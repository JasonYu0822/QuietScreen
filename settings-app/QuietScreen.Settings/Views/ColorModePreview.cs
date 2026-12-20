using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using QuietScreen;
using Windows.Foundation;
using Windows.UI;

namespace QuietScreenSettings.Views
{
    public sealed class ColorModePreview : Grid
    {
        internal const double PreviewWidth = 100;
        internal const double PreviewHeight = 75;

        public static readonly DependencyProperty ModeProperty =
            DependencyProperty.Register(
                nameof(Mode), typeof(string), typeof(ColorModePreview),
                new PropertyMetadata(ScreensaverColorModes.Auto, ModeChanged));

        public static readonly DependencyProperty LightAccentProperty =
            DependencyProperty.Register(
                nameof(LightAccent), typeof(Color), typeof(ColorModePreview),
                new PropertyMetadata(
                    Color.FromArgb(255, 0, 95, 184),
                    AccentChanged));

        public static readonly DependencyProperty DarkAccentProperty =
            DependencyProperty.Register(
                nameof(DarkAccent), typeof(Color), typeof(ColorModePreview),
                new PropertyMetadata(
                    Color.FromArgb(255, 96, 165, 250),
                    AccentChanged));

        public ColorModePreview()
        {
            Width = PreviewWidth;
            Height = PreviewHeight;
            IsHitTestVisible = false;
            UpdatePreview();
        }

        public string Mode
        {
            get { return (string)GetValue(ModeProperty); }
            set { SetValue(ModeProperty, value); }
        }

        public Color LightAccent
        {
            get { return (Color)GetValue(LightAccentProperty); }
            set { SetValue(LightAccentProperty, value); }
        }

        public Color DarkAccent
        {
            get { return (Color)GetValue(DarkAccentProperty); }
            set { SetValue(DarkAccentProperty, value); }
        }

        private static void ModeChanged(
            DependencyObject sender, DependencyPropertyChangedEventArgs args)
        {
            ((ColorModePreview)sender).UpdatePreview();
        }

        private static void AccentChanged(
            DependencyObject sender, DependencyPropertyChangedEventArgs args)
        {
            ((ColorModePreview)sender).UpdatePreview();
        }

        private void UpdatePreview()
        {
            Children.Clear();
            string mode = ScreensaverColorModes.Normalize(Mode);
            if (mode == ScreensaverColorModes.Auto)
            {
                Children.Add(CreateWindow(false, false, LightAccent));
                Children.Add(CreateWindow(true, true, DarkAccent));
            }
            else
            {
                Children.Add(CreateWindow(
                    mode == ScreensaverColorModes.Dark,
                    false,
                    mode == ScreensaverColorModes.Dark
                        ? DarkAccent
                        : LightAccent));
            }
        }

        private static Border CreateWindow(
            bool dark,
            bool split,
            Color accent)
        {
            var canvas = new Canvas();
            double offsetX = split ? -PreviewWidth / 2 : 0;
            if (split)
            {
                canvas.Clip = new RectangleGeometry
                {
                    Rect = new Rect(0, 0, PreviewWidth / 2, PreviewHeight)
                };
            }

            uint frame = dark ? 0x303030u : 0xF5F5F5u;
            uint surface = dark ? 0x171717u : 0xFFFFFFu;
            uint pane = dark ? 0x363636u : 0xF3F3F3u;
            uint stroke = dark ? 0x464646u : 0xDCDCDCu;
            uint line = dark ? 0x5C5C5Cu : 0xE1E1E1u;

            AddShape(canvas, offsetX + 7, 8, 85, 57, Fill(frame), 6,
                Fill(stroke));
            AddShape(canvas, offsetX + 8, 9, 17, 55, Fill(pane), 5);
            AddShape(canvas, offsetX + 25, 9, 66, 55, Fill(surface), 4);
            AddShape(canvas, offsetX + 12, 13, 8, 8, Fill(line), 4);
            AddShape(canvas, offsetX + 14, 15, 4, 4, Fill(pane), 2);
            AddShape(canvas, offsetX + 47, 14, 38, 2, AccentBrush(accent), 1);
            AddShape(canvas, offsetX + 29, 22, 38, 2, Fill(line), 1);
            AddShape(canvas, offsetX + 29, 27, 28, 2, Fill(line), 1);
            AddShape(canvas, offsetX + 29, 32, 45, 2, Fill(line), 1);
            AddShape(canvas, offsetX + 35, 39, 50, 2, AccentBrush(accent), 1);
            AddShape(canvas, offsetX + 55, 44, 30, 2, AccentBrush(accent), 1);
            AddShape(canvas, offsetX + 28, 51, 58, 9, Fill(surface), 4,
                Fill(stroke));
            AddShape(canvas, offsetX + 79, 54, 4, 4, AccentBrush(accent), 2);

            return new Border
            {
                Width = split ? PreviewWidth / 2 : PreviewWidth,
                Height = PreviewHeight,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                CornerRadius = split ? new CornerRadius(0, 11, 11, 0)
                    : new CornerRadius(11),
                BorderThickness = split ? new Thickness(0, 1, 1, 1)
                    : new Thickness(1),
                BorderBrush = Fill(dark ? 0x1C1C1Cu : 0xD4D4D4u),
                Background = Fill(dark ? 0x252525u : 0xF1F1F1u),
                Child = canvas
            };
        }

        private static void AddShape(
            Canvas canvas, double left, double top, double width,
            double height, Brush fill, double radius, Brush stroke = null)
        {
            var shape = new Border
            {
                Width = width,
                Height = height,
                CornerRadius = new CornerRadius(radius),
                Background = fill
            };
            if (stroke != null)
            {
                shape.BorderBrush = stroke;
                shape.BorderThickness = new Thickness(1);
            }

            Canvas.SetLeft(shape, left);
            Canvas.SetTop(shape, top);
            canvas.Children.Add(shape);
        }

        private static SolidColorBrush Fill(uint rgb)
        {
            return new SolidColorBrush(Color.FromArgb(
                255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
        }

        private static SolidColorBrush AccentBrush(Color color)
        {
            var brush = new SolidColorBrush(color);
            return brush;
        }
    }
}
