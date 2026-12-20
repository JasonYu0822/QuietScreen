using System;
using System.IO;
using System.Reflection;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace QuietScreen
{
    internal static class PaperTexture
    {
        private static readonly object Sync = new object();
        private static ImageSource _image;
        private static bool _loaded;

        internal static ImageSource Image
        {
            get
            {
                lock (Sync)
                {
                    if (_loaded)
                    {
                        return _image;
                    }

                    _loaded = true;

                    try
                    {
                        Assembly assembly = Assembly.GetExecutingAssembly();
                        using (Stream stream = assembly.GetManifestResourceStream(
                            "QuietScreen.Rendering.paper-grain.png"))
                        {
                            _image = LoadBitmap(stream);
                        }

                        if (_image == null)
                        {
                            _image = LoadLocalFile("paper-grain.png");
                        }
                    }
                    catch
                    {
                        _image = null;
                    }

                    return _image;
                }
            }
        }

        internal static ImageBrush CreateBrush(double opacity)
        {
            ImageSource image = Image;
            if (image == null)
            {
                return null;
            }

            ImageBrush brush = new ImageBrush(image)
            {
                Stretch = Stretch.Fill,
                TileMode = TileMode.None,
                Opacity = opacity
            };
            brush.Freeze();
            return brush;
        }

        private static ImageSource LoadBitmap(Stream stream)
        {
            if (stream == null)
            {
                return null;
            }

            try
            {
                BitmapImage bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.StreamSource = stream;
                bitmap.EndInit();
                bitmap.Freeze();
                return bitmap;
            }
            catch
            {
                return null;
            }
        }

        private static ImageSource LoadLocalFile(string fileName)
        {
            try
            {
                string directory = AppDomain.CurrentDomain.BaseDirectory;
                string[] candidates =
                {
                    Path.Combine(directory, fileName),
                    Path.Combine(directory, "assets", fileName)
                };

                for (int index = 0; index < candidates.Length; index++)
                {
                    if (!File.Exists(candidates[index]))
                    {
                        continue;
                    }

                    using (FileStream stream = File.OpenRead(candidates[index]))
                    {
                        ImageSource image = LoadBitmap(stream);
                        if (image != null)
                        {
                            return image;
                        }
                    }
                }
            }
            catch
            {
            }

            return null;
        }
    }
}
