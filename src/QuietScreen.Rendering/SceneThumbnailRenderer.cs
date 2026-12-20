using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace QuietScreen
{
    internal static class SceneThumbnailRenderer
    {
        private const double LayoutWidth = 1280.0;
        private const double LayoutHeight = 720.0;

        internal static BitmapSource Render(
            SceneDefinition scene,
            int width,
            int height,
            DateTime? fixedTime)
        {
            if (scene == null || width <= 0 || height <= 0)
            {
                return null;
            }

            try
            {
                FrameworkElement view = SceneViewFactory.Create(scene, null);
                FlipClockView flip = view as FlipClockView;
                if (flip != null)
                {
                    flip.SetFixedTime(fixedTime ?? DateTime.Now);
                }

                view.Width = LayoutWidth;
                view.Height = LayoutHeight;
                view.Measure(new Size(LayoutWidth, LayoutHeight));
                view.Arrange(new Rect(
                    0,
                    0,
                    LayoutWidth,
                    LayoutHeight));
                view.UpdateLayout();
                SceneViewFactory.Update(view, scene);
                view.Measure(new Size(LayoutWidth, LayoutHeight));
                view.Arrange(new Rect(
                    0,
                    0,
                    LayoutWidth,
                    LayoutHeight));
                view.UpdateLayout();

                RenderTargetBitmap fullSize = new RenderTargetBitmap(
                    (int)LayoutWidth,
                    (int)LayoutHeight,
                    96,
                    96,
                    PixelFormats.Pbgra32);
                fullSize.Render(view);
                fullSize.Freeze();

                if (width == (int)LayoutWidth &&
                    height == (int)LayoutHeight)
                {
                    return fullSize;
                }

                TransformedBitmap scaled = new TransformedBitmap(
                    fullSize,
                    new ScaleTransform(
                        (double)width / LayoutWidth,
                        (double)height / LayoutHeight));
                scaled.Freeze();
                return scaled;
            }
            catch
            {
                return null;
            }
        }
    }
}
