using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace QuietScreen
{
    internal sealed class GlobalHotkeyService : IDisposable
    {
        private const int HotkeyIdentifier = 0x5153;
        private const int ErrorHotkeyAlreadyRegistered = 1409;
        private const int WindowStylePopup = unchecked((int)0x80000000);
        private const int ExtendedStyleToolWindow = 0x00000080;
        private static readonly IntPtr MessageOnlyParent =
            new IntPtr(-3);

        private readonly Action _action;
        private readonly HwndSourceHook _hook;
        private HwndSource _source;

        private bool _disposed;
        private bool _registered;
        private bool _reportedSourceFailure;
        private string _registeredShortcut;
        private string _lastFailedShortcut;

        internal GlobalHotkeyService(Action action)
        {
            if (action == null)
            {
                throw new ArgumentNullException("action");
            }

            _action = action;
            _hook = new HwndSourceHook(WindowMessageHook);

            try
            {
                HwndSourceParameters parameters =
                    new HwndSourceParameters(
                        "QuietScreen.GlobalHotkeySink");
                parameters.Width = 1;
                parameters.Height = 1;
                parameters.ParentWindow = MessageOnlyParent;
                parameters.WindowStyle = WindowStylePopup;
                parameters.ExtendedWindowStyle =
                    ExtendedStyleToolWindow;

                _source = new HwndSource(parameters);
                _source.AddHook(_hook);
            }
            catch (Exception exception)
            {
                _source = null;
                DiagnosticsLog.Write(
                    "创建全局快捷键消息窗口失败。",
                    exception);
            }
        }

        internal bool IsRegistered
        {
            get { return _registered; }
        }

        internal string RegisteredShortcut
        {
            get { return _registeredShortcut; }
        }

        internal void Update(string shortcutText)
        {
            if (_disposed)
            {
                return;
            }

            string desired =
                ScreensaverInput.NormalizeShortcut(shortcutText);
            if (_registered &&
                String.Equals(
                    desired,
                    _registeredShortcut,
                    StringComparison.OrdinalIgnoreCase))
            {
                _lastFailedShortcut = null;
                return;
            }

            UnregisterCurrent();

            if (String.IsNullOrEmpty(desired))
            {
                _lastFailedShortcut = null;
                return;
            }

            ScreensaverShortcut shortcut;
            if (!ScreensaverInput.TryParseShortcut(
                desired,
                out shortcut) ||
                !shortcut.HasModifier)
            {
                ReportRegistrationFailure(
                    desired,
                    null);
                return;
            }

            if (_source == null ||
                _source.Handle == IntPtr.Zero)
            {
                if (!_reportedSourceFailure)
                {
                    _reportedSourceFailure = true;
                    DiagnosticsLog.Write(
                        "全局快捷键消息窗口不可用，未注册 " +
                        desired + "。",
                        null);
                }
                return;
            }

            uint modifiers = BuildModifiers(shortcut);
            bool registered = NativeMethods.RegisterHotKey(
                _source.Handle,
                HotkeyIdentifier,
                modifiers,
                (uint)shortcut.VirtualKey);

            if (!registered)
            {
                int errorCode = Marshal.GetLastWin32Error();
                Win32Exception exception = null;
                if (errorCode != 0)
                {
                    exception = new Win32Exception(errorCode);
                }

                ReportRegistrationFailure(
                    desired,
                    exception);
                return;
            }

            _registered = true;
            _registeredShortcut = desired;
            _lastFailedShortcut = null;
        }

        private static uint BuildModifiers(
            ScreensaverShortcut shortcut)
        {
            uint modifiers = NativeMethods.MOD_NOREPEAT;
            if (shortcut.Control)
            {
                modifiers |= NativeMethods.MOD_CONTROL;
            }

            if (shortcut.Alt)
            {
                modifiers |= NativeMethods.MOD_ALT;
            }

            if (shortcut.Shift)
            {
                modifiers |= NativeMethods.MOD_SHIFT;
            }

            if (shortcut.Win)
            {
                modifiers |= NativeMethods.MOD_WIN;
            }

            return modifiers;
        }

        private void ReportRegistrationFailure(
            string shortcut,
            Exception exception)
        {
            if (String.Equals(
                shortcut,
                _lastFailedShortcut,
                StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            _lastFailedShortcut = shortcut;

            Win32Exception win32 = exception as Win32Exception;
            string message;
            if (win32 != null &&
                win32.NativeErrorCode ==
                    ErrorHotkeyAlreadyRegistered)
            {
                message = "全局快捷键 " + shortcut +
                    " 已被其他程序占用。";
            }
            else
            {
                message = "注册全局快捷键 " + shortcut +
                    " 失败。";
            }

            DiagnosticsLog.Write(message, exception);
        }

        private IntPtr WindowMessageHook(
            IntPtr window,
            int message,
            IntPtr wParam,
            IntPtr lParam,
            ref bool handled)
        {
            if (message != NativeMethods.WM_HOTKEY ||
                wParam.ToInt32() != HotkeyIdentifier)
            {
                return IntPtr.Zero;
            }

            handled = true;
            if (_disposed)
            {
                return IntPtr.Zero;
            }

            try
            {
                _action();
            }
            catch (Exception exception)
            {
                DiagnosticsLog.Write(
                    "处理全局快捷键时发生错误。",
                    exception);
            }

            return IntPtr.Zero;
        }

        private void UnregisterCurrent()
        {
            if (!_registered || _source == null)
            {
                _registered = false;
                _registeredShortcut = null;
                return;
            }

            bool unregistered = NativeMethods.UnregisterHotKey(
                _source.Handle,
                HotkeyIdentifier);
            if (!unregistered)
            {
                int errorCode = Marshal.GetLastWin32Error();
                Win32Exception exception = null;
                if (errorCode != 0)
                {
                    exception = new Win32Exception(errorCode);
                }

                DiagnosticsLog.Write(
                    "注销全局快捷键失败。",
                    exception);
            }

            _registered = false;
            _registeredShortcut = null;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            UnregisterCurrent();

            if (_source != null)
            {
                _source.RemoveHook(_hook);
                _source.Dispose();
                _source = null;
            }
        }
    }
}
