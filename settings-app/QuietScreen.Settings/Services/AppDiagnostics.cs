using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace QuietScreenSettings.Services
{
    internal static class AppDiagnostics
    {
        private static readonly object Sync = new object();

        internal static void Write(
            string message,
            Exception exception)
        {
            lock (Sync)
            {
                try
                {
                    string directory = Path.Combine(
                        Environment.GetFolderPath(
                            Environment.SpecialFolder.LocalApplicationData),
                        "QuietScreen");
                    Directory.CreateDirectory(directory);

                    StringBuilder entry = new StringBuilder();
                    entry.AppendLine(DateTime.Now.ToString(
                        "yyyy-MM-dd HH:mm:ss",
                        CultureInfo.InvariantCulture));
                    entry.AppendLine(message ?? String.Empty);
                    if (exception != null)
                    {
                        entry.AppendLine(exception.ToString());
                    }
                    entry.AppendLine();

                    File.AppendAllText(
                        Path.Combine(directory, "settings-error.log"),
                        entry.ToString(),
                        Encoding.UTF8);
                }
                catch
                {
                }
            }
        }
    }
}
