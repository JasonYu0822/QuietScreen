using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;

namespace QuietScreen
{
    internal sealed class ScreensaverController
    {
        private readonly Application _application;
        private readonly SceneDefinition _scene;
        private readonly MediaSessionService _media;
        private readonly bool _allMonitors;
        private readonly IList<string> _monitorIds;
        private readonly bool _mouseMoveCloses;
        private readonly bool _mouseClickCloses;
        private readonly bool _showCloseButton;
        private readonly bool _keyboardCloses;
        private readonly bool _anyKeyCloses;
        private readonly ScreensaverShortcut _closeShortcut;
        private readonly bool _dimEnabled;
        private readonly List<FullscreenWindow> _windows;
        private readonly DispatcherTimer _inputTimer;
        private readonly DispatcherTimer _dimTimer;
        private readonly NativeMethods.LowLevelKeyboardProc _keyboardHook;
        private readonly NativeMethods.LowLevelMouseProc _mouseHook;

        private NativeMethods.POINT _lastCursor;
        private DateTime _armedAt;
        private IntPtr _keyboardHookHandle;
        private IntPtr _mouseHookHandle;
        private bool _dismissRequested;
        private bool _dismissing;
        private bool _monitoring;
        private bool _finished;

        internal ScreensaverController(
            Application application,
            SceneDefinition scene,
            MediaSessionService media,
            BehaviorSettings behavior)
        {
            _application = application;
            _scene = scene;
            _media = media;

            if (behavior == null)
            {
                behavior = BehaviorSettings.CreateDefault();
            }

            _allMonitors = behavior.ShowOnAllMonitors;
            _monitorIds = behavior.MonitorIds;
            _mouseMoveCloses = String.Equals(
                behavior.MouseCloseMode,
                ScreensaverMouseCloseModes.Move,
                StringComparison.Ordinal);
            _mouseClickCloses = String.Equals(
                behavior.MouseCloseMode,
                ScreensaverMouseCloseModes.Click,
                StringComparison.Ordinal);
            _showCloseButton = String.Equals(
                behavior.MouseCloseMode,
                ScreensaverMouseCloseModes.Button,
                StringComparison.Ordinal);
            _keyboardCloses = behavior.KeyboardCloseEnabled;
            _anyKeyCloses = String.Equals(
                behavior.KeyboardCloseMode,
                ScreensaverKeyboardCloseModes.Any,
                StringComparison.Ordinal);

            ScreensaverInput.TryGetCloseShortcut(
                behavior.KeyboardCloseKey,
                out _closeShortcut);
            _dimEnabled = behavior.DimEnabled;
            _windows = new List<FullscreenWindow>();

            _inputTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(90)
            };
            _inputTimer.Tick += CheckCursor;

            _dimTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMinutes(
                    behavior.DimAfterMinutes)
            };
            _dimTimer.Tick += BeginDim;

            _keyboardHook =
                new NativeMethods.LowLevelKeyboardProc(
                    KeyboardHookCallback);
            _mouseHook =
                new NativeMethods.LowLevelMouseProc(
                    MouseHookCallback);
        }

        internal event EventHandler Finished;

        internal bool IsActive
        {
            get { return _monitoring && !_dismissing; }
        }

        internal void Start()
        {
            _application.Exit += ApplicationExit;

            Mouse.OverrideCursor = null;
            Mouse.UpdateCursor();

            InstallInputHooks();

            List<MonitorBounds> all =
                NativeMethods.GetMonitors();
            MonitorBounds primary = FindPrimary(all);
            List<MonitorBounds> targets =
                SelectMonitors(
                    all,
                    primary,
                    _allMonitors,
                    _monitorIds);
            MonitorBounds presentationPrimary = FindPrimary(targets);

            for (int index = 0; index < targets.Count; index++)
            {
                if (_dismissing)
                {
                    Dismiss();
                    return;
                }

                MonitorBounds bounds = targets[index];
                FullscreenWindow window = null;

                try
                {
                    window = new FullscreenWindow(
                        _scene,
                        _media,
                        bounds,
                        Object.ReferenceEquals(bounds, presentationPrimary),
                        !_mouseMoveCloses,
                        _showCloseButton);

                    window.Closed += WindowClosed;
                    window.CloseRequested += WindowCloseRequested;
                    if (_keyboardCloses)
                    {
                        window.PreviewKeyDown += WindowPreviewKeyDown;
                    }
                    window.Show();
                    _windows.Add(window);
                }
                catch (Exception exception)
                {
                    if (window != null)
                    {
                        window.Closed -= WindowClosed;
                        window.CloseRequested -= WindowCloseRequested;
                        window.PreviewKeyDown -= WindowPreviewKeyDown;
                        try
                        {
                            window.Close();
                        }
                        catch
                        {
                        }
                    }

                    DiagnosticsLog.Write(
                        "创建全屏窗口失败。",
                        exception);
                }
            }

            if (_windows.Count == 0)
            {
                CleanupInput();
                Complete();
                return;
            }

            NativeMethods.GetCursorPos(out _lastCursor);
            _armedAt = DateTime.UtcNow.AddMilliseconds(500);
            _monitoring = true;

            if (_mouseMoveCloses)
            {
                _inputTimer.Start();
            }

            if (_dimEnabled)
            {
                _dimTimer.Start();
            }
        }

        private static List<MonitorBounds> SelectMonitors(
            List<MonitorBounds> all,
            MonitorBounds primary,
            bool allMonitors,
            IList<string> monitorIds)
        {
            List<MonitorBounds> targets =
                new List<MonitorBounds>();

            if (allMonitors)
            {
                for (int index = 0; index < all.Count; index++)
                {
                    if (!all[index].IsEmpty)
                    {
                        targets.Add(all[index]);
                    }
                }
            }
            else if (primary != null)
            {
                if (monitorIds != null && monitorIds.Count > 0)
                {
                    for (int index = 0; index < all.Count; index++)
                    {
                        MonitorBounds monitor = all[index];
                        if (monitor != null &&
                            !monitor.IsEmpty &&
                            ContainsMonitorId(
                                monitorIds,
                                monitor.Id))
                        {
                            targets.Add(monitor);
                        }
                    }
                }

                if (targets.Count == 0)
                {
                    targets.Add(primary);
                }
            }
            else if (all.Count > 0)
            {
                targets.Add(all[0]);
            }

            return targets;
        }

        private static bool ContainsMonitorId(
            IList<string> ids,
            string id)
        {
            if (ids == null || String.IsNullOrEmpty(id))
            {
                return false;
            }

            for (int index = 0; index < ids.Count; index++)
            {
                if (String.Equals(
                    ids[index],
                    id,
                    StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static MonitorBounds FindPrimary(
            List<MonitorBounds> monitors)
        {
            if (monitors == null || monitors.Count == 0)
            {
                return null;
            }

            for (int index = 0; index < monitors.Count; index++)
            {
                if (monitors[index].IsPrimary)
                {
                    return monitors[index];
                }
            }

            return monitors[0];
        }

        private void CheckCursor(
            object sender,
            EventArgs e)
        {
            if (!_monitoring || _dismissing || !_mouseMoveCloses)
            {
                return;
            }

            NativeMethods.POINT current;
            if (!NativeMethods.GetCursorPos(out current))
            {
                return;
            }

            if (DateTime.UtcNow < _armedAt)
            {
                _lastCursor = current;
                return;
            }

            if (current.X != _lastCursor.X ||
                current.Y != _lastCursor.Y)
            {
                _lastCursor = current;
                Dismiss();
            }
        }

        private void InstallInputHooks()
        {
            IntPtr module = NativeMethods.GetModuleHandle(null);

            if (_keyboardCloses)
            {
                InstallKeyboardHook(module);
            }

            try
            {
                _mouseHookHandle =
                    NativeMethods.SetWindowsHookEx(
                        NativeMethods.WH_MOUSE_LL,
                        _mouseHook,
                        module,
                        0);
            }
            catch (Exception exception)
            {
                DiagnosticsLog.Write(
                    "安装全局鼠标钩子失败。",
                    exception);
            }

            if (_mouseHookHandle == IntPtr.Zero && _mouseMoveCloses)
            {
                DiagnosticsLog.Write(
                    "无法安装全局鼠标钩子，鼠标移动退出将依赖窗口消息。",
                    null);
            }
        }

        private void InstallKeyboardHook(IntPtr module)
        {
            try
            {
                _keyboardHookHandle =
                    NativeMethods.SetWindowsHookEx(
                        NativeMethods.WH_KEYBOARD_LL,
                        _keyboardHook,
                        module,
                        0);
            }
            catch (Exception exception)
            {
                DiagnosticsLog.Write(
                    "安装全局键盘钩子失败。",
                    exception);
            }

            if (_keyboardHookHandle == IntPtr.Zero)
            {
                DiagnosticsLog.Write(
                    "无法安装全局键盘钩子，键盘退出将依赖窗口消息。",
                    null);
            }
        }

        private IntPtr KeyboardHookCallback(
            int code,
            IntPtr wParam,
            IntPtr lParam)
        {
            if (!_keyboardCloses)
            {
                return NativeMethods.CallNextHookEx(
                    _keyboardHookHandle,
                    code,
                    wParam,
                    lParam);
            }

            if (code >= 0 &&
                IsKeyDownMessage(wParam.ToInt32()) &&
                CanDismissFromInput())
            {
                NativeMethods.KBDLLHOOKSTRUCT data =
                    (NativeMethods.KBDLLHOOKSTRUCT)
                    Marshal.PtrToStructure(
                        lParam,
                        typeof(NativeMethods.KBDLLHOOKSTRUCT));
                int virtualKey = (int)data.VirtualKeyCode;

                if (IsCloseKey(virtualKey))
                {
                    RequestDismiss();
                    return new IntPtr(1);
                }
            }

            return NativeMethods.CallNextHookEx(
                _keyboardHookHandle,
                code,
                wParam,
                lParam);
        }

        private void WindowPreviewKeyDown(object sender, KeyEventArgs args)
        {
            if (!CanDismissFromInput())
            {
                return;
            }

            Key key = args.Key == Key.System ? args.SystemKey : args.Key;
            if (IsCloseKey(KeyInterop.VirtualKeyFromKey(key)))
            {
                args.Handled = true;
                RequestDismiss();
            }
        }

        private bool IsCloseKey(int virtualKey)
        {
            if (_anyKeyCloses)
            {
                return true;
            }

            ScreensaverShortcut shortcut = _closeShortcut;
            return shortcut != null && shortcut.VirtualKey == virtualKey &&
                (!shortcut.HasModifier || (
                    shortcut.Control == IsVirtualKeyDown(0x11) &&
                    shortcut.Alt == IsVirtualKeyDown(0x12) &&
                    shortcut.Shift == IsVirtualKeyDown(0x10) &&
                    shortcut.Win == (IsVirtualKeyDown(0x5B) ||
                        IsVirtualKeyDown(0x5C))));
        }

        private static bool IsVirtualKeyDown(int virtualKey)
        {
            return NativeMethods.GetAsyncKeyState(virtualKey) < 0;
        }

        private IntPtr MouseHookCallback(
            int code,
            IntPtr wParam,
            IntPtr lParam)
        {
            if (code >= 0 &&
                CanDismissFromInput())
            {
                int message = wParam.ToInt32();
                if ((_mouseMoveCloses &&
                    message == NativeMethods.WM_MOUSEMOVE) ||
                    (_mouseClickCloses &&
                    IsMouseButtonMessage(message)))
                {
                    RequestDismiss();
                    if (_mouseClickCloses)
                    {
                        return new IntPtr(1);
                    }
                }
            }

            return NativeMethods.CallNextHookEx(
                _mouseHookHandle,
                code,
                wParam,
                lParam);
        }

        private static bool IsMouseButtonMessage(int message)
        {
            return message == NativeMethods.WM_LBUTTONDOWN ||
                message == NativeMethods.WM_RBUTTONDOWN ||
                message == NativeMethods.WM_MBUTTONDOWN ||
                message == NativeMethods.WM_XBUTTONDOWN;
        }

        private bool CanDismissFromInput()
        {
            return _monitoring &&
                !_dismissing &&
                DateTime.UtcNow >= _armedAt;
        }

        private void RequestDismiss()
        {
            if (_dismissRequested || !CanDismissFromInput())
            {
                return;
            }

            _dismissRequested = true;
            _application.Dispatcher.BeginInvoke(
                new Action(Dismiss));
        }

        private static bool IsKeyDownMessage(int message)
        {
            return message == NativeMethods.WM_KEYDOWN ||
                message == NativeMethods.WM_SYSKEYDOWN;
        }

        private void BeginDim(
            object sender,
            EventArgs e)
        {
            _dimTimer.Stop();
            if (!_monitoring || _dismissing)
            {
                return;
            }

            for (int index = 0; index < _windows.Count; index++)
            {
                try
                {
                    _windows[index].StartDim();
                }
                catch (Exception exception)
                {
                    DiagnosticsLog.Write(
                        "启动变暗动画失败。",
                        exception);
                }
            }
        }

        private void WindowCloseRequested(
            object sender,
            EventArgs e)
        {
            Dismiss();
        }

        private void WindowClosed(
            object sender,
            EventArgs e)
        {
            if (!_dismissing)
            {
                Dismiss();
            }
        }

        internal void Dismiss()
        {
            if (_dismissing)
            {
                return;
            }

            _dismissing = true;
            _monitoring = false;
            CleanupInput();

            FullscreenWindow[] windows = _windows.ToArray();
            _windows.Clear();

            for (int index = 0; index < windows.Length; index++)
            {
                windows[index].Closed -= WindowClosed;
                windows[index].CloseRequested -= WindowCloseRequested;
                windows[index].PreviewKeyDown -= WindowPreviewKeyDown;
                try
                {
                    windows[index].Close();
                }
                catch
                {
                }
            }

            Complete();
        }

        private void CleanupInput()
        {
            _monitoring = false;
            _inputTimer.Stop();
            _dimTimer.Stop();
            RemoveInputHooks();
            _application.Exit -= ApplicationExit;

            Mouse.OverrideCursor = null;
            Mouse.UpdateCursor();
        }

        private void RemoveInputHooks()
        {
            if (_keyboardHookHandle != IntPtr.Zero)
            {
                try
                {
                    NativeMethods.UnhookWindowsHookEx(
                        _keyboardHookHandle);
                }
                catch (Exception exception)
                {
                    DiagnosticsLog.Write(
                        "移除全局键盘钩子失败。",
                        exception);
                }

                _keyboardHookHandle = IntPtr.Zero;
            }

            if (_mouseHookHandle != IntPtr.Zero)
            {
                try
                {
                    NativeMethods.UnhookWindowsHookEx(
                        _mouseHookHandle);
                }
                catch (Exception exception)
                {
                    DiagnosticsLog.Write(
                        "移除全局鼠标钩子失败。",
                        exception);
                }

                _mouseHookHandle = IntPtr.Zero;
            }
        }

        private void Complete()
        {
            if (_finished)
            {
                return;
            }

            _finished = true;
            EventHandler handler = Finished;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        private void ApplicationExit(
            object sender,
            ExitEventArgs e)
        {
            CleanupInput();
        }
    }
}
