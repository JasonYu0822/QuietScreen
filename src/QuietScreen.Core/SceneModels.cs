using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace QuietScreen
{
    public static class SceneTypes
    {
        public const string FlipClock = "flipClock";
        public const string Text = "text";
    }

    public sealed class SceneLibrary
    {
        public const int CurrentVersion = 1;

        public SceneLibrary()
        {
            Version = CurrentVersion;
            ActiveSceneId = String.Empty;
            Scenes = new List<SceneDefinition>();
            Behavior = new BehaviorSettings();
        }

        [JsonPropertyName("version")]
        [JsonRequired]
        public int Version { get; set; }

        [JsonPropertyName("activeSceneId")]
        [JsonRequired]
        public string ActiveSceneId { get; set; }

        [JsonPropertyName("scenes")]
        [JsonRequired]
        public List<SceneDefinition> Scenes { get; set; }

        [JsonPropertyName("behavior")]
        [JsonRequired]
        public BehaviorSettings Behavior { get; set; }

        [JsonExtensionData]
        public Dictionary<string, JsonElement> ExtensionData { get; set; }

        public static bool IsKnownType(string type)
        {
            return String.Equals(
                    type,
                    SceneTypes.FlipClock,
                    StringComparison.Ordinal) ||
                String.Equals(
                    type,
                    SceneTypes.Text,
                    StringComparison.Ordinal);
        }

        public static SceneLibrary CreateDefault()
        {
            SceneLibrary library = new SceneLibrary();
            SceneDefinition flip = SceneDefinition.CreateDefaultFlipClock();
            SceneDefinition text = SceneDefinition.CreateDefaultText();
            library.Scenes.Add(flip);
            library.Scenes.Add(text);
            library.ActiveSceneId = flip.Id;
            return library;
        }

        public SceneLibrary Clone()
        {
            SceneLibrary copy = new SceneLibrary();
            copy.Version = Version;
            copy.ActiveSceneId = ActiveSceneId;
            copy.Behavior = Behavior == null ? null : Behavior.Clone();
            copy.Scenes = new List<SceneDefinition>();

            if (Scenes != null)
            {
                for (int index = 0; index < Scenes.Count; index++)
                {
                    if (Scenes[index] != null)
                    {
                        copy.Scenes.Add(Scenes[index].Clone());
                    }
                }
            }

            copy.ExtensionData = CloneExtensionData(ExtensionData);
            return copy;
        }

        public bool Normalize()
        {
            bool changed = false;

            if (Version != CurrentVersion)
            {
                Version = CurrentVersion;
                changed = true;
            }

            if (Behavior == null)
            {
                Behavior = new BehaviorSettings();
                Behavior.SetDefaults();
                changed = true;
            }
            else if (Behavior.Normalize())
            {
                changed = true;
            }

            if (Scenes == null)
            {
                Scenes = new List<SceneDefinition>();
                changed = true;
            }

            List<SceneDefinition> normalized =
                new List<SceneDefinition>();
            HashSet<string> ids = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);

            for (int index = 0; index < Scenes.Count; index++)
            {
                SceneDefinition scene = Scenes[index];
                if (scene == null)
                {
                    changed = true;
                    continue;
                }

                if (scene.Normalize())
                {
                    changed = true;
                }

                if (String.IsNullOrEmpty(scene.Id) ||
                    ids.Contains(scene.Id))
                {
                    scene.Id = Guid.NewGuid().ToString("D");
                    changed = true;
                }

                ids.Add(scene.Id);
                normalized.Add(scene);
            }

            if (normalized.Count != Scenes.Count)
            {
                changed = true;
            }

            Scenes = normalized;

            if (FindKnownScene(ActiveSceneId) == null)
            {
                SceneDefinition replacement = FindMostRecentKnown();
                if (replacement == null)
                {
                    replacement = SceneDefinition.CreateDefaultFlipClock();
                    Scenes.Add(replacement);
                }

                ActiveSceneId = replacement.Id;
                changed = true;
            }
            else if (!String.Equals(
                ActiveSceneId,
                FindKnownScene(ActiveSceneId).Id,
                StringComparison.Ordinal))
            {
                ActiveSceneId = FindKnownScene(ActiveSceneId).Id;
                changed = true;
            }

            return changed;
        }

        public SceneDefinition FindScene(string id)
        {
            if (String.IsNullOrEmpty(id) || Scenes == null)
            {
                return null;
            }

            for (int index = 0; index < Scenes.Count; index++)
            {
                SceneDefinition scene = Scenes[index];
                if (scene != null &&
                    String.Equals(
                        scene.Id,
                        id,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return scene;
                }
            }

            return null;
        }

        public SceneDefinition FindKnownScene(string id)
        {
            SceneDefinition scene = FindScene(id);
            return scene != null && IsKnownType(scene.Type) ? scene : null;
        }

        public SceneDefinition GetActiveScene()
        {
            SceneDefinition active = FindKnownScene(ActiveSceneId);
            if (active != null)
            {
                return active;
            }

            SceneDefinition fallback = FindMostRecentKnown();
            if (fallback != null)
            {
                return fallback;
            }

            return SceneDefinition.CreateDefaultFlipClock();
        }

        public SceneDefinition FindMostRecentKnown()
        {
            if (Scenes == null)
            {
                return null;
            }

            SceneDefinition best = null;
            DateTimeOffset bestUpdated = DateTimeOffset.MinValue;
            DateTimeOffset bestCreated = DateTimeOffset.MinValue;

            for (int index = 0; index < Scenes.Count; index++)
            {
                SceneDefinition scene = Scenes[index];
                if (scene == null || !IsKnownType(scene.Type))
                {
                    continue;
                }

                DateTimeOffset updated =
                    SceneText.ParseTimestamp(scene.UpdatedAt);
                DateTimeOffset created =
                    SceneText.ParseTimestamp(scene.CreatedAt);

                if (best == null ||
                    updated > bestUpdated ||
                    (updated == bestUpdated && created > bestCreated))
                {
                    best = scene;
                    bestUpdated = updated;
                    bestCreated = created;
                }
            }

            return best;
        }

        private static Dictionary<string, JsonElement> CloneExtensionData(
            Dictionary<string, JsonElement> source)
        {
            if (source == null)
            {
                return null;
            }

            return new Dictionary<string, JsonElement>(
                source,
                StringComparer.Ordinal);
        }
    }

    [JsonConverter(typeof(SceneDefinitionJsonConverter))]
    public sealed class SceneDefinition
    {
        public SceneDefinition()
        {
            Id = String.Empty;
            Name = String.Empty;
            Type = String.Empty;
            CreatedAt = String.Empty;
            UpdatedAt = String.Empty;
        }

        [JsonPropertyName("id")]
        public string Id { get; set; }

        [JsonPropertyName("name")]
        public string Name { get; set; }

        [JsonPropertyName("type")]
        public string Type { get; set; }

        [JsonPropertyName("createdAt")]
        public string CreatedAt { get; set; }

        [JsonPropertyName("updatedAt")]
        public string UpdatedAt { get; set; }

        [JsonPropertyName("flipClock")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public FlipClockScene FlipClock { get; set; }

        [JsonPropertyName("text")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public TextScene Text { get; set; }

        [JsonExtensionData]
        public Dictionary<string, JsonElement> ExtensionData { get; set; }

        public static SceneDefinition CreateDefaultFlipClock()
        {
            string now = SceneText.TimestampNow();
            SceneDefinition scene = new SceneDefinition();
            scene.Id = Guid.NewGuid().ToString("D");
            scene.Name = "夜间翻页钟";
            scene.Type = SceneTypes.FlipClock;
            scene.CreatedAt = now;
            scene.UpdatedAt = now;
            scene.FlipClock = FlipClockScene.CreateDefault();
            return scene;
        }

        public static SceneDefinition CreateDefaultText()
        {
            string now = SceneText.TimestampNow();
            SceneDefinition scene = new SceneDefinition();
            scene.Id = Guid.NewGuid().ToString("D");
            scene.Name = "吃饭留言";
            scene.Type = SceneTypes.Text;
            scene.CreatedAt = now;
            scene.UpdatedAt = now;
            scene.Text = TextScene.CreateDefault();
            return scene;
        }

        public static SceneDefinition Create(string type, string name)
        {
            SceneDefinition scene = String.Equals(
                type,
                SceneTypes.FlipClock,
                StringComparison.Ordinal)
                ? CreateDefaultFlipClock()
                : CreateDefaultText();
            scene.Name = SceneText.NormalizeSingleLine(
                name,
                SceneText.MaximumNameLength);
            return scene;
        }

        public SceneDefinition Clone()
        {
            SceneDefinition copy = new SceneDefinition();
            copy.Id = Id;
            copy.Name = Name;
            copy.Type = Type;
            copy.CreatedAt = CreatedAt;
            copy.UpdatedAt = UpdatedAt;
            copy.FlipClock = FlipClock == null ? null : FlipClock.Clone();
            copy.Text = Text == null ? null : Text.Clone();
            copy.ExtensionData = CloneExtensionData(ExtensionData);
            return copy;
        }

        public SceneDefinition CloneWithNewIdentity(
            string name,
            DateTimeOffset now)
        {
            SceneDefinition copy = Clone();
            copy.Id = Guid.NewGuid().ToString("D");
            copy.Name = SceneText.NormalizeSingleLine(
                name,
                SceneText.MaximumNameLength);
            copy.CreatedAt = SceneText.FormatTimestamp(now);
            copy.UpdatedAt = copy.CreatedAt;
            return copy;
        }

        public bool Normalize()
        {
            bool changed = false;
            string normalizedId = SceneText.NormalizeSingleLine(Id, 80);
            Guid parsedId;
            if (!Guid.TryParse(normalizedId, out parsedId))
            {
                normalizedId = Guid.NewGuid().ToString("D");
            }
            else
            {
                normalizedId = parsedId.ToString("D");
            }

            if (!String.Equals(Id, normalizedId, StringComparison.Ordinal))
            {
                Id = normalizedId;
                changed = true;
            }

            string normalizedName = SceneText.NormalizeSingleLine(
                Name,
                SceneText.MaximumNameLength);
            if (String.IsNullOrEmpty(normalizedName))
            {
                normalizedName = "未命名场景";
            }

            if (!String.Equals(Name, normalizedName, StringComparison.Ordinal))
            {
                Name = normalizedName;
                changed = true;
            }

            if (Type == null)
            {
                Type = String.Empty;
                changed = true;
            }

            if (String.IsNullOrWhiteSpace(CreatedAt))
            {
                CreatedAt = SceneText.TimestampNow();
                changed = true;
            }

            if (String.IsNullOrWhiteSpace(UpdatedAt))
            {
                UpdatedAt = CreatedAt;
                changed = true;
            }

            if (String.Equals(
                Type,
                SceneTypes.FlipClock,
                StringComparison.Ordinal))
            {
                if (FlipClock == null)
                {
                    FlipClock = FlipClockScene.CreateDefault();
                    changed = true;
                }
                else if (FlipClock.Normalize())
                {
                    changed = true;
                }
            }
            else if (String.Equals(
                Type,
                SceneTypes.Text,
                StringComparison.Ordinal))
            {
                if (Text == null)
                {
                    Text = TextScene.CreateDefault();
                    changed = true;
                }
                else if (Text.Normalize())
                {
                    changed = true;
                }
            }

            return changed;
        }

        public DateTimeOffset GetUpdatedAt()
        {
            return SceneText.ParseTimestamp(UpdatedAt);
        }

        private static Dictionary<string, JsonElement> CloneExtensionData(
            Dictionary<string, JsonElement> source)
        {
            if (source == null)
            {
                return null;
            }

            return new Dictionary<string, JsonElement>(
                source,
                StringComparer.Ordinal);
        }
    }

    public sealed class FlipClockScene
    {
        public FlipClockScene()
        {
        }

        [JsonPropertyName("animateFlips")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? AnimateFlipsValue { get; set; }

        [JsonPropertyName("showMedia")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? ShowMediaValue { get; set; }

        [JsonPropertyName("dimAtNight")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? DimAtNightValue { get; set; }

        [JsonExtensionData]
        public Dictionary<string, JsonElement> ExtensionData { get; set; }

        [JsonIgnore]
        public bool AnimateFlips
        {
            get { return AnimateFlipsValue ?? true; }
            set { AnimateFlipsValue = value; }
        }

        [JsonIgnore]
        public bool ShowMedia
        {
            get { return ShowMediaValue ?? true; }
            set { ShowMediaValue = value; }
        }

        [JsonIgnore]
        public bool DimAtNight
        {
            get { return DimAtNightValue ?? false; }
            set { DimAtNightValue = value; }
        }

        public static FlipClockScene CreateDefault()
        {
            FlipClockScene scene = new FlipClockScene();
            scene.AnimateFlips = true;
            scene.ShowMedia = true;
            scene.DimAtNight = false;
            return scene;
        }

        public FlipClockScene Clone()
        {
            FlipClockScene copy = new FlipClockScene();
            copy.AnimateFlipsValue = AnimateFlipsValue;
            copy.ShowMediaValue = ShowMediaValue;
            copy.DimAtNightValue = DimAtNightValue;
            copy.ExtensionData = CloneExtensionData(ExtensionData);
            return copy;
        }

        public bool Normalize()
        {
            return false;
        }

        private static Dictionary<string, JsonElement> CloneExtensionData(
            Dictionary<string, JsonElement> source)
        {
            if (source == null)
            {
                return null;
            }

            return new Dictionary<string, JsonElement>(
                source,
                StringComparer.Ordinal);
        }
    }

    public sealed class TextScene
    {
        public TextScene()
        {
            Emoji = String.Empty;
            Title = String.Empty;
            Description = String.Empty;
            EmojiScale = 1.0;
            TitleScale = 1.0;
            DescriptionScale = 1.0;
        }

        [JsonPropertyName("emoji")]
        public string Emoji { get; set; }

        [JsonPropertyName("title")]
        public string Title { get; set; }

        [JsonPropertyName("description")]
        public string Description { get; set; }

        [JsonPropertyName("emojiScale")]
        public double EmojiScale { get; set; }

        [JsonPropertyName("titleScale")]
        public double TitleScale { get; set; }

        [JsonPropertyName("descriptionScale")]
        public double DescriptionScale { get; set; }

        [JsonExtensionData]
        public Dictionary<string, JsonElement> ExtensionData { get; set; }

        public static TextScene CreateDefault()
        {
            TextScene scene = new TextScene();
            scene.Emoji = "🍚";
            scene.Title = "这个人吃饭去了";
            scene.Description = "没下班，没跑路，一会儿就回来。";
            scene.EmojiScale = 1.0;
            scene.TitleScale = 1.0;
            scene.DescriptionScale = 1.0;
            return scene;
        }

        public TextScene Clone()
        {
            TextScene copy = new TextScene();
            copy.Emoji = Emoji;
            copy.Title = Title;
            copy.Description = Description;
            copy.EmojiScale = EmojiScale;
            copy.TitleScale = TitleScale;
            copy.DescriptionScale = DescriptionScale;
            copy.ExtensionData = CloneExtensionData(ExtensionData);
            return copy;
        }

        public bool Normalize()
        {
            bool changed = false;

            string emoji = SceneText.Truncate(
                SceneText.NormalizeText(Emoji),
                SceneText.MaximumEmojiLength);
            if (!String.Equals(Emoji, emoji, StringComparison.Ordinal))
            {
                Emoji = emoji;
                changed = true;
            }

            string title = SceneText.Truncate(
                SceneText.NormalizeText(Title),
                SceneText.MaximumTitleLength);
            if (!String.Equals(Title, title, StringComparison.Ordinal))
            {
                Title = title;
                changed = true;
            }

            string description = SceneText.Truncate(
                SceneText.NormalizeText(Description),
                SceneText.MaximumDescriptionLength);
            if (!String.Equals(Description, description, StringComparison.Ordinal))
            {
                Description = description;
                changed = true;
            }

            double emojiScale = SceneText.NormalizeScale(EmojiScale);
            if (Math.Abs(EmojiScale - emojiScale) > 0.000001)
            {
                EmojiScale = emojiScale;
                changed = true;
            }

            double titleScale = SceneText.NormalizeScale(TitleScale);
            if (Math.Abs(TitleScale - titleScale) > 0.000001)
            {
                TitleScale = titleScale;
                changed = true;
            }

            double descriptionScale =
                SceneText.NormalizeScale(DescriptionScale);
            if (Math.Abs(DescriptionScale - descriptionScale) > 0.000001)
            {
                DescriptionScale = descriptionScale;
                changed = true;
            }

            return changed;
        }

        private static Dictionary<string, JsonElement> CloneExtensionData(
            Dictionary<string, JsonElement> source)
        {
            if (source == null)
            {
                return null;
            }

            return new Dictionary<string, JsonElement>(
                source,
                StringComparer.Ordinal);
        }
    }

    public sealed class BehaviorSettings
    {
        public const int MinimumDimAfterMinutes = 1;
        public const int MaximumDimAfterMinutes = 120;

        public BehaviorSettings()
        {
        }

        [JsonPropertyName("idleEnabled")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? IdleEnabledValue { get; set; }

        [JsonPropertyName("idleMinutes")]
        public int IdleMinutes { get; set; }

        [JsonPropertyName("startAtLogin")]
        public bool StartAtLogin { get; set; }

        [JsonPropertyName("showOnAllMonitors")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? ShowOnAllMonitorsValue { get; set; }

        [JsonPropertyName("monitorIds")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<string> MonitorIds
        {
            get
            {
                if (_monitorIds == null)
                {
                    return null;
                }

                return new List<string>(_monitorIds);
            }
            set
            {
                _monitorIds = value == null
                    ? null
                    : new List<string>(value);
            }
        }

        [JsonPropertyName("colorMode")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string ColorModeValue { get; set; }

        [JsonPropertyName("accentColor")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string AccentColorValue { get; set; }

        [JsonPropertyName("openScreensaverShortcut")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string OpenScreensaverShortcutValue { get; set; }

        [JsonPropertyName("mouseCloseMode")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string MouseCloseModeValue { get; set; }

        [JsonPropertyName("keyboardCloseMode")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string KeyboardCloseModeValue { get; set; }

        [JsonPropertyName("keyboardCloseEnabled")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? KeyboardCloseEnabledValue { get; set; }

        [JsonPropertyName("keyboardCloseKey")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string KeyboardCloseKeyValue { get; set; }

        [JsonPropertyName("dimEnabled")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? DimEnabledValue { get; set; }

        [JsonPropertyName("dimAfterMinutes")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? DimAfterMinutesValue { get; set; }

        [JsonExtensionData]
        public Dictionary<string, JsonElement> ExtensionData { get; set; }

        private List<string> _monitorIds;

        [JsonIgnore]
        public bool IdleEnabled
        {
            get { return IdleEnabledValue ?? true; }
            set { IdleEnabledValue = value; }
        }

        [JsonIgnore]
        public bool ShowOnAllMonitors
        {
            get { return ShowOnAllMonitorsValue ?? true; }
            set { ShowOnAllMonitorsValue = value; }
        }

        [JsonIgnore]
        public List<string> SelectedMonitorIds
        {
            get
            {
                List<string> ids = MonitorIds;
                return ids == null
                    ? new List<string>()
                    : ids;
            }
            set { MonitorIds = value; }
        }

        [JsonIgnore]
        public string ColorMode
        {
            get { return ScreensaverColorModes.Normalize(ColorModeValue); }
            set
            {
                ColorModeValue = ScreensaverColorModes.Normalize(value);
            }
        }

        [JsonIgnore]
        public string AccentColor
        {
            get
            {
                return ScreensaverAccentColors.Normalize(
                    AccentColorValue);
            }
            set
            {
                AccentColorValue =
                    ScreensaverAccentColors.Normalize(value);
            }
        }

        [JsonIgnore]
        public bool FollowsSystemAccentColor
        {
            get
            {
                return String.Equals(
                    AccentColor,
                    ScreensaverAccentColors.FollowSystem,
                    StringComparison.Ordinal);
            }
        }

        [JsonIgnore]
        public string OpenScreensaverShortcut
        {
            get { return ScreensaverInput.NormalizeShortcut(OpenScreensaverShortcutValue); }
            set
            {
                string normalized = ScreensaverInput.NormalizeShortcut(value);
                OpenScreensaverShortcutValue = String.IsNullOrEmpty(normalized)
                    ? null
                    : normalized;
            }
        }

        [JsonIgnore]
        public string MouseCloseMode
        {
            get { return ScreensaverMouseCloseModes.Normalize(MouseCloseModeValue); }
            set
            {
                MouseCloseModeValue =
                    ScreensaverMouseCloseModes.Normalize(value);
            }
        }

        [JsonIgnore]
        public string KeyboardCloseMode
        {
            get { return ScreensaverKeyboardCloseModes.Normalize(KeyboardCloseModeValue); }
            set
            {
                KeyboardCloseModeValue =
                    ScreensaverKeyboardCloseModes.Normalize(value);
            }
        }

        [JsonIgnore]
        public bool KeyboardCloseEnabled
        {
            get { return KeyboardCloseEnabledValue ?? true; }
            set { KeyboardCloseEnabledValue = value; }
        }

        [JsonIgnore]
        public string KeyboardCloseKey
        {
            get { return ScreensaverInput.NormalizeCloseKey(KeyboardCloseKeyValue); }
            set
            {
                KeyboardCloseKeyValue =
                    ScreensaverInput.NormalizeCloseKey(value);
            }
        }

        [JsonIgnore]
        public bool DimEnabled
        {
            get { return DimEnabledValue ?? false; }
            set { DimEnabledValue = value; }
        }

        [JsonIgnore]
        public int DimAfterMinutes
        {
            get
            {
                return NormalizeDimAfterMinutes(
                    DimAfterMinutesValue ?? 10);
            }
            set { DimAfterMinutesValue = NormalizeDimAfterMinutes(value); }
        }

        public static BehaviorSettings CreateDefault()
        {
            BehaviorSettings behavior = new BehaviorSettings();
            behavior.SetDefaults();
            return behavior;
        }

        public void SetDefaults()
        {
            IdleEnabled = true;
            IdleMinutes = 10;
            StartAtLogin = false;
            ShowOnAllMonitors = true;
            ColorMode = ScreensaverColorModes.Auto;
            AccentColor = ScreensaverAccentColors.FollowSystem;
            OpenScreensaverShortcut = String.Empty;
            MouseCloseMode = ScreensaverMouseCloseModes.Move;
            KeyboardCloseEnabled = true;
            KeyboardCloseMode = ScreensaverKeyboardCloseModes.Any;
            KeyboardCloseKey = ScreensaverInput.DefaultCloseKey;
            DimEnabled = false;
            DimAfterMinutes = 10;
        }

        public BehaviorSettings Clone()
        {
            BehaviorSettings copy = new BehaviorSettings();
            copy.IdleEnabledValue = IdleEnabledValue;
            copy.IdleMinutes = IdleMinutes;
            copy.StartAtLogin = StartAtLogin;
            copy.ShowOnAllMonitorsValue = ShowOnAllMonitorsValue;
            copy.MonitorIds = MonitorIds;
            copy.ColorModeValue = ColorModeValue;
            copy.AccentColorValue = AccentColorValue;
            copy.OpenScreensaverShortcutValue = OpenScreensaverShortcutValue;
            copy.MouseCloseModeValue = MouseCloseModeValue;
            copy.KeyboardCloseModeValue = KeyboardCloseModeValue;
            copy.KeyboardCloseEnabledValue = KeyboardCloseEnabledValue;
            copy.KeyboardCloseKeyValue = KeyboardCloseKeyValue;
            copy.DimEnabledValue = DimEnabledValue;
            copy.DimAfterMinutesValue = DimAfterMinutesValue;
            copy.ExtensionData = CloneExtensionData(ExtensionData);
            return copy;
        }

        public bool Normalize()
        {
            bool changed = false;
            int normalized = SceneText.NormalizeIdleMinutes(IdleMinutes);
            if (normalized != IdleMinutes)
            {
                IdleMinutes = normalized;
                changed = true;
            }

            if (ColorModeValue != null &&
                !ScreensaverColorModes.IsKnown(ColorModeValue))
            {
                ColorModeValue = ScreensaverColorModes.Auto;
                changed = true;
            }

            if (AccentColorValue != null &&
                !ScreensaverAccentColors.IsKnown(AccentColorValue))
            {
                AccentColorValue =
                    ScreensaverAccentColors.FollowSystem;
                changed = true;
            }
            else if (AccentColorValue != null)
            {
                string accentColor =
                    ScreensaverAccentColors.Normalize(AccentColorValue);
                if (!String.Equals(
                    accentColor,
                    AccentColorValue,
                    StringComparison.Ordinal))
                {
                    AccentColorValue = accentColor;
                    changed = true;
                }
            }

            if (OpenScreensaverShortcutValue != null)
            {
                string shortcut = ScreensaverInput.NormalizeShortcut(
                    OpenScreensaverShortcutValue);
                if (!String.Equals(
                    shortcut,
                    OpenScreensaverShortcutValue,
                    StringComparison.Ordinal))
                {
                    OpenScreensaverShortcutValue = shortcut;
                    changed = true;
                }
            }

            if (MouseCloseModeValue != null &&
                !ScreensaverMouseCloseModes.IsKnown(MouseCloseModeValue))
            {
                MouseCloseModeValue = ScreensaverMouseCloseModes.Move;
                changed = true;
            }

            if (KeyboardCloseModeValue != null &&
                !ScreensaverKeyboardCloseModes.IsKnown(KeyboardCloseModeValue))
            {
                KeyboardCloseModeValue = ScreensaverKeyboardCloseModes.Any;
                changed = true;
            }

            if (KeyboardCloseKeyValue != null)
            {
                string key = ScreensaverInput.NormalizeCloseKey(
                    KeyboardCloseKeyValue);
                if (!String.Equals(
                    key,
                    KeyboardCloseKeyValue,
                    StringComparison.Ordinal))
                {
                    KeyboardCloseKeyValue = key;
                    changed = true;
                }
            }

            if (DimAfterMinutesValue.HasValue)
            {
                int minutes = NormalizeDimAfterMinutes(
                    DimAfterMinutesValue.Value);
                if (minutes != DimAfterMinutesValue.Value)
                {
                    DimAfterMinutesValue = minutes;
                    changed = true;
                }
            }

            if (_monitorIds != null)
            {
                List<string> normalizedIds =
                    NormalizeMonitorIds(_monitorIds);
                if (!MonitorIdsEqual(normalizedIds, _monitorIds))
                {
                    _monitorIds = normalizedIds;
                    changed = true;
                }
            }

            return changed;
        }

        private static List<string> NormalizeMonitorIds(
            List<string> ids)
        {
            List<string> normalized = new List<string>();
            if (ids == null)
            {
                return normalized;
            }

            for (int index = 0; index < ids.Count; index++)
            {
                string id = ids[index];
                if (String.IsNullOrWhiteSpace(id))
                {
                    continue;
                }

                string trimmed = id.Trim();
                bool duplicate = false;
                for (int existingIndex = 0;
                    existingIndex < normalized.Count;
                    existingIndex++)
                {
                    if (String.Equals(
                        normalized[existingIndex],
                        trimmed,
                        StringComparison.OrdinalIgnoreCase))
                    {
                        duplicate = true;
                        break;
                    }
                }

                if (!duplicate)
                {
                    normalized.Add(trimmed);
                }
            }

            return normalized;
        }

        private static bool MonitorIdsEqual(
            List<string> left,
            List<string> right)
        {
            if (left.Count != right.Count)
            {
                return false;
            }

            for (int index = 0; index < left.Count; index++)
            {
                if (!String.Equals(
                    left[index],
                    right[index],
                    StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        private static int NormalizeDimAfterMinutes(int value)
        {
            return Math.Min(
                Math.Max(value, MinimumDimAfterMinutes),
                MaximumDimAfterMinutes);
        }

        private static Dictionary<string, JsonElement> CloneExtensionData(
            Dictionary<string, JsonElement> source)
        {
            if (source == null)
            {
                return null;
            }

            return new Dictionary<string, JsonElement>(
                source,
                StringComparer.Ordinal);
        }
    }
}
