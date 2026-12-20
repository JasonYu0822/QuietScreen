using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace QuietScreen
{
    public static class SceneText
    {
        public const double MinimumScale = 0.65;
        public const double MaximumScale = 1.75;
        public const int MaximumNameLength = 80;
        public const int MaximumEmojiLength = 32;
        public const int MaximumTitleLength = 200;
        public const int MaximumDescriptionLength = 2000;

        public static string NormalizeSingleLine(
            string value,
            int maximumLength)
        {
            string normalized = NormalizeText(value)
                .Replace('\r', ' ')
                .Replace('\n', ' ')
                .Trim();
            return Truncate(normalized, maximumLength);
        }

        public static string NormalizeText(string value)
        {
            if (value == null)
            {
                return String.Empty;
            }

            string normalized = value
                .Replace("\r\n", "\n")
                .Replace("\r", "\n")
                .Replace("\u00a0", " ");

            return Regex.Replace(normalized, "\\n{4,}", "\n\n\n");
        }

        public static string Truncate(string value, int maximumLength)
        {
            if (value == null)
            {
                return String.Empty;
            }

            if (value.Length <= maximumLength)
            {
                return value;
            }

            int length = maximumLength;
            if (length > 0 && Char.IsHighSurrogate(value[length - 1]))
            {
                length--;
            }

            return value.Substring(0, length);
        }

        public static double NormalizeScale(double value)
        {
            if (Double.IsNaN(value) ||
                Double.IsInfinity(value) ||
                value <= 0)
            {
                return 1.0;
            }

            return Math.Min(
                Math.Max(value, MinimumScale),
                MaximumScale);
        }

        public static int NormalizeIdleMinutes(int value)
        {
            if (value <= 0)
            {
                return 10;
            }

            return Math.Min(Math.Max(value, 1), 720);
        }

        public static string FormatTimestamp(DateTimeOffset value)
        {
            return value.ToString("O", CultureInfo.InvariantCulture);
        }

        public static string TimestampNow()
        {
            return FormatTimestamp(DateTimeOffset.Now);
        }

        public static DateTimeOffset ParseTimestamp(string value)
        {
            DateTimeOffset parsed;
            if (!String.IsNullOrWhiteSpace(value) &&
                DateTimeOffset.TryParse(
                    value,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AllowWhiteSpaces,
                    out parsed))
            {
                return parsed;
            }

            return DateTimeOffset.MinValue;
        }
    }
}
