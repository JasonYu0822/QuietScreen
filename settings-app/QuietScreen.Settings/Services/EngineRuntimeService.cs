using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Microsoft.Win32;
using QuietScreen;

namespace QuietScreenSettings.Services
{
    internal sealed class EngineRuntimeService
    {
        internal string EnginePath
        {
            get
            {
                string overridePath = Environment.GetEnvironmentVariable(
                    "QUIET_SCREEN_ENGINE");
                if (!String.IsNullOrWhiteSpace(overridePath))
                {
                    return Path.GetFullPath(overridePath.Trim());
                }

                string baseDirectory = AppContext.BaseDirectory.TrimEnd(
                    Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar);
                DirectoryInfo parent = Directory.GetParent(baseDirectory);
                string directory = parent == null
                    ? baseDirectory
                    : parent.FullName;
                return Path.Combine(
                    directory,
                    QuietScreenRuntime.EngineExecutableName);
            }
        }

        internal string RequireEnginePath()
        {
            string path = EnginePath;
            if (String.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                throw new FileNotFoundException(
                    "找不到静屏.exe。请确认设置端位于 " +
                    "输出目录的 Settings 文件夹中，或设置 " +
                    "QUIET_SCREEN_ENGINE 环境变量。",
                    path);
            }

            return path;
        }

        internal bool IsEngineRunning()
        {
            try
            {
                using (Mutex mutex = Mutex.OpenExisting(
                    QuietScreenRuntime.EngineMutexName))
                {
                    return true;
                }
            }
            catch (WaitHandleCannotBeOpenedException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return true;
            }
            catch
            {
                return false;
            }
        }

        internal void LaunchBackground()
        {
            Launch("--background");
        }

        internal void LaunchPreview()
        {
            if (IsPresentationRunning())
            {
                throw new InvalidOperationException(
                    "已有场景正在全屏显示。请先退出当前全屏画面。");
            }

            Launch("--preview");
        }

        internal bool IsPresentationRunning()
        {
            try
            {
                using (Mutex mutex = Mutex.OpenExisting(
                    QuietScreenRuntime.PresentationMutexName))
                {
                    return true;
                }
            }
            catch (WaitHandleCannotBeOpenedException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return true;
            }
            catch
            {
                return false;
            }
        }

        internal void SetStartAtLogin(bool enabled)
        {
            using (RegistryKey runKey = Registry.CurrentUser.CreateSubKey(
                QuietScreenRuntime.RunKeyPath,
                true))
            {
                if (runKey == null)
                {
                    throw new InvalidOperationException(
                        "无法打开当前用户的登录启动项。");
                }

                if (!enabled)
                {
                    runKey.DeleteValue(
                        QuietScreenRuntime.RunValueName,
                        false);
                    return;
                }

                string path = RequireEnginePath();
                runKey.SetValue(
                    QuietScreenRuntime.RunValueName,
                    "\"" + path + "\" --background",
                    RegistryValueKind.String);
            }
        }

        private void Launch(string arguments)
        {
            string path = RequireEnginePath();
            string directory = Path.GetDirectoryName(path);
            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = path,
                Arguments = arguments ?? String.Empty,
                WorkingDirectory = String.IsNullOrWhiteSpace(directory)
                    ? AppContext.BaseDirectory
                    : directory,
                UseShellExecute = false
            };

            using (Process.Start(startInfo))
            {
            }
        }
    }
}
