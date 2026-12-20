using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace QuietScreen.Core.Tests;

public sealed class SceneLibraryCompatibilityTests
{
    private const string LibraryWithUnknownData = """
        {
          "version": 1,
          "activeSceneId": "3b94bfbd-c286-4935-8b84-b4470523c845",
          "rootExtra": { "keep": 42 },
          "scenes": [
            {
              "id": "3b94bfbd-c286-4935-8b84-b4470523c845",
              "name": "夜间翻页钟",
              "type": "flipClock",
              "createdAt": "2026-11-23T21:11:04.5968289+08:00",
              "updatedAt": "2026-11-23T21:11:04.5968289+08:00",
              "sceneExtra": "keep-scene",
              "flipClock": {
                "animateFlips": true,
                "showMedia": true,
                "dimAtNight": false,
                "flipExtra": [1, 2, 3]
              }
            },
            {
              "id": "30d829cf-04b3-4dd4-a984-9ee8b42a40ba",
              "name": "未知场景",
              "type": "gallery",
              "createdAt": "2026-11-23T21:11:04.5978290+08:00",
              "updatedAt": "2026-11-23T21:11:04.5978290+08:00",
              "gallery": {
                "images": ["a.png", "b.png"],
                "interval": 12
              }
            }
          ],
          "behavior": {
            "idleEnabled": true,
            "idleMinutes": 10,
            "startAtLogin": false,
            "showOnAllMonitors": true,
            "behaviorExtra": "keep-behavior"
          }
        }
        """;

    [Fact]
    public void LoadAndSave_PreserveUnknownFieldsAndUnknownScene()
    {
        using TestDirectory directory = new();
        string path = directory.GetPath("library.json");
        File.WriteAllText(path, LibraryWithUnknownData);

        SceneLibraryLoadResult loaded = SceneLibraryStore.Load(path);
        Assert.NotNull(loaded.Library);
        Assert.Null(loaded.Error);
        Assert.Equal(2, loaded.Library.Scenes.Count);

        SceneLibraryStore.Save(path, loaded.Library);

        using JsonDocument document = JsonDocument.Parse(
            File.ReadAllText(path));
        JsonElement root = document.RootElement;
        Assert.Equal(42, root.GetProperty("rootExtra").GetProperty("keep").GetInt32());

        JsonElement flipScene = root.GetProperty("scenes")[0];
        Assert.Equal("keep-scene", flipScene.GetProperty("sceneExtra").GetString());
        Assert.Equal(
            3,
            flipScene.GetProperty("flipClock").GetProperty("flipExtra").GetArrayLength());

        JsonElement gallery = root.GetProperty("scenes")[1].GetProperty("gallery");
        Assert.Equal(12, gallery.GetProperty("interval").GetInt32());
        Assert.Equal(2, gallery.GetProperty("images").GetArrayLength());
        Assert.Equal(
            "keep-behavior",
            root.GetProperty("behavior").GetProperty("behaviorExtra").GetString());
    }

    [Fact]
    public void UnknownSceneType_IsKeptButNeverActivated()
    {
        using TestDirectory directory = new();
        string path = directory.GetPath("library.json");
        File.WriteAllText(
            path,
            """
            {
              "version": 1,
              "activeSceneId": "11111111-1111-1111-1111-111111111111",
              "scenes": [
                {
                  "id": "11111111-1111-1111-1111-111111111111",
                  "name": "未来场景",
                  "type": "futureScene",
                  "createdAt": "2026-11-23T21:11:04+08:00",
                  "updatedAt": "2026-11-23T21:11:04+08:00",
                  "payload": { "value": 9 }
                }
              ],
              "behavior": {
                "idleEnabled": true,
                "idleMinutes": 10,
                "startAtLogin": false,
                "showOnAllMonitors": true
              }
            }
            """);

        SceneLibraryLoadResult loaded = SceneLibraryStore.Load(path);

        Assert.Null(loaded.Error);
        Assert.Equal(2, loaded.Library.Scenes.Count);
        Assert.Contains(
            loaded.Library.Scenes,
            scene => scene.Type == "futureScene");
        Assert.Equal(SceneTypes.FlipClock, loaded.Library.GetActiveScene().Type);

        SceneLibraryStore.Save(path, loaded.Library);
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
        JsonElement unknown = document.RootElement
            .GetProperty("scenes")
            .EnumerateArray()
            .Single(item => item.GetProperty("type").GetString() == "futureScene");
        Assert.Equal(9, unknown.GetProperty("payload").GetProperty("value").GetInt32());
    }

    [Fact]
    public void UnknownSceneType_PreservesConflictingPayloadPropertyShapes()
    {
        using TestDirectory directory = new();
        string path = directory.GetPath("library.json");
        const string longType =
            "futureSceneTypeThatIsFarLongerThanThirtyTwoCharactersAndMustStayExact";
        File.WriteAllText(
            path,
            """
            {
              "version": 1,
              "activeSceneId": "11111111-1111-1111-1111-111111111111",
              "scenes": [
                {
                  "id": "11111111-1111-1111-1111-111111111111",
                  "name": "翻页时钟",
                  "type": "flipClock",
                  "createdAt": "2026-11-23T21:11:04+08:00",
                  "updatedAt": "2026-11-23T21:11:04+08:00",
                  "flipClock": {}
                },
                {
                  "id": "22222222-2222-2222-2222-222222222222",
                  "name": "未来场景",
                  "type": "futureSceneTypeThatIsFarLongerThanThirtyTwoCharactersAndMustStayExact",
                  "createdAt": "2026-11-23T21:11:04+08:00",
                  "updatedAt": "2026-11-23T21:11:04+08:00",
                  "text": "opaque payload",
                  "flipClock": [1, 2, 3]
                }
              ],
              "behavior": {}
            }
            """);

        SceneLibraryLoadResult loaded = SceneLibraryStore.Load(path);
        Assert.Null(loaded.Error);
        SceneDefinition unknown = loaded.Library.Scenes.Single(
            scene => scene.Id == "22222222-2222-2222-2222-222222222222");
        Assert.Equal(longType, unknown.Type);
        Assert.Null(unknown.FlipClock);
        Assert.Null(unknown.Text);

        SceneLibraryStore.Save(path, loaded.Library);

        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
        JsonElement saved = document.RootElement
            .GetProperty("scenes")
            .EnumerateArray()
            .Single(item => item.GetProperty("id").GetString() ==
                "22222222-2222-2222-2222-222222222222");
        Assert.Equal(longType, saved.GetProperty("type").GetString());
        Assert.Equal(
            "opaque payload",
            saved.GetProperty("text").GetString());
        Assert.Equal(
            3,
            saved.GetProperty("flipClock").GetArrayLength());
    }

    [Fact]
    public void UnknownType_WithSurroundingWhitespace_IsNotNormalizedToKnownType()
    {
        using TestDirectory directory = new();
        string path = directory.GetPath("library.json");
        File.WriteAllText(
            path,
            """
            {
              "version": 1,
              "activeSceneId": "11111111-1111-1111-1111-111111111111",
              "scenes": [
                {
                  "id": "11111111-1111-1111-1111-111111111111",
                  "name": "翻页时钟",
                  "type": "flipClock",
                  "createdAt": "2026-11-23T21:11:04+08:00",
                  "updatedAt": "2026-11-23T21:11:04+08:00",
                  "flipClock": {}
                },
                {
                  "id": "22222222-2222-2222-2222-222222222222",
                  "name": "带空白的未知类型",
                  "type": " text ",
                  "createdAt": "2026-11-23T21:11:04+08:00",
                  "updatedAt": "2026-11-23T21:11:04+08:00",
                  "text": {
                    "emoji": "☕",
                    "title": "必须保留原始负载"
                  }
                }
              ],
              "behavior": {}
            }
            """);

        SceneLibraryLoadResult loaded = SceneLibraryStore.Load(path);

        Assert.Null(loaded.Error);
        SceneDefinition unknown = loaded.Library.Scenes.Single(
            scene => scene.Id == "22222222-2222-2222-2222-222222222222");
        Assert.Equal(" text ", unknown.Type);
        Assert.Null(unknown.Text);
        Assert.Equal(SceneTypes.FlipClock, loaded.Library.GetActiveScene().Type);
    }

    [Fact]
    public void TextAndFlipClockNestedUnknownFields_ArePreserved()
    {
        using TestDirectory directory = new();
        string path = directory.GetPath("library.json");
        File.WriteAllText(
            path,
            """
            {
              "version": 1,
              "activeSceneId": "11111111-1111-1111-1111-111111111111",
              "scenes": [
                {
                  "id": "11111111-1111-1111-1111-111111111111",
                  "name": "文字场景",
                  "type": "text",
                  "createdAt": "2026-11-23T21:11:04+08:00",
                  "updatedAt": "2026-11-23T21:11:04+08:00",
                  "text": {
                    "emoji": "☕",
                    "title": "标题",
                    "description": "说明",
                    "emojiScale": 1,
                    "titleScale": 1,
                    "descriptionScale": 1,
                    "fontFamily": "Custom Font",
                    "effects": { "shadow": true }
                  }
                }
              ],
              "behavior": {
                "idleEnabled": false,
                "idleMinutes": 10,
                "startAtLogin": false,
                "showOnAllMonitors": false
              }
            }
            """);

        SceneLibraryLoadResult loaded = SceneLibraryStore.Load(path);
        SceneLibraryStore.Save(path, loaded.Library);

        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
        JsonElement text = document.RootElement
            .GetProperty("scenes")[0]
            .GetProperty("text");
        Assert.Equal("Custom Font", text.GetProperty("fontFamily").GetString());
        Assert.True(text.GetProperty("effects").GetProperty("shadow").GetBoolean());

        JsonElement behavior = document.RootElement.GetProperty("behavior");
        Assert.False(behavior.GetProperty("idleEnabled").GetBoolean());
        Assert.False(behavior.GetProperty("showOnAllMonitors").GetBoolean());
    }

    [Fact]
    public void MissingNullableBooleans_RemainMissingWhenSaved()
    {
        using TestDirectory directory = new();
        string path = directory.GetPath("library.json");
        File.WriteAllText(
            path,
            """
            {
              "version": 1,
              "activeSceneId": "11111111-1111-1111-1111-111111111111",
              "scenes": [
                {
                  "id": "11111111-1111-1111-1111-111111111111",
                  "name": "缺省",
                  "type": "flipClock",
                  "createdAt": "2026-11-23T21:11:04+08:00",
                  "updatedAt": "2026-11-23T21:11:04+08:00",
                  "flipClock": {}
                }
              ],
              "behavior": {
                "idleMinutes": 10,
                "startAtLogin": false
              }
            }
            """);

        SceneLibraryLoadResult loaded = SceneLibraryStore.Load(path);
        SceneLibraryStore.Save(path, loaded.Library);

        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
        JsonElement flip = document.RootElement
            .GetProperty("scenes")[0]
            .GetProperty("flipClock");
        Assert.False(flip.TryGetProperty("animateFlips", out _));
        Assert.False(flip.TryGetProperty("showMedia", out _));
        Assert.False(flip.TryGetProperty("dimAtNight", out _));

        JsonElement behavior = document.RootElement.GetProperty("behavior");
        Assert.False(behavior.TryGetProperty("idleEnabled", out _));
        Assert.False(behavior.TryGetProperty("showOnAllMonitors", out _));

        Assert.True(loaded.Library.Behavior.IdleEnabled);
        Assert.True(loaded.Library.Behavior.ShowOnAllMonitors);
        Assert.True(loaded.Library.GetActiveScene().FlipClock!.AnimateFlips);
        Assert.True(loaded.Library.GetActiveScene().FlipClock!.ShowMedia);
        Assert.False(loaded.Library.GetActiveScene().FlipClock!.DimAtNight);
    }

    [Fact]
    public void NewBehaviorSettings_RoundTripAndRemainOptional()
    {
        using TestDirectory directory = new();
        string path = directory.GetPath("library.json");
        File.WriteAllText(
            path,
            """
            {
              "version": 1,
              "activeSceneId": "11111111-1111-1111-1111-111111111111",
              "scenes": [
                {
                  "id": "11111111-1111-1111-1111-111111111111",
                  "name": "翻页钟",
                  "type": "flipClock",
                  "createdAt": "2026-11-23T21:11:04+08:00",
                  "updatedAt": "2026-11-23T21:11:04+08:00",
                  "flipClock": {}
                }
              ],
              "behavior": {
                "colorMode": "dark",
                "openScreensaverShortcut": "Ctrl+Alt+L",
                "mouseCloseMode": "button",
                "keyboardCloseMode": "key",
                "keyboardCloseEnabled": false,
                "keyboardCloseKey": "F2",
                "dimEnabled": true,
                "dimAfterMinutes": 25
              }
            }
            """);

        SceneLibraryLoadResult loaded = SceneLibraryStore.Load(path);
        Assert.Null(loaded.Error);
        Assert.Equal("dark", loaded.Library.Behavior.ColorMode);
        Assert.Equal(
            "Ctrl+Alt+L",
            loaded.Library.Behavior.OpenScreensaverShortcut);
        Assert.Equal(
            ScreensaverMouseCloseModes.Button,
            loaded.Library.Behavior.MouseCloseMode);
        Assert.Equal(
            ScreensaverKeyboardCloseModes.Key,
            loaded.Library.Behavior.KeyboardCloseMode);
        Assert.False(loaded.Library.Behavior.KeyboardCloseEnabled);
        Assert.Equal("F2", loaded.Library.Behavior.KeyboardCloseKey);
        Assert.True(loaded.Library.Behavior.DimEnabled);
        Assert.Equal(25, loaded.Library.Behavior.DimAfterMinutes);

        SceneLibraryStore.Save(path, loaded.Library);
        using JsonDocument document = JsonDocument.Parse(
            File.ReadAllText(path));
        JsonElement behavior = document.RootElement.GetProperty("behavior");
        Assert.Equal("dark", behavior.GetProperty("colorMode").GetString());
        Assert.Equal(
            "Ctrl+Alt+L",
            behavior.GetProperty("openScreensaverShortcut").GetString());
        Assert.Equal(
            "button",
            behavior.GetProperty("mouseCloseMode").GetString());
        Assert.Equal(
            "key",
            behavior.GetProperty("keyboardCloseMode").GetString());
        Assert.False(
            behavior.GetProperty("keyboardCloseEnabled").GetBoolean());
        Assert.Equal("F2", behavior.GetProperty("keyboardCloseKey").GetString());
        Assert.True(behavior.GetProperty("dimEnabled").GetBoolean());
        Assert.Equal(25, behavior.GetProperty("dimAfterMinutes").GetInt32());
    }

    [Fact]
    public void MissingNewBehaviorSettings_KeepMissingAndUseRuntimeDefaults()
    {
        using TestDirectory directory = new();
        string path = directory.GetPath("library.json");
        File.WriteAllText(
            path,
            """
            {
              "version": 1,
              "activeSceneId": "11111111-1111-1111-1111-111111111111",
              "scenes": [
                {
                  "id": "11111111-1111-1111-1111-111111111111",
                  "name": "翻页钟",
                  "type": "flipClock",
                  "createdAt": "2026-11-23T21:11:04+08:00",
                  "updatedAt": "2026-11-23T21:11:04+08:00",
                  "flipClock": {}
                }
              ],
              "behavior": {
                "idleEnabled": true,
                "idleMinutes": 10,
                "startAtLogin": false,
                "showOnAllMonitors": true
              }
            }
            """);

        SceneLibraryLoadResult loaded = SceneLibraryStore.Load(path);
        Assert.Null(loaded.Error);
        SceneLibraryStore.Save(path, loaded.Library);

        using JsonDocument document = JsonDocument.Parse(
            File.ReadAllText(path));
        JsonElement behavior = document.RootElement.GetProperty("behavior");
        foreach (string name in new string[]
        {
            "colorMode",
            "openScreensaverShortcut",
            "mouseCloseMode",
            "keyboardCloseMode",
            "keyboardCloseEnabled",
            "keyboardCloseKey",
            "dimEnabled",
            "dimAfterMinutes"
        })
        {
            Assert.False(behavior.TryGetProperty(name, out _), name);
        }

        Assert.Equal(
            ScreensaverColorModes.Auto,
            loaded.Library.Behavior.ColorMode);
        Assert.Equal(
            ScreensaverMouseCloseModes.Move,
            loaded.Library.Behavior.MouseCloseMode);
        Assert.Equal(
            ScreensaverKeyboardCloseModes.Any,
            loaded.Library.Behavior.KeyboardCloseMode);
        Assert.True(loaded.Library.Behavior.KeyboardCloseEnabled);
        Assert.Equal(
            ScreensaverInput.DefaultCloseKey,
            loaded.Library.Behavior.KeyboardCloseKey);
        Assert.False(loaded.Library.Behavior.DimEnabled);
        Assert.Equal(10, loaded.Library.Behavior.DimAfterMinutes);
    }

    [Theory]
    [InlineData("Ctrl+Alt+L", "Ctrl+Alt+L")]
    [InlineData("shift+escape", "Shift+Escape")]
    [InlineData("Win+F12", "Win+F12")]
    [InlineData("L", "")]
    [InlineData("Ctrl+", "")]
    public void Shortcuts_AreNormalizedOrRejected(
        string input,
        string expected)
    {
        Assert.Equal(expected, ScreensaverInput.NormalizeShortcut(input));
    }

    [Fact]
    public void DimAndCloseValues_AreClamped()
    {
        BehaviorSettings behavior = new BehaviorSettings();
        behavior.DimAfterMinutes = 0;
        Assert.Equal(BehaviorSettings.MinimumDimAfterMinutes, behavior.DimAfterMinutes);
        behavior.DimAfterMinutes = 500;
        Assert.Equal(BehaviorSettings.MaximumDimAfterMinutes, behavior.DimAfterMinutes);

        behavior.MouseCloseModeValue = "invalid";
        behavior.KeyboardCloseModeValue = "invalid";
        behavior.ColorModeValue = "invalid";
        behavior.KeyboardCloseKeyValue = "invalid";
        Assert.True(behavior.Normalize());
        Assert.Equal(ScreensaverMouseCloseModes.Move, behavior.MouseCloseMode);
        Assert.Equal(ScreensaverKeyboardCloseModes.Any, behavior.KeyboardCloseMode);
        Assert.Equal(ScreensaverColorModes.Auto, behavior.ColorMode);
        Assert.Equal(ScreensaverInput.DefaultCloseKey, behavior.KeyboardCloseKey);
    }

    [Fact]
    public void AccentColor_IsPersistedNormalizedAndOptional()
    {
        using TestDirectory directory = new();
        string path = directory.GetPath("library.json");
        File.WriteAllText(
            path,
            """
            {
              "version": 1,
              "activeSceneId": "11111111-1111-1111-1111-111111111111",
              "scenes": [
                {
                  "id": "11111111-1111-1111-1111-111111111111",
                  "name": "翻页钟",
                  "type": "flipClock",
                  "createdAt": "2026-11-28T12:00:00+08:00",
                  "updatedAt": "2026-11-28T12:00:00+08:00",
                  "flipClock": {}
                }
              ],
              "behavior": {
                "accentColor": "#ff6600"
              }
            }
            """);

        SceneLibraryLoadResult loaded = SceneLibraryStore.Load(path);
        Assert.Null(loaded.Error);
        Assert.Equal("#FF6600", loaded.Library.Behavior.AccentColor);
        Assert.False(loaded.Library.Behavior.FollowsSystemAccentColor);

        SceneLibraryStore.Save(path, loaded.Library);
        using JsonDocument document = JsonDocument.Parse(
            File.ReadAllText(path));
        Assert.Equal(
            "#FF6600",
            document.RootElement
                .GetProperty("behavior")
                .GetProperty("accentColor")
                .GetString());
    }

    [Fact]
    public void MonitorIds_RoundTripAndNormalize()
    {
        using TestDirectory directory = new();
        string path = directory.GetPath("library.json");
        File.WriteAllText(
            path,
            """
            {
              "version": 1,
              "activeSceneId": "11111111-1111-1111-1111-111111111111",
              "scenes": [
                {
                  "id": "11111111-1111-1111-1111-111111111111",
                  "name": "翻页钟",
                  "type": "flipClock",
                  "createdAt": "2026-11-28T12:00:00+08:00",
                  "updatedAt": "2026-11-28T12:00:00+08:00",
                  "flipClock": {}
                }
              ],
              "behavior": {
                "showOnAllMonitors": false,
                "monitorIds": [
                  "\\\\.\\DISPLAY1",
                  " \\\\.\\DISPLAY2 ",
                  "\\\\.\\DISPLAY1"
                ]
              }
            }
            """);

        SceneLibraryLoadResult loaded = SceneLibraryStore.Load(path);
        Assert.Null(loaded.Error);
        Assert.False(loaded.Library.Behavior.ShowOnAllMonitors);
        Assert.Equal(
            new[] { "\\\\.\\DISPLAY1", "\\\\.\\DISPLAY2" },
            loaded.Library.Behavior.SelectedMonitorIds.ToArray());

        SceneLibraryStore.Save(path, loaded.Library);
        using JsonDocument document = JsonDocument.Parse(
            File.ReadAllText(path));
        JsonElement behavior =
            document.RootElement.GetProperty("behavior");
        Assert.Equal(
            2,
            behavior.GetProperty("monitorIds").GetArrayLength());
        Assert.Equal(
            "\\\\.\\DISPLAY1",
            behavior.GetProperty("monitorIds")[0].GetString());
    }

    [Fact]
    public void MissingMonitorIds_RemainMissing()
    {
        using TestDirectory directory = new();
        string path = directory.GetPath("library.json");
        File.WriteAllText(
            path,
            """
            {
              "version": 1,
              "activeSceneId": "11111111-1111-1111-1111-111111111111",
              "scenes": [
                {
                  "id": "11111111-1111-1111-1111-111111111111",
                  "name": "翻页钟",
                  "type": "flipClock",
                  "createdAt": "2026-11-28T12:00:00+08:00",
                  "updatedAt": "2026-11-28T12:00:00+08:00",
                  "flipClock": {}
                }
              ],
              "behavior": {
                "idleMinutes": 10
              }
            }
            """);

        SceneLibraryLoadResult loaded = SceneLibraryStore.Load(path);
        Assert.Null(loaded.Error);
        Assert.Null(loaded.Library.Behavior.MonitorIds);
        Assert.Empty(loaded.Library.Behavior.SelectedMonitorIds);

        SceneLibraryStore.Save(path, loaded.Library);
        using JsonDocument document = JsonDocument.Parse(
            File.ReadAllText(path));
        Assert.False(
            document.RootElement
                .GetProperty("behavior")
                .TryGetProperty("monitorIds", out _));
    }

    [Fact]
    public void MissingAccentColor_KeepsMissingAndFollowsSystem()
    {
        using TestDirectory directory = new();
        string path = directory.GetPath("library.json");
        File.WriteAllText(
            path,
            """
            {
              "version": 1,
              "activeSceneId": "11111111-1111-1111-1111-111111111111",
              "scenes": [
                {
                  "id": "11111111-1111-1111-1111-111111111111",
                  "name": "翻页钟",
                  "type": "flipClock",
                  "createdAt": "2026-11-28T12:00:00+08:00",
                  "updatedAt": "2026-11-28T12:00:00+08:00",
                  "flipClock": {}
                }
              ],
              "behavior": {
                "idleMinutes": 10
              }
            }
            """);

        SceneLibraryLoadResult loaded = SceneLibraryStore.Load(path);
        Assert.Null(loaded.Error);
        Assert.True(loaded.Library.Behavior.FollowsSystemAccentColor);
        Assert.Equal(
            ScreensaverAccentColors.FollowSystem,
            loaded.Library.Behavior.AccentColor);

        SceneLibraryStore.Save(path, loaded.Library);
        using JsonDocument document = JsonDocument.Parse(
            File.ReadAllText(path));
        Assert.False(
            document.RootElement
                .GetProperty("behavior")
                .TryGetProperty("accentColor", out _));
    }

    [Theory]
    [InlineData("system", true)]
    [InlineData("#00A86B", true)]
    [InlineData("#00a86b", true)]
    [InlineData("#00A86", false)]
    [InlineData("00A86B", false)]
    [InlineData("#GGGGGG", false)]
    [InlineData("", false)]
    public void AccentColor_IsKnownOnlyWhenValid(
        string value,
        bool expected)
    {
        Assert.Equal(expected, ScreensaverAccentColors.IsKnown(value));
    }

    [Fact]
    public void NullAccentColor_IsNotKnown()
    {
        Assert.False(ScreensaverAccentColors.IsKnown(null));
        Assert.Equal(
            ScreensaverAccentColors.FollowSystem,
            ScreensaverAccentColors.Normalize(null));
    }

    [Fact]
    public void InvalidAccentColor_IsNormalizedToFollowSystem()
    {
        BehaviorSettings behavior = new BehaviorSettings();
        behavior.AccentColorValue = "not-a-color";
        Assert.True(behavior.Normalize());
        Assert.True(behavior.FollowsSystemAccentColor);

        behavior.AccentColorValue = "#abc";
        Assert.Equal("#00A86B", ScreensaverAccentColors.Normalize("#00a86b"));
    }

    [Fact]
    public void MouseClickCloseMode_IsAcceptedAndRoundTrips()
    {
        using TestDirectory directory = new();
        string path = directory.GetPath("library.json");
        File.WriteAllText(
            path,
            """
            {
              "version": 1,
              "activeSceneId": "11111111-1111-1111-1111-111111111111",
              "scenes": [
                {
                  "id": "11111111-1111-1111-1111-111111111111",
                  "name": "翻页钟",
                  "type": "flipClock",
                  "createdAt": "2026-11-23T21:11:04+08:00",
                  "updatedAt": "2026-11-23T21:11:04+08:00",
                  "flipClock": {}
                }
              ],
              "behavior": {
                "mouseCloseMode": "click"
              }
            }
            """);

        SceneLibraryLoadResult loaded = SceneLibraryStore.Load(path);
        Assert.Null(loaded.Error);
        Assert.Equal(
            ScreensaverMouseCloseModes.Click,
            loaded.Library.Behavior.MouseCloseMode);
        SceneLibraryStore.Save(path, loaded.Library);
        using JsonDocument document = JsonDocument.Parse(
            File.ReadAllText(path));
        Assert.Equal(
            "click",
            document.RootElement
                .GetProperty("behavior")
                .GetProperty("mouseCloseMode")
                .GetString());

        BehaviorSettings invalid = new BehaviorSettings();
        invalid.MouseCloseModeValue = "clicky";
        Assert.True(invalid.Normalize());
        Assert.Equal(
            ScreensaverMouseCloseModes.Move,
            invalid.MouseCloseMode);
    }

    [Fact]
    public void MissingKeyboardCloseEnabled_UsesTrueAndRemainsMissing()
    {
        BehaviorSettings behavior = new BehaviorSettings();
        Assert.True(behavior.KeyboardCloseEnabled);

        using TestDirectory directory = new();
        string path = directory.GetPath("library.json");
        File.WriteAllText(
            path,
            """
            {
              "version": 1,
              "activeSceneId": "11111111-1111-1111-1111-111111111111",
              "scenes": [
                {
                  "id": "11111111-1111-1111-1111-111111111111",
                  "name": "翻页钟",
                  "type": "flipClock",
                  "createdAt": "2026-11-23T21:11:04+08:00",
                  "updatedAt": "2026-11-23T21:11:04+08:00",
                  "flipClock": {}
                }
              ],
              "behavior": {
                "idleMinutes": 10
              }
            }
            """);

        SceneLibraryLoadResult loaded = SceneLibraryStore.Load(path);
        Assert.Null(loaded.Error);
        Assert.True(loaded.Library.Behavior.KeyboardCloseEnabled);
        SceneLibraryStore.Save(path, loaded.Library);

        using JsonDocument document = JsonDocument.Parse(
            File.ReadAllText(path));
        Assert.False(
            document.RootElement
                .GetProperty("behavior")
                .TryGetProperty("keyboardCloseEnabled", out _));
    }

    [Fact]
    public void KeyboardCloseEnabledFalse_RoundTripsEvenWithKeyMode()
    {
        using TestDirectory directory = new();
        string path = directory.GetPath("library.json");
        File.WriteAllText(
            path,
            """
            {
              "version": 1,
              "activeSceneId": "11111111-1111-1111-1111-111111111111",
              "scenes": [
                {
                  "id": "11111111-1111-1111-1111-111111111111",
                  "name": "翻页钟",
                  "type": "flipClock",
                  "createdAt": "2026-11-23T21:11:04+08:00",
                  "updatedAt": "2026-11-23T21:11:04+08:00",
                  "flipClock": {}
                }
              ],
              "behavior": {
                "idleMinutes": 10,
                "keyboardCloseEnabled": false,
                "keyboardCloseMode": "key",
                "keyboardCloseKey": "F2"
              }
            }
            """);

        SceneLibraryLoadResult loaded = SceneLibraryStore.Load(path);
        Assert.Null(loaded.Error);
        Assert.False(loaded.Library.Behavior.KeyboardCloseEnabled);
        Assert.Equal(
            ScreensaverKeyboardCloseModes.Key,
            loaded.Library.Behavior.KeyboardCloseMode);
        Assert.Equal("F2", loaded.Library.Behavior.KeyboardCloseKey);

        SceneLibraryStore.Save(path, loaded.Library);
        using JsonDocument document = JsonDocument.Parse(
            File.ReadAllText(path));
        JsonElement behavior =
            document.RootElement.GetProperty("behavior");
        Assert.False(
            behavior.GetProperty("keyboardCloseEnabled").GetBoolean());
        Assert.Equal(
            "key",
            behavior.GetProperty("keyboardCloseMode").GetString());
        Assert.Equal("F2", behavior.GetProperty("keyboardCloseKey").GetString());
    }

    [Fact]
    public void KeyboardCloseShortcut_RoundTripsWithCanonicalModifiers()
    {
        using TestDirectory directory = new();
        string path = directory.GetPath("library.json");
        SceneLibrary library = SceneLibrary.CreateDefault();
        library.Behavior.IdleMinutes = 10;
        library.Behavior.KeyboardCloseMode = ScreensaverKeyboardCloseModes.Key;
        library.Behavior.KeyboardCloseKeyValue = "shift + Control + f2";

        Assert.Empty(SceneValidation.Validate(library));
        SceneLibraryStore.Save(path, library);

        SceneLibraryLoadResult loaded = SceneLibraryStore.Load(path);
        Assert.Null(loaded.Error);
        Assert.Equal("Ctrl+Shift+F2", loaded.Library.Behavior.KeyboardCloseKey);
        Assert.True(ScreensaverInput.TryGetCloseShortcut(
            loaded.Library.Behavior.KeyboardCloseKey,
            out ScreensaverShortcut shortcut));
        Assert.True(shortcut.Control);
        Assert.True(shortcut.Shift);
        Assert.False(shortcut.Alt);
        Assert.False(shortcut.Win);
        Assert.Equal(0x71, shortcut.VirtualKey);
    }

    [Theory]
    [InlineData("Ctrl+Shift")]
    [InlineData("Ctrl+F2+F3")]
    [InlineData("Ctrl++F2")]
    public void InvalidKeyboardCloseShortcuts_FallBackToEscape(string value)
    {
        Assert.False(ScreensaverInput.TryGetCloseShortcut(value, out _));
        Assert.Equal("Escape", ScreensaverInput.NormalizeCloseKey(value));
    }

    [Fact]
    public void ActiveSceneFallback_UsesMostRecentlyUpdatedKnownScene()
    {
        using TestDirectory directory = new();
        string path = directory.GetPath("library.json");
        File.WriteAllText(
            path,
            """
            {
              "version": 1,
              "activeSceneId": "22222222-2222-2222-2222-222222222222",
              "scenes": [
                {
                  "id": "11111111-1111-1111-1111-111111111111",
                  "name": "旧文字",
                  "type": "text",
                  "createdAt": "2026-11-20T10:00:00+08:00",
                  "updatedAt": "2026-11-20T10:00:00+08:00",
                  "text": {
                    "emoji": "",
                    "title": "旧",
                    "description": "",
                    "emojiScale": 1,
                    "titleScale": 1,
                    "descriptionScale": 1
                  }
                },
                {
                  "id": "22222222-2222-2222-2222-222222222222",
                  "name": "未知当前",
                  "type": "unknown",
                  "createdAt": "2026-11-23T10:00:00+08:00",
                  "updatedAt": "2026-11-23T10:00:00+08:00"
                },
                {
                  "id": "33333333-3333-3333-3333-333333333333",
                  "name": "新文字",
                  "type": "text",
                  "createdAt": "2026-11-21T10:00:00+08:00",
                  "updatedAt": "2026-11-22T10:00:00+08:00",
                  "text": {
                    "emoji": "",
                    "title": "新",
                    "description": "",
                    "emojiScale": 1,
                    "titleScale": 1,
                    "descriptionScale": 1
                  }
                }
              ],
              "behavior": {
                "idleEnabled": true,
                "idleMinutes": 10,
                "startAtLogin": false,
                "showOnAllMonitors": true
              }
            }
            """);

        SceneLibraryLoadResult loaded = SceneLibraryStore.Load(path);

        Assert.Null(loaded.Error);
        Assert.Equal(
            "33333333-3333-3333-3333-333333333333",
            loaded.Library.ActiveSceneId);
        Assert.Equal("新文字", loaded.Library.GetActiveScene().Name);
    }

    [Fact]
    public void TextAndBehaviorValues_AreNormalizedWithinSupportedRanges()
    {
        using TestDirectory directory = new();
        string path = directory.GetPath("library.json");
        File.WriteAllText(
            path,
            """
            {
              "version": 1,
              "activeSceneId": "11111111-1111-1111-1111-111111111111",
              "scenes": [
                {
                  "id": "11111111-1111-1111-1111-111111111111",
                  "name": "  长名称  ",
                  "type": "text",
                  "createdAt": "2026-11-23T21:11:04+08:00",
                  "updatedAt": "2026-11-23T21:11:04+08:00",
                  "text": {
                    "emoji": "🍚",
                    "title": "T",
                    "description": "D",
                    "emojiScale": 99,
                    "titleScale": 0,
                    "descriptionScale": 0.1
                  }
                }
              ],
              "behavior": {
                "idleEnabled": true,
                "idleMinutes": 9999,
                "startAtLogin": false,
                "showOnAllMonitors": true
              }
            }
            """);

        SceneLibraryLoadResult loaded = SceneLibraryStore.Load(path);
        SceneDefinition scene = loaded.Library.GetActiveScene();

        Assert.True(loaded.Repaired);
        Assert.Equal("长名称", scene.Name);
        Assert.Equal(SceneText.MaximumScale, scene.Text!.EmojiScale);
        Assert.Equal(1.0, scene.Text.TitleScale);
        Assert.Equal(SceneText.MinimumScale, scene.Text.DescriptionScale);
        Assert.Equal(720, loaded.Library.Behavior.IdleMinutes);
    }

    [Fact]
    public void InvalidJson_IsBackedUpWithoutOverwritingOriginal()
    {
        using TestDirectory directory = new();
        string path = directory.GetPath("library.json");
        const string invalid = "{ \"version\": 1, this is broken }";
        File.WriteAllText(path, invalid);

        SceneLibraryLoadResult loaded = SceneLibraryStore.Load(path);

        Assert.NotNull(loaded.Error);
        Assert.NotNull(loaded.BackupPath);
        Assert.True(File.Exists(loaded.BackupPath));
        Assert.Equal(invalid, File.ReadAllText(path));
        Assert.Equal(invalid, File.ReadAllText(loaded.BackupPath!));

        SceneLibraryLoadResult second = SceneLibraryStore.Load(path);
        Assert.Equal(loaded.BackupPath, second.BackupPath);
        Assert.Single(Directory.GetFiles(
            directory.Root,
            "library.invalid-*"));
    }

    [Fact]
    public void MissingRootFields_AreRejectedInsteadOfSilentlyDefaulted()
    {
        using TestDirectory directory = new();
        string path = directory.GetPath("library.json");
        File.WriteAllText(path, "{}");

        SceneLibraryLoadResult loaded = SceneLibraryStore.Load(path);

        Assert.NotNull(loaded.Error);
        Assert.NotNull(loaded.BackupPath);
        Assert.Equal("{}", File.ReadAllText(path));
    }

    [Fact]
    public void KnownTypeWithoutPayload_IsRejectedAndBackedUp()
    {
        using TestDirectory directory = new();
        string path = directory.GetPath("library.json");
        File.WriteAllText(
            path,
            """
            {
              "version": 1,
              "activeSceneId": "11111111-1111-1111-1111-111111111111",
              "scenes": [
                {
                  "id": "11111111-1111-1111-1111-111111111111",
                  "name": "缺少载荷",
                  "type": "text",
                  "createdAt": "2026-11-23T21:11:04+08:00",
                  "updatedAt": "2026-11-23T21:11:04+08:00"
                }
              ],
              "behavior": {}
            }
            """);

        SceneLibraryLoadResult loaded = SceneLibraryStore.Load(path);

        Assert.NotNull(loaded.Error);
        Assert.NotNull(loaded.BackupPath);
    }

    [Fact]
    public void RepairBackup_IsDeduplicatedAcrossRepeatedLoads()
    {
        using TestDirectory directory = new();
        string path = directory.GetPath("library.json");
        File.WriteAllText(
            path,
            """
            {
              "version": 1,
              "activeSceneId": "missing",
              "scenes": [
                {
                  "id": "11111111-1111-1111-1111-111111111111",
                  "name": "文字",
                  "type": "text",
                  "createdAt": "2026-11-23T21:11:04+08:00",
                  "updatedAt": "2026-11-23T21:11:04+08:00",
                  "text": {}
                }
              ],
              "behavior": {}
            }
            """);

        SceneLibraryLoadResult first = SceneLibraryStore.Load(path);
        SceneLibraryLoadResult second = SceneLibraryStore.Load(path);

        Assert.True(first.Repaired);
        Assert.True(second.Repaired);
        Assert.NotNull(first.BackupPath);
        Assert.Equal(first.BackupPath, second.BackupPath);
        Assert.Single(Directory.GetFiles(
            directory.Root,
            "library.repair-*"));
    }

    [Fact]
    public void DuplicateSceneIds_AreRepairedWithBackup()
    {
        using TestDirectory directory = new();
        string path = directory.GetPath("library.json");
        File.WriteAllText(
            path,
            """
            {
              "version": 1,
              "activeSceneId": "11111111-1111-1111-1111-111111111111",
              "scenes": [
                {
                  "id": "11111111-1111-1111-1111-111111111111",
                  "name": "第一项",
                  "type": "text",
                  "createdAt": "2026-11-23T21:11:04+08:00",
                  "updatedAt": "2026-11-23T21:11:04+08:00",
                  "text": {}
                },
                {
                  "id": "11111111-1111-1111-1111-111111111111",
                  "name": "第二项",
                  "type": "text",
                  "createdAt": "2026-11-23T21:11:04+08:00",
                  "updatedAt": "2026-11-23T21:11:04+08:00",
                  "text": {}
                }
              ],
              "behavior": {}
            }
            """);

        SceneLibraryLoadResult loaded = SceneLibraryStore.Load(path);

        Assert.Null(loaded.Error);
        Assert.True(loaded.Repaired);
        Assert.NotNull(loaded.BackupPath);
        Assert.Equal(
            2,
            loaded.Library.Scenes.Select(scene => scene.Id).Distinct().Count());
        Assert.Equal(
            "11111111-1111-1111-1111-111111111111",
            loaded.Library.ActiveSceneId);
    }

    [Fact]
    public void SaveFailure_LeavesOriginalFileUntouched()
    {
        using TestDirectory directory = new();
        string path = directory.GetPath("library.json");
        File.WriteAllText(path, LibraryWithUnknownData);
        string original = File.ReadAllText(path);
        SceneLibrary library = SceneLibrary.CreateDefault();

        using (FileStream held = new(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read))
        {
            Exception? error = Record.Exception(
                () => SceneLibraryStore.Save(path, library));
            Assert.NotNull(error);
            Assert.True(
                error is IOException || error is UnauthorizedAccessException,
                "Unexpected save failure: " + error);
        }

        Assert.Equal(original, File.ReadAllText(path));
        Assert.Empty(Directory.GetFiles(directory.Root, "*.tmp"));
    }

    [Fact]
    public void LegacySettings_AreImportedIntoInitialLibrary()
    {
        using TestDirectory directory = new();
        File.WriteAllText(
            directory.GetPath("NightFlipClock/settings.json"),
            """
            {
              "animateFlips": false,
              "showMedia": false,
              "dimAtNight": true
            }
            """);
        File.WriteAllText(
            directory.GetPath("QuietScreenSaver/settings.json"),
            """
            {
              "emoji": "☕",
              "title": "休息一下",
              "description": "马上回来",
              "emojiScale": 1.2,
              "titleScale": 1.1,
              "descriptionScale": 0.9
            }
            """);

        SceneLibrary library = SceneLibraryStore.BuildInitialLibrary(directory.Root);

        Assert.Equal(2, library.Scenes.Count);
        Assert.False(library.Scenes[0].FlipClock!.AnimateFlips);
        Assert.False(library.Scenes[0].FlipClock!.ShowMedia);
        Assert.True(library.Scenes[0].FlipClock!.DimAtNight);
        Assert.Equal("☕", library.Scenes[1].Text!.Emoji);
        Assert.Equal("休息一下", library.Scenes[1].Text!.Title);
        Assert.Equal(library.Scenes[0].Id, library.ActiveSceneId);
    }

    [Fact]
    public void QuietScreenLibraryOverride_UsesExplicitTempPath()
    {
        using TestDirectory directory = new();
        string path = directory.GetPath("override/library.json");
        string? previous = Environment.GetEnvironmentVariable(
            QuietScreenRuntime.LibraryPathEnvironmentVariable);
        Environment.SetEnvironmentVariable(
            QuietScreenRuntime.LibraryPathEnvironmentVariable,
            path);

        try
        {
            SceneLibraryLoadResult loaded = SceneLibraryStore.Load();

            Assert.Equal(Path.GetFullPath(path), loaded.Path);
            Assert.True(File.Exists(path));
            Assert.Equal(SceneLibrary.CurrentVersion, loaded.Library.Version);
        }
        finally
        {
            Environment.SetEnvironmentVariable(
                QuietScreenRuntime.LibraryPathEnvironmentVariable,
                previous);
        }
    }

    [Fact]
    public void Validation_ReportsUnknownTypeAsWarning()
    {
        SceneLibrary library = SceneLibrary.CreateDefault();
        library.Scenes.Add(new SceneDefinition
        {
            Id = Guid.NewGuid().ToString("D"),
            Name = "未知",
            Type = "future",
            CreatedAt = "2026-11-23T21:11:04+08:00",
            UpdatedAt = "2026-11-23T21:11:04+08:00"
        });
        library.Normalize();

        var issues = SceneValidation.Validate(library);

        Assert.Contains(
            issues,
            issue => issue.Severity == SceneValidationSeverity.Warning &&
                issue.Path.EndsWith(".type", StringComparison.Ordinal));
        Assert.DoesNotContain(
            issues,
            issue => issue.Severity == SceneValidationSeverity.Error);
    }
}
