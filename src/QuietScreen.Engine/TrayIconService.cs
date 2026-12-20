using System;
using System.IO;
using System.Windows.Forms;

namespace QuietScreen
{
    internal sealed class TrayIconService : IDisposable
    {
        private readonly Action _showScreensaver;
        private readonly Action _openSettings;
        private readonly Action _exitApplication;
        private readonly NotifyIcon _notifyIcon;
        private readonly System.Drawing.Icon _icon;
        private readonly bool _ownsIcon;
        private TrayMenuWindow _menuWindow;
        private bool _disposed;

        internal TrayIconService(
            Action showScreensaver,
            Action openSettings,
            Action exitApplication)
        {
            if (showScreensaver == null)
            {
                throw new ArgumentNullException("showScreensaver");
            }

            if (openSettings == null)
            {
                throw new ArgumentNullException("openSettings");
            }

            if (exitApplication == null)
            {
                throw new ArgumentNullException("exitApplication");
            }

            _showScreensaver = showScreensaver;
            _openSettings = openSettings;
            _exitApplication = exitApplication;

            _icon = LoadApplicationIcon(out _ownsIcon);

            _notifyIcon = new NotifyIcon
            {
                Icon = _icon,
                Text = "静屏",
                Visible = false
            };
            _notifyIcon.MouseUp += TrayMouseUp;
        }

        internal void Show()
        {
            if (_disposed)
            {
                return;
            }

            _notifyIcon.Visible = true;
        }

        private void TrayMouseUp(
            object sender,
            MouseEventArgs e)
        {
            if (_disposed)
            {
                return;
            }

            if (e.Button == MouseButtons.Left)
            {
                InvokeSafely(
                    _openSettings,
                    "打开屏保设置失败。");
            }
            else if (e.Button == MouseButtons.Right)
            {
                ShowMenu();
            }
        }

        private void ShowMenu()
        {
            try
            {
                if (_menuWindow != null)
                {
                    _menuWindow.RequestClose();
                    _menuWindow = null;
                }

                TrayMenuWindow menu = new TrayMenuWindow(
                    delegate
                    {
                        InvokeSafely(
                            _showScreensaver,
                            "打开屏保失败。");
                    },
                    delegate
                    {
                        InvokeSafely(
                            _openSettings,
                            "打开屏保设置失败。");
                    },
                    delegate
                    {
                        InvokeSafely(
                            _exitApplication,
                            "退出静屏失败。");
                    });
                menu.Closed += delegate
                {
                    if (ReferenceEquals(_menuWindow, menu))
                    {
                        _menuWindow = null;
                    }
                };
                _menuWindow = menu;
                System.Drawing.Point cursor = Cursor.Position;
                menu.ShowAt(new System.Windows.Point(
                    cursor.X,
                    cursor.Y));
            }
            catch (Exception exception)
            {
                _menuWindow = null;
                DiagnosticsLog.Write(
                    "显示托盘菜单失败。",
                    exception);
            }
        }

        private static void InvokeSafely(
            Action action,
            string errorMessage)
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                DiagnosticsLog.Write(errorMessage, exception);
            }
        }

        private static System.Drawing.Icon LoadApplicationIcon(
            out bool ownsIcon)
        {
            ownsIcon = false;

            try
            {
                string executable = Environment.ProcessPath;
                if (!String.IsNullOrWhiteSpace(executable))
                {
                    System.Drawing.Icon associated =
                        System.Drawing.Icon.ExtractAssociatedIcon(
                            executable);
                    if (associated != null)
                    {
                        ownsIcon = true;
                        return associated;
                    }
                }
            }
            catch
            {
            }

            try
            {
                string path = Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory,
                    "AppIcon.ico");
                if (File.Exists(path))
                {
                    ownsIcon = true;
                    return new System.Drawing.Icon(path);
                }
            }
            catch
            {
            }

            return System.Drawing.SystemIcons.Application;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            try
            {
                _notifyIcon.Visible = false;
            }
            catch
            {
            }

            _notifyIcon.MouseUp -= TrayMouseUp;
            _notifyIcon.ContextMenuStrip = null;
            _notifyIcon.Dispose();

            if (_menuWindow != null)
            {
                _menuWindow.RequestClose();
                _menuWindow = null;
            }

            if (_ownsIcon)
            {
                _icon.Dispose();
            }
        }
    }
}
