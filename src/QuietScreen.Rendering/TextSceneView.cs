using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace QuietScreen
{
    internal sealed class TextSceneView : Grid
    {
        private readonly EllipseGlow _glow;
        private readonly StackPanel _content;
        private readonly ColorEmojiView _emoji;
        private readonly TextBlock _title;
        private readonly TextBlock _description;
        private TextScene _scene;

        internal TextSceneView(TextScene scene)
        {
            _scene = (scene ?? TextScene.CreateDefault()).Clone();
            _scene.Normalize();

            ClipToBounds = true;
            Focusable = false;
            IsHitTestVisible = false;
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;
            Background = CreateBackground();

            _glow = new EllipseGlow();
            Children.Add(_glow);

            _emoji = new ColorEmojiView(_scene.Emoji);
            _emoji.HorizontalAlignment =
                HorizontalAlignment.Center;
            _emoji.VerticalAlignment =
                VerticalAlignment.Center;
            _emoji.Effect = Theme.Shadow(
                Color.FromArgb(46, 255, 255, 255),
                34,
                10,
                270);

            _title = new TextBlock
            {
                FontFamily = Theme.Serif,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Ink,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                SnapsToDevicePixels = true,
                IsHitTestVisible = false
            };

            _description = new TextBlock
            {
                FontFamily = Theme.Sans,
                FontWeight = FontWeights.Normal,
                Foreground = Theme.Muted,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                SnapsToDevicePixels = true,
                IsHitTestVisible = false
            };

            _content = new StackPanel
            {
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                SnapsToDevicePixels = true,
                IsHitTestVisible = false
            };
            _content.Children.Add(_emoji);
            _content.Children.Add(_title);
            _content.Children.Add(_description);
            Children.Add(_content);

            SizeChanged += delegate
            {
                ApplyResponsiveLayout();
            };

            Loaded += delegate
            {
                ApplyResponsiveLayout();
            };

            ApplyText();
            ApplyResponsiveLayout();
        }

        internal void ApplySettings(TextScene settings)
        {
            if (settings == null)
            {
                return;
            }

            _scene = settings.Clone();
            _scene.Normalize();
            ApplyText();
            ApplyResponsiveLayout();
        }

        private void ApplyText()
        {
            _emoji.SetText(_scene.Emoji ?? String.Empty);
            _title.Text = _scene.Title ?? String.Empty;
            _description.Text = _scene.Description ?? String.Empty;

            _emoji.Visibility = IsVisibleText(_scene.Emoji)
                ? Visibility.Visible
                : Visibility.Collapsed;

            _title.Visibility = IsVisibleText(_title.Text)
                ? Visibility.Visible
                : Visibility.Collapsed;

            _description.Visibility = IsVisibleText(_description.Text)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        private void ApplyResponsiveLayout()
        {
            double width = Math.Max(1, ActualWidth);
            double height = Math.Max(1, ActualHeight);
            bool compact = width < 640;
            bool micro = height < 360;

            double horizontalPadding = micro
                ? 12
                : compact
                ? 24
                : Clamp(width * 0.08, 28, 132);

            double contentWidth = Math.Max(
                1,
                Math.Min(1040, width - horizontalPadding * 2));

            double gap = micro
                ? Clamp(height * 0.035, 8, 16)
                : compact
                ? 26
                : Clamp(height * 0.04, 24, 48);

            double emojiSize = micro
                ? Clamp(height * 0.23, 24, 84)
                : compact
                ? Clamp(width * 0.20, 64, 96)
                : Clamp(width * 0.09, 64, 124);

            double titleSize = micro
                ? Clamp(height * 0.23, 20, 64)
                : compact
                ? Clamp(width * 0.115, 34, 64)
                : Clamp(width * 0.072, 46, 112);

            double descriptionSize = micro
                ? Clamp(height * 0.052, 8, 14)
                : compact
                ? Clamp(width * 0.044, 16, 19)
                : Clamp(width * 0.0145, 17, 23);

            double descriptionWidth = Math.Max(
                1,
                Math.Min(
                    contentWidth,
                    Math.Min(
                        width * (micro ? 0.84 : compact ? 0.94 : 0.88),
                        700)));

            double verticalPadding = micro
                ? 8
                : compact
                    ? 84
                    : Clamp(height * 0.11, 80, 132);

            _content.MaxWidth = contentWidth;
            _content.Margin = new Thickness(
                horizontalPadding,
                verticalPadding,
                horizontalPadding,
                verticalPadding);

            bool hasEmoji = IsVisibleText(_scene.Emoji);
            bool hasTitle = IsVisibleText(_scene.Title);
            bool hasDescription =
                IsVisibleText(_scene.Description);

            _emoji.Margin = new Thickness(
                0,
                0,
                0,
                hasEmoji && (hasTitle || hasDescription)
                    ? gap
                    : 0);
            _title.Margin = new Thickness(
                0,
                0,
                0,
                hasTitle && hasDescription ? gap : 0);
            _description.Margin = new Thickness(0);
            _description.MaxWidth = descriptionWidth;
            _emoji.MaxWidth = contentWidth;
            _title.MaxWidth = contentWidth;

            double emojiFontSize = emojiSize * _scene.EmojiScale;
            double titleFontSize = titleSize * _scene.TitleScale;
            double descriptionFontSize =
                descriptionSize * _scene.DescriptionScale;

            _emoji.SetFontSize(emojiFontSize);

            _title.FontSize = titleFontSize;
            _title.LineHeight = Math.Max(
                titleFontSize,
                titleFontSize * 1.2);

            _description.FontSize = descriptionFontSize;
            _description.LineHeight = Math.Max(
                descriptionFontSize,
                descriptionFontSize *
                    (compact && !micro ? 1.85 : 1.95));

            _glow.SetGeometry(width, height);
        }

        private static bool IsVisibleText(string text)
        {
            return !String.IsNullOrWhiteSpace(text);
        }

        private static double Clamp(
            double value,
            double minimum,
            double maximum)
        {
            return Math.Min(Math.Max(value, minimum), maximum);
        }

        private static Brush CreateBackground()
        {
            LinearGradientBrush brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1)
            };

            brush.GradientStops.Add(new GradientStop(
                Color.FromRgb(0, 0, 0),
                0));
            brush.GradientStops.Add(new GradientStop(
                Color.FromRgb(3, 3, 3),
                0.52));
            brush.GradientStops.Add(new GradientStop(
                Color.FromRgb(0, 0, 0),
                1));
            brush.Freeze();
            return brush;
        }
    }

    internal sealed class EllipseGlow : FrameworkElement
    {
        private readonly RadialGradientBrush _brush;
        private double _width;
        private double _height;

        internal EllipseGlow()
        {
            IsHitTestVisible = false;
            _brush = new RadialGradientBrush
            {
                GradientOrigin = new Point(0.5, 0.5),
                Center = new Point(0.5, 0.5),
                RadiusX = 0.5,
                RadiusY = 0.5
            };
            _brush.GradientStops.Add(new GradientStop(
                Color.FromArgb(9, 255, 255, 255),
                0));
            _brush.GradientStops.Add(new GradientStop(
                Color.FromArgb(4, 255, 255, 255),
                0.45));
            _brush.GradientStops.Add(new GradientStop(
                Color.FromArgb(0, 255, 255, 255),
                1));
            _brush.Freeze();
        }

        internal void SetGeometry(
            double viewportWidth,
            double viewportHeight)
        {
            double diameter =
                Math.Max(viewportWidth, viewportHeight) * 0.78;
            _width = diameter;
            _height = diameter;
            RenderTransform = new TranslateTransform(
                0,
                -viewportHeight * 0.04);
            InvalidateVisual();
        }

        protected override void OnRender(
            DrawingContext drawingContext)
        {
            double left =
                (Math.Max(0, ActualWidth) - _width) / 2;
            double top =
                (Math.Max(0, ActualHeight) - _height) / 2;

            drawingContext.DrawEllipse(
                _brush,
                null,
                new Point(
                    left + _width / 2,
                    top + _height / 2),
                _width / 2,
                _height / 2);
        }
    }
}
