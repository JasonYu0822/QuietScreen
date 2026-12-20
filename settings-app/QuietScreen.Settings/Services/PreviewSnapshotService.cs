using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Xaml.Media.Imaging;
using QuietScreen;
using Windows.Storage.Streams;

namespace QuietScreenSettings.Services
{
    internal sealed class PreviewSnapshotService
    {
        internal const int MaxConcurrentRenders = 8;

        private const int ThumbnailRenderWidth = 1280;
        private const int ThumbnailRenderHeight = 720;
        private const int ThumbnailDecodeWidth = 320;

        private readonly EngineRuntimeService _engine;
        private readonly SceneLibraryService _library;
        private readonly SemaphoreSlim _renderGate =
            new SemaphoreSlim(
                MaxConcurrentRenders,
                MaxConcurrentRenders);
        private readonly string _cacheDirectory;

        internal PreviewSnapshotService(
            EngineRuntimeService engine,
            SceneLibraryService library)
        {
            _engine = engine ?? throw new ArgumentNullException("engine");
            _library = library ?? throw new ArgumentNullException("library");
            _cacheDirectory = Path.Combine(
                Path.GetTempPath(),
                "QuietScreen",
                "Preview");
            Directory.CreateDirectory(_cacheDirectory);
        }

        internal async Task<BitmapImage> RenderSceneAsync(
            SceneDefinition scene,
            int width,
            int height,
            CancellationToken cancellationToken)
        {
            if (scene == null || !SceneLibrary.IsKnownType(scene.Type))
            {
                throw new InvalidOperationException(
                    "该场景类型不能生成预览。");
            }

            return await RenderAsync(
                scene,
                width,
                height,
                _library.LibraryPath,
                0,
                cancellationToken);
        }

        internal async Task<BitmapImage> RenderThumbnailAsync(
            SceneDefinition scene,
            CancellationToken cancellationToken)
        {
            if (scene == null || !SceneLibrary.IsKnownType(scene.Type))
            {
                throw new InvalidOperationException(
                    "该场景类型不能生成预览。");
            }

            return await RenderAsync(
                scene,
                ThumbnailRenderWidth,
                ThumbnailRenderHeight,
                _library.LibraryPath,
                ThumbnailDecodeWidth,
                cancellationToken);
        }

        internal async Task<BitmapImage> RenderDraftAsync(
            SceneDefinition scene,
            int width,
            int height,
            CancellationToken cancellationToken)
        {
            if (scene == null || !SceneLibrary.IsKnownType(scene.Type))
            {
                throw new InvalidOperationException(
                    "该场景类型不能生成预览。");
            }

            string draftPath = NewTempPath(".json");
            try
            {
                SceneLibrary draftLibrary = new SceneLibrary();
                draftLibrary.ActiveSceneId = scene.Id;
                draftLibrary.Scenes = new List<SceneDefinition>
                {
                    scene.Clone()
                };
                draftLibrary.Behavior = BehaviorSettings.CreateDefault();
                SceneLibraryStore.Save(draftPath, draftLibrary);

                return await RenderAsync(
                    scene,
                    width,
                    height,
                    draftPath,
                    0,
                    cancellationToken);
            }
            finally
            {
                TryDelete(draftPath);
            }
        }

        private async Task<BitmapImage> RenderAsync(
            SceneDefinition scene,
            int width,
            int height,
            string libraryPath,
            int decodeWidth,
            CancellationToken cancellationToken)
        {
            if (width <= 0 || height <= 0)
            {
                throw new ArgumentOutOfRangeException("width");
            }

            string pngPath = NewTempPath(".png");
            try
            {
                await _renderGate.WaitAsync(cancellationToken);
                try
                {
                    await RunRenderAsync(
                        scene,
                        width,
                        height,
                        libraryPath,
                        pngPath,
                        cancellationToken);
                }
                finally
                {
                    _renderGate.Release();
                }

                return await LoadBitmapAsync(
                    pngPath,
                    decodeWidth,
                    cancellationToken);
            }
            finally
            {
                TryDelete(pngPath);
            }
        }

        private async Task RunRenderAsync(
            SceneDefinition scene,
            int width,
            int height,
            string libraryPath,
            string pngPath,
            CancellationToken cancellationToken)
        {
            string enginePath = _engine.RequireEnginePath();
            string directory = Path.GetDirectoryName(enginePath);
            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = enginePath,
                WorkingDirectory = String.IsNullOrWhiteSpace(directory)
                    ? AppContext.BaseDirectory
                    : directory,
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            startInfo.ArgumentList.Add("--render");
            startInfo.ArgumentList.Add(pngPath);
            startInfo.ArgumentList.Add(width.ToString(
                CultureInfo.InvariantCulture));
            startInfo.ArgumentList.Add(height.ToString(
                CultureInfo.InvariantCulture));
            startInfo.ArgumentList.Add(scene.Id);
            startInfo.Environment[
                QuietScreenRuntime.LibraryPathEnvironmentVariable] =
                libraryPath;

            using (Process process = Process.Start(startInfo))
            {
                if (process == null)
                {
                    throw new InvalidOperationException(
                        "无法启动场景预览渲染进程。");
                }

                using (CancellationTokenSource timeout =
                    CancellationTokenSource.CreateLinkedTokenSource(
                        cancellationToken))
                {
                    timeout.CancelAfter(TimeSpan.FromSeconds(30));
                    try
                    {
                        await process.WaitForExitAsync(timeout.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        TryKill(process);
                        if (cancellationToken.IsCancellationRequested)
                        {
                            throw;
                        }

                        throw new TimeoutException(
                            "场景预览生成超时。");
                    }

                    if (process.ExitCode != 0)
                    {
                        throw new InvalidOperationException(
                            "场景预览进程退出码为 " +
                            process.ExitCode.ToString(
                                CultureInfo.InvariantCulture) +
                            "。");
                    }
                }
            }

            if (!File.Exists(pngPath))
            {
                throw new InvalidOperationException(
                    "场景预览进程没有生成图片。");
            }
        }

        private static async Task<BitmapImage> LoadBitmapAsync(
            string path,
            int decodeWidth,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            byte[] bytes = await File.ReadAllBytesAsync(
                path,
                cancellationToken);
            using (InMemoryRandomAccessStream stream =
                new InMemoryRandomAccessStream())
            {
                using (DataWriter writer = new DataWriter(
                    stream.GetOutputStreamAt(0)))
                {
                    writer.WriteBytes(bytes);
                    await writer.StoreAsync();
                    await writer.FlushAsync();
                    writer.DetachStream();
                }

                stream.Seek(0);
                BitmapImage image = new BitmapImage();
                if (decodeWidth > 0)
                {
                    image.DecodePixelWidth = decodeWidth;
                }

                image.DecodePixelType = DecodePixelType.Physical;
                await image.SetSourceAsync(stream);
                return image;
            }
        }

        private string NewTempPath(string extension)
        {
            return Path.Combine(
                _cacheDirectory,
                Guid.NewGuid().ToString("N") + extension);
        }

        private static void TryKill(Process process)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill();
                }
            }
            catch
            {
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (!String.IsNullOrWhiteSpace(path) &&
                    File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
            }
        }
    }
}
