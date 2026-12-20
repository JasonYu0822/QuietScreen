using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace QuietScreen
{
    internal enum LaunchMode
    {
        Interactive,
        Background,
        Preview,
        Render
    }

    internal sealed class LaunchOptions
    {
        internal LaunchMode Mode;
        internal string RenderPath;
        internal int RenderWidth = 1600;
        internal int RenderHeight = 900;
        internal string SceneId;
        internal DateTime? RenderTime;
        internal bool RenderSampleMedia;
        internal string ErrorMessage;

        internal static LaunchOptions Parse(string[] args)
        {
            LaunchOptions options = new LaunchOptions();
            options.Mode = LaunchMode.Interactive;

            for (int index = 0; index < args.Length; index++)
            {
                string argument = args[index] ?? String.Empty;
                string lowered = argument.ToLowerInvariant();

                if (lowered == "--background")
                {
                    options.Mode = LaunchMode.Background;
                    continue;
                }

                if (lowered == "--preview")
                {
                    options.Mode = LaunchMode.Preview;
                    continue;
                }

                if (lowered == "--render")
                {
                    options.Mode = LaunchMode.Render;

                    if (index + 1 >= args.Length)
                    {
                        options.ErrorMessage =
                            "渲染参数缺少输出路径。";
                        break;
                    }

                    options.RenderPath = args[++index];

                    if (index + 1 >= args.Length ||
                        !TryParseDimension(
                            args[++index],
                            out options.RenderWidth))
                    {
                        options.ErrorMessage =
                            "渲染参数缺少有效宽度。";
                        break;
                    }

                    if (index + 1 >= args.Length ||
                        !TryParseDimension(
                            args[++index],
                            out options.RenderHeight))
                    {
                        options.ErrorMessage =
                            "渲染参数缺少有效高度。";
                        break;
                    }

                    continue;
                }

                if (lowered == "--time" && index + 1 < args.Length)
                {
                    DateTime parsed;
                    if (DateTime.TryParseExact(
                        args[++index],
                        new string[] { "H:mm", "HH:mm" },
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out parsed))
                    {
                        options.RenderTime = DateTime.Today.Add(
                            parsed.TimeOfDay);
                    }
                    continue;
                }

                if (lowered == "--sample-media")
                {
                    options.RenderSampleMedia = true;
                    continue;
                }

                if (options.Mode == LaunchMode.Render &&
                    options.SceneId == null &&
                    !lowered.StartsWith("-", StringComparison.Ordinal))
                {
                    options.SceneId = argument;
                }
            }

            return options;
        }

        private static bool TryParseDimension(
            string value,
            out int result)
        {
            return Int32.TryParse(
                    value,
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out result) &&
                result > 0 &&
                result <= 16384;
        }
    }

    internal static class Program
    {
        [STAThread]
        internal static int Main(string[] args)
        {
            LaunchOptions options;

            try
            {
                options = LaunchOptions.Parse(args);
            }
            catch (Exception exception)
            {
                DiagnosticsLog.Write(
                    "解析启动参数失败。",
                    exception);
                return 2;
            }

            try
            {
                switch (options.Mode)
                {
                    case LaunchMode.Background:
                        return RunBackground();

                    case LaunchMode.Preview:
                        return RunPreview();

                    case LaunchMode.Render:
                        return RunRender(options);

                    default:
                        return RunInteractive();
                }
            }
            catch (Exception exception)
            {
                DiagnosticsLog.Write(
                    "静屏启动失败。",
                    exception);
                return 1;
            }
        }

        private static int RunInteractive()
        {
            using (NamedMutexGuard engine =
                NamedMutexGuard.TryAcquire(MutexNames.Engine))
            {
                if (!engine.Acquired)
                {
                    SettingsLauncher.Launch();
                    return 0;
                }

                if (!SettingsLauncher.Launch())
                {
                    return 1;
                }

                return RunEngine();
            }
        }

        private static int RunBackground()
        {
            using (NamedMutexGuard engine =
                NamedMutexGuard.TryAcquire(MutexNames.Engine))
            {
                if (!engine.Acquired)
                {
                    return 0;
                }

                return RunEngine();
            }
        }

        private static int RunEngine()
        {
            Application application = new Application();
            application.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            MediaSessionService media =
                new MediaSessionService(application.Dispatcher);
            IdleMonitor monitor = new IdleMonitor(
                application,
                media);
            TrayIconService tray = null;

            application.Exit += delegate
            {
                if (tray != null)
                {
                    tray.Dispose();
                    tray = null;
                }

                monitor.Dispose();
                media.Dispose();
                ResetCursor();
            };

            application.DispatcherUnhandledException += delegate(
                object sender,
                DispatcherUnhandledExceptionEventArgs e)
            {
                DiagnosticsLog.Write(
                    "后台引擎发生未处理错误。",
                    e.Exception);
                e.Handled = true;
                application.Shutdown(1);
            };

            media.Start();
            monitor.Start();
            tray = new TrayIconService(
                delegate
                {
                    monitor.PresentFromTray();
                },
                delegate
                {
                    SettingsLauncher.Launch();
                },
                delegate
                {
                    SettingsLauncher.CloseRunningSettings();
                    application.Shutdown(0);
                });
            tray.Show();
            return application.Run();
        }

        private static int RunPreview()
        {
            using (NamedMutexGuard presentation =
                NamedMutexGuard.TryAcquire(
                    MutexNames.Presentation))
            {
                if (!presentation.Acquired)
                {
                    return 0;
                }

                SceneLibrary library = LoadLibrary();
                SceneDefinition scene = library.GetActiveScene();

                Application application = new Application();
                application.ShutdownMode =
                    ShutdownMode.OnExplicitShutdown;

                MediaSessionService media =
                    new MediaSessionService(
                        application.Dispatcher);

                ScreensaverController controller = null;

                application.Exit += delegate
                {
                    media.Dispose();
                    ResetCursor();
                };

                application.DispatcherUnhandledException += delegate(
                    object sender,
                    DispatcherUnhandledExceptionEventArgs e)
                {
                    DiagnosticsLog.Write(
                        "立即全屏发生未处理错误。",
                        e.Exception);
                    e.Handled = true;
                    application.Shutdown(1);
                };

                application.Startup += delegate
                {
                    controller = new ScreensaverController(
                        application,
                        scene,
                        media,
                        library.Behavior);

                    controller.Finished += delegate
                    {
                        application.Shutdown(0);
                    };

                    media.Start();
                    controller.Start();
                };

                return application.Run();
            }
        }

        private static int RunRender(LaunchOptions options)
        {
            if (!String.IsNullOrEmpty(options.ErrorMessage))
            {
                DiagnosticsLog.Write(
                    options.ErrorMessage,
                    null);
                return 2;
            }

            SceneLibrary library = LoadLibrary();
            SceneDefinition scene;

            if (!String.IsNullOrEmpty(options.SceneId))
            {
                scene = library.FindScene(options.SceneId);
                if (scene == null ||
                    !SceneLibrary.IsKnownType(scene.Type))
                {
                    DiagnosticsLog.Write(
                        "找不到可渲染的指定场景。",
                        null);
                    return 2;
                }
            }
            else
            {
                scene = library.GetActiveScene();
            }

            Application application = new Application();
            application.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            FrameworkElement view = SceneViewFactory.Create(
                scene,
                null);

            FlipClockView flip = view as FlipClockView;
            if (flip != null)
            {
                if (options.RenderTime.HasValue)
                {
                    flip.SetFixedTime(options.RenderTime);
                }

                if (options.RenderSampleMedia)
                {
                    flip.SetExternalMedia(CreateSampleMedia());
                }
            }

            view.Width = options.RenderWidth;
            view.Height = options.RenderHeight;
            view.Measure(new Size(
                options.RenderWidth,
                options.RenderHeight));
            view.Arrange(new Rect(
                0,
                0,
                options.RenderWidth,
                options.RenderHeight));
            view.UpdateLayout();

            RenderTargetBitmap bitmap = new RenderTargetBitmap(
                options.RenderWidth,
                options.RenderHeight,
                96,
                96,
                PixelFormats.Pbgra32);
            bitmap.Render(view);

            PngBitmapEncoder encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));

            string path = Path.GetFullPath(options.RenderPath);
            string directory = Path.GetDirectoryName(path);
            if (!String.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            using (FileStream stream = new FileStream(
                path,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None))
            {
                encoder.Save(stream);
            }

            application.Shutdown();
            return 0;
        }

        private static MediaSnapshot CreateSampleMedia()
        {
            MediaSnapshot media = new MediaSnapshot();
            media.Available = true;
            media.Title = "Halcyon Drift";
            media.Artist = "Mira Vale";
            media.Album = "Low Light";
            media.SourceAppId = "Spotify.exe";
            media.SourceName = "Spotify";
            media.IsPlaying = true;
            return media;
        }

        private static SceneLibrary LoadLibrary()
        {
            SceneLibraryLoadResult result = SceneLibraryStore.Load();
            if (result.Error != null)
            {
                DiagnosticsLog.Write(
                    "读取场景库失败，使用默认场景。",
                    result.Error);
            }

            return result.Library ?? SceneLibrary.CreateDefault();
        }

        private static void ResetCursor()
        {
            Mouse.OverrideCursor = null;
            Mouse.UpdateCursor();
        }
    }
}
