using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace QuietScreen
{
    internal sealed class FlipCard : FrameworkElement
    {
        private static readonly DependencyProperty ProgressProperty =
            DependencyProperty.Register(
                "Progress",
                typeof(double),
                typeof(FlipCard),
                new FrameworkPropertyMetadata(
                    0.0,
                    FrameworkPropertyMetadataOptions.AffectsRender));

        private readonly Dictionary<string, Geometry> _textCache =
            new Dictionary<string, Geometry>();

        private Typeface _typeface;
        private Geometry _topGeometry;
        private Geometry _bottomGeometry;
        private Rect _topRect;
        private Rect _bottomRect;
        private Brush _topFill;
        private Brush _bottomFill;
        private Brush _paperGrain;
        private double _geometryWidth = -1;
        private double _geometryHeight = -1;
        private double _geometryGap = -1;
        private double _geometryRadius = -1;
        private double _digitFontSize = 300;
        private double _outerRadius = 42;
        private double _seamGap = 8;
        private double _visualScale = 1;
        private string _value = "00";
        private string _fromValue = "00";
        private string _toValue = "00";
        private bool _animating;
        private bool _animationEnabled = true;

        internal FlipCard()
        {
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;
            ClipToBounds = false;
            IsHitTestVisible = false;

            _typeface = new Typeface(
                Theme.NumberFont,
                FontStyles.Normal,
                FontWeights.Bold,
                FontStretches.Normal);

            _paperGrain = PaperTexture.CreateBrush(0.42);
            SetVisualScale(1.0);
        }

        internal string Value
        {
            get { return _value; }
        }

        internal bool AnimationEnabled
        {
            get { return _animationEnabled; }
            set { _animationEnabled = value; }
        }

        internal double DigitFontSize
        {
            get { return _digitFontSize; }
            set
            {
                double normalized = Math.Max(12, value);
                if (Math.Abs(normalized - _digitFontSize) < 0.01)
                {
                    return;
                }

                _digitFontSize = normalized;
                _textCache.Clear();
                InvalidateVisual();
            }
        }

        internal double CornerRadius
        {
            get { return _outerRadius; }
            set
            {
                double normalized = Math.Max(2, value);
                if (Math.Abs(normalized - _outerRadius) < 0.01)
                {
                    return;
                }

                _outerRadius = normalized;
                InvalidateLayoutCache();
            }
        }

        internal double SeamGap
        {
            get { return _seamGap; }
            set
            {
                double normalized = Math.Max(2, value);
                if (Math.Abs(normalized - _seamGap) < 0.01)
                {
                    return;
                }

                _seamGap = normalized;
                InvalidateLayoutCache();
            }
        }

        internal void SetVisualScale(double scale)
        {
            _visualScale = Math.Max(0.35, Math.Min(3.0, scale));
            Effect = new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 20 * _visualScale,
                ShadowDepth = 13 * _visualScale,
                Direction = 270,
                Opacity = 0.54
            };
            InvalidateVisual();
        }

        internal void SetDisplayValue(string value, bool animate)
        {
            string normalized = value ?? String.Empty;
            if (normalized.Length < 1)
            {
                normalized = "0";
            }

            if (String.Equals(normalized, _value, StringComparison.Ordinal) &&
                !_animating)
            {
                return;
            }

            if (!animate ||
                !_animationEnabled ||
                !IsLoaded ||
                ActualWidth < 4 ||
                ActualHeight < 4)
            {
                BeginAnimation(ProgressProperty, null);
                _animating = false;
                _fromValue = normalized;
                _toValue = normalized;
                _value = normalized;
                InvalidateVisual();
                return;
            }

            if (_animating)
            {
                BeginAnimation(ProgressProperty, null);
                _value = _toValue;
            }

            _fromValue = _value;
            _toValue = normalized;
            _animating = true;

            DoubleAnimation animation = new DoubleAnimation
            {
                From = 0,
                To = 1,
                Duration = TimeSpan.FromMilliseconds(520),
                EasingFunction = new CubicEase
                {
                    EasingMode = EasingMode.EaseInOut
                }
            };

            animation.Completed += delegate
            {
                _value = _toValue;
                _animating = false;
                BeginAnimation(ProgressProperty, null);
                InvalidateVisual();
            };

            BeginAnimation(ProgressProperty, animation);
            InvalidateVisual();
        }

        internal void SnapToValue(string value)
        {
            SetDisplayValue(value, false);
        }

        protected override void OnRenderSizeChanged(
            SizeChangedInfo sizeInfo)
        {
            base.OnRenderSizeChanged(sizeInfo);
            InvalidateLayoutCache();
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            base.OnRender(drawingContext);
            EnsureLayout();

            if (_topGeometry == null || _bottomGeometry == null)
            {
                return;
            }

            DrawAxle(drawingContext);

            if (!_animating)
            {
                DrawFace(drawingContext, true, _value);
                DrawFace(drawingContext, false, _value);
                DrawSeamShadows(drawingContext);
                DrawHinges(drawingContext);
                return;
            }

            double progress = (double)GetValue(ProgressProperty);
            progress = Math.Max(0, Math.Min(1, progress));

            if (progress < 0.5)
            {
                DrawFace(drawingContext, true, _toValue);
                DrawFace(drawingContext, false, _fromValue);
                DrawShadowAtSeam(drawingContext, false, 0.3);
                DrawTopFlap(drawingContext, progress);
            }
            else
            {
                DrawFace(drawingContext, true, _toValue);
                DrawFace(drawingContext, false, _fromValue);
                DrawShadowAtSeam(drawingContext, false, 0.23);
                DrawBottomFlap(drawingContext, progress);
            }

            DrawHinges(drawingContext);
        }

        private void EnsureLayout()
        {
            double width = Math.Max(0, ActualWidth);
            double height = Math.Max(0, ActualHeight);
            double gap = Math.Min(_seamGap, height * 0.08);
            double radius = Math.Min(_outerRadius, width * 0.22);

            if (Math.Abs(width - _geometryWidth) < 0.01 &&
                Math.Abs(height - _geometryHeight) < 0.01 &&
                Math.Abs(gap - _geometryGap) < 0.01 &&
                Math.Abs(radius - _geometryRadius) < 0.01 &&
                _topGeometry != null)
            {
                return;
            }

            _geometryWidth = width;
            _geometryHeight = height;
            _geometryGap = gap;
            _geometryRadius = radius;

            if (width < 2 || height < 2)
            {
                _topGeometry = null;
                _bottomGeometry = null;
                return;
            }

            double half = (height - gap) / 2;
            double innerRadius = Math.Min(8 * _visualScale, radius * 0.3);

            _topRect = new Rect(0, 0, width, half);
            _bottomRect = new Rect(0, half + gap, width, height - half - gap);

            _topGeometry = BuildRoundedGeometry(
                _topRect,
                radius,
                radius,
                innerRadius,
                innerRadius);
            _bottomGeometry = BuildRoundedGeometry(
                _bottomRect,
                innerRadius,
                innerRadius,
                radius,
                radius);

            LinearGradientBrush topFill = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1)
            };
            topFill.GradientStops.Add(new GradientStop(
                Color.FromRgb(48, 49, 51),
                0));
            topFill.GradientStops.Add(new GradientStop(
                Color.FromRgb(44, 45, 47),
                0.62));
            topFill.GradientStops.Add(new GradientStop(
                Color.FromRgb(39, 40, 42),
                1));
            topFill.Freeze();
            _topFill = topFill;

            LinearGradientBrush bottomFill = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1)
            };
            bottomFill.GradientStops.Add(new GradientStop(
                Color.FromRgb(27, 28, 30),
                0));
            bottomFill.GradientStops.Add(new GradientStop(
                Color.FromRgb(33, 34, 36),
                0.18));
            bottomFill.GradientStops.Add(new GradientStop(
                Color.FromRgb(37, 38, 40),
                1));
            bottomFill.Freeze();
            _bottomFill = bottomFill;

            InvalidateVisual();
        }

        private void DrawFace(
            DrawingContext drawingContext,
            bool top,
            string value)
        {
            Geometry geometry = top ? _topGeometry : _bottomGeometry;
            Brush fill = top ? _topFill : _bottomFill;
            if (geometry == null)
            {
                return;
            }

            drawingContext.PushClip(geometry);
            drawingContext.DrawGeometry(fill, null, geometry);

            if (_paperGrain != null)
            {
                drawingContext.DrawRectangle(
                    _paperGrain,
                    null,
                    new Rect(0, 0, ActualWidth, ActualHeight));
            }

            DrawCenteredDigits(drawingContext, value);

            drawingContext.DrawGeometry(
                null,
                new Pen(Theme.Brush(Color.FromArgb(
                    16,
                    255,
                    255,
                    255)), 1),
                geometry);
            drawingContext.Pop();

            DrawLeafEdgeLighting(drawingContext, top);
        }

        private void DrawCenteredDigits(
            DrawingContext drawingContext,
            string value)
        {
            Geometry text = GetTextGeometry(value);
            if (text == null)
            {
                return;
            }

            Rect bounds = text.Bounds;
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                return;
            }

            double dx = ActualWidth / 2 - bounds.Left - bounds.Width / 2;
            double dy = ActualHeight / 2 - bounds.Top - bounds.Height / 2;

            drawingContext.PushTransform(new TranslateTransform(dx, dy));
            drawingContext.DrawGeometry(Theme.Ink, null, text);
            drawingContext.Pop();
        }

        private Geometry GetTextGeometry(string value)
        {
            string normalized = value ?? String.Empty;
            string key = normalized + "|" +
                _digitFontSize.ToString(
                    "0.###",
                    CultureInfo.InvariantCulture);

            Geometry cached;
            if (_textCache.TryGetValue(key, out cached))
            {
                return cached;
            }

            if (normalized.Length == 0)
            {
                return null;
            }

            GeometryGroup group = new GeometryGroup
            {
                FillRule = FillRule.Nonzero
            };

            double cursor = 0;
            double tracking = _digitFontSize * 0.055;

            for (int index = 0; index < normalized.Length; index++)
            {
                FormattedText formatted = new FormattedText(
                    normalized.Substring(index, 1),
                    CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight,
                    _typeface,
                    _digitFontSize,
                    Brushes.White,
                    1.0);

                Geometry glyph = formatted.BuildGeometry(new Point(0, 0));
                Rect glyphBounds = glyph.Bounds;

                if (glyphBounds.Width <= 0 || glyphBounds.Height <= 0)
                {
                    cursor += _digitFontSize * 0.4;
                    continue;
                }

                Geometry translated = glyph.Clone();
                translated.Transform = new TranslateTransform(
                    cursor - glyphBounds.Left,
                    0);
                group.Children.Add(translated);

                cursor += glyphBounds.Width + tracking;
            }

            if (group.Children.Count == 0)
            {
                return null;
            }

            group.Freeze();
            _textCache[key] = group;
            return group;
        }

        private void DrawTopFlap(
            DrawingContext drawingContext,
            double progress)
        {
            double factor = Math.Cos(progress * Math.PI);
            factor = Math.Max(0, Math.Min(1, factor));
            double half = (ActualHeight - _geometryGap) / 2;
            double topEdge = half * (1 - factor);

            drawingContext.PushTransform(new MatrixTransform(
                1,
                0,
                0,
                Math.Max(0.0001, factor),
                0,
                topEdge));
            DrawFace(drawingContext, true, _fromValue);
            drawingContext.Pop();

            double alpha = (1 - factor) * 0.33;
            if (alpha > 0.001)
            {
                LinearGradientBrush shade = new LinearGradientBrush
                {
                    StartPoint = new Point(0, 0),
                    EndPoint = new Point(0, 1)
                };
                shade.GradientStops.Add(new GradientStop(
                    Color.FromArgb((byte)Math.Round(alpha * 110), 0, 0, 0),
                    0));
                shade.GradientStops.Add(new GradientStop(
                    Color.FromArgb((byte)Math.Round(alpha * 255), 0, 0, 0),
                    1));
                shade.Freeze();

                drawingContext.DrawRectangle(
                    shade,
                    null,
                    new Rect(0, topEdge, ActualWidth, half * factor));
            }

            drawingContext.DrawLine(
                new Pen(Theme.Brush(Color.FromArgb(
                    (byte)Math.Round((1 - factor) * 80),
                    255,
                    255,
                    255)), Math.Max(0.7, 1 * _visualScale)),
                new Point(0, topEdge),
                new Point(ActualWidth, topEdge));
        }

        private void DrawBottomFlap(
            DrawingContext drawingContext,
            double progress)
        {
            double local = (progress - 0.5) / 0.5;
            local = Math.Max(0, Math.Min(1, local));
            double factor = Math.Sin(local * Math.PI / 2);
            double half = (ActualHeight - _geometryGap) / 2;
            double bottomTop = half + _geometryGap;

            drawingContext.PushTransform(new MatrixTransform(
                1,
                0,
                0,
                Math.Max(0.0001, factor),
                0,
                bottomTop * (1 - factor)));
            DrawFace(drawingContext, false, _toValue);
            drawingContext.Pop();

            double alpha = (1 - factor) * 0.27;
            if (alpha > 0.001)
            {
                drawingContext.DrawRectangle(
                    Theme.Brush(Color.FromArgb(
                        (byte)Math.Round(alpha * 255),
                        0,
                        0,
                        0)),
                    null,
                    new Rect(
                        0,
                        bottomTop,
                        ActualWidth,
                        Math.Max(0, ActualHeight - bottomTop) * factor));
            }

            double edgeY = bottomTop +
                Math.Max(0, ActualHeight - bottomTop) * factor;
            drawingContext.DrawLine(
                new Pen(Theme.Brush(Color.FromArgb(
                    (byte)Math.Round((1 - factor) * 70),
                    255,
                    255,
                    255)), Math.Max(0.7, 1 * _visualScale)),
                new Point(0, edgeY),
                new Point(ActualWidth, edgeY));
        }

        private void DrawShadowAtSeam(
            DrawingContext drawingContext,
            bool top,
            double opacity)
        {
            double half = (ActualHeight - _geometryGap) / 2;
            double y = top ? 0 : half + _geometryGap;
            double height = Math.Min(28 * _visualScale, half * 0.32);

            LinearGradientBrush shade = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1)
            };
            shade.GradientStops.Add(new GradientStop(
                Color.FromArgb((byte)Math.Round(opacity * 255), 0, 0, 0),
                top ? 1 : 0));
            shade.GradientStops.Add(new GradientStop(
                Color.FromArgb(0, 0, 0, 0),
                top ? 0 : 1));
            shade.Freeze();

            drawingContext.DrawRectangle(
                shade,
                null,
                new Rect(0, y, ActualWidth, height));
        }

        private void DrawSeamShadows(DrawingContext drawingContext)
        {
            double half = (ActualHeight - _geometryGap) / 2;

            LinearGradientBrush topShade = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1)
            };
            topShade.GradientStops.Add(new GradientStop(
                Color.FromArgb(0, 0, 0, 0),
                0));
            topShade.GradientStops.Add(new GradientStop(
                Color.FromArgb(70, 0, 0, 0),
                1));
            topShade.Freeze();

            drawingContext.PushClip(_topGeometry);
            drawingContext.DrawRectangle(
                topShade,
                null,
                new Rect(
                    0,
                    Math.Max(0, half - 5 * _visualScale),
                    ActualWidth,
                    5 * _visualScale));
            drawingContext.Pop();

            LinearGradientBrush bottomShade = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1)
            };
            bottomShade.GradientStops.Add(new GradientStop(
                Color.FromArgb(58, 0, 0, 0),
                0));
            bottomShade.GradientStops.Add(new GradientStop(
                Color.FromArgb(0, 0, 0, 0),
                1));
            bottomShade.Freeze();

            drawingContext.PushClip(_bottomGeometry);
            drawingContext.DrawRectangle(
                bottomShade,
                null,
                new Rect(
                    0,
                    half + _geometryGap,
                    ActualWidth,
                    9 * _visualScale));
            drawingContext.Pop();
        }

        private void DrawLeafEdgeLighting(
            DrawingContext drawingContext,
            bool top)
        {
            if (top)
            {
                drawingContext.DrawRectangle(
                    Theme.Brush(Color.FromArgb(16, 255, 255, 255)),
                    null,
                    new Rect(
                        _outerRadius * 0.55,
                        1,
                        Math.Max(0, ActualWidth - _outerRadius * 1.1),
                        Math.Max(0.7, _visualScale)));
            }
            else
            {
                drawingContext.DrawRectangle(
                    Theme.Brush(Color.FromArgb(11, 255, 255, 255)),
                    null,
                    new Rect(
                        _outerRadius * 0.4,
                        (ActualHeight + _geometryGap) / 2 + 1,
                        Math.Max(0, ActualWidth - _outerRadius * 0.8),
                        Math.Max(0.7, _visualScale)));
            }
        }

        private void DrawAxle(DrawingContext drawingContext)
        {
            double centerY = ActualHeight / 2;
            double reach = Math.Min(
                ActualWidth * 0.09,
                31 * _visualScale);

            Brush axis = Theme.Brush(Color.FromArgb(33, 255, 255, 255));
            Pen axisPen = new Pen(axis, Math.Max(0.65, 0.8 * _visualScale));

            drawingContext.DrawLine(
                axisPen,
                new Point(-reach, centerY),
                new Point(ActualWidth + reach, centerY));

            double capHeight = 7 * _visualScale;
            drawingContext.DrawLine(
                axisPen,
                new Point(-reach, centerY - capHeight),
                new Point(-reach, centerY + capHeight));
            drawingContext.DrawLine(
                axisPen,
                new Point(ActualWidth + reach, centerY - capHeight),
                new Point(ActualWidth + reach, centerY + capHeight));
        }

        private void DrawHinges(DrawingContext drawingContext)
        {
            double centerY = ActualHeight / 2;
            double width = Math.Max(3.5, 5.2 * _visualScale);
            double height = Math.Min(
                ActualHeight * 0.055,
                20 * _visualScale);
            double top = centerY - height / 2;

            LinearGradientBrush metal = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1)
            };
            metal.GradientStops.Add(new GradientStop(
                Color.FromRgb(112, 116, 118),
                0));
            metal.GradientStops.Add(new GradientStop(
                Color.FromRgb(56, 59, 61),
                0.52));
            metal.GradientStops.Add(new GradientStop(
                Color.FromRgb(30, 32, 34),
                1));
            metal.Freeze();

            Pen outline = new Pen(
                Theme.Brush(Color.FromArgb(100, 0, 0, 0)),
                Math.Max(0.6, 0.8 * _visualScale));

            drawingContext.DrawRoundedRectangle(
                metal,
                outline,
                new Rect(
                    -width * 0.82,
                    top,
                    width,
                    height),
                width / 2,
                width / 2);

            drawingContext.DrawRoundedRectangle(
                metal,
                outline,
                new Rect(
                    ActualWidth - width * 0.18,
                    top,
                    width,
                    height),
                width / 2,
                width / 2);
        }

        private void InvalidateLayoutCache()
        {
            _topGeometry = null;
            _bottomGeometry = null;
            _geometryWidth = -1;
            _geometryHeight = -1;
            InvalidateVisual();
        }

        private static Geometry BuildRoundedGeometry(
            Rect rect,
            double topLeft,
            double topRight,
            double bottomRight,
            double bottomLeft)
        {
            if (rect.Width <= 0 || rect.Height <= 0)
            {
                return null;
            }

            double maxRadius = Math.Min(rect.Width, rect.Height) / 2;
            topLeft = Math.Min(topLeft, maxRadius);
            topRight = Math.Min(topRight, maxRadius);
            bottomRight = Math.Min(bottomRight, maxRadius);
            bottomLeft = Math.Min(bottomLeft, maxRadius);

            StreamGeometry geometry = new StreamGeometry();
            using (StreamGeometryContext context = geometry.Open())
            {
                double left = rect.Left;
                double top = rect.Top;
                double right = rect.Right;
                double bottom = rect.Bottom;

                context.BeginFigure(
                    new Point(left + topLeft, top),
                    true,
                    true);
                context.LineTo(
                    new Point(right - topRight, top),
                    true,
                    false);
                AddCorner(
                    context,
                    new Point(right - topRight, top),
                    new Point(right, top + topRight),
                    topRight,
                    true);
                context.LineTo(
                    new Point(right, bottom - bottomRight),
                    true,
                    false);
                AddCorner(
                    context,
                    new Point(right, bottom - bottomRight),
                    new Point(right - bottomRight, bottom),
                    bottomRight,
                    false);
                context.LineTo(
                    new Point(left + bottomLeft, bottom),
                    true,
                    false);
                AddCorner(
                    context,
                    new Point(left + bottomLeft, bottom),
                    new Point(left, bottom - bottomLeft),
                    bottomLeft,
                    true);
                context.LineTo(
                    new Point(left, top + topLeft),
                    true,
                    false);
                AddCorner(
                    context,
                    new Point(left, top + topLeft),
                    new Point(left + topLeft, top),
                    topLeft,
                    false);
            }

            geometry.Freeze();
            return geometry;
        }

        private static void AddCorner(
            StreamGeometryContext context,
            Point start,
            Point end,
            double radius,
            bool horizontalFirst)
        {
            if (radius <= 0.01)
            {
                context.LineTo(end, true, false);
                return;
            }

            Vector direction = end - start;
            if (direction.Length < 0.01)
            {
                return;
            }

            double kappa = 0.5522847498;
            Point control1;
            Point control2;

            if (horizontalFirst)
            {
                control1 = new Point(
                    start.X + direction.X * kappa,
                    start.Y);
                control2 = new Point(
                    end.X,
                    end.Y - direction.Y * kappa);
            }
            else
            {
                control1 = new Point(
                    start.X,
                    start.Y + direction.Y * kappa);
                control2 = new Point(
                    end.X - direction.X * kappa,
                    end.Y);
            }

            context.BezierTo(control1, control2, end, true, false);
        }
    }
}
