using System;
using System.Diagnostics;
using System.IO;
using System.Windows;

namespace QuietScreen
{
    internal static class SettingsLauncher
    {
        internal static bool Launch()
        {
            string directory = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                QuietScreenRuntime.SettingsDirectoryName);
            string executable = Path.Combine(
                directory,
                QuietScreenRuntime.SettingsExecutableName);

            if (!File.Exists(executable))
            {
                MessageBox.Show(
                    "无法打开设置。\n\n" +
                    "缺少 Settings 文件夹中的静屏设置.exe。",
                    "静屏",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                return false;
            }

            if (TryActivateRunningSettings())
            {
                return true;
            }

            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = executable,
                WorkingDirectory = directory,
                UseShellExecute = false
            };

            try
            {
                using (Process process = Process.Start(startInfo))
                {
                    if (process != null)
                    {
                        return true;
                    }
                }

                MessageBox.Show(
                    "无法打开设置。",
                    "静屏",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                return false;
            }
            catch (Exception exception)
            {
                MessageBox.Show(
                    "无法打开设置。\n\n" + exception.Message,
                    "静屏",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                return false;
            }
        }

        internal static void CloseRunningSettings()
        {
            string processName = Path.GetFileNameWithoutExtension(
                QuietScreenRuntime.SettingsExecutableName);

            try
            {
                Process[] processes =
                    Process.GetProcessesByName(processName);
                for (int index = 0; index < processes.Length; index++)
                {
                    Process process = processes[index];
                    using (process)
                    {
                        try
                        {
                            if (!process.HasExited)
                            {
                                process.CloseMainWindow();
                            }
                        }
                        catch (Exception exception)
                        {
                            DiagnosticsLog.Write(
                                "关闭静屏设置窗口失败。",
                                exception);
                        }
                    }
                }
            }
            catch (Exception exception)
            {
                DiagnosticsLog.Write(
                    "查找静屏设置进程失败。",
                    exception);
            }
        }

        private static bool TryActivateRunningSettings()
        {
            string processName = Path.GetFileNameWithoutExtension(
                QuietScreenRuntime.SettingsExecutableName);

            try
            {
                Process[] processes =
                    Process.GetProcessesByName(processName);
                for (int index = 0; index < processes.Length; index++)
                {
                    Process process = processes[index];
                    using (process)
                    {
                        try
                        {
                            if (process.HasExited)
                            {
                                continue;
                            }

                            IntPtr window = process.MainWindowHandle;
                            if (window == IntPtr.Zero)
                            {
                                continue;
                            }

                            NativeMethods.ShowWindow(
                                window,
                                NativeMethods.SW_RESTORE);
                            NativeMethods.SetForegroundWindow(window);
                            return true;
                        }
                        catch (Exception exception)
                        {
                            DiagnosticsLog.Write(
                                "激活静屏设置窗口失败。",
                                exception);
                        }
                    }
                }
            }
            catch (Exception exception)
            {
                DiagnosticsLog.Write(
                    "查找静屏设置窗口失败。",
                    exception);
            }

            return false;
        }
    }
}
