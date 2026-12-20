using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using QuietScreen;

namespace QuietScreenSettings.Services
{
    internal sealed class UiStateService
    {
        private const int MaximumAccentHistory = 5;
        private readonly string _path;
        private UiState _state;

        internal UiStateService()
        {
            _path = Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData),
                "QuietScreen",
                "settings-ui.json");
            _state = Load();
        }

        internal bool SidebarCollapsed
        {
            get { return _state.SidebarCollapsed; }
        }

        internal bool HasSidebarState
        {
            get { return _state.HasSidebarState; }
        }

        internal IReadOnlyList<string> RecentAccentColors
        {
            get { return _state.RecentAccentColors; }
        }

        internal void RememberAccentColor(string value)
        {
            string color = ScreensaverAccentColors.Normalize(value);
            if (color == ScreensaverAccentColors.FollowSystem)
            {
                return;
            }

            List<string> colors = _state.RecentAccentColors;
            if (colors.Count > 0 && colors[0] == color)
            {
                return;
            }

            colors.Remove(color);
            colors.Insert(0, color);
            if (colors.Count > MaximumAccentHistory)
            {
                colors.RemoveAt(MaximumAccentHistory);
            }

            Save();
        }

        internal void SetSidebarCollapsed(bool collapsed)
        {
            if (_state.SidebarCollapsed == collapsed)
            {
                return;
            }

            _state.SidebarCollapsed = collapsed;
            _state.HasSidebarState = true;
            Save();
        }

        private UiState Load()
        {
            try
            {
                if (!File.Exists(_path))
                {
                    return new UiState();
                }

                UiState state = JsonSerializer.Deserialize<UiState>(
                    File.ReadAllText(_path));
                if (state == null)
                {
                    return new UiState();
                }

                var colors = new List<string>();
                foreach (string item in state.RecentAccentColors ?? new List<string>())
                {
                    string color = ScreensaverAccentColors.Normalize(item);
                    if (color != ScreensaverAccentColors.FollowSystem &&
                        !colors.Contains(color))
                    {
                        colors.Add(color);
                    }

                    if (colors.Count == MaximumAccentHistory)
                    {
                        break;
                    }
                }

                state.RecentAccentColors = colors;
                return state;
            }
            catch (Exception exception)
            {
                AppDiagnostics.Write(
                    "读取设置端界面状态失败。",
                    exception);
                return new UiState();
            }
        }

        private void Save()
        {
            try
            {
                string directory = Path.GetDirectoryName(_path);
                if (!String.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                string temporaryPath = _path + "." +
                    Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    File.WriteAllText(
                        temporaryPath,
                        JsonSerializer.Serialize(_state));
                    if (File.Exists(_path))
                    {
                        File.Replace(temporaryPath, _path, null, true);
                    }
                    else
                    {
                        File.Move(temporaryPath, _path);
                    }
                }
                finally
                {
                    try
                    {
                        if (File.Exists(temporaryPath))
                        {
                            File.Delete(temporaryPath);
                        }
                    }
                    catch
                    {
                    }
                }
            }
            catch (Exception exception)
            {
                AppDiagnostics.Write(
                    "保存设置端界面状态失败。",
                    exception);
            }
        }

        private sealed class UiState
        {
            [JsonPropertyName("sidebarCollapsed")]
            public bool SidebarCollapsed { get; set; }

            [JsonPropertyName("hasSidebarState")]
            public bool HasSidebarState { get; set; }

            [JsonPropertyName("recentAccentColors")]
            public List<string> RecentAccentColors { get; set; } = new List<string>();
        }
    }
}
