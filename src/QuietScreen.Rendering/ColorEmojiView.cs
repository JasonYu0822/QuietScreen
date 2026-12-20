using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace QuietScreen
{
    internal sealed class ColorEmojiView : FrameworkElement
    {
        private string _text;
        private string _cachedText;
        private double _fontSize;
        private double _cachedFontSize = -1;
        private double _cachedDpiScale = -1;
        private EmojiRaster _raster;

        internal ColorEmojiView(string text)
        {
            _text = text ?? String.Empty;
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;
            IsHitTestVisible = false;
        }

        internal void SetText(string text)
        {
            string normalized = text ?? String.Empty;
            if (String.Equals(
                _text,
                normalized,
                StringComparison.Ordinal))
            {
                return;
            }

            _text = normalized;
            InvalidateMeasure();
            InvalidateVisual();
        }

        internal void SetFontSize(double fontSize)
        {
            double normalized = Math.Max(1, fontSize);
            if (Math.Abs(_fontSize - normalized) < 0.01)
            {
                return;
            }

            _fontSize = normalized;
            InvalidateMeasure();
            InvalidateVisual();
        }

        protected override Size MeasureOverride(
            Size availableSize)
        {
            EnsureRaster();

            if (_raster != null)
            {
                double maximum = Double.IsInfinity(
                    availableSize.Width)
                    ? MaxWidth
                    : Math.Min(MaxWidth, availableSize.Width);

                if (Double.IsNaN(maximum) ||
                    Double.IsInfinity(maximum))
                {
                    maximum = _raster.Width;
                }

                double scale = Math.Min(
                    1,
                    maximum / Math.Max(1, _raster.Width));

                return new Size(
                    Math.Max(1, _raster.Width * scale),
                    Math.Max(1, _raster.Height * scale));
            }

            FormattedText fallback = CreateFallbackText();
            return new Size(
                Math.Max(1, fallback.Width),
                Math.Max(1, fallback.Height));
        }

        protected override void OnRender(
            DrawingContext drawingContext)
        {
            drawingContext.DrawRectangle(
                Brushes.Transparent,
                null,
                new Rect(0, 0, ActualWidth, ActualHeight));

            EnsureRaster();

            if (_raster != null)
            {
                double scale = Math.Min(
                    1,
                    ActualWidth / Math.Max(1, _raster.Width));
                double width = _raster.Width * scale;
                double height = _raster.Height * scale;

                drawingContext.DrawImage(
                    _raster.Image,
                    new Rect(
                        (ActualWidth - width) / 2,
                        (ActualHeight - height) / 2,
                        width,
                        height));
                return;
            }

            FormattedText fallback = CreateFallbackText();
            drawingContext.DrawText(
                fallback,
                new Point(
                    (ActualWidth - fallback.Width) / 2,
                    (ActualHeight - fallback.Height) / 2));
        }

        private void EnsureRaster()
        {
            if (String.IsNullOrEmpty(_text))
            {
                _raster = null;
                return;
            }

            double pixelsPerDip = 1.0;
            try
            {
                pixelsPerDip =
                    VisualTreeHelper.GetDpi(this).DpiScaleX;
            }
            catch
            {
            }

            if (String.Equals(
                    _cachedText,
                    _text,
                    StringComparison.Ordinal) &&
                Math.Abs(_cachedFontSize - _fontSize) < 0.01 &&
                Math.Abs(_cachedDpiScale - pixelsPerDip) < 0.01 &&
                _raster != null)
            {
                return;
            }

            _cachedText = _text;
            _cachedFontSize = _fontSize;
            _cachedDpiScale = pixelsPerDip;

            EmojiRaster rendered = ColorEmojiRenderer.Render(
                _text,
                _fontSize,
                pixelsPerDip);

            _raster = rendered;
        }

        private FormattedText CreateFallbackText()
        {
            double pixelsPerDip = 1.0;
            try
            {
                pixelsPerDip =
                    VisualTreeHelper.GetDpi(this).PixelsPerDip;
            }
            catch
            {
            }

            FormattedText text = new FormattedText(
                String.IsNullOrEmpty(_text) ? " " : _text,
                CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                new Typeface(
                    Theme.Emoji,
                    FontStyles.Normal,
                    FontWeights.Normal,
                    FontStretches.Normal),
                Math.Max(1, _fontSize),
                Theme.Ink,
                pixelsPerDip);

            text.TextAlignment = TextAlignment.Center;
            return text;
        }
    }
}
