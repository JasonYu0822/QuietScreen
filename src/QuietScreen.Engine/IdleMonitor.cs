using System;
using System.Windows;
using System.Windows.Threading;

namespace QuietScreen
{
    internal sealed class IdleMonitor : IDisposable
    {
        private readonly Application _application;
        private readonly MediaSessionService _media;
        private readonly DispatcherTimer _timer;
        private GlobalHotkeyService _hotkeys;

        private SceneLibrary _library;
        private ScreensaverController _activeController;
        private NamedMutexGuard _presentationGuard;
        private DateTime _nextReload = DateTime.MinValue;
        private bool _presenting;
        private bool _armed = true;
        private bool _disposed;
        private bool _reportedReloadError;

        internal IdleMonitor(
            Application application,
            MediaSessionService media)
        {
            _application = application;
            _media = media;

            _timer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1)
            };
            _timer.Tick += TimerTick;
        }

        internal void Start()
        {
            _hotkeys = new GlobalHotkeyService(
                delegate
                {
                    PresentNow(true);
                });

            ReloadLibrary();
            _nextReload = DateTime.UtcNow.AddSeconds(5);
            _timer.Start();
        }

        private void TimerTick(
            object sender,
            EventArgs e)
        {
            if (_disposed || _presenting)
            {
                return;
            }

            try
            {
                if (DateTime.UtcNow >= _nextReload)
                {
                    ReloadLibrary();
                    _nextReload = DateTime.UtcNow.AddSeconds(5);
                }

                if (_library == null ||
                    _library.Behavior == null ||
                    !_library.Behavior.IdleEnabled)
                {
                    return;
                }

                uint idleMilliseconds =
                    NativeMethods.GetIdleMilliseconds();

                if (idleMilliseconds < 5000)
                {
                    _armed = true;
                }

                if (!_armed)
                {
                    return;
                }

                if (ProcessMutex.IsPresent(MutexNames.Settings) ||
                    ProcessMutex.IsPresent(MutexNames.Presentation))
                {
                    return;
                }

                long threshold =
                    (long)_library.Behavior.IdleMinutes * 60000L;

                if (idleMilliseconds >= threshold)
                {
                    PresentNow(false);
                }
            }
            catch (Exception exception)
            {
                DiagnosticsLog.Write(
                    "空闲监听发生错误。",
                    exception);
            }
        }

        private void ReloadLibrary()
        {
            try
            {
                SceneLibraryLoadResult result = SceneLibraryStore.Load();
                if (result.Error != null)
                {
                    throw result.Error;
                }

                _library = result.Library;
                _reportedReloadError = false;
                UpdateHotkey();
            }
            catch (Exception exception)
            {
                if (!_reportedReloadError)
                {
                    _reportedReloadError = true;
                    DiagnosticsLog.Write(
                        "后台刷新场景库失败。",
                        exception);
                }
            }
        }

        private void UpdateHotkey()
        {
            if (_hotkeys == null)
            {
                return;
            }

            BehaviorSettings behavior = _library == null
                ? null
                : _library.Behavior;
            string shortcut = behavior == null
                ? String.Empty
                : ScreensaverInput.NormalizeShortcut(
                    behavior.OpenScreensaverShortcut);

            bool registered = _hotkeys.IsRegistered;
            string activeShortcut = registered
                ? _hotkeys.RegisteredShortcut
                : null;
            if (String.Equals(
                    shortcut,
                    activeShortcut,
                    StringComparison.OrdinalIgnoreCase) &&
                (registered || String.IsNullOrEmpty(shortcut)))
            {
                return;
            }

            try
            {
                _hotkeys.Update(shortcut);
            }
            catch (Exception exception)
            {
                DiagnosticsLog.Write(
                    "更新全局快捷键失败。",
                    exception);
            }
        }

        internal void PresentFromTray()
        {
            PresentNow(true);
        }

        private void PresentNow(bool manual)
        {
            NamedMutexGuard guard = null;
            ScreensaverController controller = null;

            try
            {
                if (_disposed || _presenting)
                {
                    return;
                }

                if (!manual &&
                    ProcessMutex.IsPresent(MutexNames.Settings))
                {
                    return;
                }

                guard = NamedMutexGuard.TryAcquire(
                    MutexNames.Presentation);

                if (!guard.Acquired)
                {
                    guard.Dispose();
                    return;
                }

                SceneLibraryLoadResult loadResult =
                    SceneLibraryStore.Load();
                if (loadResult.Error != null || loadResult.Library == null)
                {
                    guard.Dispose();
                    return;
                }

                SceneLibrary fresh = loadResult.Library;
                BehaviorSettings behavior = fresh.Behavior ??
                    BehaviorSettings.CreateDefault();
                if (!manual &&
                    (!behavior.IdleEnabled ||
                    ProcessMutex.IsPresent(MutexNames.Settings)))
                {
                    guard.Dispose();
                    return;
                }

                SceneDefinition scene = fresh.GetActiveScene();
                controller = new ScreensaverController(
                    _application,
                    scene,
                    _media,
                    behavior);

                controller.Finished += PresentationFinished;
                _presentationGuard = guard;
                _activeController = controller;
                _presenting = true;

                controller.Start();
            }
            catch (Exception exception)
            {
                _presenting = false;

                if (controller != null)
                {
                    try
                    {
                        controller.Dismiss();
                    }
                    catch
                    {
                    }
                }

                _activeController = null;
                _presentationGuard = null;

                if (guard != null)
                {
                    guard.Dispose();
                }

                DiagnosticsLog.Write(
                    "启动全屏展示失败。",
                    exception);
            }
        }

        private void PresentationFinished(
            object sender,
            EventArgs e)
        {
            _presenting = false;
            _activeController = null;
            _armed = false;

            NamedMutexGuard guard = _presentationGuard;
            _presentationGuard = null;
            if (guard != null)
            {
                guard.Dispose();
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _timer.Stop();
            _timer.Tick -= TimerTick;

            GlobalHotkeyService hotkeys = _hotkeys;
            _hotkeys = null;
            if (hotkeys != null)
            {
                hotkeys.Dispose();
            }

            ScreensaverController controller = _activeController;
            _activeController = null;
            if (controller != null)
            {
                try
                {
                    controller.Dismiss();
                }
                catch
                {
                }
            }

            NamedMutexGuard guard = _presentationGuard;
            _presentationGuard = null;
            if (guard != null)
            {
                guard.Dispose();
            }
        }
    }
}
