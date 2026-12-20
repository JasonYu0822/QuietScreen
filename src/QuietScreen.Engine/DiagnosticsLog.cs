using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace QuietScreen
{
    internal static class DiagnosticsLog
    {
        private static readonly object Sync = new object();

        internal static string LogPath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(
                        Environment.SpecialFolder.LocalApplicationData),
                    "QuietScreen",
                    "error.log");
            }
        }

        internal static void Write(
            string message,
            Exception exception)
        {
            lock (Sync)
            {
                try
                {
                    string path = LogPath;
                    string directory = Path.GetDirectoryName(path);
                    if (!String.IsNullOrEmpty(directory))
                    {
                        Directory.CreateDirectory(directory);
                    }

                    StringBuilder builder = new StringBuilder();
                    builder.AppendLine(
                        DateTime.Now.ToString(
                            "yyyy-MM-dd HH:mm:ss",
                            CultureInfo.InvariantCulture));

                    if (!String.IsNullOrEmpty(message))
                    {
                        builder.AppendLine(message);
                    }

                    if (exception != null)
                    {
                        builder.AppendLine(exception.ToString());
                    }

                    builder.AppendLine();
                    File.AppendAllText(
                        path,
                        builder.ToString(),
                        Encoding.UTF8);
                }
                catch
                {
                }
            }
        }
    }
}
