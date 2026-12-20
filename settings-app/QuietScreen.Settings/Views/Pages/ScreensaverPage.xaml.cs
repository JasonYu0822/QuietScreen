using System;
using System.Numerics;
using System.Threading;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using QuietScreen;
using QuietScreenSettings.Services;
using QuietScreenSettings.ViewModels;
using Windows.Foundation;
using Windows.UI.ViewManagement;

namespace QuietScreenSettings.Views.Pages
{
    public sealed partial class ScreensaverPage : Page
    {
        private const int PreviewWidth = 1280;
        private const int PreviewHeight = 720;
        private const int PaneResizeWindowMilliseconds = 300;

        private readonly UISettings _uiSettings = new UISettings();
        private readonly Vector3Transition _previewScaleTransition =
            new Vector3Transition { Duration = TimeSpan.FromMilliseconds(200) };
        private AppServices _services;
        private SceneDefinition _scene;
        private DispatcherQueueTimer _refreshTimer;
        private CancellationTokenSource _refreshCancellation;
        private int _refreshVersion;
        private string _lastMinute;
        private long _paneResizeDeadline;

        public ScreensaverPage()
        {
            InitializeComponent();
            PreviewImage.Width = PreviewWidth;
            PreviewImage.Height = PreviewHeight;
            PreviewImage.CenterPoint = new Vector3(
                PreviewWidth / 2f, PreviewHeight / 2f, 0);
        }

        private void PreviewViewportSizeChanged(
            object sender,
            SizeChangedEventArgs e)
        {
            Size size = e.NewSize;
            PreviewClip.Rect = new Rect(0, 0, size.Width, size.Height);
            if (size.Width <= 0 || size.Height <= 0)
            {
                return;
            }

            bool animate = _paneResizeDeadline >= Environment.TickCount64 &&
                e.PreviousSize.Width > 0 && e.PreviousSize.Height > 0 &&
                PreviewImage.Source != null && _uiSettings.AnimationsEnabled;
            _paneResizeDeadline = 0;

            float scale = (float)Math.Min(
                size.Width / PreviewWidth, size.Height / PreviewHeight);
            Canvas.SetLeft(PreviewImage, (size.Width - PreviewWidth) / 2);
            Canvas.SetTop(PreviewImage, (size.Height - PreviewHeight) / 2);
            PreviewImage.ScaleTransition = animate ? _previewScaleTransition : null;
            PreviewImage.Scale = new Vector3(scale, scale, 1);
        }

        internal void RequestLayoutTransition()
        {
            _paneResizeDeadline = Environment.TickCount64 + PaneResizeWindowMilliseconds;
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            _services = App.CurrentApp.Services;
            _services.Library.Changed += LibraryChanged;

            _refreshTimer =
                DispatcherQueue.GetForCurrentThread().CreateTimer();
            _refreshTimer.Interval = TimeSpan.FromSeconds(30);
            _refreshTimer.Tick += RefreshTimerTick;
            _refreshTimer.Start();

            RefreshPreviewAsync();
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            _paneResizeDeadline = 0;
            PreviewImage.ScaleTransition = null;
            if (_services != null)
            {
                _services.Library.Changed -= LibraryChanged;
            }

            if (_refreshTimer != null)
            {
                _refreshTimer.Stop();
                _refreshTimer.Tick -= RefreshTimerTick;
                _refreshTimer = null;
            }

            CancelRefresh();
            base.OnNavigatedFrom(e);
        }

        private void LibraryChanged(object sender, EventArgs e)
        {
            RefreshPreviewAsync();
        }

        private void RefreshTimerTick(
            DispatcherQueueTimer sender,
            object args)
        {
            if (_scene == null ||
                !String.Equals(
                    _scene.Type,
                    SceneTypes.FlipClock,
                    StringComparison.Ordinal))
            {
                return;
            }

            string minute = DateTime.Now.ToString("yyyyMMddHHmm");
            if (!String.Equals(
                minute,
                _lastMinute,
                StringComparison.Ordinal))
            {
                RefreshPreviewAsync();
            }
        }

        private async void RefreshPreviewAsync()
        {
            CancelRefresh();
            _refreshCancellation = new CancellationTokenSource();
            int version = ++_refreshVersion;
            CancellationToken token = _refreshCancellation.Token;

            try
            {
                SceneDefinition scene = _services.Library.GetActiveScene();
                if (!String.Equals(_scene?.Id, scene?.Id, StringComparison.Ordinal))
                {
                    PreviewImage.Source = null;
                }
                _scene = scene;
                SceneNameText.Text = _scene == null ||
                    String.IsNullOrWhiteSpace(_scene.Name)
                    ? "—"
                    : _scene.Name;
                SceneTypeText.Text =
                    SceneDisplayText.GetTypeLabel(_scene);
                LaunchFullscreenButton.IsEnabled =
                    _scene != null &&
                    SceneLibrary.IsKnownType(_scene.Type);
                _lastMinute = DateTime.Now.ToString("yyyyMMddHHmm");

                PreviewInfoBar.IsOpen = false;
                PreviewProgressRing.IsActive = PreviewImage.Source == null;

                BitmapImage image =
                    await _services.Snapshots.RenderSceneAsync(
                        _scene,
                        PreviewWidth,
                        PreviewHeight,
                        token);
                if (version != _refreshVersion || token.IsCancellationRequested)
                {
                    return;
                }

                PreviewImage.Source = image;
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                if (version != _refreshVersion || token.IsCancellationRequested)
                {
                    return;
                }

                AppDiagnostics.Write(
                    "生成屏幕保护预览失败。",
                    exception);
                PreviewInfoBar.Title = "无法生成场景预览";
                PreviewInfoBar.Message = exception.Message;
                PreviewInfoBar.IsOpen = true;
            }
            finally
            {
                if (version == _refreshVersion)
                {
                    PreviewProgressRing.IsActive = false;
                }
            }
        }

        private void CancelRefresh()
        {
            CancellationTokenSource old = _refreshCancellation;
            _refreshCancellation = null;
            if (old != null)
            {
                old.Cancel();
                old.Dispose();
            }
        }

        private async void LaunchFullscreenClick(
            object sender,
            RoutedEventArgs e)
        {
            try
            {
                _services.Engine.LaunchPreview();
            }
            catch (Exception exception)
            {
                await DialogHelper.ShowErrorAsync(
                    XamlRoot,
                    "无法启动静屏",
                    exception.Message);
            }
        }
    }
}
