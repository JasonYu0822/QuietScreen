using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace QuietScreen
{
    internal sealed class MediaNowLine : Grid
    {
        private readonly Border _cover;
        private readonly Image _coverImage;
        private readonly System.Windows.Shapes.Ellipse _coverMark;
        private readonly StackPanel _textPanel;
        private readonly TextBlock _titleText;
        private readonly TextBlock _artistText;
        private readonly MediaBars _bars;
        private double _scale = 1.0;

        internal MediaNowLine()
        {
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;
            IsHitTestVisible = false;
            HorizontalAlignment = HorizontalAlignment.Right;
            VerticalAlignment = VerticalAlignment.Bottom;

            ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = GridLength.Auto
            });
            ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });
            ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = GridLength.Auto
            });

            _coverImage = new Image
            {
                Stretch = Stretch.UniformToFill,
                Visibility = Visibility.Collapsed,
                SnapsToDevicePixels = true
            };
            RenderOptions.SetBitmapScalingMode(
                _coverImage,
                BitmapScalingMode.HighQuality);

            _coverMark = new System.Windows.Shapes.Ellipse
            {
                Width = 4,
                Height = 4,
                Fill = Theme.Brush(Color.FromArgb(170, 236, 238, 239)),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            Grid coverContent = new Grid();
            coverContent.Children.Add(_coverMark);
            coverContent.Children.Add(_coverImage);

            _cover = new Border
            {
                Background = CreateCoverBrush(),
                BorderBrush = Theme.Brush(Color.FromArgb(42, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                ClipToBounds = true,
                VerticalAlignment = VerticalAlignment.Center,
                Child = coverContent
            };
            Children.Add(_cover);

            _titleText = new TextBlock
            {
                FontFamily = Theme.UiFont,
                FontSize = 15.5,
                FontWeight = FontWeights.Medium,
                Foreground = Theme.Brush(
                    Color.FromRgb(216, 220, 222)),
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextWrapping = TextWrapping.NoWrap
            };
            _artistText = new TextBlock
            {
                FontFamily = Theme.UiFont,
                FontSize = 12,
                Foreground = Theme.Brush(
                    Color.FromRgb(142, 148, 152)),
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextWrapping = TextWrapping.NoWrap,
                Margin = new Thickness(0, 3.5, 0, 0)
            };

            _textPanel = new StackPanel
            {
                Orientation = Orientation.Vertical,
                VerticalAlignment = VerticalAlignment.Center
            };
            _textPanel.Children.Add(_titleText);
            _textPanel.Children.Add(_artistText);
            Grid.SetColumn(_textPanel, 1);
            Children.Add(_textPanel);

            _bars = new MediaBars();
            Grid.SetColumn(_bars, 2);
            Children.Add(_bars);

            Visibility = Visibility.Collapsed;
            SetScale(1.0);
        }

        internal void SetScale(double scale)
        {
            _scale = Math.Max(0.6, Math.Min(2.2, scale));

            double coverSize = 42 * _scale;
            _cover.Width = coverSize;
            _cover.Height = coverSize;
            _cover.CornerRadius = new CornerRadius(8 * _scale);
            _cover.Clip = new RectangleGeometry(
                new Rect(0, 0, coverSize, coverSize),
                8 * _scale,
                8 * _scale);

            _titleText.FontSize = 15.5 * _scale;
            _artistText.FontSize = 12 * _scale;
            _artistText.Margin = new Thickness(
                0,
                3.5 * _scale,
                0,
                0);
            _textPanel.Margin = new Thickness(
                13 * _scale,
                0,
                12 * _scale,
                0);

            _bars.SetScale(_scale);
            Height = 48 * _scale;
        }

        internal void SetMedia(MediaSnapshot media, bool showMedia)
        {
            if (!showMedia ||
                media == null ||
                !media.Available)
            {
                Visibility = Visibility.Collapsed;
                UpdateCoverArtwork(null);
                _bars.SetPlaying(false);
                return;
            }

            Visibility = Visibility.Visible;
            Opacity = media.IsPlaying ? 0.94 : 0.82;

            _titleText.Text = media.DisplayTitle;
            _artistText.Text = media.Artist == null
                ? String.Empty
                : media.Artist.Trim();
            _artistText.Visibility = String.IsNullOrWhiteSpace(
                _artistText.Text)
                ? Visibility.Collapsed
                : Visibility.Visible;

            UpdateCoverArtwork(media.Artwork);
            _bars.SetPlaying(media.IsPlaying);

            string automationText = _titleText.Text;
            if (_artistText.Visibility == Visibility.Visible)
            {
                automationText += "，" + _artistText.Text;
            }
            AutomationProperties.SetName(this, automationText);
        }

        private void UpdateCoverArtwork(ImageSource artwork)
        {
            if (artwork == null)
            {
                _coverImage.Source = null;
                _coverImage.Visibility = Visibility.Collapsed;
                _coverMark.Visibility = Visibility.Visible;
            }
            else
            {
                _coverImage.Source = artwork;
                _coverImage.Visibility = Visibility.Visible;
                _coverMark.Visibility = Visibility.Collapsed;
            }
        }

        private static Brush CreateCoverBrush()
        {
            LinearGradientBrush brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1)
            };
            brush.GradientStops.Add(new GradientStop(
                Color.FromRgb(74, 81, 82),
                0));
            brush.GradientStops.Add(new GradientStop(
                Color.FromRgb(37, 42, 43),
                0.68));
            brush.GradientStops.Add(new GradientStop(
                Color.FromRgb(23, 25, 26),
                1));
            brush.Freeze();
            return brush;
        }
    }

    internal sealed class MediaBars : FrameworkElement
    {
        private readonly DispatcherTimer _timer;
        private bool _playing;
        private double _scale = 1.0;
        private double _phase;

        internal MediaBars()
        {
            SnapsToDevicePixels = true;
            IsHitTestVisible = false;
            Width = 13;
            Height = 16;

            _timer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(90)
            };
            _timer.Tick += delegate
            {
                _phase += 0.17;
                if (_phase > Math.PI * 200)
                {
                    _phase = 0;
                }
                InvalidateVisual();
            };

            IsVisibleChanged += delegate
            {
                UpdateTimerState();
            };

            Loaded += delegate
            {
                UpdateTimerState();
            };

            Unloaded += delegate
            {
                _timer.Stop();
            };
        }

        internal void SetScale(double scale)
        {
            _scale = Math.Max(0.6, Math.Min(2.2, scale));
            Width = 13 * _scale;
            Height = 16 * _scale;
            InvalidateVisual();
        }

        internal void SetPlaying(bool playing)
        {
            _playing = playing;
            UpdateTimerState();
            InvalidateVisual();
        }

        private void UpdateTimerState()
        {
            if (_playing && IsVisible && IsLoaded)
            {
                _timer.Start();
            }
            else
            {
                _timer.Stop();
            }
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            double width = Math.Max(1, ActualWidth);
            double height = Math.Max(1, ActualHeight);
            double barWidth = Math.Max(1.2, 1.4 * _scale);
            double gap = Math.Max(1.4, 2.4 * _scale);
            double totalWidth = barWidth * 4 + gap * 3;
            double x = (width - totalWidth) / 2;

            for (int index = 0; index < 4; index++)
            {
                double factor;

                if (_playing)
                {
                    factor = 0.32 +
                        0.68 * Math.Abs(Math.Sin(
                            _phase + index * 0.92));
                }
                else
                {
                    factor = index == 1 || index == 2 ? 0.2 : 0.13;
                }

                double barHeight = Math.Max(2 * _scale, height * factor);
                double top = (height - barHeight) / 2;

                drawingContext.DrawRoundedRectangle(
                    Theme.Brush(Color.FromArgb(
                        _playing ? (byte)178 : (byte)100,
                        169,
                        173,
                        175)),
                    null,
                    new Rect(x, top, barWidth, barHeight),
                    barWidth / 2,
                    barWidth / 2);

                x += barWidth + gap;
            }
        }
    }
}
