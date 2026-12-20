using System;
using System.Collections.Generic;

namespace QuietScreen
{
    public enum SceneValidationSeverity
    {
        Warning,
        Error
    }

    public sealed class SceneValidationIssue
    {
        public SceneValidationIssue(
            SceneValidationSeverity severity,
            string path,
            string message)
        {
            Severity = severity;
            Path = path ?? String.Empty;
            Message = message ?? String.Empty;
        }

        public SceneValidationSeverity Severity { get; private set; }
        public string Path { get; private set; }
        public string Message { get; private set; }
    }

    public static class SceneValidation
    {
        public static List<SceneValidationIssue> Validate(
            SceneLibrary library)
        {
            List<SceneValidationIssue> issues =
                new List<SceneValidationIssue>();

            if (library == null)
            {
                AddError(issues, "library", "场景库为空");
                return issues;
            }

            if (library.Version != SceneLibrary.CurrentVersion)
            {
                AddError(issues, "version", "version 必须为 1");
            }

            if (String.IsNullOrWhiteSpace(library.ActiveSceneId))
            {
                AddError(issues, "activeSceneId", "activeSceneId 不能为空");
            }

            if (library.Behavior == null)
            {
                AddError(issues, "behavior", "behavior 缺失");
            }
            else
            {
                if (library.Behavior.IdleMinutes < 1 ||
                    library.Behavior.IdleMinutes > 720)
                {
                    AddError(
                        issues,
                        "behavior.idleMinutes",
                        "idleMinutes 必须在 1 到 720 之间");
                }

                if (library.Behavior.DimAfterMinutesValue.HasValue &&
                    !IsDimAfterMinutesValid(
                        library.Behavior.DimAfterMinutesValue.Value))
                {
                    AddError(
                        issues,
                        "behavior.dimAfterMinutes",
                        "dimAfterMinutes 必须在 1 到 120 之间");
                }

                if (library.Behavior.ColorModeValue != null &&
                    !ScreensaverColorModes.IsKnown(
                        library.Behavior.ColorModeValue))
                {
                    AddError(
                        issues,
                        "behavior.colorMode",
                        "colorMode 必须是 auto、light 或 dark");
                }

                if (library.Behavior.AccentColorValue != null &&
                    !ScreensaverAccentColors.IsKnown(
                        library.Behavior.AccentColorValue))
                {
                    AddError(
                        issues,
                        "behavior.accentColor",
                        "accentColor 必须是 system 或 #RRGGBB");
                }

                if (library.Behavior.MonitorIds != null)
                {
                    for (int monitorIndex = 0;
                        monitorIndex <
                            library.Behavior.MonitorIds.Count;
                        monitorIndex++)
                    {
                        string monitorId =
                            library.Behavior.MonitorIds[monitorIndex];
                        if (String.IsNullOrWhiteSpace(monitorId) ||
                            monitorId.Length > 128)
                        {
                            AddError(
                                issues,
                                "behavior.monitorIds[" +
                                    monitorIndex.ToString() + "]",
                                "monitorIds 中的显示器标识不能为空且最多 128 个字符");
                        }
                    }
                }

                if (library.Behavior.MouseCloseModeValue != null &&
                    !ScreensaverMouseCloseModes.IsKnown(
                        library.Behavior.MouseCloseModeValue))
                {
                    AddError(
                        issues,
                        "behavior.mouseCloseMode",
                        "mouseCloseMode 必须是 move、button 或 click");
                }

                if (library.Behavior.KeyboardCloseModeValue != null &&
                    !ScreensaverKeyboardCloseModes.IsKnown(
                        library.Behavior.KeyboardCloseModeValue))
                {
                    AddError(
                        issues,
                        "behavior.keyboardCloseMode",
                        "keyboardCloseMode 必须是 any 或 key");
                }

                if (library.Behavior.KeyboardCloseKeyValue != null)
                {
                    ScreensaverShortcut closeShortcut;
                    if (!ScreensaverInput.TryGetCloseShortcut(
                        library.Behavior.KeyboardCloseKeyValue,
                        out closeShortcut))
                    {
                        AddError(
                            issues,
                            "behavior.keyboardCloseKey",
                            "keyboardCloseKey 不是受支持的按键或组合键");
                    }
                }

                if (library.Behavior.OpenScreensaverShortcutValue != null)
                {
                    ScreensaverShortcut shortcut;
                    if (!ScreensaverInput.TryParseShortcut(
                        library.Behavior.OpenScreensaverShortcutValue,
                        out shortcut))
                    {
                        AddError(
                            issues,
                            "behavior.openScreensaverShortcut",
                            "openScreensaverShortcut 必须包含修饰键和受支持的按键");
                    }
                }
            }

            if (library.Scenes == null || library.Scenes.Count == 0)
            {
                AddError(issues, "scenes", "scenes 至少需要一个场景");
                return issues;
            }

            HashSet<string> ids = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            SceneDefinition active = null;

            for (int index = 0; index < library.Scenes.Count; index++)
            {
                SceneDefinition scene = library.Scenes[index];
                string prefix = "scenes[" + index.ToString() + "]";

                if (scene == null)
                {
                    AddError(issues, prefix, "场景不能为空");
                    continue;
                }

                Guid sceneId;
                if (!Guid.TryParse(scene.Id, out sceneId))
                {
                    AddError(issues, prefix + ".id", "id 必须是 GUID");
                }
                else if (!ids.Add(sceneId.ToString("D")))
                {
                    AddError(issues, prefix + ".id", "id 重复");
                }

                if (String.IsNullOrWhiteSpace(scene.Name))
                {
                    AddError(issues, prefix + ".name", "场景名称不能为空");
                }
                else if (scene.Name.Length > SceneText.MaximumNameLength)
                {
                    AddError(
                        issues,
                        prefix + ".name",
                        "场景名称超过 80 个字符");
                }

                if (SceneText.ParseTimestamp(scene.CreatedAt) ==
                    DateTimeOffset.MinValue)
                {
                    AddError(
                        issues,
                        prefix + ".createdAt",
                        "createdAt 必须是 ISO 8601 时间");
                }

                if (SceneText.ParseTimestamp(scene.UpdatedAt) ==
                    DateTimeOffset.MinValue)
                {
                    AddError(
                        issues,
                        prefix + ".updatedAt",
                        "updatedAt 必须是 ISO 8601 时间");
                }

                if (String.Equals(
                    scene.Id,
                    library.ActiveSceneId,
                    StringComparison.OrdinalIgnoreCase))
                {
                    active = scene;
                }

                if (String.Equals(
                    scene.Type,
                    SceneTypes.FlipClock,
                    StringComparison.Ordinal))
                {
                    ValidateFlipClock(issues, scene, prefix);
                }
                else if (String.Equals(
                    scene.Type,
                    SceneTypes.Text,
                    StringComparison.Ordinal))
                {
                    ValidateText(issues, scene, prefix);
                }
                else
                {
                    AddWarning(
                        issues,
                        prefix + ".type",
                        "未知场景类型，将保留但不可激活");
                }
            }

            if (!String.IsNullOrWhiteSpace(library.ActiveSceneId))
            {
                if (active == null)
                {
                    AddError(
                        issues,
                        "activeSceneId",
                        "activeSceneId 未指向任何场景");
                }
                else if (!SceneLibrary.IsKnownType(active.Type))
                {
                    AddWarning(
                        issues,
                        "activeSceneId",
                        "当前场景类型未知，不会被激活");
                }
            }

            return issues;
        }

        private static void ValidateFlipClock(
            List<SceneValidationIssue> issues,
            SceneDefinition scene,
            string prefix)
        {
            if (scene.FlipClock == null)
            {
                AddError(issues, prefix + ".flipClock", "flipClock 缺失");
                return;
            }

        }

        private static void ValidateText(
            List<SceneValidationIssue> issues,
            SceneDefinition scene,
            string prefix)
        {
            if (scene.Text == null)
            {
                AddError(issues, prefix + ".text", "text 缺失");
                return;
            }

            ValidateTextLength(
                issues,
                scene.Text.Emoji,
                SceneText.MaximumEmojiLength,
                prefix + ".text.emoji");
            ValidateTextLength(
                issues,
                scene.Text.Title,
                SceneText.MaximumTitleLength,
                prefix + ".text.title");
            ValidateTextLength(
                issues,
                scene.Text.Description,
                SceneText.MaximumDescriptionLength,
                prefix + ".text.description");
            ValidateScale(
                issues,
                scene.Text.EmojiScale,
                prefix + ".text.emojiScale");
            ValidateScale(
                issues,
                scene.Text.TitleScale,
                prefix + ".text.titleScale");
            ValidateScale(
                issues,
                scene.Text.DescriptionScale,
                prefix + ".text.descriptionScale");
        }

        private static bool IsDimAfterMinutesValid(int value)
        {
            return value >= BehaviorSettings.MinimumDimAfterMinutes &&
                value <= BehaviorSettings.MaximumDimAfterMinutes;
        }

        private static void ValidateTextLength(
            List<SceneValidationIssue> issues,
            string value,
            int maximum,
            string path)
        {
            if (value != null && value.Length > maximum)
            {
                AddError(
                    issues,
                    path,
                    "文本超过 " + maximum.ToString() + " 个字符");
            }
        }

        private static void ValidateScale(
            List<SceneValidationIssue> issues,
            double value,
            string path)
        {
            if (Double.IsNaN(value) ||
                Double.IsInfinity(value) ||
                value < SceneText.MinimumScale ||
                value > SceneText.MaximumScale)
            {
                AddError(
                    issues,
                    path,
                    "字号比例必须在 0.65 到 1.75 之间");
            }
        }

        private static void AddError(
            List<SceneValidationIssue> issues,
            string path,
            string message)
        {
            issues.Add(new SceneValidationIssue(
                SceneValidationSeverity.Error,
                path,
                message));
        }

        private static void AddWarning(
            List<SceneValidationIssue> issues,
            string path,
            string message)
        {
            issues.Add(new SceneValidationIssue(
                SceneValidationSeverity.Warning,
                path,
                message));
        }
    }
}
