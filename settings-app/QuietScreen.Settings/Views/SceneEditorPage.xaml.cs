using System;
using System.ComponentModel;
using System.Threading;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using QuietScreen;
using QuietScreenSettings.Services;
using QuietScreenSettings.ViewModels;

namespace QuietScreenSettings.Views.Pages
{
    public sealed partial class SceneEditorPage : Page
    {
        private AppServices _services;
        private SceneEditorViewModel _viewModel;
        private DispatcherQueueTimer _previewTimer;
        private CancellationTokenSource _previewCancellation;
        private int _previewVersion;
        private bool _loading;

        public SceneEditorPage()
        {
            InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            SceneEditorContext context =
                e.Parameter as SceneEditorContext;
            if (context == null)
            {
                App.CurrentApp.MainWindow.ReturnToLibrary();
                return;
            }

            _services = App.CurrentApp.Services;
            _viewModel = new SceneEditorViewModel(
                context.Scene,
                context.IsNew);
            _viewModel.PropertyChanged += ViewModelPropertyChanged;

            EditorTitleText.Text = _viewModel.EditorTitle;
            EditorTypeText.Text = _viewModel.TypeLabel;
            FlipClockPanel.Visibility = _viewModel.IsFlipClock
                ? Visibility.Visible
                : Visibility.Collapsed;
            TextScenePanel.Visibility = _viewModel.IsText
                ? Visibility.Visible
                : Visibility.Collapsed;

            LoadFields();
            _previewTimer =
                DispatcherQueue.GetForCurrentThread().CreateTimer();
            _previewTimer.Interval = TimeSpan.FromMilliseconds(450);
            _previewTimer.Tick += PreviewTimerTick;
            SchedulePreview();
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            if (_viewModel != null)
            {
                _viewModel.PropertyChanged -= ViewModelPropertyChanged;
            }

            if (_previewTimer != null)
            {
                _previewTimer.Stop();
                _previewTimer.Tick -= PreviewTimerTick;
                _previewTimer = null;
            }

            CancelPreview();
            base.OnNavigatedFrom(e);
        }

        private void LoadFields()
        {
            _loading = true;
            try
            {
                NameBox.Text = _viewModel.Name;
                AnimateFlipsSwitch.IsOn = _viewModel.AnimateFlips;
                ShowMediaSwitch.IsOn = _viewModel.ShowMedia;
                DimAtNightSwitch.IsOn = _viewModel.DimAtNight;
                EmojiBox.Text = _viewModel.Emoji;
                TitleBox.Text = _viewModel.Title;
                DescriptionBox.Text = _viewModel.Description;
                EmojiScaleSlider.Value =
                    _viewModel.EmojiScalePercent;
                TitleScaleSlider.Value =
                    _viewModel.TitleScalePercent;
                DescriptionScaleSlider.Value =
                    _viewModel.DescriptionScalePercent;
                UpdateScaleLabels();
            }
            finally
            {
                _loading = false;
            }
        }

        private void ViewModelPropertyChanged(
            object sender,
            PropertyChangedEventArgs e)
        {
            if (_loading || _viewModel == null)
            {
                return;
            }

            SchedulePreview();
        }

        private void SchedulePreview()
        {
            if (_previewTimer == null)
            {
                return;
            }

            _previewTimer.Stop();
            _previewTimer.Start();
        }

        private async void PreviewTimerTick(
            DispatcherQueueTimer sender,
            object args)
        {
            _previewTimer.Stop();
            CancellationTokenSource cancellation = CancelPreview();
            _previewCancellation = new CancellationTokenSource();
            int version = ++_previewVersion;
            CancellationToken token = _previewCancellation.Token;

            try
            {
                EditorInfoBar.IsOpen = false;
                EditorPreviewProgress.IsActive = true;
                BitmapImage image =
                    await _services.Snapshots.RenderDraftAsync(
                        _viewModel.PreviewScene,
                        1280,
                        720,
                        token);
                if (version != _previewVersion ||
                    token.IsCancellationRequested)
                {
                    return;
                }

                EditorPreviewImage.Source = image;
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                if (version == _previewVersion)
                {
                    AppDiagnostics.Write(
                        "生成场景编辑预览失败。",
                        exception);
                    EditorInfoBar.Title = "无法生成编辑预览";
                    EditorInfoBar.Message = exception.Message;
                    EditorInfoBar.IsOpen = true;
                }
            }
            finally
            {
                if (version == _previewVersion)
                {
                    EditorPreviewProgress.IsActive = false;
                }
            }
        }

        private CancellationTokenSource CancelPreview()
        {
            CancellationTokenSource old = _previewCancellation;
            _previewCancellation = null;
            if (old != null)
            {
                old.Cancel();
                old.Dispose();
            }

            return old;
        }

        private void NameChanged(
            object sender,
            TextChangedEventArgs e)
        {
            if (_loading || _viewModel == null)
            {
                return;
            }

            _viewModel.Name = NameBox.Text;
        }

        private void AnimateFlipsToggled(
            object sender,
            RoutedEventArgs e)
        {
            if (!_loading && _viewModel != null)
            {
                _viewModel.AnimateFlips = AnimateFlipsSwitch.IsOn;
            }
        }

        private void ShowMediaToggled(
            object sender,
            RoutedEventArgs e)
        {
            if (!_loading && _viewModel != null)
            {
                _viewModel.ShowMedia = ShowMediaSwitch.IsOn;
            }
        }

        private void DimAtNightToggled(
            object sender,
            RoutedEventArgs e)
        {
            if (!_loading && _viewModel != null)
            {
                _viewModel.DimAtNight = DimAtNightSwitch.IsOn;
            }
        }

        private void EmojiChanged(
            object sender,
            TextChangedEventArgs e)
        {
            if (!_loading && _viewModel != null)
            {
                _viewModel.Emoji = EmojiBox.Text;
            }
        }

        private void TitleChanged(
            object sender,
            TextChangedEventArgs e)
        {
            if (!_loading && _viewModel != null)
            {
                _viewModel.Title = TitleBox.Text;
            }
        }

        private void DescriptionChanged(
            object sender,
            TextChangedEventArgs e)
        {
            if (!_loading && _viewModel != null)
            {
                _viewModel.Description = DescriptionBox.Text;
            }
        }

        private void EmojiScaleChanged(
            object sender,
            RangeBaseValueChangedEventArgs e)
        {
            if (!_loading && _viewModel != null)
            {
                _viewModel.EmojiScalePercent = e.NewValue;
                UpdateScaleLabels();
            }
        }

        private void TitleScaleChanged(
            object sender,
            RangeBaseValueChangedEventArgs e)
        {
            if (!_loading && _viewModel != null)
            {
                _viewModel.TitleScalePercent = e.NewValue;
                UpdateScaleLabels();
            }
        }

        private void DescriptionScaleChanged(
            object sender,
            RangeBaseValueChangedEventArgs e)
        {
            if (!_loading && _viewModel != null)
            {
                _viewModel.DescriptionScalePercent = e.NewValue;
                UpdateScaleLabels();
            }
        }

        private void UpdateScaleLabels()
        {
            EmojiScaleText.Text =
                ((int)Math.Round(EmojiScaleSlider.Value)) + "%";
            TitleScaleText.Text =
                ((int)Math.Round(TitleScaleSlider.Value)) + "%";
            DescriptionScaleText.Text =
                ((int)Math.Round(DescriptionScaleSlider.Value)) + "%";
        }

        private void BackClick(
            object sender,
            RoutedEventArgs e)
        {
            App.CurrentApp.MainWindow.ReturnToLibrary();
        }

        private async void SaveClick(
            object sender,
            RoutedEventArgs e)
        {
            await SaveAsync();
        }

        private async void SaveAcceleratorInvoked(
            KeyboardAccelerator sender,
            KeyboardAcceleratorInvokedEventArgs args)
        {
            args.Handled = true;
            await SaveAsync();
        }

        private async System.Threading.Tasks.Task SaveAsync()
        {
            SceneDefinition scene;
            string errorMessage;
            if (!_viewModel.TryCreateForSave(
                out scene,
                out errorMessage))
            {
                ShowEditorError("无法保存场景", errorMessage);
                return;
            }

            try
            {
                _services.Library.SaveScene(
                    scene,
                    _viewModel.IsNew);
            }
            catch (Exception exception)
            {
                ShowEditorError("无法保存场景", exception.Message);
                return;
            }

            string engineError;
            _services.EnsureBackgroundEngine(out engineError);
            if (!String.IsNullOrWhiteSpace(engineError))
            {
                await DialogHelper.ShowErrorAsync(
                    XamlRoot,
                    "场景已保存，但后台引擎未启动",
                    engineError);
            }

            App.CurrentApp.MainWindow.ReturnToLibrary();
        }

        private void ShowEditorError(string title, string message)
        {
            EditorInfoBar.Title = title;
            EditorInfoBar.Message = message ?? String.Empty;
            EditorInfoBar.IsOpen = true;
        }
    }
}
