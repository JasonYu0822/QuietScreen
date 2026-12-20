using System;
using QuietScreen;

namespace QuietScreenSettings.Services
{
    internal sealed class AppServices
    {
        internal AppServices(SceneLibraryLoadResult loadResult)
        {
            if (loadResult == null)
            {
                throw new ArgumentNullException("loadResult");
            }

            Library = new SceneLibraryService(
                loadResult.Library,
                loadResult.Path);
            Engine = new EngineRuntimeService();
            Snapshots = new PreviewSnapshotService(
                Engine,
                Library);
            Theme = new ThemeService();
            Power = new SystemPowerService();
            UiState = new UiStateService();
        }

        internal SceneLibraryService Library { get; private set; }

        internal EngineRuntimeService Engine { get; private set; }

        internal PreviewSnapshotService Snapshots { get; private set; }

        internal ThemeService Theme { get; private set; }

        internal SystemPowerService Power { get; private set; }

        internal UiStateService UiState { get; private set; }

        internal bool EnsureBackgroundEngine(out string errorMessage)
        {
            errorMessage = null;
            if (Engine.IsEngineRunning())
            {
                return true;
            }

            try
            {
                Engine.LaunchBackground();
                return true;
            }
            catch (Exception exception)
            {
                errorMessage = exception.Message;
                AppDiagnostics.Write(
                    "启动后台引擎失败。",
                    exception);
                return false;
            }
        }
    }
}
