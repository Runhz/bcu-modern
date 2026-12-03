using System;
using System.Windows.Media;

namespace BulkCrapUninstaller.Wpf.Services
{
    public sealed class StyleBPalette
    {
        public string Frame { get; init; } = string.Empty;
        public string Surface { get; init; } = string.Empty;
        public string Border { get; init; } = string.Empty;
        public string TextPrimary { get; init; } = string.Empty;
        public string TextMuted { get; init; } = string.Empty;
        public string Accent { get; init; } = string.Empty;
        public string AccentFg { get; init; } = string.Empty;
        public string Danger { get; init; } = string.Empty;
        public string DangerFg { get; init; } = "#FFFFFF";
        public string DangerText { get; init; } = string.Empty;
        public string Selected { get; init; } = string.Empty;
    }

    public static class StyleBThemeTokens
    {
        public static StyleBPalette Light { get; } = new()
        {
            Frame = "#FAFAFA",
            Surface = "#FFFFFF",
            Border = "#E4E4E7",
            TextPrimary = "#18181B",
            TextMuted = "#71717A",
            Accent = "#18181B",
            AccentFg = "#FFFFFF",
            Danger = "#DC2626",
            DangerFg = "#FFFFFF",
            DangerText = "#DC2626",
            Selected = "#ECEEFB"
        };

        public static StyleBPalette Dark { get; } = new()
        {
            Frame = "#0D0E11",
            Surface = "#14151A",
            Border = "#262830",
            TextPrimary = "#F4F4F5",
            TextMuted = "#9396A5",
            Accent = "#5E6AD2",
            AccentFg = "#FFFFFF",
            Danger = "#DC2626",
            DangerFg = "#FFFFFF",
            DangerText = "#F87171",
            Selected = "#23263B"
        };

        public static StyleBPalette GetPalette(bool isDark) => isDark ? Dark : Light;

        public static Color ParseColor(string hex)
        {
            return (Color)ColorConverter.ConvertFromString(hex);
        }

        public static int ToColorRef(string hex)
        {
            var c = ParseColor(hex);
            return c.R | (c.G << 8) | (c.B << 16);
        }

        /// <summary>
        /// Compute WCAG 2.1 contrast ratio between two hex colors.
        /// </summary>
        public static double ComputeContrastRatio(string foregroundHex, string backgroundHex)
        {
            var l1 = RelativeLuminance(ParseColor(foregroundHex));
            var l2 = RelativeLuminance(ParseColor(backgroundHex));
            var lighter = Math.Max(l1, l2);
            var darker = Math.Min(l1, l2);
            return (lighter + 0.05) / (darker + 0.05);
        }

        private static double RelativeLuminance(Color c)
        {
            static double Channel(byte value)
            {
                var srgb = value / 255.0;
                return srgb <= 0.03928 ? srgb / 12.92 : Math.Pow((srgb + 0.055) / 1.055, 2.4);
            }

            return 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
        }
    }
}
