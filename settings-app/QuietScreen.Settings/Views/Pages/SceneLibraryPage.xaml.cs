using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using QuietScreen;
using QuietScreenSettings.Services;
using QuietScreenSettings.ViewModels;

namespace QuietScreenSettings.Views.Pages
{
    public sealed partial class SceneLibraryPage : Page
    {
        private readonly ObservableCollection<SceneCardItem> _items =
            new ObservableCollection<SceneCardItem>();
        private AppServices _services;
        private CancellationTokenSource _thumbnailCancellation;
        private DispatcherQueueTimer _clockTimer;

        public SceneLibraryPage()
        {
            InitializeComponent();
            SceneList.ItemsSource = _items;
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            _services = App.CurrentApp.Services;
            _services.Library.Changed += LibraryChanged;

            _clockTimer =
                DispatcherQueue.GetForCurrentThread().CreateTimer();
            _clockTimer.Interval = TimeSpan.FromSeconds(30);
            _clockTimer.Tick += ClockTimerTick;
            _clockTimer.Start();

            Refresh();
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            if (_services != null)
            {
                _services.Library.Changed -= LibraryChanged;
            }

            if (_clockTimer != null)
            {
                _clockTimer.Stop();
                _clockTimer.Tick -= ClockTimerTick;
                _clockTimer = null;
            }

            CancelThumbnails();
            base.OnNavigatedFrom(e);
        }

        private void LibraryChanged(object sender, EventArgs e)
        {
            Refresh();
        }

        private void Refresh()
        {
            CancelThumbnails();
            SceneDefinition active = _services.Library.GetActiveScene();
            string activeId = active == null ? String.Empty : active.Id;
            List<SceneDefinition> scenes = _services.Library
                .GetScenesSnapshot()
                .OrderByDescending(scene => String.Equals(
                    scene.Id,
                    activeId,
                    StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(scene =>
                    SceneText.ParseTimestamp(scene.UpdatedAt))
                .ThenByDescending(scene =>
                    SceneText.ParseTimestamp(scene.CreatedAt))
                .ThenBy(scene => scene.Name, StringComparer.CurrentCulture)
                .ToList();

            Dictionary<string, string> labels = CreateUniqueLabels(scenes);
            _items.Clear();
            foreach (SceneDefinition scene in scenes)
            {
                _items.Add(new SceneCardItem(
                    scene,
                    String.Equals(
                        scene.Id,
                        activeId,
                        StringComparison.OrdinalIgnoreCase),
                    labels[scene.Id]));
            }

            int unknown = scenes.Count(
                scene => !SceneLibrary.IsKnownType(scene.Type));
            string countText = scenes.Count + " 个场景";
            if (unknown > 0)
            {
                countText += " · " + unknown + " 个未知";
            }
            SceneCountText.Text = countText;

            _thumbnailCancellation = new CancellationTokenSource();
            LoadThumbnailsAsync(_thumbnailCancellation.Token);
        }

        private async void LoadThumbnailsAsync(
            CancellationToken cancellationToken)
        {
            try
            {
                SceneCardItem[] items = _items.ToArray();
                await Task.WhenAll(items.Select(item =>
                    LoadThumbnailAsync(item, cancellationToken)));
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                if (!cancellationToken.IsCancellationRequested)
                {
                    AppDiagnostics.Write(
                        "生成场景缩略图失败。",
                        exception);
                    ShowError("无法生成场景缩略图", exception.Message);
                }
            }
        }

        private async Task LoadThumbnailAsync(
            SceneCardItem item,
            CancellationToken cancellationToken)
        {
            string error = await item.LoadThumbnailAsync(
                _services.Snapshots,
                cancellationToken);
            if (!String.IsNullOrWhiteSpace(error) &&
                !cancellationToken.IsCancellationRequested)
            {
                AppDiagnostics.Write(
                    "生成场景缩略图失败: " + error,
                    null);
                ShowError("无法生成场景缩略图", error);
            }
        }

        private void ClockTimerTick(
            DispatcherQueueTimer sender,
            object args)
        {
            bool needsReload = false;
            foreach (SceneCardItem item in _items)
            {
                if (item.RefreshClock())
                {
                    needsReload = true;
                }
            }

            if (needsReload)
            {
                CancelThumbnails();
                _thumbnailCancellation = new CancellationTokenSource();
                LoadThumbnailsAsync(_thumbnailCancellation.Token);
            }
        }

        private async void NewSceneClick(
            object sender,
            RoutedEventArgs e)
        {
            NewSceneRequest request =
                await DialogHelper.ShowNewSceneAsync(XamlRoot);
            if (request == null)
            {
                return;
            }

            SceneDefinition scene = SceneDefinition.Create(
                request.Type,
                request.Name);
            App.CurrentApp.MainWindow.OpenSceneEditor(scene, true);
        }

        private void SetActiveClick(
            object sender,
            RoutedEventArgs e)
        {
            SceneCardItem card = GetCard(sender);
            if (card == null || !card.CanActivate)
            {
                return;
            }

            try
            {
                _services.Library.SetActiveScene(card.Id);
            }
            catch (Exception exception)
            {
                ShowError("无法切换当前场景", exception.Message);
            }
        }

        private void EditSceneClick(
            object sender,
            RoutedEventArgs e)
        {
            SceneCardItem card = GetCard(sender);
            if (card == null || !card.IsKnown)
            {
                return;
            }

            SceneDefinition scene =
                _services.Library.GetSceneClone(card.Id);
            if (scene == null)
            {
                ShowError("无法编辑场景", "该场景已经不存在。");
                return;
            }

            App.CurrentApp.MainWindow.OpenSceneEditor(scene, false);
        }

        private void DuplicateSceneClick(
            object sender,
            RoutedEventArgs e)
        {
            SceneCardItem card = GetCard(sender);
            if (card == null || !card.IsKnown)
            {
                return;
            }

            try
            {
                _services.Library.DuplicateScene(card.Id);
            }
            catch (Exception exception)
            {
                ShowError("复制失败", exception.Message);
            }
        }

        private async void DeleteSceneClick(
            object sender,
            RoutedEventArgs e)
        {
            SceneCardItem card = GetCard(sender);
            if (card == null)
            {
                return;
            }

            bool confirmed = await DialogHelper.ConfirmDeleteAsync(
                XamlRoot,
                card.Name,
                card.IsUnknown);
            if (!confirmed)
            {
                return;
            }

            try
            {
                _services.Library.DeleteScene(card.Id);
            }
            catch (Exception exception)
            {
                ShowError("删除失败", exception.Message);
            }
        }

        private void ShowError(string title, string message)
        {
            PageInfoBar.Title = title;
            PageInfoBar.Message = message ?? String.Empty;
            PageInfoBar.IsOpen = true;
        }

        private void CancelThumbnails()
        {
            CancellationTokenSource old = _thumbnailCancellation;
            _thumbnailCancellation = null;
            if (old != null)
            {
                old.Cancel();
                old.Dispose();
            }
        }

        private static SceneCardItem GetCard(object sender)
        {
            FrameworkElement element = sender as FrameworkElement;
            return element == null
                ? null
                : element.DataContext as SceneCardItem;
        }

        private static Dictionary<string, string> CreateUniqueLabels(
            IReadOnlyList<SceneDefinition> scenes)
        {
            Dictionary<string, string> labels =
                new Dictionary<string, string>(
                    StringComparer.OrdinalIgnoreCase);
            HashSet<string> used = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);

            foreach (SceneDefinition scene in scenes)
            {
                string baseLabel = String.IsNullOrWhiteSpace(scene.Name)
                    ? SceneDisplayText.GetTypeLabel(scene)
                    : scene.Name.Trim();
                string label = baseLabel;
                int suffix = 2;
                while (!used.Add(label))
                {
                    label = baseLabel + " " + suffix;
                    suffix++;
                }

                labels[scene.Id] = label;
            }

            return labels;
        }
    }
}
