using System;
using System.Collections.Generic;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using QuietScreen;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace QuietScreenSettings.Services
{
    internal sealed class ThemeService : IDisposable
    {
        private static readonly TimeSpan TransitionDuration =
            TimeSpan.FromMilliseconds(260);

        private static readonly string[] FillResourceStems =
        {
            "AccentButtonBackground",
            "CheckBoxCheckBackgroundFillChecked",
            "CheckBoxCheckBackgroundStrokeChecked",
            "CheckBoxCheckBackgroundFillIndeterminate",
            "CheckBoxCheckBackgroundStrokeIndeterminate",
            "RadioButtonOuterEllipseCheckedFill",
            "RadioButtonOuterEllipseCheckedStroke",
            "ToggleSwitchFillOn",
            "ToggleSwitchStrokeOn"
        };

        private readonly UISettings _systemSettings = new UISettings();
        private readonly ResourceDictionary _darkResources = new ResourceDictionary();
        private readonly ResourceDictionary _lightResources = new ResourceDictionary();
        private readonly List<SolidColorBrush> _darkAccentBrushes =
            new List<SolidColorBrush>();
        private readonly List<SolidColorBrush> _lightAccentBrushes =
            new List<SolidColorBrush>();
        private FrameworkElement _root;
        private DispatcherQueue _dispatcher;
        private string _colorMode = ScreensaverColorModes.Auto;
        private string _accentColor = ScreensaverAccentColors.FollowSystem;
        private Color _lastDarkAccent;
        private Color _lastLightAccent;
        private bool _transitionedOnce;
        private bool _paletteAttached;
        private bool _disposed;

        internal ThemeService()
        {
            AddAccentBrush("AccentFillColorDefaultBrush");
            AddAccentBrush("AccentFillColorSecondaryBrush", 0.9);
            AddAccentBrush("AccentFillColorTertiaryBrush", 0.8);
            AddAccentBrush("AccentFillColorSelectedTextBackgroundBrush");
            AddAccentBrush("AccentTextFillColorPrimaryBrush");
            AddAccentBrush("AccentTextFillColorSecondaryBrush", 0.9);
            AddAccentBrush("NavigationViewSelectionIndicatorForeground");
            AddAccentBrush("ProgressRingForegroundThemeBrush");
            foreach (string key in FillResourceStems)
            {
                AddAccentBrush(key);
                AddAccentBrush(key + "PointerOver", 0.9);
                AddAccentBrush(key + "Pressed", 0.8);
            }

            _systemSettings.ColorValuesChanged += SystemColorValuesChanged;
        }

        internal event EventHandler SystemAccentChanged;

        internal void PrepareAppearance(string colorMode, string accentColor)
        {
            _colorMode = ScreensaverColorModes.Normalize(colorMode);
            _accentColor = ScreensaverAccentColors.Normalize(accentColor);
            UpdateAccentBrushes();
            if (!_paletteAttached)
            {
                var overrides = new ResourceDictionary();
                overrides.ThemeDictionaries["Dark"] = _darkResources;
                overrides.ThemeDictionaries["Light"] = _lightResources;
                Application.Current.Resources.MergedDictionaries.Add(overrides);
                _paletteAttached = true;
            }
        }

        internal void Attach(FrameworkElement root)
        {
            _root = root;
            _dispatcher = root.DispatcherQueue;
            ApplyElementTheme();
        }

        internal void ApplyAppearance(string colorMode, string accentColor)
        {
            string mode = ScreensaverColorModes.Normalize(colorMode);
            bool animate = _transitionedOnce &&
                !_disposed &&
                !String.Equals(_colorMode, mode, StringComparison.Ordinal);
            _colorMode = mode;
            ApplyAccent(accentColor);
            ApplyElementTheme();
            if (animate)
            {
                PlayModeTransition();
            }
        }

        internal void ApplyAccent(string accentColor)
        {
            string color = ScreensaverAccentColors.Normalize(accentColor);
            if (_accentColor != color)
            {
                _accentColor = color;
                UpdateAccentBrushes();
            }
        }

        internal Color GetSystemAccentColor()
        {
            return ReadSystemColor(UIColorType.Accent, Color.FromArgb(255, 0, 120, 212));
        }

        internal Color GetConfiguredAccentColor()
        {
            return ScreensaverAccentColors.TryParseColor(
                _accentColor, out byte red, out byte green, out byte blue)
                ? Color.FromArgb(255, red, green, blue)
                : GetSystemAccentColor();
        }

        internal Color GetLightAccentColor()
        {
            return ResolveLightAccentColor();
        }

        internal Color GetDarkAccentColor()
        {
            return ResolveDarkAccentColor();
        }

        internal void PrepareDialog(ContentDialog dialog)
        {
            if (dialog != null)
            {
                dialog.RequestedTheme = ResolveElementTheme();
            }
        }

        private void ApplyElementTheme()
        {
            if (_root == null)
            {
                return;
            }

            ElementTheme theme = ResolveElementTheme();
            if (_root.RequestedTheme != theme)
            {
                _root.RequestedTheme = theme;
            }
        }

        private void PlayModeTransition()
        {
            if (_root == null)
            {
                return;
            }

            DoubleAnimation fade = new DoubleAnimation
            {
                From = 0.0,
                To = 1.0,
                Duration = TransitionDuration,
                EnableDependentAnimation = true
            };
            Storyboard.SetTarget(fade, _root);
            Storyboard.SetTargetProperty(fade, "Opacity");
            Storyboard storyboard = new Storyboard();
            storyboard.Children.Add(fade);
            storyboard.Begin();
        }

        private ElementTheme ResolveElementTheme()
        {
            if (_colorMode == ScreensaverColorModes.Light)
            {
                return ElementTheme.Light;
            }

            if (_colorMode == ScreensaverColorModes.Dark)
            {
                return ElementTheme.Dark;
            }

            Color background = ReadSystemColor(UIColorType.Background, default);
            if (background.A == 0)
            {
                return ElementTheme.Default;
            }

            return RelativeLuminance(background) < 0.25
                ? ElementTheme.Dark : ElementTheme.Light;
        }

        private Color ReadSystemColor(UIColorType type, Color fallback)
        {
            try
            {
                return _systemSettings.GetColorValue(type);
            }
            catch
            {
                return fallback;
            }
        }

        private void SystemColorValuesChanged(UISettings sender, object args)
        {
            _dispatcher?.TryEnqueue(() =>
            {
                if (_disposed)
                {
                    return;
                }

                if (_colorMode == ScreensaverColorModes.Auto)
                {
                    ApplyElementTheme();
                }

                if (_accentColor == ScreensaverAccentColors.FollowSystem)
                {
                    UpdateAccentBrushes();
                    SystemAccentChanged?.Invoke(this, EventArgs.Empty);
                }
            });
        }

        private void AddAccentBrush(string key, double opacity = 1)
        {
            AddAccentBrush(
                _darkResources,
                _darkAccentBrushes,
                key,
                opacity);
            AddAccentBrush(
                _lightResources,
                _lightAccentBrushes,
                key,
                opacity);
        }

        private static void AddAccentBrush(
            ResourceDictionary resources,
            List<SolidColorBrush> brushes,
            string key,
            double opacity)
        {
            var brush = new SolidColorBrush { Opacity = opacity };
            resources[key] = brush;
            brushes.Add(brush);
        }

        private void UpdateAccentBrushes()
        {
            Color darkAccent = ResolveDarkAccentColor();
            Color lightAccent = ResolveLightAccentColor();
            bool animate = _transitionedOnce && !_disposed;

            ApplyAccentColor(
                _darkAccentBrushes,
                _lastDarkAccent,
                darkAccent,
                animate);
            ApplyAccentColor(
                _lightAccentBrushes,
                _lastLightAccent,
                lightAccent,
                animate);

            _lastDarkAccent = darkAccent;
            _lastLightAccent = lightAccent;
            _transitionedOnce = true;
        }

        private Color ResolveDarkAccentColor()
        {
            Color accent = GetConfiguredAccentColor();
            if (_accentColor == ScreensaverAccentColors.FollowSystem)
            {
                accent = ReadSystemColor(
                    UIColorType.AccentLight2,
                    accent);
            }

            return LightenUntil(accent, 0.30);
        }

        private Color ResolveLightAccentColor()
        {
            Color accent = GetConfiguredAccentColor();
            if (_accentColor == ScreensaverAccentColors.FollowSystem)
            {
                accent = ReadSystemColor(
                    UIColorType.AccentDark1,
                    accent);
            }

            return DarkenUntil(accent, 0.18);
        }

        private void ApplyAccentColor(
            List<SolidColorBrush> brushes,
            Color from,
            Color to,
            bool animate)
        {
            foreach (SolidColorBrush brush in brushes)
            {
                if (!animate)
                {
                    if (!brush.Color.Equals(to))
                    {
                        brush.Color = to;
                    }

                    continue;
                }

                ColorAnimation animation = new ColorAnimation
                {
                    From = from,
                    To = to,
                    Duration = TransitionDuration,
                    EnableDependentAnimation = true
                };
                Storyboard.SetTarget(animation, brush);
                Storyboard.SetTargetProperty(
                    animation,
                    "Color");
                Storyboard storyboard = new Storyboard();
                storyboard.Children.Add(animation);
                storyboard.Begin();
            }
        }

        private static Color LightenUntil(Color color, double minimum)
        {
            Color result = color;
            for (int step = 1;
                step <= 12 && RelativeLuminance(result) < minimum;
                step++)
            {
                result = Tint(color, step / 12.0);
            }

            return result;
        }

        private static Color DarkenUntil(Color color, double maximum)
        {
            Color result = color;
            for (int step = 1;
                step <= 12 && RelativeLuminance(result) > maximum;
                step++)
            {
                result = Shade(color, step / 12.0);
            }

            return result;
        }

        private static Color Shade(Color color, double amount)
        {
            return Color.FromArgb(
                255,
                (byte)Math.Round(color.R * (1 - amount)),
                (byte)Math.Round(color.G * (1 - amount)),
                (byte)Math.Round(color.B * (1 - amount)));
        }

        private static Color Tint(Color color, double amount)
        {
            return Color.FromArgb(
                255,
                (byte)Math.Round(color.R + (255 - color.R) * amount),
                (byte)Math.Round(color.G + (255 - color.G) * amount),
                (byte)Math.Round(color.B + (255 - color.B) * amount));
        }

        private static double RelativeLuminance(Color color)
        {
            return 0.2126 * LinearChannel(color.R) +
                0.7152 * LinearChannel(color.G) + 0.0722 * LinearChannel(color.B);
        }

        private static double LinearChannel(byte channel)
        {
            double value = channel / 255.0;
            return value <= 0.04045
                ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        public void Dispose()
        {
            _disposed = true;
            _root = null;
            _dispatcher = null;
            _systemSettings.ColorValuesChanged -= SystemColorValuesChanged;
        }
    }
}
