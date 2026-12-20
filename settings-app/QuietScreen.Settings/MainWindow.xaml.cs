using System;
using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using QuietScreen;
using QuietScreenSettings.Services;
using QuietScreenSettings.ViewModels;
using QuietScreenSettings.Views.Pages;
using Windows.Foundation;
using Windows.Graphics;
using Windows.UI.ViewManagement;

namespace QuietScreenSettings
{
    public sealed partial class MainWindow : Window
    {
        private const uint WmNcLButtonDown = 0x00A1;
        private const int HtCaption = 2;
        private const int SwRestore = 9;
        private const int SwShow = 5;

        private readonly AppServices _services;
        private readonly UISettings _uiSettings = new UISettings();
        private readonly long _paneOpenToken;
        private readonly long _panePressedToken;
        private OverlappedPresenter _presenter;
        private long _lastTitleBarPressTick;
        private Point _lastTitleBarPressPoint;
        private bool _loaded;

        internal MainWindow(AppServices services)
        {
            _services = services ?? throw new ArgumentNullException("services");

            BehaviorSettings startupBehavior =
                _services.Library.GetBehaviorClone();
            _services.Theme.PrepareAppearance(
                startupBehavior.ColorMode,
                startupBehavior.AccentColor);

            InitializeComponent();
            _services.Theme.Attach(RootGrid);
            _services.Theme.ApplyAppearance(
                startupBehavior.ColorMode,
                startupBehavior.AccentColor);

            ConfigureWindowChrome();
            SetWindowIcon();
            SizeAndCenterWindow();

            MainNavigation.IsPaneOpen = !_services.UiState.HasSidebarState ||
                !_services.UiState.SidebarCollapsed;
            UpdatePaneToggleName();
            _paneOpenToken = MainNavigation.RegisterPropertyChangedCallback(
                NavigationView.IsPaneOpenProperty, NavigationPaneOpenChanged);
            _panePressedToken = PaneToggleButton.RegisterPropertyChangedCallback(
                ButtonBase.IsPressedProperty, PaneTogglePressedChanged);

            RootGrid.Loaded += RootGridLoaded;
            Closed += WindowClosed;
            AppWindow.Changed += AppWindowChanged;
        }

        internal AppServices Services
        {
            get { return _services; }
        }

        internal void BringToForeground()
        {
            IntPtr hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            if (hwnd != IntPtr.Zero)
            {
                ShowWindow(
                    hwnd,
                    IsIconic(hwnd) ? SwRestore : SwShow);
                SetForegroundWindow(hwnd);
            }

            Activate();
        }

        internal void ShowEngineError(string message)
        {
            GlobalInfoBar.Title = "无法启动后台引擎";
            GlobalInfoBar.Message = message ??
                "请检查静屏.exe 是否与 Settings 文件夹位于同一输出目录。";
            GlobalInfoBar.Severity = InfoBarSeverity.Error;
            GlobalInfoBar.IsOpen = true;
        }

        internal void ShowNavigationError(string title, string message)
        {
            GlobalInfoBar.Title = title;
            GlobalInfoBar.Message = message ?? String.Empty;
            GlobalInfoBar.Severity = InfoBarSeverity.Error;
            GlobalInfoBar.IsOpen = true;
        }

        internal void OpenSceneEditor(SceneDefinition scene, bool isNew)
        {
            if (scene == null)
            {
                return;
            }

            ContentFrame.Navigate(
                typeof(SceneEditorPage),
                new SceneEditorContext(scene, isNew));
        }

        internal void ReturnToLibrary()
        {
            SelectNavigation("library");
            ContentFrame.Navigate(typeof(SceneLibraryPage));
        }

        internal void SelectNavigation(string tag)
        {
            foreach (object itemObject in MainNavigation.MenuItems)
            {
                NavigationViewItem item =
                    itemObject as NavigationViewItem;
                if (item == null ||
                    !String.Equals(
                        item.Tag as string,
                        tag,
                        StringComparison.Ordinal))
                {
                    continue;
                }

                MainNavigation.SelectedItem = item;
                return;
            }
        }

        private void RootGridLoaded(object sender, RoutedEventArgs e)
        {
            if (_loaded)
            {
                return;
            }

            _loaded = true;
            RootGrid.Loaded -= RootGridLoaded;
            SelectNavigation("screensaver");
            ContentFrame.Navigate(typeof(ScreensaverPage));
        }

        private void WindowClosed(
            object sender,
            WindowEventArgs args)
        {
            AppWindow.Changed -= AppWindowChanged;
            MainNavigation.UnregisterPropertyChangedCallback(
                NavigationView.IsPaneOpenProperty, _paneOpenToken);
            PaneToggleButton.UnregisterPropertyChangedCallback(
                ButtonBase.IsPressedProperty, _panePressedToken);
            _services.Theme.Dispose();
        }

        private void ConfigureWindowChrome()
        {
            ExtendsContentIntoTitleBar = true;
            _presenter = AppWindow.Presenter as OverlappedPresenter;
            if (_presenter != null)
            {
                _presenter.IsResizable = true;
                _presenter.IsMaximizable = true;
                _presenter.IsMinimizable = true;
                _presenter.SetBorderAndTitleBar(true, false);
            }

            UpdateWindowButtons();
        }

        private void PaneToggleClick(
            object sender,
            RoutedEventArgs e)
        {
            MainNavigation.IsPaneOpen = !MainNavigation.IsPaneOpen;
        }

        private void NavigationPaneOpenChanged(
            DependencyObject sender,
            DependencyProperty property)
        {
            if (ContentFrame.Content is ScreensaverPage screensaverPage)
            {
                screensaverPage.RequestLayoutTransition();
            }

            _services.UiState.SetSidebarCollapsed(!MainNavigation.IsPaneOpen);
            UpdatePaneToggleName();
        }

        private void PaneTogglePressedChanged(
            DependencyObject sender,
            DependencyProperty property)
        {
            bool pressed = PaneToggleButton.IsPressed &&
                _uiSettings.AnimationsEnabled;
            AnimatedIcon.SetState(
                PaneToggleGlyph,
                pressed ? "Pressed" : "Normal");
        }

        private void UpdatePaneToggleName()
        {
            AutomationProperties.SetName(
                PaneToggleButton,
                MainNavigation.IsPaneOpen ? "收起侧边栏" : "展开侧边栏");
        }

        private void NavigationItemInvoked(
            NavigationView sender,
            NavigationViewItemInvokedEventArgs args)
        {
            NavigationViewItem item =
                args.InvokedItemContainer as NavigationViewItem;
            string tag = item == null ? null : item.Tag as string;
            if (String.IsNullOrWhiteSpace(tag))
            {
                return;
            }

            MainNavigation.SelectedItem = item;
            switch (tag)
            {
                case "screensaver":
                    ContentFrame.Navigate(typeof(ScreensaverPage));
                    break;

                case "library":
                    ContentFrame.Navigate(typeof(SceneLibraryPage));
                    break;

                case "behavior":
                    ContentFrame.Navigate(typeof(BehaviorPage));
                    break;
            }
        }

        private void SetWindowIcon()
        {
            string iconPath = Path.Combine(
                AppContext.BaseDirectory,
                "Assets",
                "AppIcon.ico");
            if (File.Exists(iconPath))
            {
                AppWindow.SetIcon(iconPath);
            }
        }

        private void SizeAndCenterWindow()
        {
            IntPtr hwnd =
                WinRT.Interop.WindowNative.GetWindowHandle(this);
            uint dpi = GetDpiForWindow(hwnd);
            double scale = dpi == 0 ? 1.0 : dpi / 96.0;
            int width = (int)Math.Round(1240 * scale);
            int height = (int)Math.Round(820 * scale);
            AppWindow.Resize(new SizeInt32(width, height));

            DisplayArea displayArea = DisplayArea.GetFromWindowId(
                AppWindow.Id,
                DisplayAreaFallback.Primary);
            RectInt32 workArea = displayArea.WorkArea;
            AppWindow.Move(new PointInt32(
                workArea.X + Math.Max(0, (workArea.Width - width) / 2),
                workArea.Y + Math.Max(0, (workArea.Height - height) / 2)));
        }

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(
            IntPtr hWnd,
            int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hWnd);

        private void AppWindowChanged(
            AppWindow sender,
            AppWindowChangedEventArgs args)
        {
            UpdateWindowButtons();
        }

        private void MinimizeClick(
            object sender,
            RoutedEventArgs e)
        {
            if (_presenter != null)
            {
                _presenter.Minimize();
            }
        }

        private void MaximizeClick(
            object sender,
            RoutedEventArgs e)
        {
            ToggleMaximizeRestore();
        }

        private void CloseClick(
            object sender,
            RoutedEventArgs e)
        {
            Close();
        }

        private void ToggleMaximizeRestore()
        {
            if (_presenter == null)
            {
                return;
            }

            if (_presenter.State ==
                OverlappedPresenterState.Maximized)
            {
                _presenter.Restore();
            }
            else
            {
                _presenter.Maximize();
            }

            UpdateWindowButtons();
        }

        private void UpdateWindowButtons()
        {
            if (MaximizeButton == null)
            {
                return;
            }

            bool maximized = _presenter != null &&
                _presenter.State ==
                    OverlappedPresenterState.Maximized;
            if (MaximizeGlyph != null)
            {
                MaximizeGlyph.Glyph = maximized
                    ? "\uE923"
                    : "\uE922";
            }

            AutomationProperties.SetName(
                MaximizeButton,
                maximized ? "还原" : "最大化");
        }

        private void TitleBarPointerPressed(
            object sender,
            PointerRoutedEventArgs e)
        {
            PointerPoint point =
                e.GetCurrentPoint(TitleBarDragRegion);
            if (!point.Properties.IsLeftButtonPressed)
            {
                return;
            }

            long now = Environment.TickCount64;
            Point position = point.Position;
            double threshold = 4.0;
            bool isDoubleClick =
                _lastTitleBarPressTick != 0 &&
                now - _lastTitleBarPressTick <=
                    (long)GetDoubleClickTime() &&
                Math.Abs(position.X - _lastTitleBarPressPoint.X) <=
                    threshold &&
                Math.Abs(position.Y - _lastTitleBarPressPoint.Y) <=
                    threshold;

            _lastTitleBarPressTick = now;
            _lastTitleBarPressPoint = position;
            e.Handled = true;

            if (isDoubleClick)
            {
                ToggleMaximizeRestore();
                return;
            }

            IntPtr hwnd =
                WinRT.Interop.WindowNative.GetWindowHandle(this);
            TitleBarDragRegion.ReleasePointerCaptures();
            ReleaseCapture();
            SendMessage(
                hwnd,
                WmNcLButtonDown,
                new IntPtr(HtCaption),
                IntPtr.Zero);
        }

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(
            IntPtr hWnd,
            uint msg,
            IntPtr wParam,
            IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern uint GetDoubleClickTime();

    }
}
