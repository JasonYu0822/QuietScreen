using System;

namespace QuietScreen
{
    public static class QuietScreenRuntime
    {
        public const string LibraryPathEnvironmentVariable =
            "QUIET_SCREEN_LIBRARY";

        public const string EngineMutexName =
            @"Local\QuietScreen.Engine";
        public const string SettingsMutexName =
            @"Local\QuietScreen.Settings";
        public const string PresentationMutexName =
            @"Local\QuietScreen.Presentation";
        public const string LibraryMutexName =
            @"Local\QuietScreen.Library";

        public const string EngineExecutableName = "静屏.exe";
        public const string SettingsExecutableName = "静屏设置.exe";
        public const string SettingsDirectoryName = "Settings";

        public const string RunValueName = "QuietScreen";
        public const string RunKeyPath =
            @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static string DefaultLibraryPath
        {
            get
            {
                string overridePath = Environment.GetEnvironmentVariable(
                    LibraryPathEnvironmentVariable);
                if (!String.IsNullOrWhiteSpace(overridePath))
                {
                    return System.IO.Path.GetFullPath(overridePath.Trim());
                }

                return System.IO.Path.Combine(
                    Environment.GetFolderPath(
                        Environment.SpecialFolder.LocalApplicationData),
                    "QuietScreen",
                    "library.json");
            }
        }
    }
}
