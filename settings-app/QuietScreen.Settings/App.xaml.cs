using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using QuietScreen;
using QuietScreenSettings.Services;

namespace QuietScreenSettings
{
    public partial class App : Application
    {
        private const string ActivateEventName =
            @"Local\QuietScreen.Settings.Activate";

        private readonly object _lifecycleSync = new object();
        private Mutex _settingsMutex;
        private bool _ownsSettingsMutex;
        private EventWaitHandle _activateEvent;
        private Thread _activationThread;
        private DispatcherQueue _dispatcherQueue;
        private volatile bool _listenerStopping;
        private bool _shuttingDown;

        public App()
        {
            InitializeComponent();
            UnhandledException += AppUnhandledException;
            AppDomain.CurrentDomain.UnhandledException +=
                CurrentDomainUnhandledException;
            TaskScheduler.UnobservedTaskException +=
                TaskSchedulerUnobservedTaskException;
        }

        internal static App CurrentApp
        {
            get { return (App)Application.Current; }
        }

        internal AppServices Services { get; private set; }

        internal MainWindow MainWindow { get; private set; }

        protected override async void OnLaunched(
            LaunchActivatedEventArgs args)
        {
            AppDiagnostics.Write("设置端启动。", null);

            if (!TryAcquireSettingsMutex())
            {
                SignalExistingInstance();
                Exit();
                return;
            }

            _dispatcherQueue = DispatcherQueue.GetForCurrentThread();
            TryCreateActivationEvent();

            SceneLibraryLoadResult loadResult =
                SceneLibraryStore.Load();
            if (loadResult.Error != null)
            {
                AppDiagnostics.Write(
                    "读取场景库失败。",
                    loadResult.Error);
                string backupText =
                    String.IsNullOrWhiteSpace(loadResult.BackupPath)
                        ? String.Empty
                        : "\n\n原文件已备份为:\n" +
                            loadResult.BackupPath;
                await ShowStartupErrorAsync(
                    "无法读取场景库",
                    "设置端不会覆盖原文件。" +
                    backupText +
                    "\n\n" + loadResult.Error.Message);
                ShutdownApplication();
                return;
            }

            if (loadResult.Repaired)
            {
                AppDiagnostics.Write(
                    "场景库在内存中完成兼容性修复。",
                    null);
            }

            try
            {
                Services = new AppServices(loadResult);
                MainWindow = new MainWindow(Services);
                MainWindow.Closed += MainWindowClosed;
                MainWindow.Activate();
                StartActivationListener();

                string engineError;
                if (!Services.EnsureBackgroundEngine(out engineError))
                {
                    MainWindow.ShowEngineError(engineError);
                }
            }
            catch (Exception exception)
            {
                AppDiagnostics.Write(
                    "设置端启动失败。",
                    exception);
                await ShowStartupErrorAsync(
                    "设置端启动失败",
                    exception.GetBaseException().Message);
                ShutdownApplication();
            }
        }

        private void MainWindowClosed(
            object sender,
            WindowEventArgs args)
        {
            ShutdownApplication();
        }

        private void ShutdownApplication()
        {
            lock (_lifecycleSync)
            {
                if (_shuttingDown)
                {
                    return;
                }

                _shuttingDown = true;
            }

            StopActivationListener();
            ReleaseSettingsMutex();
            AppDiagnostics.Write("设置端退出。", null);
            Exit();
        }

        private bool TryAcquireSettingsMutex()
        {
            Mutex mutex = null;

            try
            {
                mutex = new Mutex(
                    false,
                    QuietScreenRuntime.SettingsMutexName);

                bool acquired;
                try
                {
                    acquired = mutex.WaitOne(0);
                }
                catch (AbandonedMutexException)
                {
                    acquired = true;
                }

                if (!acquired)
                {
                    mutex.Dispose();
                    return false;
                }

                _settingsMutex = mutex;
                _ownsSettingsMutex = true;
                return true;
            }
            catch (Exception exception)
            {
                AppDiagnostics.Write(
                    "创建设置端互斥体失败。",
                    exception);
                if (mutex != null)
                {
                    try
                    {
                        mutex.Dispose();
                    }
                    catch
                    {
                    }
                }

                return false;
            }
        }

        private void ReleaseSettingsMutex()
        {
            if (_settingsMutex == null)
            {
                return;
            }

            if (_ownsSettingsMutex)
            {
                try
                {
                    _settingsMutex.ReleaseMutex();
                }
                catch (ApplicationException)
                {
                }
                catch (ObjectDisposedException)
                {
                }
            }

            try
            {
                _settingsMutex.Dispose();
            }
            catch
            {
            }

            _settingsMutex = null;
            _ownsSettingsMutex = false;
        }

        private void TryCreateActivationEvent()
        {
            try
            {
                _activateEvent = new EventWaitHandle(
                    false,
                    EventResetMode.AutoReset,
                    ActivateEventName);
            }
            catch (Exception exception)
            {
                AppDiagnostics.Write(
                    "创建设置端激活事件失败。",
                    exception);
                _activateEvent = null;
            }
        }

        private void StartActivationListener()
        {
            if (_activateEvent == null || _dispatcherQueue == null)
            {
                return;
            }

            _listenerStopping = false;
            _activationThread = new Thread(ActivationListenerMain)
            {
                IsBackground = true,
                Name = "QuietScreen settings activation"
            };
            _activationThread.Start();
        }

        private void ActivationListenerMain()
        {
            while (!_listenerStopping)
            {
                try
                {
                    int signaled = WaitHandle.WaitAny(
                        new WaitHandle[] { _activateEvent },
                        250);
                    if (signaled == 0 && !_listenerStopping)
                    {
                        _dispatcherQueue.TryEnqueue(
                            delegate
                            {
                                if (!_listenerStopping &&
                                    MainWindow != null)
                                {
                                    MainWindow.BringToForeground();
                                }
                            });
                    }
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
                catch (Exception exception)
                {
                    AppDiagnostics.Write(
                        "设置端激活监听失败。",
                        exception);
                    return;
                }
            }
        }

        private void StopActivationListener()
        {
            _listenerStopping = true;
            EventWaitHandle activateEvent = _activateEvent;
            if (activateEvent != null)
            {
                try
                {
                    activateEvent.Set();
                }
                catch
                {
                }
            }

            Thread thread = _activationThread;
            _activationThread = null;
            if (thread != null && thread.IsAlive)
            {
                try
                {
                    thread.Join(500);
                }
                catch
                {
                }
            }

            if (activateEvent != null)
            {
                try
                {
                    activateEvent.Dispose();
                }
                catch
                {
                }
            }

            _activateEvent = null;
        }

        private static void SignalExistingInstance()
        {
            for (int attempt = 0; attempt < 20; attempt++)
            {
                EventWaitHandle existing;
                if (EventWaitHandle.TryOpenExisting(
                    ActivateEventName,
                    out existing))
                {
                    try
                    {
                        existing.Set();
                    }
                    finally
                    {
                        existing.Dispose();
                    }

                    return;
                }

                Thread.Sleep(50);
            }
        }

        private static async Task ShowStartupErrorAsync(
            string title,
            string message)
        {
            Window window = new Window
            {
                Title = "静屏设置"
            };
            Grid content = new Grid();
            window.Content = content;

            TaskCompletionSource<bool> loaded =
                new TaskCompletionSource<bool>();
            content.Loaded += delegate
            {
                loaded.TrySetResult(true);
            };
            window.Activate();
            await loaded.Task;

            ContentDialog dialog = new ContentDialog
            {
                XamlRoot = content.XamlRoot,
                Title = title,
                Content = new TextBlock
                {
                    Text = message,
                    TextWrapping = TextWrapping.Wrap
                },
                CloseButtonText = "关闭",
                DefaultButton = ContentDialogButton.Close
            };
            dialog.RequestedTheme = ElementTheme.Default;
            await dialog.ShowAsync();
            window.Close();
        }

        private static void AppUnhandledException(
            object sender,
            Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
        {
            AppDiagnostics.Write(
                "设置端发生未处理错误。",
                e.Exception);
            e.Handled = true;
        }

        private static void CurrentDomainUnhandledException(
            object sender,
            System.UnhandledExceptionEventArgs e)
        {
            AppDiagnostics.Write(
                "设置端发生致命错误。",
                e.ExceptionObject as Exception);
        }

        private static void TaskSchedulerUnobservedTaskException(
            object sender,
            UnobservedTaskExceptionEventArgs e)
        {
            AppDiagnostics.Write(
                "设置端发生未观察的任务错误。",
                e.Exception);
            e.SetObserved();
        }
    }
}
