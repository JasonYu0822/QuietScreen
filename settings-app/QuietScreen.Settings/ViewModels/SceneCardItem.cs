using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using QuietScreen;
using QuietScreenSettings.Services;

namespace QuietScreenSettings.ViewModels
{
    public sealed class SceneCardItem : ObservableObject
    {
        private readonly string _automationLabel;
        private ImageSource _thumbnail;
        private bool _thumbnailLoading;
        private string _thumbnailMinute;

        internal SceneCardItem(
            SceneDefinition scene,
            bool isActive,
            string automationLabel)
        {
            Scene = scene ?? throw new ArgumentNullException("scene");
            IsActive = isActive;
            IsKnown = SceneLibrary.IsKnownType(Scene.Type);
            _automationLabel = String.IsNullOrWhiteSpace(automationLabel)
                ? Name
                : automationLabel;
        }

        public SceneDefinition Scene { get; private set; }

        public string Id
        {
            get { return Scene.Id; }
        }

        public string Name
        {
            get
            {
                return String.IsNullOrWhiteSpace(Scene.Name)
                    ? SceneDisplayText.GetTypeLabel(Scene)
                    : Scene.Name;
            }
        }

        public string TypeLabel
        {
            get { return SceneDisplayText.GetTypeLabel(Scene); }
        }

        public string UpdatedText
        {
            get { return SceneDisplayText.GetUpdatedText(Scene); }
        }

        public bool IsActive { get; private set; }

        public bool IsKnown { get; private set; }

        public bool IsUnknown
        {
            get { return !IsKnown; }
        }

        public bool IsFlipClock
        {
            get
            {
                return String.Equals(
                    Scene.Type,
                    SceneTypes.FlipClock,
                    StringComparison.Ordinal);
            }
        }

        public bool CanActivate
        {
            get { return IsKnown && !IsActive; }
        }

        public string AutomationLabel
        {
            get { return _automationLabel; }
        }

        public string AutomationName
        {
            get
            {
                return _automationLabel + "，" + TypeLabel +
                    (IsActive ? "，当前" : String.Empty);
            }
        }

        public ImageSource Thumbnail
        {
            get { return _thumbnail; }
            private set
            {
                if (Object.ReferenceEquals(_thumbnail, value))
                {
                    return;
                }

                _thumbnail = value;
                OnPropertyChanged();
                OnPropertyChanged("ThumbnailVisibility");
                OnPropertyChanged("PlaceholderVisibility");
            }
        }

        public bool ThumbnailLoading
        {
            get { return _thumbnailLoading; }
            private set
            {
                if (_thumbnailLoading == value)
                {
                    return;
                }

                _thumbnailLoading = value;
                OnPropertyChanged();
                OnPropertyChanged("LoadingVisibility");
                OnPropertyChanged("PlaceholderVisibility");
            }
        }

        public Visibility CurrentVisibility
        {
            get
            {
                return IsActive
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }

        public Visibility UnknownVisibility
        {
            get
            {
                return IsUnknown
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }

        public Visibility ActivateVisibility
        {
            get
            {
                return CanActivate
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }

        public Visibility ThumbnailVisibility
        {
            get
            {
                return _thumbnail == null
                    ? Visibility.Collapsed
                    : Visibility.Visible;
            }
        }

        public Visibility LoadingVisibility
        {
            get
            {
                return _thumbnailLoading
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }

        public Visibility PlaceholderVisibility
        {
            get
            {
                return _thumbnail == null && !_thumbnailLoading
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }

        internal async Task<string> LoadThumbnailAsync(
            PreviewSnapshotService snapshots,
            CancellationToken cancellationToken)
        {
            if (!IsKnown || snapshots == null)
            {
                return null;
            }

            string minute = IsFlipClock
                ? DateTime.Now.ToString("yyyyMMddHHmm")
                : String.Empty;
            if (_thumbnail != null &&
                String.Equals(
                    _thumbnailMinute,
                    minute,
                    StringComparison.Ordinal))
            {
                return null;
            }

            if (ThumbnailLoading)
            {
                return null;
            }

            ThumbnailLoading = true;
            try
            {
                ImageSource image =
                    await snapshots.RenderThumbnailAsync(
                        Scene,
                        cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                Thumbnail = image;
                _thumbnailMinute = minute;
                return null;
            }
            catch (OperationCanceledException)
            {
                return null;
            }
            catch (Exception exception)
            {
                return exception.Message;
            }
            finally
            {
                ThumbnailLoading = false;
            }
        }

        internal bool RefreshClock()
        {
            if (!IsFlipClock)
            {
                return false;
            }

            string minute = DateTime.Now.ToString("yyyyMMddHHmm");
            if (String.Equals(
                _thumbnailMinute,
                minute,
                StringComparison.Ordinal))
            {
                return false;
            }

            _thumbnail = null;
            _thumbnailMinute = null;
            OnPropertyChanged("Thumbnail");
            OnPropertyChanged("ThumbnailVisibility");
            OnPropertyChanged("PlaceholderVisibility");
            return true;
        }
    }
}
