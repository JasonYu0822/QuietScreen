using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace QuietScreen.Rendering.Tests;

public sealed class RenderingSmokeTests
{
    [Fact]
    public void Factory_CreatesTheSharedViewTypes()
    {
        StaTestRunner.Run(() =>
        {
            SceneDefinition flip = SceneDefinition.CreateDefaultFlipClock();
            SceneDefinition text = SceneDefinition.CreateDefaultText();

            FrameworkElement flipView = SceneViewFactory.Create(flip, null);
            FrameworkElement textView = SceneViewFactory.Create(text, null);

            Assert.IsType<FlipClockView>(flipView);
            Assert.IsType<TextSceneView>(textView);
        });
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(800, 450)]
    [InlineData(480, 800)]
    public void FlipClock_RendersAtSupportedSizes(int width, int height)
    {
        RenderedImage rendered = StaTestRunner.Run(() =>
        {
            SceneDefinition scene = SceneDefinition.CreateDefaultFlipClock();
            FrameworkElement view = SceneViewFactory.Create(scene, null);
            FlipClockView flip = Assert.IsType<FlipClockView>(view);
            flip.SetFixedTime(new DateTime(2026, 11, 24, 19, 26, 0));
            flip.SetExternalMedia(CreateSampleMedia());
            return Render(view, width, height);
        });

        Assert.Equal(width, rendered.Width);
        Assert.Equal(height, rendered.Height);
        Assert.True(rendered.BrightPixelCount > 50);
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(800, 450)]
    [InlineData(480, 800)]
    [InlineData(1280, 320)]
    public void TextScene_RendersAtWideCompactAndNarrowSizes(
        int width,
        int height)
    {
        RenderedImage rendered = StaTestRunner.Run(() =>
        {
            SceneDefinition scene = SceneDefinition.CreateDefaultText();
            FrameworkElement view = SceneViewFactory.Create(scene, null);
            return Render(view, width, height);
        });

        Assert.Equal(width, rendered.Width);
        Assert.Equal(height, rendered.Height);
        Assert.True(rendered.BrightPixelCount > 50);
    }

    [Fact]
    public void Update_ChangesTheRenderedTextContent()
    {
        (RenderedImage Before, RenderedImage After) images =
            StaTestRunner.Run(() =>
            {
                SceneDefinition scene = SceneDefinition.CreateDefaultText();
                FrameworkElement view = SceneViewFactory.Create(scene, null);
                RenderedImage before = Render(view, 800, 450);

                scene.Text = new TextScene
                {
                    Emoji = "☕",
                    Title = "换了标题",
                    Description = "渲染视图已更新",
                    EmojiScale = 1.2,
                    TitleScale = 1.1,
                    DescriptionScale = 0.9
                };
                SceneViewFactory.Update(view, scene);
                RenderedImage after = Render(view, 800, 450);
                return (before, after);
            });

        Assert.NotEqual(images.Before.PixelHash, images.After.PixelHash);
    }

    [Fact]
    public void Update_ChangesFlipClockOptions()
    {
        RenderedImage[] images = StaTestRunner.Run(() =>
        {
            SceneDefinition scene = SceneDefinition.CreateDefaultFlipClock();
            FrameworkElement view = SceneViewFactory.Create(scene, null);
            FlipClockView flip = Assert.IsType<FlipClockView>(view);
            flip.SetFixedTime(new DateTime(2026, 11, 24, 23, 30, 0));
            RenderedImage before = Render(view, 640, 360);

            scene.FlipClock = FlipClockScene.CreateDefault();
            scene.FlipClock.DimAtNight = true;
            SceneViewFactory.Update(view, scene);
            RenderedImage after = Render(view, 640, 360);
            return new[] { before, after };
        });

        Assert.NotEqual(images[0].PixelHash, images[1].PixelHash);
    }

    [Fact]
    public void Factory_RejectsUnknownSceneTypes()
    {
        StaTestRunner.Run(() =>
        {
            SceneDefinition scene = SceneDefinition.CreateDefaultText();
            scene.Type = "futureScene";

            Assert.Throws<InvalidOperationException>(
                () => SceneViewFactory.Create(scene, null));
        });
    }

    [Fact]
    public void ThumbnailRenderer_UsesSharedViewsAtExpectedSize()
    {
        BitmapSource[] images = StaTestRunner.Run(() =>
        {
            SceneDefinition flip = SceneDefinition.CreateDefaultFlipClock();
            SceneDefinition text = SceneDefinition.CreateDefaultText();
            DateTime now = new DateTime(2026, 11, 25, 9, 30, 0);
            return new[]
            {
                SceneThumbnailRenderer.Render(flip, 320, 180, now),
                SceneThumbnailRenderer.Render(text, 320, 180, now)
            };
        });

        foreach (BitmapSource image in images)
        {
            Assert.NotNull(image);
            Assert.Equal(320, image.PixelWidth);
            Assert.Equal(180, image.PixelHeight);
            Assert.True(CountBrightPixels(image) > 20);
        }
    }

    [Fact]
    public void ThumbnailRenderer_ReflectsTextSceneContent()
    {
        BitmapSource[] images = StaTestRunner.Run(() =>
        {
            SceneDefinition first = SceneDefinition.CreateDefaultText();
            first.Text = new TextScene
            {
                Emoji = "☕",
                Title = "稍后回来",
                Description = "第一张预览",
                EmojiScale = 1,
                TitleScale = 1,
                DescriptionScale = 1
            };

            SceneDefinition second = SceneDefinition.CreateDefaultText();
            second.Text = new TextScene
            {
                Emoji = "🌙",
                Title = "已经离开",
                Description = "第二张预览",
                EmojiScale = 1,
                TitleScale = 1,
                DescriptionScale = 1
            };

            DateTime now = new DateTime(2026, 11, 25, 9, 30, 0);
            return new[]
            {
                SceneThumbnailRenderer.Render(first, 320, 180, now),
                SceneThumbnailRenderer.Render(second, 320, 180, now)
            };
        });

        Assert.NotEqual(
            GetPixelHash(images[0]),
            GetPixelHash(images[1]));
    }

    private static string GetPixelHash(BitmapSource image)
    {
        int stride = image.PixelWidth * 4;
        byte[] pixels = new byte[stride * image.PixelHeight];
        image.CopyPixels(pixels, stride, 0);
        return Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(pixels));
    }

    private static int CountBrightPixels(BitmapSource image)
    {
        int stride = image.PixelWidth * 4;
        byte[] pixels = new byte[stride * image.PixelHeight];
        image.CopyPixels(pixels, stride, 0);
        int bright = 0;
        for (int index = 0; index + 3 < pixels.Length; index += 4)
        {
            int luminance = pixels[index] +
                pixels[index + 1] +
                pixels[index + 2];
            if (luminance > 90)
            {
                bright++;
            }
        }

        return bright;
    }

    private static MediaSnapshot CreateSampleMedia()
    {
        MediaSnapshot media = new();
        media.Available = true;
        media.Title = "Halcyon Drift";
        media.Artist = "Night Runner";
        media.Album = "Low Light";
        media.SourceAppId = "Spotify.exe";
        media.SourceName = "Spotify";
        media.IsPlaying = true;
        return media;
    }

    private static RenderedImage Render(
        FrameworkElement view,
        int width,
        int height)
    {
        view.Width = width;
        view.Height = height;
        view.Measure(new Size(width, height));
        view.Arrange(new Rect(0, 0, width, height));
        view.UpdateLayout();

        RenderTargetBitmap bitmap = new(
            width,
            height,
            96,
            96,
            PixelFormats.Pbgra32);
        bitmap.Render(view);

        int stride = width * 4;
        byte[] pixels = new byte[stride * height];
        bitmap.CopyPixels(pixels, stride, 0);

        int bright = 0;
        for (int index = 0; index + 3 < pixels.Length; index += 4)
        {
            int luminance = pixels[index] +
                pixels[index + 1] +
                pixels[index + 2];
            if (luminance > 90)
            {
                bright++;
            }
        }

        return new RenderedImage(
            width,
            height,
            bright,
            Convert.ToHexString(
                System.Security.Cryptography.SHA256.HashData(pixels)));
    }

    private sealed record RenderedImage(
        int Width,
        int Height,
        int BrightPixelCount,
        string PixelHash);
}
