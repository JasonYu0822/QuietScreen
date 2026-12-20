using System;
using QuietScreen;

namespace QuietScreenSettings.ViewModels
{
    public sealed class SceneEditorContext
    {
        internal SceneEditorContext(SceneDefinition scene, bool isNew)
        {
            Scene = scene ?? throw new ArgumentNullException("scene");
            IsNew = isNew;
        }

        public SceneDefinition Scene { get; private set; }

        public bool IsNew { get; private set; }
    }
}
