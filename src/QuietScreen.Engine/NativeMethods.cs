using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace QuietScreen
{
    internal sealed class MonitorBounds
    {
        internal string Id;
        internal string Name;
        internal int Left;
        internal int Top;
        internal int Width;
        internal int Height;
        internal bool IsPrimary;

        internal bool IsEmpty
        {
            get { return Width <= 0 || Height <= 0; }
        }
    }

    internal static class NativeMethods
    {
        internal const int WM_KEYDOWN = 0x0100;
        internal const int WM_SYSKEYDOWN = 0x0104;
        internal const int WM_HOTKEY = 0x0312;
        internal const int WM_MOUSEMOVE = 0x0200;
        internal const int WM_LBUTTONDOWN = 0x0201;
        internal const int WM_RBUTTONDOWN = 0x0204;
        internal const int WM_MBUTTONDOWN = 0x0207;
        internal const int WM_XBUTTONDOWN = 0x020B;
        internal const int WM_MOUSEWHEEL = 0x020A;
        internal const int WM_MOUSEHWHEEL = 0x020E;
        internal const uint MOD_ALT = 0x0001;
        internal const uint MOD_CONTROL = 0x0002;
        internal const uint MOD_SHIFT = 0x0004;
        internal const uint MOD_WIN = 0x0008;
        internal const uint MOD_NOREPEAT = 0x4000;

        internal const int WH_KEYBOARD_LL = 13;
        internal const int WH_MOUSE_LL = 14;

        internal const uint SWP_NOACTIVATE = 0x0010;
        internal const uint SWP_FRAMECHANGED = 0x0020;
        internal const uint SWP_SHOWWINDOW = 0x0040;
        internal const int SW_RESTORE = 9;

        internal static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

        private const uint MONITORINFOF_PRIMARY = 1;
        private const int SM_CXSCREEN = 0;
        private const int SM_CYSCREEN = 1;

        [StructLayout(LayoutKind.Sequential)]
        internal struct POINT
        {
            internal int X;
            internal int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct RECT
        {
            internal int Left;
            internal int Top;
            internal int Right;
            internal int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct KBDLLHOOKSTRUCT
        {
            internal uint VirtualKeyCode;
            internal uint ScanCode;
            internal uint Flags;
            internal uint Time;
            internal IntPtr ExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO
        {
            internal uint cbSize;
            internal uint dwTime;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct MONITORINFOEX
        {
            internal uint cbSize;
            internal RECT rcMonitor;
            internal RECT rcWork;
            internal uint dwFlags;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            internal string szDevice;
        }

        private delegate bool MonitorEnumProc(
            IntPtr monitor,
            IntPtr deviceContext,
            ref RECT monitorRect,
            IntPtr data);

        internal delegate IntPtr LowLevelKeyboardProc(
            int code,
            IntPtr wParam,
            IntPtr lParam);

        internal delegate IntPtr LowLevelMouseProc(
            int code,
            IntPtr wParam,
            IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowPos(
            IntPtr window,
            IntPtr insertAfter,
            int x,
            int y,
            int width,
            int height,
            uint flags);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool RegisterHotKey(
            IntPtr window,
            int identifier,
            uint modifiers,
            uint virtualKey);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool UnregisterHotKey(
            IntPtr window,
            int identifier);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern IntPtr SetWindowsHookEx(
            int hookType,
            LowLevelKeyboardProc callback,
            IntPtr module,
            uint threadId);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern IntPtr SetWindowsHookEx(
            int hookType,
            LowLevelMouseProc callback,
            IntPtr module,
            uint threadId);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool UnhookWindowsHookEx(IntPtr hook);

        [DllImport("user32.dll")]
        internal static extern IntPtr CallNextHookEx(
            IntPtr hook,
            int code,
            IntPtr wParam,
            IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        internal static extern IntPtr GetModuleHandle(string moduleName);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetCursorPos(out POINT point);

        [DllImport("user32.dll")]
        internal static extern short GetAsyncKeyState(int virtualKey);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool IsWindow(IntPtr window);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetForegroundWindow(IntPtr window);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool ShowWindow(
            IntPtr window,
            int command);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetLastInputInfo(
            ref LASTINPUTINFO inputInfo);

        [DllImport("kernel32.dll")]
        private static extern ulong GetTickCount64();

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumDisplayMonitors(
            IntPtr deviceContext,
            IntPtr clipRect,
            MonitorEnumProc callback,
            IntPtr data);

        [DllImport(
            "user32.dll",
            EntryPoint = "GetMonitorInfoW",
            ExactSpelling = true,
            CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetMonitorInfo(
            IntPtr monitor,
            ref MONITORINFOEX info);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int index);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(
            POINT point,
            uint flags);

        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(
            IntPtr monitor,
            int dpiType,
            out uint dpiX,
            out uint dpiY);

        internal static uint GetDpiForPoint(int x, int y)
        {
            try
            {
                POINT point = new POINT();
                point.X = x;
                point.Y = y;
                IntPtr monitor = MonitorFromPoint(point, 2);
                uint dpiX;
                uint dpiY;
                if (monitor != IntPtr.Zero &&
                    GetDpiForMonitor(
                        monitor,
                        0,
                        out dpiX,
                        out dpiY) == 0 &&
                    dpiX > 0)
                {
                    return dpiX;
                }
            }
            catch
            {
            }

            return 96;
        }

        internal static void SetWindowPosition(
            IntPtr window,
            int x,
            int y,
            int width,
            int height)
        {
            SetWindowPos(
                window,
                HWND_TOPMOST,
                x,
                y,
                width,
                height,
                SWP_FRAMECHANGED);
        }

        internal static uint GetIdleMilliseconds()
        {
            LASTINPUTINFO inputInfo = new LASTINPUTINFO();
            inputInfo.cbSize = (uint)Marshal.SizeOf(
                typeof(LASTINPUTINFO));

            if (!GetLastInputInfo(ref inputInfo))
            {
                return 0;
            }

            ulong now = GetTickCount64();
            return unchecked((uint)now - inputInfo.dwTime);
        }

        internal static uint GetLastInputTick()
        {
            LASTINPUTINFO inputInfo = new LASTINPUTINFO();
            inputInfo.cbSize = (uint)Marshal.SizeOf(
                typeof(LASTINPUTINFO));

            if (!GetLastInputInfo(ref inputInfo))
            {
                return 0;
            }

            return inputInfo.dwTime;
        }

        internal static List<MonitorBounds> GetMonitors()
        {
            List<MonitorBounds> monitors = new List<MonitorBounds>();

            try
            {
                MonitorEnumProc callback = delegate(
                    IntPtr monitor,
                    IntPtr deviceContext,
                    ref RECT monitorRect,
                    IntPtr data)
                {
                    MONITORINFOEX info = new MONITORINFOEX();
                    info.cbSize = (uint)Marshal.SizeOf(
                        typeof(MONITORINFOEX));

                    RECT bounds = monitorRect;
                    uint flags = 0;
                    string deviceName = null;

                    if (GetMonitorInfo(monitor, ref info))
                    {
                        bounds = info.rcMonitor;
                        flags = info.dwFlags;
                        deviceName = info.szDevice;
                    }

                    int width = bounds.Right - bounds.Left;
                    int height = bounds.Bottom - bounds.Top;

                    if (width > 0 && height > 0)
                    {
                        MonitorBounds item = new MonitorBounds();
                        if (String.IsNullOrWhiteSpace(deviceName))
                        {
                            deviceName = "MONITOR-" +
                                monitors.Count.ToString();
                        }

                        item.Id = deviceName.Trim();
                        item.Left = bounds.Left;
                        item.Top = bounds.Top;
                        item.Width = width;
                        item.Height = height;
                        item.IsPrimary =
                            (flags & MONITORINFOF_PRIMARY) != 0;
                        item.Name = "显示器 " +
                            (monitors.Count + 1).ToString();
                        monitors.Add(item);
                    }

                    return true;
                };

                EnumDisplayMonitors(
                    IntPtr.Zero,
                    IntPtr.Zero,
                    callback,
                    IntPtr.Zero);
                GC.KeepAlive(callback);
            }
            catch
            {
                monitors.Clear();
            }

            if (monitors.Count == 0)
            {
                int width = GetSystemMetrics(SM_CXSCREEN);
                int height = GetSystemMetrics(SM_CYSCREEN);

                if (width > 0 && height > 0)
                {
                    MonitorBounds primary = new MonitorBounds();
                    primary.Id = "PRIMARY";
                    primary.Left = 0;
                    primary.Top = 0;
                    primary.Width = width;
                    primary.Height = height;
                    primary.IsPrimary = true;
                    primary.Name = "显示器 1";
                    monitors.Add(primary);
                }
            }

            for (int index = 0; index < monitors.Count; index++)
            {
                MonitorBounds item = monitors[index];
                item.Name = "显示器 " +
                    (index + 1).ToString() +
                    (item.IsPrimary ? "（主）" : String.Empty);
            }

            return monitors;
        }

        internal static MonitorBounds GetPrimaryMonitor()
        {
            List<MonitorBounds> monitors = GetMonitors();
            if (monitors.Count == 0)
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

        internal static void FillScreen(
            Window window,
            MonitorBounds bounds)
        {
            if (window == null || bounds == null || bounds.IsEmpty)
            {
                return;
            }

            WindowInteropHelper helper = new WindowInteropHelper(window);
            IntPtr handle = helper.EnsureHandle();

            SetWindowPos(
                handle,
                HWND_TOPMOST,
                bounds.Left,
                bounds.Top,
                bounds.Width,
                bounds.Height,
                SWP_FRAMECHANGED |
                    SWP_SHOWWINDOW |
                    SWP_NOACTIVATE);
        }
    }
}
