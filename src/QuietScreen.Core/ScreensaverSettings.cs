using System;
using System.Globalization;

namespace QuietScreen
{
    public static class ScreensaverAccentColors
    {
        public const string FollowSystem = "system";

        public static bool IsKnown(string value)
        {
            return String.Equals(
                    value,
                    FollowSystem,
                    StringComparison.Ordinal) ||
                IsHexadecimalColor(value);
        }

        public static bool IsHexadecimalColor(string value)
        {
            byte red;
            byte green;
            byte blue;
            return TryParseColor(value, out red, out green, out blue);
        }

        public static bool TryParseColor(
            string value,
            out byte red,
            out byte green,
            out byte blue)
        {
            red = 0;
            green = 0;
            blue = 0;
            if (value == null || value.Length != 7 || value[0] != '#')
            {
                return false;
            }

            for (int index = 1; index < value.Length; index++)
            {
                if (!Uri.IsHexDigit(value[index]))
                {
                    return false;
                }
            }

            red = Byte.Parse(
                value.Substring(1, 2),
                NumberStyles.HexNumber,
                CultureInfo.InvariantCulture);
            green = Byte.Parse(
                value.Substring(3, 2),
                NumberStyles.HexNumber,
                CultureInfo.InvariantCulture);
            blue = Byte.Parse(
                value.Substring(5, 2),
                NumberStyles.HexNumber,
                CultureInfo.InvariantCulture);
            return true;
        }

        public static string FormatColor(byte red, byte green, byte blue)
        {
            return "#" +
                red.ToString("X2", CultureInfo.InvariantCulture) +
                green.ToString("X2", CultureInfo.InvariantCulture) +
                blue.ToString("X2", CultureInfo.InvariantCulture);
        }

        public static string Normalize(string value)
        {
            if (String.Equals(
                value,
                FollowSystem,
                StringComparison.Ordinal))
            {
                return FollowSystem;
            }

            byte red;
            byte green;
            byte blue;
            if (!TryParseColor(value, out red, out green, out blue))
            {
                return FollowSystem;
            }

            return FormatColor(red, green, blue);
        }
    }

    public static class ScreensaverColorModes
    {
        public const string Auto = "auto";
        public const string Light = "light";
        public const string Dark = "dark";

        public static bool IsKnown(string value)
        {
            return String.Equals(value, Auto, StringComparison.Ordinal) ||
                String.Equals(value, Light, StringComparison.Ordinal) ||
                String.Equals(value, Dark, StringComparison.Ordinal);
        }

        public static string Normalize(string value)
        {
            return IsKnown(value) ? value : Auto;
        }
    }

    public static class ScreensaverMouseCloseModes
    {
        public const string Move = "move";
        public const string Button = "button";
        public const string Click = "click";

        public static bool IsKnown(string value)
        {
            return String.Equals(value, Move, StringComparison.Ordinal) ||
                String.Equals(value, Button, StringComparison.Ordinal) ||
                String.Equals(value, Click, StringComparison.Ordinal);
        }

        public static string Normalize(string value)
        {
            return IsKnown(value) ? value : Move;
        }
    }

    public static class ScreensaverKeyboardCloseModes
    {
        public const string Any = "any";
        public const string Key = "key";

        public static bool IsKnown(string value)
        {
            return String.Equals(value, Any, StringComparison.Ordinal) ||
                String.Equals(value, Key, StringComparison.Ordinal);
        }

        public static string Normalize(string value)
        {
            return IsKnown(value) ? value : Any;
        }
    }

    public sealed class ScreensaverShortcut
    {
        internal bool IsValid { get; set; }
        public bool Control { get; internal set; }
        public bool Alt { get; internal set; }
        public bool Shift { get; internal set; }
        public bool Win { get; internal set; }
        public int VirtualKey { get; internal set; }
        public string KeyName { get; internal set; }

        public bool HasModifier
        {
            get { return Control || Alt || Shift || Win; }
        }
    }

    public static class ScreensaverInput
    {
        public const string DefaultCloseKey = "Escape";

        public static string NormalizeShortcut(string value)
        {
            ScreensaverShortcut shortcut;
            return TryParseShortcut(value, out shortcut)
                ? FormatShortcut(shortcut)
                : String.Empty;
        }

        public static bool TryParseShortcut(
            string value,
            out ScreensaverShortcut shortcut)
        {
            shortcut = null;
            if (String.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            bool control = false;
            bool alt = false;
            bool shift = false;
            bool win = false;
            string keyName = null;
            int virtualKey = 0;

            string[] parts = value.Split('+');
            for (int index = 0; index < parts.Length; index++)
            {
                string part = (parts[index] ?? String.Empty).Trim();
                if (part.Length == 0)
                {
                    return false;
                }

                if (IsModifier(part, "Ctrl", "Control"))
                {
                    control = true;
                }
                else if (IsModifier(part, "Alt"))
                {
                    alt = true;
                }
                else if (IsModifier(part, "Shift"))
                {
                    shift = true;
                }
                else if (IsModifier(part, "Win", "Windows"))
                {
                    win = true;
                }
                else if (keyName == null &&
                    TryGetVirtualKey(part, out virtualKey, out keyName))
                {
                }
                else
                {
                    return false;
                }
            }

            if (keyName == null || !(control || alt || shift || win))
            {
                return false;
            }

            shortcut = new ScreensaverShortcut();
            shortcut.IsValid = true;
            shortcut.Control = control;
            shortcut.Alt = alt;
            shortcut.Shift = shift;
            shortcut.Win = win;
            shortcut.VirtualKey = virtualKey;
            shortcut.KeyName = keyName;
            return true;
        }

        public static string FormatShortcut(ScreensaverShortcut shortcut)
        {
            if (shortcut == null || !shortcut.IsValid)
            {
                return String.Empty;
            }

            string result = String.Empty;
            if (shortcut.Control)
            {
                result += "Ctrl+";
            }

            if (shortcut.Alt)
            {
                result += "Alt+";
            }

            if (shortcut.Shift)
            {
                result += "Shift+";
            }

            if (shortcut.Win)
            {
                result += "Win+";
            }

            return result + shortcut.KeyName;
        }

        public static string NormalizeCloseKey(string value)
        {
            ScreensaverShortcut shortcut;
            return TryGetCloseShortcut(value, out shortcut)
                ? FormatShortcut(shortcut)
                : DefaultCloseKey;
        }

        public static bool TryGetCloseShortcut(
            string value,
            out ScreensaverShortcut shortcut)
        {
            int virtualKey;
            string keyName;
            if (!TryGetVirtualKey(value, out virtualKey, out keyName))
            {
                return TryParseShortcut(value, out shortcut);
            }

            shortcut = new ScreensaverShortcut
            {
                IsValid = true,
                VirtualKey = virtualKey,
                KeyName = keyName
            };
            return true;
        }

        public static string FormatShortcut(
            bool control,
            bool alt,
            bool shift,
            bool win,
            int virtualKey)
        {
            string keyName;
            if (!TryGetKeyName(virtualKey, out keyName))
            {
                return String.Empty;
            }

            ScreensaverShortcut shortcut = new ScreensaverShortcut();
            shortcut.IsValid = true;
            shortcut.Control = control;
            shortcut.Alt = alt;
            shortcut.Shift = shift;
            shortcut.Win = win;
            shortcut.VirtualKey = virtualKey;
            shortcut.KeyName = keyName;
            return FormatShortcut(shortcut);
        }

        public static bool TryGetKeyName(
            int virtualKey,
            out string keyName)
        {
            keyName = null;

            if (virtualKey >= 0x41 && virtualKey <= 0x5A)
            {
                keyName = ((char)virtualKey).ToString();
                return true;
            }

            if (virtualKey >= 0x30 && virtualKey <= 0x39)
            {
                keyName = ((char)virtualKey).ToString();
                return true;
            }

            if (virtualKey >= 0x70 && virtualKey <= 0x87)
            {
                keyName = "F" +
                    (virtualKey - 0x70 + 1).ToString(
                        System.Globalization.CultureInfo.InvariantCulture);
                return true;
            }

            string text;
            switch (virtualKey)
            {
                case 0x08:
                    text = "Backspace";
                    break;
                case 0x09:
                    text = "Tab";
                    break;
                case 0x0D:
                    text = "Enter";
                    break;
                case 0x1B:
                    text = "Escape";
                    break;
                case 0x20:
                    text = "Space";
                    break;
                case 0x21:
                    text = "PageUp";
                    break;
                case 0x22:
                    text = "PageDown";
                    break;
                case 0x23:
                    text = "End";
                    break;
                case 0x24:
                    text = "Home";
                    break;
                case 0x25:
                    text = "Left";
                    break;
                case 0x26:
                    text = "Up";
                    break;
                case 0x27:
                    text = "Right";
                    break;
                case 0x28:
                    text = "Down";
                    break;
                case 0x2E:
                    text = "Delete";
                    break;
                case 0x5B:
                case 0x5C:
                    text = "Win";
                    break;
                default:
                    return false;
            }

            keyName = text;
            return true;
        }

        public static bool TryGetCloseKeyVirtualKey(
            string value,
            out int virtualKey)
        {
            string keyName;
            return TryGetVirtualKey(value, out virtualKey, out keyName);
        }

        public static bool TryGetVirtualKey(
            string value,
            out int virtualKey,
            out string keyName)
        {
            virtualKey = 0;
            keyName = null;
            if (String.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            string text = value.Trim();
            if (text.Length == 1)
            {
                char character = Char.ToUpperInvariant(text[0]);
                if (character >= 'A' && character <= 'Z')
                {
                    virtualKey = character;
                    keyName = character.ToString();
                    return true;
                }

                if (character >= '0' && character <= '9')
                {
                    virtualKey = character;
                    keyName = character.ToString();
                    return true;
                }
            }

            if (String.Equals(text, "Escape", StringComparison.OrdinalIgnoreCase) ||
                String.Equals(text, "Esc", StringComparison.OrdinalIgnoreCase))
            {
                virtualKey = 0x1B;
                keyName = "Escape";
                return true;
            }

            if (String.Equals(text, "Space", StringComparison.OrdinalIgnoreCase))
            {
                virtualKey = 0x20;
                keyName = "Space";
                return true;
            }

            if (String.Equals(text, "Enter", StringComparison.OrdinalIgnoreCase) ||
                String.Equals(text, "Return", StringComparison.OrdinalIgnoreCase))
            {
                virtualKey = 0x0D;
                keyName = "Enter";
                return true;
            }

            if (String.Equals(text, "Tab", StringComparison.OrdinalIgnoreCase))
            {
                virtualKey = 0x09;
                keyName = "Tab";
                return true;
            }

            if (String.Equals(text, "Backspace", StringComparison.OrdinalIgnoreCase))
            {
                virtualKey = 0x08;
                keyName = "Backspace";
                return true;
            }

            if (String.Equals(text, "Delete", StringComparison.OrdinalIgnoreCase))
            {
                virtualKey = 0x2E;
                keyName = "Delete";
                return true;
            }

            if (String.Equals(text, "Home", StringComparison.OrdinalIgnoreCase))
            {
                virtualKey = 0x24;
                keyName = "Home";
                return true;
            }

            if (String.Equals(text, "End", StringComparison.OrdinalIgnoreCase))
            {
                virtualKey = 0x23;
                keyName = "End";
                return true;
            }

            if (String.Equals(text, "PageUp", StringComparison.OrdinalIgnoreCase))
            {
                virtualKey = 0x21;
                keyName = "PageUp";
                return true;
            }

            if (String.Equals(text, "PageDown", StringComparison.OrdinalIgnoreCase))
            {
                virtualKey = 0x22;
                keyName = "PageDown";
                return true;
            }

            if (String.Equals(text, "Up", StringComparison.OrdinalIgnoreCase))
            {
                virtualKey = 0x26;
                keyName = "Up";
                return true;
            }

            if (String.Equals(text, "Down", StringComparison.OrdinalIgnoreCase))
            {
                virtualKey = 0x28;
                keyName = "Down";
                return true;
            }

            if (String.Equals(text, "Left", StringComparison.OrdinalIgnoreCase))
            {
                virtualKey = 0x25;
                keyName = "Left";
                return true;
            }

            if (String.Equals(text, "Right", StringComparison.OrdinalIgnoreCase))
            {
                virtualKey = 0x27;
                keyName = "Right";
                return true;
            }

            if (text.Length >= 2 &&
                (text[0] == 'F' || text[0] == 'f'))
            {
                int functionNumber;
                if (Int32.TryParse(
                    text.Substring(1),
                    out functionNumber) &&
                    functionNumber >= 1 &&
                    functionNumber <= 24)
                {
                    virtualKey = 0x70 + functionNumber - 1;
                    keyName = "F" + functionNumber.ToString();
                    return true;
                }
            }

            return false;
        }

        private static bool IsModifier(
            string value,
            string firstName,
            string secondName)
        {
            return String.Equals(
                    value,
                    firstName,
                    StringComparison.OrdinalIgnoreCase) ||
                (secondName != null &&
                String.Equals(
                    value,
                    secondName,
                    StringComparison.OrdinalIgnoreCase));
        }

        private static bool IsModifier(
            string value,
            string name)
        {
            return String.Equals(
                value,
                name,
                StringComparison.OrdinalIgnoreCase);
        }
    }
}
