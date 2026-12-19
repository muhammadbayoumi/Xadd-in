using System;
using System.Drawing;
using Oxygen.Tokens;

namespace mbi.platform.designsystem
{
    /// <summary>
    /// How a pack's translucent role is drawn with GDI+, which fills opaque: laid over what is under it. The one blend the
    /// window's colours (<c>WindowTheme</c>), the drawing palettes (<c>DrawingPalettes</c>) and the table editor's colours
    /// (<c>TableEditorColours</c>) all use, and the one reading of a pack's darkness.
    /// </summary>
    internal static class PackColours
    {
        /// <summary>
        /// Whether <paramref name="pack"/> is a dark pack: the one reading of the pack's <c>appearance</c> token, which the
        /// window, the drawing palettes and the table editor all go through.
        /// </summary>
        internal static bool IsDark(Pack pack) => pack.Appearance == "dark";

        /// <summary><paramref name="over"/> laid over <paramref name="under"/> by its alpha; an opaque colour is itself.</summary>
        internal static Color Over(Color under, Color over)
        {
            if (over.A == 255) return over;
            float a = over.A / 255f;
            return Color.FromArgb(
                (int)Math.Round(over.R * a + under.R * (1 - a)),
                (int)Math.Round(over.G * a + under.G * (1 - a)),
                (int)Math.Round(over.B * a + under.B * (1 - a)));
        }

        /// <summary>WCAG 2.2's contrast ratio of two opaque colours, (L1 + 0.05) / (L2 + 0.05), from 1 to 21.</summary>
        internal static double ContrastRatio(Color a, Color b)
        {
            double la = Luminance(a), lb = Luminance(b);
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }

        /// <summary>WCAG 2.2's relative luminance of an sRGB colour.</summary>
        private static double Luminance(Color c) => 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);

        private static double Linear(int channel)
        {
            double s = channel / 255.0;
            return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
    }
}
