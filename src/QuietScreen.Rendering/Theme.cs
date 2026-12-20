using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace QuietScreen
{
    internal static class Theme
    {
        internal static readonly Color InkColor =
            Color.FromRgb(247, 247, 244);

        internal static readonly Brush Ink = FrozenBrush(InkColor);
        internal static readonly Brush Muted = FrozenBrush(
            Color.FromArgb(179, 247, 247, 244));
        internal static readonly Brush Faint = FrozenBrush(
            Color.FromArgb(82, 247, 247, 244));

        internal static readonly FontFamily UiFont = new FontFamily(
            "Microsoft YaHei UI, Microsoft YaHei, Segoe UI");

        internal static readonly FontFamily Sans = new FontFamily(
            "Microsoft YaHei UI, Microsoft YaHei, Segoe UI");

        internal static readonly FontFamily Serif = new FontFamily(
            "SimSun, Songti SC, Microsoft YaHei");

        internal static readonly FontFamily Emoji = new FontFamily(
            "Segoe UI Emoji");

        internal static readonly FontFamily NumberFont = new FontFamily(
            "Bahnschrift");

        internal static SolidColorBrush FrozenBrush(Color color)
        {
            SolidColorBrush brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        internal static SolidColorBrush Brush(Color color)
        {
            SolidColorBrush brush = new SolidColorBrush(color);
            if (brush.CanFreeze)
            {
                brush.Freeze();
            }
            return brush;
        }

        internal static DropShadowEffect Shadow(
            Color color,
            double blurRadius,
            double depth,
            double direction)
        {
            DropShadowEffect effect = new DropShadowEffect
            {
                Color = color,
                BlurRadius = blurRadius,
                ShadowDepth = depth,
                Direction = direction,
                Opacity = 1.0
            };
            effect.Freeze();
            return effect;
        }
    }
}
