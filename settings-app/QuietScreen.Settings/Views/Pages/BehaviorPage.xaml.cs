using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using QuietScreen;
using QuietScreenSettings.Services;
using Windows.System;
using Windows.UI;
using Windows.UI.Core;

namespace QuietScreenSettings.Views.Pages
{
    public sealed partial class BehaviorPage : Page
    {
        private static readonly string[] PresetAccentColors =
        {
            "#FFB900", "#FF8C00", "#F7630C", "#CA5010", "#DA3B01", "#EF6950", "#D13438", "#FF4343", "#E74856",
            "#E81123", "#EA005E", "#C30052", "#E3008C", "#BF0077", "#C239B3", "#9A0089", "#0078D4", "#0063B1",
            "#8E8CD8", "#6B69D6", "#8764B8", "#744DA9", "#B146C2", "#881798", "#0099BC", "#2D7D9A", "#00B7C3",
            "#038387", "#00B294", "#018574", "#00CC6A", "#10893E", "#7A7574", "#5D5A58", "#68768A", "#515C6B",
            "#567C73", "#486860", "#498205", "#107C10", "#767676", "#4C4A48", "#69797E", "#4A5459", "#647C64",
            "#525E54", "#847545", "#7E735F"
        };

        private static readonly int[] TurnOffMinutes =
            new int[]
            {
                0,
                1,
                2,
                5,
                10,
                15,
                20,
                30,
                45,
                60,
                120,
                180,
                240,
                300
            };

        private enum ShortcutRecording
        {
            None,
            Open,
            Close
        }

        private readonly HashSet<string> _monitorDraft =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private AppServices _services;
        private bool _loading;
        private ShortcutRecording _shortcutRecording;
        private bool _keyboardCloseModePending;
        private string _presentedAccent;

        public BehaviorPage()
        {
            InitializeComponent();
            SetAccentSwatches(AccentPresetGrid, PresetAccentColors);
            BuildTurnOffItems();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            _services = App.CurrentApp.Services;
            _services.Theme.SystemAccentChanged += SystemAccentChanged;
            LoadBehavior();
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            _keyboardCloseModePending = false;
            EndShortcutRecording();
            _services.Theme.SystemAccentChanged -= SystemAccentChanged;

            base.OnNavigatedFrom(e);
        }

        private void LoadBehavior()
        {
            BehaviorSettings behavior =
                _services.Library.GetBehaviorClone();
            _shortcutRecording = ShortcutRecording.None;
            _keyboardCloseModePending = false;
            KeyboardModeExpander.IsExpanded = false;
            MonitorSelectionExpander.IsExpanded = false;
            AccentColorExpander.IsExpanded = false;
            _loading = true;
            try
            {
                SelectColorMode(behavior.ColorMode);
                UpdateAccentPresentation(behavior.AccentColor);
                IdleEnabledToggle.IsOn = behavior.IdleEnabled;
                IdleMinutesBox.Value = SceneText.NormalizeIdleMinutes(
                    behavior.IdleMinutes);
                StartAtLoginToggle.IsOn = behavior.StartAtLogin;
                AllMonitorsToggle.IsOn = behavior.ShowOnAllMonitors;
                UpdateMonitorVisibility(behavior.ShowOnAllMonitors);
                _monitorDraft.Clear();
                _monitorDraft.UnionWith(behavior.SelectedMonitorIds);
                MouseCloseModes.SelectedIndex =
                    GetMouseCloseModeIndex(behavior.MouseCloseMode);
                UpdateKeyboardPresentation(behavior);
                DimEnabledToggle.IsOn = behavior.DimEnabled;
                DimMinutesBox.Value = behavior.DimAfterMinutes;
                DimMinutesBox.IsEnabled = behavior.DimEnabled;
                UpdateColorModePreviews();
                LoadSystemTurnOff();
            }
            finally
            {
                _loading = false;
            }
        }

        private void SelectColorMode(string colorMode)
        {
            string mode = ScreensaverColorModes.Normalize(colorMode);
            ColorModeAutoButton.IsChecked =
                String.Equals(
                    mode,
                    ScreensaverColorModes.Auto,
                    StringComparison.Ordinal);
            ColorModeLightButton.IsChecked =
                String.Equals(
                    mode,
                    ScreensaverColorModes.Light,
                    StringComparison.Ordinal);
            ColorModeDarkButton.IsChecked =
                String.Equals(
                    mode,
                    ScreensaverColorModes.Dark,
                    StringComparison.Ordinal);
        }

        private void ColorModeOptionChecked(
            object sender,
            RoutedEventArgs e)
        {
            if (_loading || _services == null)
            {
                return;
            }

            RadioButton selected = sender as RadioButton;
            if (selected == null)
            {
                return;
            }

            string mode = ScreensaverColorModes.Normalize(
                selected.Tag as string);
            BehaviorSettings previous =
                _services.Library.GetBehaviorClone();
            try
            {
                _services.Library.UpdateBehavior(
                    delegate(BehaviorSettings behavior)
                    {
                        behavior.ColorMode = mode;
                    });
                _services.Theme.ApplyAppearance(
                    mode,
                    previous.AccentColor);
                SelectColorMode(mode);
            }
            catch (Exception exception)
            {
                _services.Theme.ApplyAppearance(
                    previous.ColorMode,
                    previous.AccentColor);
                _loading = true;
                SelectColorMode(previous.ColorMode);
                _loading = false;
                ShowError("无法保存颜色模式", exception.Message);
            }
        }

        private void UpdateAccentPresentation(string accentColor)
        {
            _presentedAccent = ScreensaverAccentColors.Normalize(accentColor);
            UpdateColorModePreviews();
            bool followSystem = _presentedAccent == ScreensaverAccentColors.FollowSystem;
            bool wasLoading = _loading;
            _loading = true;
            try
            {
                AccentColorSwatch.Background = new SolidColorBrush(
                    _services.Theme.GetConfiguredAccentColor());
                AccentColorText.Text = followSystem ? "跟随系统颜色" : "手动";
                FollowSystemAccentButton.IsChecked = followSystem;
                ManualAccentButton.IsChecked = !followSystem;
                AccentPalettePanel.Visibility = followSystem ? Visibility.Collapsed : Visibility.Visible;
                if (!followSystem)
                {
                    var recent = new List<string> { _presentedAccent };
                    foreach (string color in _services.UiState.RecentAccentColors)
                    {
                        if (recent.Count >= 5)
                        {
                            break;
                        }

                        if (color != _presentedAccent)
                        {
                            recent.Add(color);
                        }
                    }

                    SetAccentSwatches(AccentHistoryGrid, recent);
                    SelectAccentSwatch(AccentHistoryGrid, _presentedAccent);
                    SelectAccentSwatch(AccentPresetGrid, _presentedAccent);
                }
            }
            finally
            {
                _loading = wasLoading;
            }
        }

        private static void SetAccentSwatches(GridView grid, IEnumerable<string> colors)
        {
            grid.Items.Clear();
            foreach (string value in colors)
            {
                var swatch = new GridViewItem
                {
                    Style = grid.ItemContainerStyle,
                    Tag = value,
                    Content = new Border
                    {
                        Width = 40,
                        Height = 40,
                        Background = new SolidColorBrush(ParseAccent(value)),
                        CornerRadius = new CornerRadius(3)
                    }
                };
                AutomationProperties.SetName(swatch, value);
                grid.Items.Add(swatch);
            }
        }

        private static void SelectAccentSwatch(GridView grid, string value)
        {
            foreach (GridViewItem swatch in grid.Items)
            {
                if ((string)swatch.Tag == value)
                {
                    grid.SelectedItem = swatch;
                    return;
                }
            }

            grid.SelectedItem = null;
        }

        private static Color ParseAccent(string value)
        {
            ScreensaverAccentColors.TryParseColor(value, out byte red, out byte green, out byte blue);
            return Color.FromArgb(255, red, green, blue);
        }

        private void SystemAccentChanged(object sender, EventArgs e)
        {
            if (_presentedAccent == ScreensaverAccentColors.FollowSystem)
            {
                AccentColorSwatch.Background = new SolidColorBrush(_services.Theme.GetSystemAccentColor());
            }

            UpdateColorModePreviews();
        }

        private void UpdateColorModePreviews()
        {
            if (_services == null)
            {
                return;
            }

            Color light = _services.Theme.GetLightAccentColor();
            Color dark = _services.Theme.GetDarkAccentColor();
            ColorModeAutoPreview.LightAccent = light;
            ColorModeAutoPreview.DarkAccent = dark;
            ColorModeLightPreview.LightAccent = light;
            ColorModeDarkPreview.DarkAccent = dark;
        }

        private void ManualAccentChecked(object sender, RoutedEventArgs e)
        {
            if (_loading || _services == null ||
                _presentedAccent != ScreensaverAccentColors.FollowSystem)
            {
                return;
            }

            IReadOnlyList<string> recent = _services.UiState.RecentAccentColors;
            Color systemAccent = _services.Theme.GetSystemAccentColor();
            SaveAccentColor(recent.Count == 0
                ? ScreensaverAccentColors.FormatColor(systemAccent.R, systemAccent.G, systemAccent.B)
                : recent[0]);
        }

        private void FollowSystemAccentChecked(object sender, RoutedEventArgs e)
        {
            if (!_loading && _services != null)
            {
                SaveAccentColor(ScreensaverAccentColors.FollowSystem);
            }
        }

        private void AccentSwatchSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_loading && e.AddedItems.Count > 0 &&
                e.AddedItems[0] is GridViewItem swatch && swatch.Tag is string value)
            {
                SaveAccentColor(value);
            }
        }

        private async void ChooseAccentColorClick(object sender, RoutedEventArgs e)
        {
            if (_services == null || XamlRoot == null)
            {
                return;
            }

            var picker = new ColorPicker
            {
                Width = 312,
                Color = _services.Theme.GetConfiguredAccentColor(),
                IsAlphaEnabled = false,
                IsAlphaSliderVisible = false,
                IsAlphaTextInputVisible = false,
                IsColorChannelTextInputVisible = false,
                IsColorPreviewVisible = false,
                IsMoreButtonVisible = false
            };
            picker.Loaded += FitAccentColorPicker;
            var dialog = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "自定义颜色",
                Content = picker,
                DefaultButton = ContentDialogButton.Primary,
                PrimaryButtonText = "确定",
                CloseButtonText = "取消"
            };
            dialog.Resources["ContentDialogMaxWidth"] = 362.0;
            _services.Theme.PrepareDialog(dialog);
            try
            {
                if (await dialog.ShowAsync() == ContentDialogResult.Primary)
                {
                    Color color = picker.Color;
                    SaveAccentColor(ScreensaverAccentColors.FormatColor(color.R, color.G, color.B));
                }
            }
            catch (Exception exception)
            {
                ShowError("无法打开取色板", exception.Message);
            }
        }

        private static void FitAccentColorPicker(object sender, RoutedEventArgs e)
        {
            var picker = (ColorPicker)sender;
            FrameworkElement spectrum = FindTemplatePart(picker, "ColorSpectrum");
            FrameworkElement hexInput = FindTemplatePart(picker, "HexTextBox");
            if (spectrum != null)
            {
                spectrum.Width = picker.Width;
                spectrum.Height = picker.Width;
            }

            if (hexInput != null)
            {
                Grid.SetColumnSpan(hexInput, 3);
                hexInput.Width = picker.Width;
            }
        }

        private static FrameworkElement FindTemplatePart(DependencyObject root, string name)
        {
            for (int index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(root, index);
                if (child is FrameworkElement element && element.Name == name)
                {
                    return element;
                }

                FrameworkElement descendant = FindTemplatePart(child, name);
                if (descendant != null)
                {
                    return descendant;
                }
            }

            return null;
        }

        private void SaveAccentColor(string accentColor)
        {
            string normalized = ScreensaverAccentColors.Normalize(accentColor);
            if (_services == null || normalized == _presentedAccent)
            {
                return;
            }

            BehaviorSettings previous =
                _services.Library.GetBehaviorClone();
            try
            {
                _services.Library.UpdateBehavior(
                    delegate(BehaviorSettings behavior)
                    {
                        behavior.AccentColorValue = normalized == ScreensaverAccentColors.FollowSystem
                            ? null : normalized;
                    });
                _services.UiState.RememberAccentColor(normalized == ScreensaverAccentColors.FollowSystem
                    ? previous.AccentColor : normalized);
                _services.Theme.ApplyAccent(normalized);
                UpdateAccentPresentation(normalized);
            }
            catch (Exception exception)
            {
                _services.Theme.ApplyAccent(previous.AccentColor);
                UpdateAccentPresentation(previous.AccentColor);
                ShowError("无法保存主题色", exception.Message);
            }
        }

        private void IdleEnabledToggled(
            object sender,
            RoutedEventArgs e)
        {
            if (_loading || _services == null)
            {
                return;
            }

            try
            {
                _services.Library.UpdateBehavior(
                    delegate(BehaviorSettings behavior)
                    {
                        behavior.IdleEnabled =
                            IdleEnabledToggle.IsOn;
                    });
                EnsureBackgroundEngine(true);
            }
            catch (Exception exception)
            {
                _loading = true;
                IdleEnabledToggle.IsOn = !IdleEnabledToggle.IsOn;
                _loading = false;
                ShowError("无法保存空闲设置", exception.Message);
            }
        }

        private void IdleMinutesValueChanged(
            NumberBox sender,
            NumberBoxValueChangedEventArgs args)
        {
            if (_loading || _services == null ||
                Double.IsNaN(args.NewValue))
            {
                return;
            }

            int minutes = Math.Min(
                Math.Max((int)Math.Round(args.NewValue), 1),
                720);
            try
            {
                _services.Library.UpdateBehavior(
                    delegate(BehaviorSettings behavior)
                    {
                        behavior.IdleMinutes = minutes;
                    });
                if (Math.Abs(sender.Value - minutes) > 0.001)
                {
                    _loading = true;
                    sender.Value = minutes;
                    _loading = false;
                }

                EnsureBackgroundEngine(true);
            }
            catch (Exception exception)
            {
                _loading = true;
                sender.Value = SceneText.NormalizeIdleMinutes(
                    _services.Library.GetBehaviorClone().IdleMinutes);
                _loading = false;
                ShowError("无法保存空闲分钟数", exception.Message);
            }
        }

        private void StartAtLoginToggled(
            object sender,
            RoutedEventArgs e)
        {
            if (_loading || _services == null)
            {
                return;
            }

            bool value = StartAtLoginToggle.IsOn;
            bool oldValue = !value;
            bool registryUpdated = false;
            try
            {
                _services.Engine.SetStartAtLogin(value);
                registryUpdated = true;
                _services.Library.UpdateBehavior(
                    delegate(BehaviorSettings behavior)
                    {
                        behavior.StartAtLogin = value;
                    });
                EnsureBackgroundEngine(true);
            }
            catch (Exception exception)
            {
                if (registryUpdated)
                {
                    try
                    {
                        _services.Engine.SetStartAtLogin(oldValue);
                    }
                    catch (Exception rollbackException)
                    {
                        AppDiagnostics.Write(
                            "回滚登录启动项失败。",
                            rollbackException);
                    }
                }

                _loading = true;
                StartAtLoginToggle.IsOn = oldValue;
                _loading = false;
                ShowError("无法更新登录启动项", exception.Message);
            }
        }

        private void AllMonitorsToggled(
            object sender,
            RoutedEventArgs e)
        {
            if (_loading || _services == null)
            {
                return;
            }

            try
            {
                _services.Library.UpdateBehavior(
                    delegate(BehaviorSettings behavior)
                    {
                        behavior.ShowOnAllMonitors =
                            AllMonitorsToggle.IsOn;
                    });
                UpdateMonitorVisibility(
                    AllMonitorsToggle.IsOn);
                EnsureBackgroundEngine(true);
            }
            catch (Exception exception)
            {
                _loading = true;
                AllMonitorsToggle.IsOn = !AllMonitorsToggle.IsOn;
                UpdateMonitorVisibility(AllMonitorsToggle.IsOn);
                _loading = false;
                ShowError("无法保存显示器设置", exception.Message);
            }
        }

        private void UpdateMonitorVisibility(bool allMonitors)
        {
            if (allMonitors)
            {
                MonitorSelectionExpander.IsExpanded = false;
            }

            MonitorSelectionExpander.Visibility = allMonitors
                ? Visibility.Collapsed
                : Visibility.Visible;
        }

        private void MonitorSelectionExpanderExpanding(
            object sender,
            ExpanderExpandingEventArgs e)
        {
            RefreshMonitorOptions();
        }

        private void RefreshMonitorsClick(
            object sender,
            RoutedEventArgs e)
        {
            RefreshMonitorOptions();
        }

        private void SaveMonitorsClick(
            object sender,
            RoutedEventArgs e)
        {
            if (_loading || _services == null || AllMonitorsToggle.IsOn)
            {
                return;
            }

            RefreshMonitorOptions();
            List<string> selected = GetCheckedMonitorIds();
            if (selected.Count == 0)
            {
                return;
            }

            try
            {
                _services.Library.UpdateBehavior(
                    delegate(BehaviorSettings behavior)
                    {
                        behavior.SelectedMonitorIds = selected;
                    });
                _monitorDraft.IntersectWith(selected);
                EnsureBackgroundEngine(true);
            }
            catch (Exception exception)
            {
                ShowError("无法保存显示器选择", exception.Message);
            }
        }

        private void CaptureOpenShortcutClick(
            object sender,
            RoutedEventArgs e)
        {
            ToggleShortcutRecording(ShortcutRecording.Open);
        }

        private void CaptureCloseShortcutClick(
            object sender,
            RoutedEventArgs e)
        {
            ToggleShortcutRecording(ShortcutRecording.Close);
        }

        private void ToggleShortcutRecording(ShortcutRecording kind)
        {
            if (_loading || _services == null)
            {
                return;
            }

            if (_shortcutRecording == kind)
            {
                EndShortcutRecording();
                return;
            }

            _shortcutRecording = kind;
            UpdateShortcutPresentation(_services.Library.GetBehaviorClone());
            TextBox box = kind == ShortcutRecording.Open
                ? OpenShortcutBox
                : KeyboardCloseKeyBox;
            if (!box.Focus(FocusState.Programmatic))
            {
                EndShortcutRecording();
            }
        }

        private void ShortcutBoxPreviewKeyDown(
            object sender,
            KeyRoutedEventArgs args)
        {
            if (!IsRecordingIn(sender))
            {
                return;
            }

            VirtualKey key = args.Key;
            bool control = IsModifierDown(VirtualKey.Control);
            bool alt = IsModifierDown(VirtualKey.Menu);
            bool shift = IsModifierDown(VirtualKey.Shift);
            bool win = IsDown(VirtualKey.LeftWindows) ||
                IsDown(VirtualKey.RightWindows);
            if (key == VirtualKey.Tab && !control && !alt && !win)
            {
                return;
            }

            args.Handled = true;
            if (IsModifierKey(key) || args.KeyStatus.WasKeyDown)
            {
                return;
            }

            bool opening = _shortcutRecording == ShortcutRecording.Open;
            if (opening && key == VirtualKey.Escape &&
                !control && !alt && !shift && !win)
            {
                EndShortcutRecording();
                CaptureOpenShortcutButton.Focus(FocusState.Programmatic);
                return;
            }

            if (opening && !control && !alt && !shift && !win)
            {
                return;
            }

            string shortcut = ScreensaverInput.FormatShortcut(
                control, alt, shift, win, (int)key);
            if (!String.IsNullOrEmpty(shortcut))
            {
                SaveRecordedShortcut(shortcut, opening);
            }
        }

        private bool IsRecordingIn(object element)
        {
            return (_shortcutRecording == ShortcutRecording.Open &&
                    ReferenceEquals(element, OpenShortcutBox)) ||
                (_shortcutRecording == ShortcutRecording.Close &&
                    ReferenceEquals(element, KeyboardCloseKeyBox));
        }

        private void ShortcutBoxLosingFocus(
            object sender,
            LosingFocusEventArgs args)
        {
            if (!IsRecordingIn(sender) || args.NewFocusedElement == null)
            {
                return;
            }

            Button action = _shortcutRecording == ShortcutRecording.Open
                ? CaptureOpenShortcutButton
                : CaptureCloseShortcutButton;
            if (!ReferenceEquals(args.NewFocusedElement, action))
            {
                EndShortcutRecording();
            }
        }

        private void SaveRecordedShortcut(string shortcut, bool opening)
        {
            try
            {
                _services.Library.UpdateBehavior(
                    delegate(BehaviorSettings behavior)
                    {
                        if (opening)
                        {
                            behavior.OpenScreensaverShortcut = shortcut;
                        }
                        else
                        {
                            behavior.KeyboardCloseMode = ScreensaverKeyboardCloseModes.Key;
                            behavior.KeyboardCloseKey = shortcut;
                        }
                    });
                if (!opening)
                {
                    _keyboardCloseModePending = false;
                }
            }
            catch (Exception exception)
            {
                ShowError(
                    opening ? "无法保存打开屏保快捷键" : "无法保存关闭屏保快捷键",
                    exception.Message);
            }

            EndShortcutRecording();
            Button action = opening ? CaptureOpenShortcutButton : CaptureCloseShortcutButton;
            action.Focus(FocusState.Programmatic);
        }

        private void EndShortcutRecording()
        {
            _shortcutRecording = ShortcutRecording.None;
            if (_services != null)
            {
                UpdateKeyboardPresentation(_services.Library.GetBehaviorClone());
            }
        }

        private void UpdateShortcutPresentation(BehaviorSettings behavior)
        {
            bool recordingOpen = _shortcutRecording == ShortcutRecording.Open;
            bool recordingClose = _shortcutRecording == ShortcutRecording.Close;
            OpenShortcutBox.Text = recordingOpen ? String.Empty : behavior.OpenScreensaverShortcut;
            OpenShortcutBox.PlaceholderText = recordingOpen ? "按下组合键" : "未设置";
            CaptureOpenShortcutButton.Content = recordingOpen ? "取消" : "录入";
            AutomationProperties.SetName(
                CaptureOpenShortcutButton,
                recordingOpen ? "取消录入打开屏保快捷键" : "录入打开屏保快捷键");
            ClearOpenShortcutButton.IsEnabled = !recordingOpen &&
                !String.IsNullOrEmpty(behavior.OpenScreensaverShortcut);

            KeyboardCloseKeyBox.Text = recordingClose || _keyboardCloseModePending
                ? String.Empty
                : behavior.KeyboardCloseKey;
            KeyboardCloseKeyBox.PlaceholderText = recordingClose ? "按下快捷键" : "未设置";
            CaptureCloseShortcutButton.Content = recordingClose ? "取消" : "录入";
            AutomationProperties.SetName(
                CaptureCloseShortcutButton,
                recordingClose ? "取消录入关闭屏保快捷键" : "录入关闭屏保快捷键");
        }

        private void ClearOpenShortcutClick(
            object sender,
            RoutedEventArgs e)
        {
            if (_loading || _services == null || _shortcutRecording == ShortcutRecording.Open)
            {
                return;
            }

            try
            {
                _services.Library.UpdateBehavior(
                    delegate(BehaviorSettings behavior)
                    {
                        behavior.OpenScreensaverShortcut = String.Empty;
                    });
                UpdateShortcutPresentation(_services.Library.GetBehaviorClone());
            }
            catch (Exception exception)
            {
                ShowError("无法清除打开屏保快捷键", exception.Message);
            }
        }

        private void MouseCloseModesSelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (_loading || _services == null)
            {
                return;
            }

            string mode = GetMouseCloseMode(MouseCloseModes.SelectedIndex);
            try
            {
                _services.Library.UpdateBehavior(
                    delegate(BehaviorSettings behavior)
                    {
                        behavior.MouseCloseMode = mode;
                    });
            }
            catch (Exception exception)
            {
                _loading = true;
                MouseCloseModes.SelectedIndex =
                    GetMouseCloseModeIndex(
                        _services.Library.GetBehaviorClone()
                            .MouseCloseMode);
                _loading = false;
                ShowError("无法保存鼠标关闭方式", exception.Message);
            }
        }

        private static int GetMouseCloseModeIndex(string mode)
        {
            if (String.Equals(
                mode,
                ScreensaverMouseCloseModes.Button,
                StringComparison.Ordinal))
            {
                return 1;
            }

            if (String.Equals(
                mode,
                ScreensaverMouseCloseModes.Click,
                StringComparison.Ordinal))
            {
                return 2;
            }

            return 0;
        }

        private static string GetMouseCloseMode(int index)
        {
            if (index == 1)
            {
                return ScreensaverMouseCloseModes.Button;
            }

            if (index == 2)
            {
                return ScreensaverMouseCloseModes.Click;
            }

            return ScreensaverMouseCloseModes.Move;
        }

        private void UpdateKeyboardPresentation(BehaviorSettings behavior)
        {
            bool specific = _keyboardCloseModePending ||
                behavior.KeyboardCloseMode == ScreensaverKeyboardCloseModes.Key;
            bool wasLoading = _loading;
            _loading = true;
            try
            {
                KeyboardCloseEnabledToggle.IsOn = behavior.KeyboardCloseEnabled;
                KeyboardAnyKeyItem.IsChecked = !specific;
                KeyboardSpecificKeyItem.IsChecked = specific;
                KeyboardAnyKeyItem.IsEnabled = behavior.KeyboardCloseEnabled;
                KeyboardSpecificKeyItem.IsEnabled = behavior.KeyboardCloseEnabled;
                KeyboardOptionsPanel.Opacity = behavior.KeyboardCloseEnabled
                    ? 1.0
                    : 0.4;
                KeyboardKeyRow.Visibility = behavior.KeyboardCloseEnabled && specific
                    ? Visibility.Visible
                    : Visibility.Collapsed;
                KeyboardCloseModeText.Text = !behavior.KeyboardCloseEnabled
                    ? "关闭"
                    : specific ? "快捷键关闭" : "任意按键";
                UpdateShortcutPresentation(behavior);
            }
            finally
            {
                _loading = wasLoading;
            }
        }

        private void KeyboardCloseModeOptionChecked(
            object sender,
            RoutedEventArgs e)
        {
            if (_loading || _services == null || !KeyboardCloseEnabledToggle.IsOn)
            {
                return;
            }

            BehaviorSettings behavior = _services.Library.GetBehaviorClone();
            bool wasSpecific = behavior.KeyboardCloseMode == ScreensaverKeyboardCloseModes.Key;
            if (ReferenceEquals(sender, KeyboardSpecificKeyItem))
            {
                _keyboardCloseModePending = !wasSpecific;
                UpdateKeyboardPresentation(behavior);
                return;
            }

            ResetCloseShortcutDraft();
            if (wasSpecific)
            {
                try
                {
                    _services.Library.UpdateBehavior(
                        settings => settings.KeyboardCloseMode = ScreensaverKeyboardCloseModes.Any);
                }
                catch (Exception exception)
                {
                    ShowError("无法保存键盘关闭方式", exception.Message);
                }
            }

            UpdateKeyboardPresentation(_services.Library.GetBehaviorClone());
        }

        private void KeyboardModeExpanderCollapsed(
            Expander sender,
            ExpanderCollapsedEventArgs args)
        {
            if (_services != null)
            {
                ResetCloseShortcutDraft();
                UpdateKeyboardPresentation(_services.Library.GetBehaviorClone());
            }
        }

        private void ResetCloseShortcutDraft()
        {
            _keyboardCloseModePending = false;
            if (_shortcutRecording == ShortcutRecording.Close)
            {
                _shortcutRecording = ShortcutRecording.None;
            }
        }

        private void KeyboardCloseEnabledToggled(
            object sender,
            RoutedEventArgs e)
        {
            if (_loading || _services == null)
            {
                return;
            }

            bool enabled = KeyboardCloseEnabledToggle.IsOn;
            try
            {
                _services.Library.UpdateBehavior(
                    delegate(BehaviorSettings behavior)
                    {
                        behavior.KeyboardCloseEnabled = enabled;
                    });
                if (!enabled)
                {
                    ResetCloseShortcutDraft();
                }
            }
            catch (Exception exception)
            {
                ShowError("无法保存键盘关闭开关", exception.Message);
            }

            UpdateKeyboardPresentation(_services.Library.GetBehaviorClone());
        }

        private void DimEnabledToggled(
            object sender,
            RoutedEventArgs e)
        {
            if (_loading || _services == null)
            {
                return;
            }

            bool value = DimEnabledToggle.IsOn;
            DimMinutesBox.IsEnabled = value;
            try
            {
                _services.Library.UpdateBehavior(
                    delegate(BehaviorSettings behavior)
                    {
                        behavior.DimEnabled = value;
                    });
            }
            catch (Exception exception)
            {
                _loading = true;
                DimEnabledToggle.IsOn = !value;
                DimMinutesBox.IsEnabled = !value;
                _loading = false;
                ShowError("无法保存变暗设置", exception.Message);
            }
        }

        private void DimMinutesValueChanged(
            NumberBox sender,
            NumberBoxValueChangedEventArgs args)
        {
            if (_loading || _services == null ||
                Double.IsNaN(args.NewValue))
            {
                return;
            }

            int minutes = Math.Min(
                Math.Max((int)Math.Round(args.NewValue), 1),
                120);
            try
            {
                _services.Library.UpdateBehavior(
                    delegate(BehaviorSettings behavior)
                    {
                        behavior.DimAfterMinutes = minutes;
                    });
                if (Math.Abs(sender.Value - minutes) > 0.001)
                {
                    _loading = true;
                    sender.Value = minutes;
                    _loading = false;
                }
            }
            catch (Exception exception)
            {
                _loading = true;
                sender.Value = _services.Library.GetBehaviorClone()
                    .DimAfterMinutes;
                _loading = false;
                ShowError("无法保存变暗时间", exception.Message);
            }
        }

        private void BuildTurnOffItems()
        {
            for (int index = 0;
                index < TurnOffMinutes.Length;
                index++)
            {
                int minutes = TurnOffMinutes[index];
                RadioMenuFlyoutItem acItem =
                    CreateTurnOffItem(
                        minutes,
                        "SystemTurnOffAcGroup",
                        SystemTurnOffAcItemClick);
                RadioMenuFlyoutItem dcItem =
                    CreateTurnOffItem(
                        minutes,
                        "SystemTurnOffDcGroup",
                        SystemTurnOffDcItemClick);
                SystemTurnOffAcFlyout.Items.Add(acItem);
                SystemTurnOffDcFlyout.Items.Add(dcItem);
            }
        }

        private RadioMenuFlyoutItem CreateTurnOffItem(
            int minutes,
            string groupName,
            RoutedEventHandler handler)
        {
            RadioMenuFlyoutItem item = new RadioMenuFlyoutItem();
            item.Text = FormatTurnOffText(minutes);
            item.Tag = minutes;
            item.GroupName = groupName;
            item.Click += handler;
            return item;
        }

        private static string FormatTurnOffText(int minutes)
        {
            if (minutes <= 0)
            {
                return "从不";
            }

            if (minutes < 60)
            {
                return minutes + " 分钟";
            }

            return (minutes / 60) + " 小时";
        }

        private void LoadSystemTurnOff()
        {
            bool battery = false;
            try
            {
                battery = _services.Power.IsBatteryPresent();
            }
            catch (Exception exception)
            {
                AppDiagnostics.Write(
                    "检测电池状态失败。",
                    exception);
            }

            SystemTurnOffDcRow.Visibility = battery
                ? Visibility.Visible
                : Visibility.Collapsed;
            SystemTurnOffDcSeparator.Visibility = battery
                ? Visibility.Visible
                : Visibility.Collapsed;
            ApplySystemTurnOff(SystemTurnOffAcFlyout, true);
            if (battery)
            {
                ApplySystemTurnOff(SystemTurnOffDcFlyout, false);
            }
        }

        private void ApplySystemTurnOff(
            MenuFlyout flyout,
            bool onBattery)
        {
            int minutes;
            try
            {
                minutes = ReadSystemTurnOff(onBattery);
            }
            catch (Exception exception)
            {
                AppDiagnostics.Write(
                    "读取系统息屏设置失败。",
                    exception);
                minutes = ReadFlyoutMinutes(flyout);
            }

            SetSystemTurnOffSelection(flyout, minutes, onBattery);
        }

        private int ReadSystemTurnOff(bool onBattery)
        {
            return _services.Power.GetDisplayTurnOffMinutes(onBattery);
        }

        private void SetSystemTurnOffSelection(
            MenuFlyout flyout,
            int minutes,
            bool onBattery)
        {
            int matched = 0;
            bool found = false;
            for (int index = 0; index < flyout.Items.Count; index++)
            {
                RadioMenuFlyoutItem item =
                    flyout.Items[index] as RadioMenuFlyoutItem;
                if (item == null)
                {
                    continue;
                }

                int value = item.Tag is int ? (int)item.Tag : 0;
                bool selected = value == minutes;
                item.IsChecked = selected;
                if (selected)
                {
                    matched = value;
                    found = true;
                }
            }

            string label = found || minutes <= 0
                ? FormatTurnOffText(matched)
                : FormatCustomTurnOff(minutes);
            if (onBattery)
            {
                SystemTurnOffDcText.Text = label;
            }
            else
            {
                SystemTurnOffAcText.Text = label;
            }
        }

        private static string FormatCustomTurnOff(int minutes)
        {
            int hours = minutes / 60;
            int remainder = minutes % 60;
            if (hours > 0 && remainder == 0)
            {
                return hours + " 小时";
            }

            if (hours > 0)
            {
                return hours + " 小时 " + remainder + " 分钟";
            }

            return minutes + " 分钟";
        }

        private int ReadFlyoutMinutes(MenuFlyout flyout)
        {
            for (int index = 0; index < flyout.Items.Count; index++)
            {
                RadioMenuFlyoutItem item =
                    flyout.Items[index] as RadioMenuFlyoutItem;
                if (item != null && item.IsChecked && item.Tag is int)
                {
                    return (int)item.Tag;
                }
            }

            return 0;
        }

        private void SystemTurnOffAcItemClick(
            object sender,
            RoutedEventArgs e)
        {
            SaveSystemTurnOff(true, sender);
        }

        private void SystemTurnOffDcItemClick(
            object sender,
            RoutedEventArgs e)
        {
            SaveSystemTurnOff(false, sender);
        }

        private void SaveSystemTurnOff(bool onBattery, object sender)
        {
            RadioMenuFlyoutItem item = sender as RadioMenuFlyoutItem;
            if (item == null || !(item.Tag is int))
            {
                return;
            }

            int minutes = (int)item.Tag;
            try
            {
                _services.Power.SetDisplayTurnOffMinutes(
                    onBattery,
                    minutes);
                SetSystemTurnOffSelection(
                    onBattery
                        ? SystemTurnOffDcFlyout
                        : SystemTurnOffAcFlyout,
                    minutes,
                    onBattery);
            }
            catch (Exception exception)
            {
                ShowError("无法修改系统息屏时间", exception.Message);
                ApplySystemTurnOff(
                    onBattery
                        ? SystemTurnOffDcFlyout
                        : SystemTurnOffAcFlyout,
                    onBattery);
            }
        }

        private static bool IsModifierKey(VirtualKey key)
        {
            return key == VirtualKey.Control ||
                key == VirtualKey.LeftControl ||
                key == VirtualKey.RightControl ||
                key == VirtualKey.Menu ||
                key == VirtualKey.LeftMenu ||
                key == VirtualKey.RightMenu ||
                key == VirtualKey.Shift ||
                key == VirtualKey.LeftShift ||
                key == VirtualKey.RightShift ||
                key == VirtualKey.LeftWindows ||
                key == VirtualKey.RightWindows;
        }

        private static bool IsDown(VirtualKey key)
        {
            CoreVirtualKeyStates states =
                InputKeyboardSource.GetKeyStateForCurrentThread(key);
            return (states & CoreVirtualKeyStates.Down) ==
                CoreVirtualKeyStates.Down;
        }

        private static bool IsModifierDown(VirtualKey key)
        {
            VirtualKey left;
            VirtualKey right;
            switch (key)
            {
                case VirtualKey.Control:
                    left = VirtualKey.LeftControl;
                    right = VirtualKey.RightControl;
                    break;

                case VirtualKey.Menu:
                    left = VirtualKey.LeftMenu;
                    right = VirtualKey.RightMenu;
                    break;

                case VirtualKey.Shift:
                    left = VirtualKey.LeftShift;
                    right = VirtualKey.RightShift;
                    break;

                default:
                    return IsDown(key);
            }

            return IsDown(left) || IsDown(right);
        }

        private void EnsureBackgroundEngine(bool showError)
        {
            string error;
            if (_services.EnsureBackgroundEngine(out error) || !showError)
            {
                return;
            }

            PageInfoBar.Title = "无法启动后台引擎";
            PageInfoBar.Message = error;
            PageInfoBar.Severity = InfoBarSeverity.Error;
            PageInfoBar.IsOpen = true;
        }

        private void ShowError(string title, string message)
        {
            PageInfoBar.Title = title;
            PageInfoBar.Message = message ?? String.Empty;
            PageInfoBar.Severity = InfoBarSeverity.Error;
            PageInfoBar.IsOpen = true;
        }

        private void RefreshMonitorOptions()
        {
            MonitorCheckList.Children.Clear();
            foreach (MonitorOption option in LoadMonitorOptions())
            {
                CheckBox checkBox = new CheckBox
                {
                    Content = option.Name,
                    Tag = option.Id,
                    IsChecked = _monitorDraft.Contains(option.Id)
                };
                checkBox.Checked += MonitorCheckBoxChanged;
                checkBox.Unchecked += MonitorCheckBoxChanged;
                MonitorCheckList.Children.Add(checkBox);
            }

            SaveMonitorsButton.IsEnabled = GetCheckedMonitorIds().Count > 0;
        }

        private void MonitorCheckBoxChanged(object sender, RoutedEventArgs args)
        {
            if (sender is CheckBox checkBox && checkBox.Tag is string id)
            {
                if (checkBox.IsChecked == true)
                {
                    _monitorDraft.Add(id);
                }
                else
                {
                    _monitorDraft.Remove(id);
                }
            }

            SaveMonitorsButton.IsEnabled = GetCheckedMonitorIds().Count > 0;
        }

        private List<string> GetCheckedMonitorIds()
        {
            List<string> ids = new List<string>();
            for (int index = 0;
                index < MonitorCheckList.Children.Count;
                index++)
            {
                CheckBox checkBox =
                    MonitorCheckList.Children[index] as CheckBox;
                if (checkBox != null &&
                    checkBox.IsChecked == true &&
                    checkBox.Tag is string)
                {
                    ids.Add((string)checkBox.Tag);
                }
            }

            return ids;
        }

        private static int GetDisplayNumber(string deviceName)
        {
            const string displayPrefix = @"\\.\DISPLAY";
            return deviceName.StartsWith(displayPrefix, StringComparison.OrdinalIgnoreCase) &&
                Int32.TryParse(
                    deviceName.AsSpan(displayPrefix.Length),
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out int number)
                ? number
                : Int32.MaxValue;
        }

        private static List<MonitorOption> LoadMonitorOptions()
        {
            List<MonitorOption> options = new List<MonitorOption>();
            HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            NativeMonitorEnumProc callback = delegate(
                IntPtr monitor,
                IntPtr deviceContext,
                ref NativeRect monitorRect,
                IntPtr data)
            {
                NativeMonitorInfo info = new NativeMonitorInfo
                {
                    Size = (uint)Marshal.SizeOf<NativeMonitorInfo>()
                };
                if (GetMonitorInfo(monitor, ref info) &&
                    !String.IsNullOrWhiteSpace(info.DeviceName) &&
                    ids.Add(info.DeviceName))
                {
                    int number = GetDisplayNumber(info.DeviceName);
                    string name = number == Int32.MaxValue
                        ? info.DeviceName
                        : $"显示器 {number}";
                    if ((info.Flags & 1) != 0)
                    {
                        name += "（主显示器）";
                    }

                    int width = info.Monitor.Right - info.Monitor.Left;
                    int height = info.Monitor.Bottom - info.Monitor.Top;
                    options.Add(new MonitorOption(info.DeviceName, $"{name} · {width} × {height}", number));
                }

                return true;
            };

            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero);
            options.Sort((first, second) => first.Number != second.Number
                ? first.Number.CompareTo(second.Number)
                : StringComparer.OrdinalIgnoreCase.Compare(first.Id, second.Id));
            return options;
        }

        private sealed record MonitorOption(string Id, string Name, int Number);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct NativeRect
        {
            internal int Left;
            internal int Top;
            internal int Right;
            internal int Bottom;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct NativeMonitorInfo
        {
            internal uint Size;
            internal NativeRect Monitor;
            internal NativeRect Work;
            internal uint Flags;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            internal string DeviceName;
        }

        [return: MarshalAs(UnmanagedType.Bool)]
        private delegate bool NativeMonitorEnumProc(
            IntPtr monitor,
            IntPtr deviceContext,
            ref NativeRect monitorRect,
            IntPtr data);

        [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", ExactSpelling = true, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetMonitorInfo(
            IntPtr monitor,
            ref NativeMonitorInfo info);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumDisplayMonitors(
            IntPtr deviceContext,
            IntPtr clipRect,
            NativeMonitorEnumProc callback,
            IntPtr data);

    }
}
