using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace QuietScreen
{
    internal sealed class FlipClockView : Grid
    {
        private readonly FlipCard _hourCard;
        private readonly FlipCard _minuteCard;
        private readonly MediaNowLine _mediaLine;
        private readonly Border _dimOverlay;
        private readonly DispatcherTimer _clockTimer;
        private MediaSessionService _mediaService;

        private FlipClockScene _settings;
        private DateTime? _fixedTime;
        private MediaSnapshot _externalMedia;
        private bool _mediaSubscribed;
        private string _lastHour;
        private string _lastMinute;

        internal FlipClockView(
            FlipClockScene settings,
            MediaSessionService mediaService)
        {
            _settings = (settings ?? FlipClockScene.CreateDefault()).Clone();
            _settings.Normalize();
            _mediaService = mediaService;

            SnapsToDevicePixels = true;
            UseLayoutRounding = true;
            ClipToBounds = true;
            Focusable = false;
            Background = CreateBackground();

            Grid clockHost = new Grid
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                SnapsToDevicePixels = true
            };
            clockHost.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = GridLength.Auto
            });
            clockHost.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(0)
            });
            clockHost.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = GridLength.Auto
            });

            _hourCard = new FlipCard();
            _minuteCard = new FlipCard();
            Grid.SetColumn(_hourCard, 0);
            Grid.SetColumn(_minuteCard, 2);
            clockHost.Children.Add(_hourCard);
            clockHost.Children.Add(_minuteCard);

            _mediaLine = new MediaNowLine();
            _mediaLine.HorizontalAlignment = HorizontalAlignment.Right;
            _mediaLine.VerticalAlignment = VerticalAlignment.Bottom;
            _mediaLine.IsHitTestVisible = false;

            _dimOverlay = new Border
            {
                Background = Brushes.Black,
                Opacity = 0,
                IsHitTestVisible = false
            };

            Children.Add(clockHost);
            Children.Add(_mediaLine);
            Children.Add(_dimOverlay);

            _clockTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(120)
            };
            _clockTimer.Tick += delegate
            {
                UpdateClock(false);
                UpdateDimOverlay();
            };

            SizeChanged += ViewSizeChanged;
            Loaded += ViewLoaded;
            Unloaded += ViewUnloaded;

            _hourCard.AnimationEnabled = _settings.AnimateFlips;
            _minuteCard.AnimationEnabled = _settings.AnimateFlips;
            UpdateClock(true);
            UpdateDimOverlay();
        }

        internal void SetMediaService(MediaSessionService mediaService)
        {
            if (Object.ReferenceEquals(_mediaService, mediaService))
            {
                return;
            }

            UnsubscribeMedia();
            _mediaService = mediaService;

            if (IsLoaded)
            {
                SubscribeMedia();
            }

            ApplyMedia(
                _externalMedia ??
                (_mediaService == null ? null : _mediaService.Current));
        }

        internal void ApplySettings(FlipClockScene settings)
        {
            if (settings == null)
            {
                return;
            }

            _settings = settings.Clone();
            _settings.Normalize();
            _hourCard.AnimationEnabled = _settings.AnimateFlips;
            _minuteCard.AnimationEnabled = _settings.AnimateFlips;

            if (_externalMedia != null)
            {
                _mediaLine.SetMedia(_externalMedia, _settings.ShowMedia);
            }
            else if (_mediaService != null)
            {
                _mediaLine.SetMedia(_mediaService.Current, _settings.ShowMedia);
            }

            UpdateDimOverlay();
            UpdateLayoutMetrics();
        }

        internal void SetFixedTime(DateTime? time)
        {
            _fixedTime = time;
            _lastHour = null;
            _lastMinute = null;
            UpdateClock(false);
            UpdateDimOverlay();
        }

        internal void SetExternalMedia(MediaSnapshot media)
        {
            _externalMedia = media;
            _mediaLine.SetMedia(media, _settings.ShowMedia);
        }

        internal void RefreshMedia()
        {
            if (_mediaService == null)
            {
                return;
            }

            ApplyMedia(_mediaService.Current);
        }

        private void ViewLoaded(object sender, RoutedEventArgs e)
        {
            if (_fixedTime == null)
            {
                _clockTimer.Start();
            }

            SubscribeMedia();
            UpdateClock(false);
            UpdateDimOverlay();
        }

        private void ViewUnloaded(object sender, RoutedEventArgs e)
        {
            _clockTimer.Stop();
            UnsubscribeMedia();
        }

        private void SubscribeMedia()
        {
            if (_mediaSubscribed || _mediaService == null)
            {
                return;
            }

            _mediaService.MediaChanged += MediaChanged;
            _mediaSubscribed = true;
            ApplyMedia(_mediaService.Current);
        }

        private void UnsubscribeMedia()
        {
            if (!_mediaSubscribed || _mediaService == null)
            {
                return;
            }

            _mediaService.MediaChanged -= MediaChanged;
            _mediaSubscribed = false;
        }

        private void MediaChanged(
            object sender,
            MediaChangedEventArgs e)
        {
            ApplyMedia(e.Media);
        }

        private void ApplyMedia(MediaSnapshot media)
        {
            if (_externalMedia != null)
            {
                media = _externalMedia;
            }

            bool show = _settings.ShowMedia &&
                ActualWidth >= 240 &&
                ActualHeight >= 160;

            _mediaLine.SetMedia(media, show);
        }

        private void UpdateClock(bool initial)
        {
            DateTime now = _fixedTime ?? DateTime.Now;
            string hour = now.ToString("HH", CultureInfo.InvariantCulture);
            string minute = now.ToString("mm", CultureInfo.InvariantCulture);
            bool animate = !initial &&
                IsLoaded &&
                _settings.AnimateFlips;

            if (_lastHour == null || _lastMinute == null)
            {
                _hourCard.SnapToValue(hour);
                _minuteCard.SnapToValue(minute);
            }
            else
            {
                if (!String.Equals(_lastHour, hour, StringComparison.Ordinal))
                {
                    _hourCard.SetDisplayValue(hour, animate);
                }

                if (!String.Equals(_lastMinute, minute, StringComparison.Ordinal))
                {
                    _minuteCard.SetDisplayValue(minute, animate);
                }
            }

            _lastHour = hour;
            _lastMinute = minute;
        }

        private void ViewSizeChanged(
            object sender,
            SizeChangedEventArgs e)
        {
            UpdateLayoutMetrics();
            UpdateDimOverlay();
        }

        private void UpdateLayoutMetrics()
        {
            double width = Math.Max(1, ActualWidth);
            double height = Math.Max(1, ActualHeight);
            double scale = Math.Min(width / 1600.0, height / 900.0);
            scale = Math.Max(0.12, Math.Min(scale, 3.2));

            double cardWidth = 430 * scale;
            double cardHeight = 450 * scale;
            double gap = 44 * scale;

            _hourCard.Width = cardWidth;
            _hourCard.Height = cardHeight;
            _hourCard.Margin = new Thickness(0);
            _minuteCard.Width = cardWidth;
            _minuteCard.Height = cardHeight;

            _hourCard.DigitFontSize = cardHeight * (336.0 / 450.0);
            _minuteCard.DigitFontSize = cardHeight * (336.0 / 450.0);
            _hourCard.CornerRadius = 42 * scale;
            _minuteCard.CornerRadius = 42 * scale;
            _hourCard.SeamGap = 8 * scale;
            _minuteCard.SeamGap = 8 * scale;
            _hourCard.SetVisualScale(scale);
            _minuteCard.SetVisualScale(scale);

            Grid parent = _hourCard.Parent as Grid;
            if (parent != null && parent.ColumnDefinitions.Count >= 2)
            {
                parent.ColumnDefinitions[1].Width =
                    new GridLength(gap);
            }

            double mediaScale = Math.Max(0.92, Math.Min(scale, 1.9));
            _mediaLine.SetScale(mediaScale);
            _mediaLine.Margin = new Thickness(
                0,
                0,
                42 * scale,
                33 * scale);
            _mediaLine.MaxWidth = Math.Max(240, width * 0.42);

            ApplyMedia(
                _externalMedia ??
                (_mediaService == null ? null : _mediaService.Current));
        }

        private void UpdateDimOverlay()
        {
            DateTime now = _fixedTime ?? DateTime.Now;
            bool night = now.Hour >= 22 || now.Hour < 7;

            _dimOverlay.Opacity =
                _settings.DimAtNight && night ? 0.18 : 0.0;
        }

        private static Brush CreateBackground()
        {
            RadialGradientBrush brush = new RadialGradientBrush
            {
                GradientOrigin = new Point(0.5, 0.47),
                Center = new Point(0.5, 0.47),
                RadiusX = 0.72,
                RadiusY = 0.74
            };
            brush.GradientStops.Add(new GradientStop(
                Color.FromRgb(10, 11, 12),
                0));
            brush.GradientStops.Add(new GradientStop(
                Color.FromRgb(6, 7, 8),
                0.55));
            brush.GradientStops.Add(new GradientStop(
                Color.FromRgb(3, 3, 4),
                1));
            brush.Freeze();
            return brush;
        }
    }
}
