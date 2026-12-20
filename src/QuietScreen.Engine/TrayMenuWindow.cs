using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Microsoft.Win32;

namespace QuietScreen
{
    internal sealed class TrayMenuWindow : Window
    {
        private const double WindowWidth = 272.0;
        private const double ShadowInset = 10.0;
        private const double ItemHeight = 42.0;

        private readonly Action _showScreensaver;
        private readonly Action _openSettings;
        private readonly Action _exitApplication;
        private readonly List<Button> _buttons;

        private System.Windows.Point _anchor;
        private bool _closing;

        internal TrayMenuWindow(
            Action showScreensaver,
            Action openSettings,
            Action exitApplication)
        {
            if (showScreensaver == null)
            {
                throw new ArgumentNullException("showScreensaver");
            }

            if (openSettings == null)
            {
                throw new ArgumentNullException("openSettings");
            }

            if (exitApplication == null)
            {
                throw new ArgumentNullException("exitApplication");
            }

            _showScreensaver = showScreensaver;
            _openSettings = openSettings;
            _exitApplication = exitApplication;
            _buttons = new List<Button>();

            bool dark = IsDarkTheme();
            Color cardColor = dark
                ? Color.FromRgb(0x2C, 0x2C, 0x2C)
                : Color.FromRgb(0xF9, 0xF9, 0xF9);
            Color borderColor = dark
                ? Color.FromRgb(0x3A, 0x3A, 0x3A)
                : Color.FromRgb(0xE5, 0xE5, 0xE5);
            Color textColor = dark
                ? Color.FromRgb(0xFF, 0xFF, 0xFF)
                : Color.FromRgb(0x1A, 0x1A, 0x1A);
            Color iconColor = dark
                ? Color.FromRgb(0xC5, 0xC5, 0xC5)
                : Color.FromRgb(0x5F, 0x5F, 0x5F);
            Color separatorColor = dark
                ? Color.FromRgb(0x3A, 0x3A, 0x3A)
                : Color.FromRgb(0xE5, 0xE5, 0xE5);
            Color hoverColor = dark
                ? Color.FromArgb(0x0D, 0xFF, 0xFF, 0xFF)
                : Color.FromArgb(0x0A, 0x00, 0x00, 0x00);
            Color pressedColor = dark
                ? Color.FromArgb(0x1A, 0xFF, 0xFF, 0xFF)
                : Color.FromArgb(0x14, 0x00, 0x00, 0x00);

            Title = "静屏";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = true;
            Topmost = true;
            WindowStartupLocation = WindowStartupLocation.Manual;
            SizeToContent = SizeToContent.WidthAndHeight;
            Width = WindowWidth;
            Left = -10000;
            Top = -10000;
            Opacity = 0;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;

            FontFamily uiFont = new FontFamily(
                "Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI");
            FontFamily iconFont = new FontFamily(
                "Segoe MDL2 Assets, Segoe UI Symbol");

            Border card = new Border();
            card.Margin = new Thickness(ShadowInset);
            card.Padding = new Thickness(4);
            card.Background = Brush(cardColor);
            card.BorderBrush = Brush(borderColor);
            card.BorderThickness = new Thickness(1);
            card.CornerRadius = new CornerRadius(8);
            card.Effect = CreateShadow(dark);

            StackPanel menu = new StackPanel();
            menu.Orientation = Orientation.Vertical;

            Button screensaver = CreateItem(
                "打开屏保",
                "\uE740",
                uiFont,
                iconFont,
                Brush(textColor),
                Brush(iconColor),
                Brush(hoverColor),
                Brush(pressedColor),
                delegate
                {
                    Execute(_showScreensaver);
                });
            menu.Children.Add(screensaver);

            Button settings = CreateItem(
                "打开屏保设置",
                "\uE713",
                uiFont,
                iconFont,
                Brush(textColor),
                Brush(iconColor),
                Brush(hoverColor),
                Brush(pressedColor),
                delegate
                {
                    Execute(_openSettings);
                });
            menu.Children.Add(settings);

            Border divider = new Border();
            divider.Height = 1;
            divider.Margin = new Thickness(8, 4, 8, 4);
            divider.Background = Brush(separatorColor);
            menu.Children.Add(divider);

            Button exit = CreateItem(
                "退出应用",
                "\uE7E8",
                uiFont,
                iconFont,
                Brush(textColor),
                Brush(iconColor),
                Brush(hoverColor),
                Brush(pressedColor),
                delegate
                {
                    Execute(_exitApplication);
                });
            menu.Children.Add(exit);

            card.Child = menu;
            Content = card;

            Loaded += WindowLoaded;
            Deactivated += WindowDeactivated;
            PreviewKeyDown += WindowKeyDown;
        }

        internal void ShowAt(System.Windows.Point screenPoint)
        {
            _anchor = screenPoint;
            Show();
        }

        internal void RequestClose()
        {
            CloseOnce();
        }

        private Button CreateItem(
            string label,
            string glyph,
            System.Windows.Media.FontFamily uiFont,
            System.Windows.Media.FontFamily iconFont,
            System.Windows.Media.Brush textBrush,
            System.Windows.Media.Brush iconBrush,
            System.Windows.Media.Brush hoverBrush,
            System.Windows.Media.Brush pressedBrush,
            RoutedEventHandler clickHandler)
        {
            TextBlock icon = new TextBlock();
            icon.Text = glyph;
            icon.FontFamily = iconFont;
            icon.FontSize = 17;
            icon.FontWeight = FontWeights.Normal;
            icon.Foreground = iconBrush;
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            icon.VerticalAlignment = VerticalAlignment.Center;
            icon.IsHitTestVisible = false;

            TextBlock text = new TextBlock();
            text.Text = label;
            text.FontFamily = uiFont;
            text.FontSize = 14;
            text.FontWeight = FontWeights.Normal;
            text.Foreground = textBrush;
            text.VerticalAlignment = VerticalAlignment.Center;
            text.TextTrimming = TextTrimming.CharacterEllipsis;
            text.TextWrapping = TextWrapping.NoWrap;
            text.IsHitTestVisible = false;

            Grid content = new Grid();
            ColumnDefinition iconColumn = new ColumnDefinition();
            iconColumn.Width = new GridLength(36);
            content.ColumnDefinitions.Add(iconColumn);
            ColumnDefinition textColumn = new ColumnDefinition();
            textColumn.Width = new GridLength(1, GridUnitType.Star);
            content.ColumnDefinitions.Add(textColumn);
            content.Children.Add(icon);
            Grid.SetColumn(text, 1);
            content.Children.Add(text);

            Button item = new Button();
            item.Height = ItemHeight;
            item.Content = content;
            item.Style = CreateItemStyle(hoverBrush, pressedBrush);
            item.HorizontalContentAlignment =
                HorizontalAlignment.Stretch;
            item.FocusVisualStyle = null;
            item.Click += clickHandler;
            AutomationProperties.SetName(item, label);
            _buttons.Add(item);
            return item;
        }

        private static Style CreateItemStyle(
            Brush hoverBrush,
            Brush pressedBrush)
        {
            Style style = new Style(typeof(Button));
            style.Setters.Add(new Setter(
                Control.HeightProperty,
                ItemHeight));
            style.Setters.Add(new Setter(
                Control.PaddingProperty,
                new Thickness(0)));
            style.Setters.Add(new Setter(
                Control.BackgroundProperty,
                Brushes.Transparent));
            style.Setters.Add(new Setter(
                Control.BorderThicknessProperty,
                new Thickness(0)));
            style.Setters.Add(new Setter(
                Control.HorizontalContentAlignmentProperty,
                HorizontalAlignment.Stretch));
            style.Setters.Add(new Setter(
                Control.TemplateProperty,
                CreateItemTemplate()));

            Trigger hover = new Trigger();
            hover.Property = UIElement.IsMouseOverProperty;
            hover.Value = true;
            hover.Setters.Add(new Setter(
                Control.BackgroundProperty,
                hoverBrush));
            style.Triggers.Add(hover);

            Trigger keyboardFocus = new Trigger();
            keyboardFocus.Property =
                UIElement.IsKeyboardFocusedProperty;
            keyboardFocus.Value = true;
            keyboardFocus.Setters.Add(new Setter(
                Control.BackgroundProperty,
                hoverBrush));
            style.Triggers.Add(keyboardFocus);

            Trigger pressed = new Trigger();
            pressed.Property = ButtonBase.IsPressedProperty;
            pressed.Value = true;
            pressed.Setters.Add(new Setter(
                Control.BackgroundProperty,
                pressedBrush));
            style.Triggers.Add(pressed);

            return style;
        }

        private static ControlTemplate CreateItemTemplate()
        {
            ControlTemplate template = new ControlTemplate(
                typeof(Button));
            FrameworkElementFactory border =
                new FrameworkElementFactory(typeof(Border));
            border.SetValue(
                Border.BackgroundProperty,
                new TemplateBindingExtension(
                    Control.BackgroundProperty));
            border.SetValue(
                Border.CornerRadiusProperty,
                new CornerRadius(5));
            border.SetValue(
                Border.PaddingProperty,
                new Thickness(8, 0, 8, 0));

            FrameworkElementFactory presenter =
                new FrameworkElementFactory(
                    typeof(ContentPresenter));
            presenter.SetValue(
                ContentPresenter.VerticalAlignmentProperty,
                VerticalAlignment.Center);
            border.AppendChild(presenter);
            template.VisualTree = border;
            return template;
        }

        private void WindowLoaded(
            object sender,
            RoutedEventArgs e)
        {
            IntPtr handle =
                new WindowInteropHelper(this).Handle;
            if (handle == IntPtr.Zero)
            {
                CloseOnce();
                return;
            }

            uint dpi = NativeMethods.GetDpiForPoint(
                (int)_anchor.X,
                (int)_anchor.Y);
            double scale = dpi <= 0 ? 1.0 : dpi / 96.0;
            int pixelWidth = (int)Math.Ceiling(
                ActualWidth * scale);
            int pixelHeight = (int)Math.Ceiling(
                ActualHeight * scale);

            System.Windows.Forms.Screen screen =
                System.Windows.Forms.Screen.FromPoint(
                    new System.Drawing.Point(
                        (int)_anchor.X,
                        (int)_anchor.Y));
            System.Drawing.Rectangle workArea = screen.WorkingArea;
            int x = (int)_anchor.X - pixelWidth;
            int y = (int)_anchor.Y - pixelHeight;
            if (x < workArea.Left)
            {
                x = workArea.Left;
            }

            if (y < workArea.Top)
            {
                y = workArea.Top;
            }

            if (x + pixelWidth > workArea.Right)
            {
                x = workArea.Right - pixelWidth;
            }

            if (y + pixelHeight > workArea.Bottom)
            {
                y = workArea.Bottom - pixelHeight;
            }

            NativeMethods.SetWindowPosition(
                handle,
                x,
                y,
                pixelWidth,
                pixelHeight);
            Opacity = 1;
            try
            {
                NativeMethods.SetForegroundWindow(handle);
                Activate();
            }
            catch
            {
            }
        }

        private void WindowDeactivated(
            object sender,
            EventArgs e)
        {
            Dispatcher.BeginInvoke(
                DispatcherPriority.Input,
                new Action(CloseAfterDeactivate));
        }

        private void CloseAfterDeactivate()
        {
            if (_closing || IsActive || !IsVisible)
            {
                return;
            }

            CloseOnce();
        }

        private void WindowKeyDown(
            object sender,
            KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                CloseOnce();
                return;
            }

            if (e.Key == Key.Up)
            {
                e.Handled = true;
                MoveFocus(-1);
                return;
            }

            if (e.Key == Key.Down)
            {
                e.Handled = true;
                MoveFocus(1);
                return;
            }

            if (e.Key == Key.Home)
            {
                e.Handled = true;
                FocusItem(0);
                return;
            }

            if (e.Key == Key.End)
            {
                e.Handled = true;
                FocusItem(_buttons.Count - 1);
            }
        }

        private void MoveFocus(int direction)
        {
            int index = -1;
            for (int itemIndex = 0;
                itemIndex < _buttons.Count;
                itemIndex++)
            {
                if (_buttons[itemIndex].IsKeyboardFocused)
                {
                    index = itemIndex;
                    break;
                }
            }

            if (index < 0)
            {
                index = direction < 0 ? _buttons.Count : -1;
            }

            int target = index + direction;
            if (target < 0)
            {
                target = _buttons.Count - 1;
            }
            else if (target >= _buttons.Count)
            {
                target = 0;
            }

            FocusItem(target);
        }

        private void FocusItem(int index)
        {
            if (index < 0 || index >= _buttons.Count)
            {
                return;
            }

            _buttons[index].Focus();
        }

        private void Execute(Action action)
        {
            CloseOnce();
            if (action != null)
            {
                action();
            }
        }

        private void CloseOnce()
        {
            if (_closing)
            {
                return;
            }

            _closing = true;
            Close();
        }

        private static DropShadowEffect CreateShadow(bool dark)
        {
            DropShadowEffect effect = new DropShadowEffect();
            effect.Color = Colors.Black;
            effect.BlurRadius = 18;
            effect.Direction = 270;
            effect.ShadowDepth = 2;
            effect.Opacity = dark ? 0.42 : 0.18;
            return effect;
        }

        private static bool IsDarkTheme()
        {
            try
            {
                object value = Registry.GetValue(
                    "HKEY_CURRENT_USER\\Software\\Microsoft\\" +
                    "Windows\\CurrentVersion\\Themes\\Personalize",
                    "AppsUseLightTheme",
                    1);
                if (value is int)
                {
                    return (int)value == 0;
                }

                if (value is long)
                {
                    return (long)value == 0;
                }
            }
            catch
            {
            }

            return false;
        }

        private static SolidColorBrush Brush(
            System.Windows.Media.Color color)
        {
            SolidColorBrush brush = new SolidColorBrush(color);
            if (brush.CanFreeze)
            {
                brush.Freeze();
            }

            return brush;
        }
    }
}
