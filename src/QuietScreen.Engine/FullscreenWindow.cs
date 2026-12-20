using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace QuietScreen
{
    internal sealed class FullscreenWindow : Window
    {
        private const double MaximumDimOpacity = 0.7;
        private const double DimAnimationSeconds = 3.0;
        private static readonly TimeSpan DimAnimationDuration =
            TimeSpan.FromSeconds(DimAnimationSeconds);

        private readonly MonitorBounds _bounds;
        private readonly bool _primary;
        private readonly bool _showCursor;
        private readonly Rectangle _dimOverlay;
        private readonly Button _closeButton;

        internal FullscreenWindow(
            SceneDefinition scene,
            MediaSessionService media,
            MonitorBounds bounds,
            bool primary,
            bool showCursor,
            bool buttonCloseMode)
        {
            _bounds = bounds;
            _primary = primary;
            _showCursor = showCursor;

            Title = "静屏";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = primary;
            Focusable = true;
            Background = Brushes.Black;
            Cursor = showCursor ? Cursors.Arrow : Cursors.None;
            Left = bounds.Left;
            Top = bounds.Top;
            Width = Math.Max(1, bounds.Width);
            Height = Math.Max(1, bounds.Height);
            Opacity = 0;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;

            Grid root = new Grid();

            FrameworkElement sceneView =
                SceneViewFactory.Create(scene, media);
            root.Children.Add(sceneView);

            _dimOverlay = new Rectangle();
            _dimOverlay.Fill = Brushes.Black;
            _dimOverlay.Stretch = Stretch.Fill;
            _dimOverlay.HorizontalAlignment =
                HorizontalAlignment.Stretch;
            _dimOverlay.VerticalAlignment =
                VerticalAlignment.Stretch;
            _dimOverlay.Opacity = 0;
            _dimOverlay.IsHitTestVisible = false;
            _dimOverlay.Focusable = false;
            Panel.SetZIndex(_dimOverlay, 1);
            root.Children.Add(_dimOverlay);

            _closeButton = CreateCloseButton();
            _closeButton.Visibility = primary && buttonCloseMode
                ? Visibility.Visible
                : Visibility.Collapsed;
            _closeButton.IsHitTestVisible = primary && buttonCloseMode;
            _closeButton.Cursor = buttonCloseMode
                ? Cursors.Arrow
                : Cursors.None;
            _closeButton.Click += CloseButtonClicked;
            Panel.SetZIndex(_closeButton, 2);
            root.Children.Add(_closeButton);

            Content = root;
            Loaded += WindowLoaded;
        }

        internal event EventHandler CloseRequested;

        internal void StartDim()
        {
            _dimOverlay.BeginAnimation(
                UIElement.OpacityProperty,
                new DoubleAnimation(
                    0,
                    MaximumDimOpacity,
                    DimAnimationDuration)
                {
                    FillBehavior = FillBehavior.HoldEnd
                });
        }

        private static Button CreateCloseButton()
        {
            Button button = new Button();
            button.Width = 34;
            button.Height = 34;
            button.Margin = new Thickness(0, 0, 20, 20);
            button.HorizontalAlignment = HorizontalAlignment.Right;
            button.VerticalAlignment = VerticalAlignment.Bottom;
            button.Background = new SolidColorBrush(
                Color.FromArgb(0x08, 0x00, 0x00, 0x00));
            button.BorderThickness = new Thickness(1);
            button.BorderBrush = new SolidColorBrush(
                Color.FromArgb(0x2E, 0xFF, 0xFF, 0xFF));
            button.Foreground = new SolidColorBrush(
                Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF));
            button.Cursor = Cursors.Arrow;
            button.Focusable = false;
            button.IsTabStop = false;
            button.Opacity = 1;

            Path cross = new Path();
            cross.Data = Geometry.Parse("M 1,1 L 7,7 M 7,1 L 1,7");
            cross.Width = 8;
            cross.Height = 8;
            cross.Stretch = Stretch.None;
            cross.Stroke = button.Foreground;
            cross.StrokeThickness = 1.2;
            cross.HorizontalAlignment = HorizontalAlignment.Center;
            cross.VerticalAlignment = VerticalAlignment.Center;
            cross.IsHitTestVisible = false;
            button.Content = cross;

            ControlTemplate template = new ControlTemplate(
                typeof(Button));
            FrameworkElementFactory border =
                new FrameworkElementFactory(typeof(Border));
            border.SetValue(
                Border.BackgroundProperty,
                new TemplateBindingExtension(
                    Control.BackgroundProperty));
            border.SetValue(
                Border.BorderBrushProperty,
                new TemplateBindingExtension(
                    Control.BorderBrushProperty));
            border.SetValue(
                Border.BorderThicknessProperty,
                new TemplateBindingExtension(
                    Control.BorderThicknessProperty));
            border.SetValue(
                Border.CornerRadiusProperty,
                new CornerRadius(3));
            border.SetValue(
                Border.OpacityProperty,
                0.42);

            FrameworkElementFactory presenter =
                new FrameworkElementFactory(
                    typeof(ContentPresenter));
            presenter.SetValue(
                ContentPresenter.HorizontalAlignmentProperty,
                HorizontalAlignment.Center);
            presenter.SetValue(
                ContentPresenter.VerticalAlignmentProperty,
                VerticalAlignment.Center);
            border.AppendChild(presenter);
            template.VisualTree = border;

            Trigger hover = new Trigger();
            hover.Property = UIElement.IsMouseOverProperty;
            hover.Value = true;
            Setter hoverOpacity = new Setter(
                UIElement.OpacityProperty,
                1.0);
            hover.Setters.Add(hoverOpacity);
            template.Triggers.Add(hover);

            Trigger pressed = new Trigger();
            pressed.Property = ButtonBase.IsPressedProperty;
            pressed.Value = true;
            Setter pressedOpacity = new Setter(
                UIElement.OpacityProperty,
                1.0);
            pressed.Setters.Add(pressedOpacity);
            template.Triggers.Add(pressed);

            button.Template = template;
            return button;
        }

        private void CloseButtonClicked(
            object sender,
            RoutedEventArgs e)
        {
            EventHandler handler = CloseRequested;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        private void WindowLoaded(
            object sender,
            RoutedEventArgs e)
        {
            NativeMethods.FillScreen(this, _bounds);
            Opacity = 1;
            Cursor = _showCursor ? Cursors.Arrow : Cursors.None;

            if (_primary)
            {
                bool activated = Activate();

                IntPtr handle =
                    new WindowInteropHelper(this).Handle;
                bool foreground = false;
                if (handle != IntPtr.Zero)
                {
                    foreground =
                        NativeMethods.SetForegroundWindow(handle);
                }

                if (!activated || !foreground)
                {
                    DiagnosticsLog.Write(
                        "全屏窗口未能取得前台焦点，将依赖全局输入检测退出。",
                        null);
                }
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            _closeButton.Click -= CloseButtonClicked;
            _dimOverlay.BeginAnimation(
                UIElement.OpacityProperty,
                null);
            base.OnClosed(e);
        }
    }
}
