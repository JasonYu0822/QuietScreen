using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace QuietScreen
{
    internal sealed class MediaChangedEventArgs : EventArgs
    {
        internal MediaChangedEventArgs(MediaSnapshot media)
        {
            Media = media;
        }

        internal MediaSnapshot Media { get; private set; }
    }

    internal sealed class MediaSessionService : IDisposable
    {
        private readonly Dispatcher _dispatcher;
        private readonly DispatcherTimer _pollTimer;

        private GlobalSystemMediaTransportControlsSessionManager _manager;
        private MediaSnapshot _current;
        private bool _started;
        private bool _disposed;
        private bool _refreshing;
        private DateTime _nextManagerRetry = DateTime.MinValue;
        private string _lastError;
        private ImageSource _artwork;
        private string _artworkKey;
        private int _artworkRequestId;

        internal MediaSessionService(Dispatcher dispatcher)
        {
            _dispatcher = dispatcher ?? Dispatcher.CurrentDispatcher;
            _current = MediaSnapshot.Unavailable();

            _pollTimer = new DispatcherTimer(
                DispatcherPriority.Background,
                _dispatcher)
            {
                Interval = TimeSpan.FromMilliseconds(1200)
            };
            _pollTimer.Tick += PollTimerTick;
        }

        internal event EventHandler<MediaChangedEventArgs> MediaChanged;

        internal MediaSnapshot Current
        {
            get { return _current == null ? null : _current.Clone(); }
        }

        internal string LastError
        {
            get { return _lastError; }
        }

        internal void Start()
        {
            if (_started || _disposed)
            {
                return;
            }

            _started = true;
            _pollTimer.Start();
            BeginRefresh();
        }

        internal void RefreshNow()
        {
            if (!_started || _disposed)
            {
                return;
            }

            BeginRefresh();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _started = false;
            _pollTimer.Stop();
            _pollTimer.Tick -= PollTimerTick;
            _manager = null;
            _artwork = null;
            _artworkKey = null;
            _artworkRequestId++;
            MediaChanged = null;
        }

        private void BeginRefresh()
        {
            Task task = RefreshAsync();
            if (task.IsFaulted && task.Exception != null)
            {
                _lastError = task.Exception.GetBaseException().Message;
            }
        }

        private async void PollTimerTick(object sender, EventArgs e)
        {
            await RefreshAsync();
        }

        private async Task RefreshAsync()
        {
            if (_disposed || !_started || _refreshing)
            {
                return;
            }

            _refreshing = true;

            try
            {
                if (_manager == null)
                {
                    if (DateTime.UtcNow < _nextManagerRetry)
                    {
                        return;
                    }

                    try
                    {
                        _manager =
                            await GlobalSystemMediaTransportControlsSessionManager
                                .RequestAsync();
                        _lastError = null;
                    }
                    catch (Exception exception)
                    {
                        _lastError = exception.GetBaseException().Message;
                        _nextManagerRetry = DateTime.UtcNow.AddSeconds(5);
                        SetCurrent(MediaSnapshot.Unavailable());
                        return;
                    }
                }

                if (_disposed || _manager == null)
                {
                    return;
                }

                GlobalSystemMediaTransportControlsSession session;
                try
                {
                    session = _manager.GetCurrentSession();
                }
                catch (Exception exception)
                {
                    _lastError = exception.GetBaseException().Message;
                    SetCurrent(MediaSnapshot.Unavailable());
                    return;
                }

                if (session == null)
                {
                    ClearArtwork();
                    SetCurrent(MediaSnapshot.Unavailable());
                    return;
                }

                GlobalSystemMediaTransportControlsSessionMediaProperties
                    properties = null;
                try
                {
                    properties =
                        await session.TryGetMediaPropertiesAsync();
                    _lastError = null;
                }
                catch (Exception exception)
                {
                    _lastError = exception.GetBaseException().Message;
                }

                if (_disposed)
                {
                    return;
                }

                MediaSnapshot snapshot = BuildSnapshot(session, properties);
                string artworkKey = BuildArtworkKey(snapshot);
                bool shouldLoadArtwork = false;

                if (String.Equals(
                    _artworkKey,
                    artworkKey,
                    StringComparison.Ordinal))
                {
                    snapshot.Artwork = _artwork;
                }
                else
                {
                    _artwork = null;
                    _artworkKey = artworkKey;
                    _artworkRequestId++;

                    if (properties != null && properties.Thumbnail != null)
                    {
                        shouldLoadArtwork = true;
                    }
                }

                SetCurrent(snapshot);

                if (shouldLoadArtwork)
                {
                    ImageSource artwork = await LoadArtworkAsync(
                        properties.Thumbnail);

                    if (_disposed ||
                        !String.Equals(
                            artworkKey,
                            _artworkKey,
                            StringComparison.Ordinal))
                    {
                        return;
                    }

                    _artwork = artwork;
                    if (_current == null || !_current.Available)
                    {
                        return;
                    }

                    MediaSnapshot updated = _current.Clone();
                    updated.Artwork = _artwork;
                    SetCurrent(updated);
                }
            }
            catch (Exception exception)
            {
                if (!_disposed)
                {
                    _lastError = exception.GetBaseException().Message;
                    SetCurrent(MediaSnapshot.Unavailable());
                }
            }
            finally
            {
                _refreshing = false;
            }
        }

        private async Task<ImageSource> LoadArtworkAsync(
            IRandomAccessStreamReference reference)
        {
            if (reference == null)
            {
                return null;
            }

            try
            {
                using (IRandomAccessStreamWithContentType stream =
                    await reference.OpenReadAsync())
                {
                    uint requested = (uint)Math.Min(
                        stream.Size,
                        8L * 1024L * 1024L);
                    DataReader reader = new DataReader(stream);
                    try
                    {
                        uint loaded = 0;
                        while (loaded < requested)
                        {
                            uint read = await reader.LoadAsync(
                                requested - loaded);
                            if (read == 0)
                            {
                                break;
                            }

                            loaded += read;
                        }

                        if (loaded == 0)
                        {
                            return null;
                        }

                        byte[] bytes = new byte[(int)loaded];
                        reader.ReadBytes(bytes);

                        BitmapImage bitmap = new BitmapImage();
                        using (MemoryStream memory = new MemoryStream(bytes))
                        {
                            bitmap.BeginInit();
                            bitmap.CacheOption = BitmapCacheOption.OnLoad;
                            bitmap.DecodePixelWidth = 160;
                            bitmap.StreamSource = memory;
                            bitmap.EndInit();
                        }
                        bitmap.Freeze();
                        return bitmap;
                    }
                    finally
                    {
                        reader.Dispose();
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        private void ClearArtwork()
        {
            _artwork = null;
            _artworkKey = null;
            _artworkRequestId++;
        }

        private static string BuildArtworkKey(MediaSnapshot snapshot)
        {
            return (snapshot.SourceAppId ?? String.Empty) +
                "|" + (snapshot.Title ?? String.Empty) +
                "|" + (snapshot.Artist ?? String.Empty) +
                "|" + (snapshot.Album ?? String.Empty);
        }

        private static MediaSnapshot BuildSnapshot(
            GlobalSystemMediaTransportControlsSession session,
            GlobalSystemMediaTransportControlsSessionMediaProperties properties)
        {
            string sourceAppId = String.Empty;
            bool playing = false;

            try
            {
                sourceAppId = session.SourceAppUserModelId ?? String.Empty;
                playing = session.GetPlaybackInfo().PlaybackStatus ==
                    GlobalSystemMediaTransportControlsSessionPlaybackStatus
                        .Playing;
            }
            catch
            {
            }

            MediaSnapshot snapshot = new MediaSnapshot();
            snapshot.Available = true;
            snapshot.Title = properties == null
                ? String.Empty
                : properties.Title;
            snapshot.Artist = properties == null
                ? String.Empty
                : properties.Artist;
            snapshot.Album = properties == null
                ? String.Empty
                : properties.AlbumTitle;
            snapshot.SourceAppId = sourceAppId;
            snapshot.SourceName = FriendlySourceName(sourceAppId);
            snapshot.IsPlaying = playing;

            if (String.IsNullOrWhiteSpace(snapshot.Title))
            {
                snapshot.Title = snapshot.SourceName;
            }

            return snapshot;
        }

        private void SetCurrent(MediaSnapshot snapshot)
        {
            MediaSnapshot normalized = snapshot ??
                MediaSnapshot.Unavailable();

            if (_current != null && _current.SameContent(normalized))
            {
                _current = normalized;
                return;
            }

            _current = normalized;
            EventHandler<MediaChangedEventArgs> handler = MediaChanged;
            if (handler != null)
            {
                handler(this, new MediaChangedEventArgs(normalized.Clone()));
            }
        }

        private static string FriendlySourceName(string appId)
        {
            if (String.IsNullOrWhiteSpace(appId))
            {
                return String.Empty;
            }

            if (appId.IndexOf(
                "QQMusic",
                StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "QQ音乐";
            }

            if (appId.IndexOf(
                "Spotify",
                StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Spotify";
            }

            if (appId.IndexOf(
                "cloudmusic",
                StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "网易云音乐";
            }

            if (appId.IndexOf(
                    "ZuneMusic",
                    StringComparison.OrdinalIgnoreCase) >= 0 ||
                appId.IndexOf(
                    "MediaPlayer",
                    StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "媒体播放器";
            }

            string value = appId;
            int bang = value.IndexOf('!');
            if (bang >= 0)
            {
                value = value.Substring(0, bang);
            }

            int slash = value.LastIndexOf('\\');
            if (slash >= 0)
            {
                value = value.Substring(slash + 1);
            }

            int dot = value.LastIndexOf('.');
            if (dot > 0)
            {
                value = value.Substring(0, dot);
            }

            return value;
        }
    }
}
