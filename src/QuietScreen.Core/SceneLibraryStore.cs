using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;

namespace QuietScreen
{
    public sealed class SceneLibraryLoadResult
    {
        public SceneLibrary Library { get; internal set; }
        public string Path { get; internal set; }
        public bool Created { get; internal set; }
        public bool Repaired { get; internal set; }
        public string BackupPath { get; internal set; }
        public Exception Error { get; internal set; }

        public bool IsValid
        {
            get { return Error == null; }
        }
    }

    public static class SceneLibraryStore
    {
        private static readonly object Sync = new object();

        private static readonly JsonSerializerOptions JsonOptions =
            new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                PropertyNameCaseInsensitive = true,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
            };

        private static readonly JsonSerializerOptions LegacyJsonOptions =
            new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            };

        public static string LibraryPath
        {
            get { return QuietScreenRuntime.DefaultLibraryPath; }
        }

        public static string LegacyFlipClockPath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(
                        Environment.SpecialFolder.LocalApplicationData),
                    "NightFlipClock",
                    "settings.json");
            }
        }

        public static string LegacyTextPath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(
                        Environment.SpecialFolder.LocalApplicationData),
                    "QuietScreenSaver",
                    "settings.json");
            }
        }

        public static SceneLibraryLoadResult Load()
        {
            lock (Sync)
            {
                string path = LibraryPath;
                if (File.Exists(path))
                {
                    return Read(path);
                }

                return CreateInitial(path);
            }
        }

        public static SceneLibraryLoadResult Load(string path)
        {
            if (String.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("场景库路径不能为空", "path");
            }

            lock (Sync)
            {
                string fullPath = Path.GetFullPath(path);
                if (File.Exists(fullPath))
                {
                    return Read(fullPath);
                }

                return CreateInitial(fullPath);
            }
        }

        public static void Save(SceneLibrary library)
        {
            Save(LibraryPath, library);
        }

        public static void Save(string path, SceneLibrary library)
        {
            if (String.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("场景库路径不能为空", "path");
            }

            if (library == null)
            {
                throw new ArgumentNullException("library");
            }

            SaveAtomic(Path.GetFullPath(path), library);
        }

        public static SceneLibrary BuildInitialLibrary()
        {
            return BuildInitialLibrary(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData));
        }

        public static SceneLibrary BuildInitialLibrary(string legacyRoot)
        {
            SceneDefinition importedFlip =
                ImportFlipClock(legacyRoot);
            SceneDefinition importedText =
                ImportText(legacyRoot);

            SceneDefinition flip = importedFlip ??
                SceneDefinition.CreateDefaultFlipClock();
            SceneDefinition text = importedText ??
                SceneDefinition.CreateDefaultText();

            SceneLibrary library = new SceneLibrary();
            library.Scenes.Add(flip);
            library.Scenes.Add(text);

            if (importedFlip != null)
            {
                library.ActiveSceneId = flip.Id;
            }
            else if (importedText != null)
            {
                library.ActiveSceneId = text.Id;
            }
            else
            {
                library.ActiveSceneId = flip.Id;
            }

            library.Normalize();
            return library;
        }

        private static SceneLibraryLoadResult Read(string path)
        {
            SceneLibrary library = null;
            Exception error = null;

            try
            {
                library = DeserializeLibrary(path);
            }
            catch (Exception exception)
            {
                error = exception;
            }

            if (error == null && library == null)
            {
                error = new InvalidDataException("场景库内容为空");
            }

            if (error == null &&
                library.Version != SceneLibrary.CurrentVersion)
            {
                error = new InvalidDataException(
                    "不支持的场景库版本: " +
                    library.Version.ToString(
                        CultureInfo.InvariantCulture));
            }

            if (error != null)
            {
                SceneLibraryLoadResult failed =
                    new SceneLibraryLoadResult();
                failed.Library = SceneLibrary.CreateDefault();
                failed.Path = path;
                failed.Error = error;
                failed.BackupPath = TryBackup(path, "invalid");
                return failed;
            }

            bool repaired = library.Normalize();

            SceneLibraryLoadResult result =
                new SceneLibraryLoadResult();
            result.Library = library;
            result.Path = path;
            result.Repaired = repaired;
            if (repaired)
            {
                result.BackupPath = TryBackup(path, "repair");
            }

            return result;
        }

        private static SceneLibrary DeserializeLibrary(string path)
        {
            using (FileStream stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete))
            using (StreamReader reader = new StreamReader(
                stream,
                new UTF8Encoding(false, true),
                true))
            {
                string json = reader.ReadToEnd();
                return JsonSerializer.Deserialize<SceneLibrary>(
                    json,
                    JsonOptions);
            }
        }

        private static SceneLibraryLoadResult CreateInitial(string path)
        {
            bool entered = false;
            Mutex mutex = null;

            try
            {
                try
                {
                    mutex = new Mutex(
                        false,
                        QuietScreenRuntime.LibraryMutexName);
                    entered = mutex.WaitOne(5000);
                }
                catch (AbandonedMutexException)
                {
                    entered = true;
                }
                catch
                {
                    entered = false;
                }

                if (File.Exists(path))
                {
                    return Read(path);
                }

                SceneLibrary library = BuildInitialLibrary();
                SceneLibraryLoadResult result =
                    new SceneLibraryLoadResult();
                result.Library = library;
                result.Path = path;

                if (!entered)
                {
                    result.Error = new IOException(
                        "无法获取首次建库互斥体，未写入场景库。");
                    return result;
                }

                result.Created = true;

                try
                {
                    SaveAtomic(path, library);
                }
                catch (Exception exception)
                {
                    result.Error = exception;
                }

                return result;
            }
            finally
            {
                if (mutex != null)
                {
                    if (entered)
                    {
                        try
                        {
                            mutex.ReleaseMutex();
                        }
                        catch
                        {
                        }
                    }

                    mutex.Dispose();
                }
            }
        }

        private static void SaveAtomic(string path, SceneLibrary library)
        {
            string directory = Path.GetDirectoryName(path);
            if (!String.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string temporaryPath = path + "." +
                Guid.NewGuid().ToString("N") + ".tmp";

            try
            {
                string json = JsonSerializer.Serialize(
                    library,
                    JsonOptions);

                using (FileStream stream = new FileStream(
                    temporaryPath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None,
                    4096,
                    FileOptions.WriteThrough))
                using (StreamWriter writer = new StreamWriter(
                    stream,
                    new UTF8Encoding(false)))
                {
                    writer.Write(json);
                    writer.Write(Environment.NewLine);
                    writer.Flush();
                    stream.Flush(true);
                }

                if (File.Exists(path))
                {
                    try
                    {
                        File.Replace(
                            temporaryPath,
                            path,
                            null,
                            true);
                    }
                    catch (IOException)
                    {
                        File.Move(temporaryPath, path, true);
                    }
                    catch (PlatformNotSupportedException)
                    {
                        File.Move(temporaryPath, path, true);
                    }
                }
                else
                {
                    File.Move(temporaryPath, path);
                }
            }
            finally
            {
                try
                {
                    if (File.Exists(temporaryPath))
                    {
                        File.Delete(temporaryPath);
                    }
                }
                catch
                {
                }
            }
        }

        private static string TryBackup(string path, string reason)
        {
            try
            {
                string directory = Path.GetDirectoryName(path);
                string stem = Path.GetFileNameWithoutExtension(path);
                string extension = Path.GetExtension(path);
                string contentHash = ComputeContentHash(path);
                if (String.IsNullOrEmpty(contentHash))
                {
                    return null;
                }

                string hashSuffix = "-" + contentHash + extension;
                if (!String.IsNullOrEmpty(directory) &&
                    Directory.Exists(directory))
                {
                    string[] existing = Directory.GetFiles(directory);
                    for (int index = 0; index < existing.Length; index++)
                    {
                        string fileName = Path.GetFileName(existing[index]);
                        if (fileName.StartsWith(
                                stem + "." + reason + "-",
                                StringComparison.OrdinalIgnoreCase) &&
                            fileName.EndsWith(
                                hashSuffix,
                                StringComparison.OrdinalIgnoreCase))
                        {
                            return existing[index];
                        }
                    }
                }

                string timestamp = DateTime.Now.ToString(
                    "yyyyMMdd-HHmmss",
                    CultureInfo.InvariantCulture);
                string backup = Path.Combine(
                    directory ?? String.Empty,
                    stem + "." + reason + "-" + timestamp +
                    hashSuffix);
                int suffix = 2;

                while (File.Exists(backup))
                {
                    backup = Path.Combine(
                        directory ?? String.Empty,
                        stem + "." + reason + "-" + timestamp + "-" +
                        suffix.ToString(CultureInfo.InvariantCulture) +
                        hashSuffix);
                    suffix++;
                }

                File.Copy(path, backup, false);
                return backup;
            }
            catch
            {
                return null;
            }
        }

        private static string ComputeContentHash(string path)
        {
            try
            {
                using (FileStream stream = new FileStream(
                    path,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete))
                using (SHA256 sha = SHA256.Create())
                {
                    byte[] hash = sha.ComputeHash(stream);
                    string text = BitConverter.ToString(hash)
                        .Replace("-", String.Empty)
                        .ToLowerInvariant();
                    return text.Substring(0, 16);
                }
            }
            catch
            {
                return null;
            }
        }

        private static SceneDefinition ImportFlipClock(string legacyRoot)
        {
            try
            {
                string path = Path.Combine(
                    legacyRoot ?? String.Empty,
                    "NightFlipClock",
                    "settings.json");
                if (!File.Exists(path))
                {
                    return null;
                }

                LegacyFlipClockSettings legacy =
                    JsonSerializer.Deserialize<LegacyFlipClockSettings>(
                        File.ReadAllText(path),
                        LegacyJsonOptions);
                if (legacy == null)
                {
                    return null;
                }

                FlipClockScene flip = FlipClockScene.CreateDefault();
                if (legacy.AnimateFlips.HasValue)
                {
                    flip.AnimateFlips = legacy.AnimateFlips.Value;
                }

                if (legacy.ShowMedia.HasValue)
                {
                    flip.ShowMedia = legacy.ShowMedia.Value;
                }

                if (legacy.DimAtNight.HasValue)
                {
                    flip.DimAtNight = legacy.DimAtNight.Value;
                }

                SceneDefinition scene =
                    SceneDefinition.CreateDefaultFlipClock();
                scene.FlipClock = flip;
                return scene;
            }
            catch
            {
                return null;
            }
        }

        private static SceneDefinition ImportText(string legacyRoot)
        {
            try
            {
                string path = Path.Combine(
                    legacyRoot ?? String.Empty,
                    "QuietScreenSaver",
                    "settings.json");
                if (!File.Exists(path))
                {
                    return null;
                }

                LegacyTextSettings legacy =
                    JsonSerializer.Deserialize<LegacyTextSettings>(
                        File.ReadAllText(path),
                        LegacyJsonOptions);
                if (legacy == null)
                {
                    return null;
                }

                TextScene defaults = TextScene.CreateDefault();
                TextScene text = new TextScene();
                text.Emoji = legacy.Emoji ?? defaults.Emoji;
                text.Title = legacy.Title ?? defaults.Title;
                text.Description = legacy.Description ??
                    defaults.Description;
                text.EmojiScale = legacy.EmojiScale.HasValue
                    ? legacy.EmojiScale.Value
                    : 1.0;
                text.TitleScale = legacy.TitleScale.HasValue
                    ? legacy.TitleScale.Value
                    : 1.0;
                text.DescriptionScale = legacy.DescriptionScale.HasValue
                    ? legacy.DescriptionScale.Value
                    : 1.0;
                text.Normalize();

                SceneDefinition scene = SceneDefinition.CreateDefaultText();
                scene.Text = text;
                return scene;
            }
            catch
            {
                return null;
            }
        }

        private sealed class LegacyFlipClockSettings
        {
            [JsonPropertyName("animateFlips")]
            public bool? AnimateFlips { get; set; }

            [JsonPropertyName("showMedia")]
            public bool? ShowMedia { get; set; }

            [JsonPropertyName("dimAtNight")]
            public bool? DimAtNight { get; set; }
        }

        private sealed class LegacyTextSettings
        {
            [JsonPropertyName("emoji")]
            public string Emoji { get; set; }

            [JsonPropertyName("title")]
            public string Title { get; set; }

            [JsonPropertyName("description")]
            public string Description { get; set; }

            [JsonPropertyName("emojiScale")]
            public double? EmojiScale { get; set; }

            [JsonPropertyName("titleScale")]
            public double? TitleScale { get; set; }

            [JsonPropertyName("descriptionScale")]
            public double? DescriptionScale { get; set; }
        }
    }
}
