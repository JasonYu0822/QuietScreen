using System;
using System.Windows;

namespace QuietScreen
{
    internal static class SceneViewFactory
    {
        internal static FrameworkElement Create(
            SceneDefinition scene,
            MediaSessionService media)
        {
            if (scene == null)
            {
                throw new ArgumentNullException("scene");
            }

            if (String.Equals(
                scene.Type,
                SceneTypes.FlipClock,
                StringComparison.Ordinal))
            {
                FlipClockScene settings = scene.FlipClock ??
                    FlipClockScene.CreateDefault();
                return new FlipClockView(settings, media);
            }

            if (String.Equals(
                scene.Type,
                SceneTypes.Text,
                StringComparison.Ordinal))
            {
                TextScene text = scene.Text ??
                    TextScene.CreateDefault();
                return new TextSceneView(text);
            }

            throw new InvalidOperationException(
                "不支持的场景类型。");
        }

        internal static void Update(
            FrameworkElement view,
            SceneDefinition scene)
        {
            if (view == null)
            {
                throw new ArgumentNullException("view");
            }

            if (scene == null)
            {
                throw new ArgumentNullException("scene");
            }

            FlipClockView flip = view as FlipClockView;
            if (flip != null)
            {
                if (!String.Equals(
                    scene.Type,
                    SceneTypes.FlipClock,
                    StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        "渲染视图与场景类型不匹配。");
                }

                flip.ApplySettings(
                    scene.FlipClock ?? FlipClockScene.CreateDefault());
                return;
            }

            TextSceneView text = view as TextSceneView;
            if (text != null)
            {
                if (!String.Equals(
                    scene.Type,
                    SceneTypes.Text,
                    StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        "渲染视图与场景类型不匹配。");
                }

                text.ApplySettings(
                    scene.Text ?? TextScene.CreateDefault());
                return;
            }

            throw new InvalidOperationException(
                "不支持的渲染视图。");
        }
    }
}
