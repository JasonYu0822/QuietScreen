using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace QuietScreen
{
    internal sealed class EmojiRaster
    {
        internal BitmapSource Image;
        internal double Width;
        internal double Height;
    }

    internal static class ColorEmojiRenderer
    {
        private const int WicBitmapCacheOnLoad = 2;
        private const int D2D1FactoryTypeSingleThreaded = 0;
        private const int D2D1AlphaModePremultiplied = 1;
        private const int D2D1RenderTargetTypeDefault = 0;
        private const int D2D1UsageNone = 0;
        private const int D2D1FeatureLevelDefault = 0;
        private const int DxgiFormatB8G8R8A8Unorm = 87;
        private const int D2D1DrawTextOptionsEnableColorFont = 4;
        private const int D2D1TextAntialiasModeGrayscale = 2;
        private const int DWriteTextAlignmentCenter = 2;
        private const int DWriteParagraphAlignmentCenter = 2;
        private const int DWriteWordWrappingNoWrap = 1;
        private const int DWriteFontWeightNormal = 400;
        private const int DWriteFontStyleNormal = 0;
        private const int DWriteFontStretchNormal = 5;

        private static readonly Guid DWriteFactoryId =
            new Guid("b859ee5a-d838-4b5b-a2e8-1adc7d93db48");
        private static readonly Guid D2D1FactoryId =
            new Guid("06152247-6f50-465a-9245-118bfd3b6007");
        private static readonly Guid WicImagingFactoryClassId =
            new Guid("cacaf262-9370-4615-a13b-9f5539da4c0a");
        private static readonly Guid WicImagingFactoryId =
            new Guid("ec5ec8a9-c395-4314-9c77-54d7a935ff70");
        private static readonly Guid WicPixelFormat32bppPBGRA =
            new Guid("6fddc324-4e03-4bfe-b185-3d77768dc910");

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate int ReleaseDelegate(IntPtr instance);

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate int CreateTextFormatDelegate(
            IntPtr instance,
            [MarshalAs(UnmanagedType.LPWStr)] string familyName,
            IntPtr fontCollection,
            int weight,
            int style,
            int stretch,
            float fontSize,
            [MarshalAs(UnmanagedType.LPWStr)] string localeName,
            out IntPtr textFormat);

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate int CreateTextLayoutDelegate(
            IntPtr instance,
            [MarshalAs(UnmanagedType.LPWStr)] string text,
            uint textLength,
            IntPtr textFormat,
            float maximumWidth,
            float maximumHeight,
            out IntPtr textLayout);

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate int SetTextIntDelegate(
            IntPtr instance,
            int value);

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate int CreateWicBitmapDelegate(
            IntPtr instance,
            uint width,
            uint height,
            ref Guid pixelFormat,
            int cacheOption,
            out IntPtr bitmap);

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate int CreateWicRenderTargetDelegate(
            IntPtr instance,
            IntPtr bitmap,
            ref RenderTargetProperties properties,
            out IntPtr renderTarget);

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate int CreateSolidColorBrushDelegate(
            IntPtr instance,
            ref ColorF color,
            IntPtr brushProperties,
            out IntPtr brush);

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate void ClearDelegate(
            IntPtr instance,
            ref ColorF color);

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate void BeginDrawDelegate(IntPtr instance);

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate int EndDrawDelegate(
            IntPtr instance,
            out ulong tag1,
            out ulong tag2);

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate void SetTextAntialiasModeDelegate(
            IntPtr instance,
            int mode);

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate void DrawTextLayoutDelegate(
            IntPtr instance,
            PointF origin,
            IntPtr textLayout,
            IntPtr brush,
            int options);

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate int CopyPixelsDelegate(
            IntPtr instance,
            IntPtr rectangle,
            uint stride,
            uint bufferSize,
            [Out] byte[] buffer);

        [StructLayout(LayoutKind.Sequential)]
        private struct ColorF
        {
            internal float R;
            internal float G;
            internal float B;
            internal float A;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PointF
        {
            internal float X;
            internal float Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RenderTargetProperties
        {
            internal int Type;
            internal int PixelFormat;
            internal int AlphaMode;
            internal float DpiX;
            internal float DpiY;
            internal int Usage;
            internal int MinimumFeatureLevel;
        }

        [DllImport(
            "dwrite.dll",
            CharSet = CharSet.Unicode,
            PreserveSig = true)]
        private static extern int DWriteCreateFactory(
            int factoryType,
            ref Guid interfaceId,
            out IntPtr factory);

        [DllImport("d2d1.dll", PreserveSig = true)]
        private static extern int D2D1CreateFactory(
            int factoryType,
            ref Guid interfaceId,
            IntPtr options,
            out IntPtr factory);

        [DllImport("ole32.dll")]
        private static extern int CoCreateInstance(
            ref Guid classId,
            IntPtr outer,
            int context,
            ref Guid interfaceId,
            out IntPtr instance);

        internal static EmojiRaster Render(
            string text,
            double fontSize,
            double dpiScale)
        {
            if (String.IsNullOrEmpty(text) || fontSize <= 0)
            {
                return null;
            }

            IntPtr writeFactory = IntPtr.Zero;
            IntPtr textFormat = IntPtr.Zero;
            IntPtr textLayout = IntPtr.Zero;
            IntPtr d2dFactory = IntPtr.Zero;
            IntPtr wicFactory = IntPtr.Zero;
            IntPtr wicBitmap = IntPtr.Zero;
            IntPtr renderTarget = IntPtr.Zero;
            IntPtr brush = IntPtr.Zero;

            try
            {
                double safeDpiScale = Math.Min(
                    Math.Max(dpiScale, 1.0),
                    3.0);
                double emojiFontSize = Math.Max(8, fontSize);
                int pixelSize = (int)Math.Ceiling(
                    emojiFontSize * safeDpiScale * 1.55);
                pixelSize = Math.Max(16, Math.Min(pixelSize, 512));

                Guid writeFactoryId = DWriteFactoryId;
                if (DWriteCreateFactory(
                    0,
                    ref writeFactoryId,
                    out writeFactory) != 0 ||
                    writeFactory == IntPtr.Zero)
                {
                    return null;
                }

                if (Call<CreateTextFormatDelegate>(
                    writeFactory,
                    15)(
                    writeFactory,
                    "Segoe UI Emoji",
                    IntPtr.Zero,
                    DWriteFontWeightNormal,
                    DWriteFontStyleNormal,
                    DWriteFontStretchNormal,
                    (float)(emojiFontSize * safeDpiScale),
                    "zh-cn",
                    out textFormat) != 0 ||
                    textFormat == IntPtr.Zero)
                {
                    return null;
                }

                if (Call<CreateTextLayoutDelegate>(
                    writeFactory,
                    18)(
                    writeFactory,
                    text,
                    (uint)text.Length,
                    textFormat,
                    pixelSize,
                    pixelSize,
                    out textLayout) != 0 ||
                    textLayout == IntPtr.Zero)
                {
                    return null;
                }

                Call<SetTextIntDelegate>(textLayout, 3)(
                    textLayout,
                    DWriteTextAlignmentCenter);
                Call<SetTextIntDelegate>(textLayout, 4)(
                    textLayout,
                    DWriteParagraphAlignmentCenter);
                Call<SetTextIntDelegate>(textLayout, 5)(
                    textLayout,
                    DWriteWordWrappingNoWrap);

                Guid d2dFactoryId = D2D1FactoryId;
                if (D2D1CreateFactory(
                    D2D1FactoryTypeSingleThreaded,
                    ref d2dFactoryId,
                    IntPtr.Zero,
                    out d2dFactory) != 0 ||
                    d2dFactory == IntPtr.Zero)
                {
                    return null;
                }

                Guid wicClassId = WicImagingFactoryClassId;
                Guid wicFactoryId = WicImagingFactoryId;
                if (CoCreateInstance(
                    ref wicClassId,
                    IntPtr.Zero,
                    1,
                    ref wicFactoryId,
                    out wicFactory) != 0 ||
                    wicFactory == IntPtr.Zero)
                {
                    return null;
                }

                Guid pixelFormat = WicPixelFormat32bppPBGRA;
                if (Call<CreateWicBitmapDelegate>(
                    wicFactory,
                    17)(
                    wicFactory,
                    (uint)pixelSize,
                    (uint)pixelSize,
                    ref pixelFormat,
                    WicBitmapCacheOnLoad,
                    out wicBitmap) != 0 ||
                    wicBitmap == IntPtr.Zero)
                {
                    return null;
                }

                RenderTargetProperties properties =
                    new RenderTargetProperties();
                properties.Type = D2D1RenderTargetTypeDefault;
                properties.PixelFormat = DxgiFormatB8G8R8A8Unorm;
                properties.AlphaMode = D2D1AlphaModePremultiplied;
                properties.DpiX = 96;
                properties.DpiY = 96;
                properties.Usage = D2D1UsageNone;
                properties.MinimumFeatureLevel =
                    D2D1FeatureLevelDefault;

                if (Call<CreateWicRenderTargetDelegate>(
                    d2dFactory,
                    13)(
                    d2dFactory,
                    wicBitmap,
                    ref properties,
                    out renderTarget) != 0 ||
                    renderTarget == IntPtr.Zero)
                {
                    return null;
                }

                ColorF transparent = new ColorF();
                ColorF white = new ColorF();
                white.R = 1;
                white.G = 1;
                white.B = 1;
                white.A = 1;
                PointF origin = new PointF();

                if (Call<CreateSolidColorBrushDelegate>(
                    renderTarget,
                    8)(
                    renderTarget,
                    ref white,
                    IntPtr.Zero,
                    out brush) != 0 ||
                    brush == IntPtr.Zero)
                {
                    return null;
                }

                Call<BeginDrawDelegate>(renderTarget, 48)(
                    renderTarget);
                Call<ClearDelegate>(renderTarget, 47)(
                    renderTarget,
                    ref transparent);
                Call<SetTextAntialiasModeDelegate>(
                    renderTarget,
                    34)(
                    renderTarget,
                    D2D1TextAntialiasModeGrayscale);
                Call<DrawTextLayoutDelegate>(
                    renderTarget,
                    28)(
                    renderTarget,
                    origin,
                    textLayout,
                    brush,
                    D2D1DrawTextOptionsEnableColorFont);

                ulong tag1;
                ulong tag2;
                int drawResult = Call<EndDrawDelegate>(
                    renderTarget,
                    49)(
                    renderTarget,
                    out tag1,
                    out tag2);

                if (drawResult != 0)
                {
                    return null;
                }

                int stride = pixelSize * 4;
                byte[] pixels = new byte[stride * pixelSize];
                if (Call<CopyPixelsDelegate>(wicBitmap, 7)(
                    wicBitmap,
                    IntPtr.Zero,
                    (uint)stride,
                    (uint)pixels.Length,
                    pixels) != 0)
                {
                    return null;
                }

                BitmapSource source = BitmapSource.Create(
                    pixelSize,
                    pixelSize,
                    96,
                    96,
                    PixelFormats.Pbgra32,
                    null,
                    pixels,
                    stride);

                Int32Rect bounds = FindOpaqueBounds(
                    pixels,
                    pixelSize,
                    pixelSize,
                    stride);

                if (bounds.Width <= 0 || bounds.Height <= 0)
                {
                    return null;
                }

                CroppedBitmap cropped = new CroppedBitmap(
                    source,
                    bounds);
                cropped.Freeze();

                EmojiRaster raster = new EmojiRaster();
                raster.Image = cropped;
                raster.Width =
                    cropped.PixelWidth / safeDpiScale;
                raster.Height =
                    cropped.PixelHeight / safeDpiScale;
                return raster;
            }
            catch
            {
                return null;
            }
            finally
            {
                Release(brush);
                Release(renderTarget);
                Release(wicBitmap);
                Release(wicFactory);
                Release(d2dFactory);
                Release(textLayout);
                Release(textFormat);
                Release(writeFactory);
            }
        }

        private static Int32Rect FindOpaqueBounds(
            byte[] pixels,
            int width,
            int height,
            int stride)
        {
            int minX = width;
            int minY = height;
            int maxX = -1;
            int maxY = -1;

            for (int y = 0; y < height; y++)
            {
                int row = y * stride;
                for (int x = 0; x < width; x++)
                {
                    byte alpha = pixels[row + x * 4 + 3];
                    if (alpha > 2)
                    {
                        if (x < minX)
                        {
                            minX = x;
                        }
                        if (y < minY)
                        {
                            minY = y;
                        }
                        if (x > maxX)
                        {
                            maxX = x;
                        }
                        if (y > maxY)
                        {
                            maxY = y;
                        }
                    }
                }
            }

            if (maxX < minX || maxY < minY)
            {
                return new Int32Rect(0, 0, 0, 0);
            }

            const int padding = 2;
            minX = Math.Max(0, minX - padding);
            minY = Math.Max(0, minY - padding);
            maxX = Math.Min(width - 1, maxX + padding);
            maxY = Math.Min(height - 1, maxY + padding);

            return new Int32Rect(
                minX,
                minY,
                maxX - minX + 1,
                maxY - minY + 1);
        }

        private static T Call<T>(IntPtr instance, int slot)
            where T : class
        {
            IntPtr vtable = Marshal.ReadIntPtr(instance);
            IntPtr function = Marshal.ReadIntPtr(
                vtable,
                slot * IntPtr.Size);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(
                function,
                typeof(T));
        }

        private static void Release(IntPtr instance)
        {
            if (instance == IntPtr.Zero)
            {
                return;
            }

            try
            {
                Call<ReleaseDelegate>(instance, 2)(instance);
            }
            catch
            {
            }
        }
    }
}
