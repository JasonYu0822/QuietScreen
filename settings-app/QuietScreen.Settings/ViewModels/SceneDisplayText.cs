using System;
using System.Globalization;
using QuietScreen;

namespace QuietScreenSettings.ViewModels
{
    internal static class SceneDisplayText
    {
        internal static string GetTypeLabel(SceneDefinition scene)
        {
            if (scene == null)
            {
                return "—";
            }

            if (String.Equals(
                scene.Type,
                SceneTypes.FlipClock,
                StringComparison.Ordinal))
            {
                return "翻页时钟";
            }

            if (String.Equals(
                scene.Type,
                SceneTypes.Text,
                StringComparison.Ordinal))
            {
                return "文字留言";
            }

            if (String.IsNullOrWhiteSpace(scene.Type))
            {
                return "未知";
            }

            return "未知 · " + scene.Type;
        }

        internal static string GetUpdatedText(SceneDefinition scene)
        {
            DateTimeOffset updated = scene == null
                ? DateTimeOffset.MinValue
                : SceneText.ParseTimestamp(scene.UpdatedAt);
            if (updated == DateTimeOffset.MinValue)
            {
                return "—";
            }

            return updated.ToLocalTime().ToString(
                "yyyy-MM-dd HH:mm",
                CultureInfo.CurrentCulture);
        }
    }
}
