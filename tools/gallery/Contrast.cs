using System;
using System.Drawing;

namespace mbi.gallery
{
    /// <summary>
    /// The WCAG 2.2 contrast ratio, which every state colour of every surface is held to: 4.5:1 for text,
    /// 3:1 for icons and borders (design profile, section 2: every pack meets WCAG 2.2 AA).
    /// </summary>
    public static class Contrast
    {
        public const double MinimumForText = 4.5;

        public const double MinimumForGraphics = 3.0;

        /// <summary>(L1 + 0.05) / (L2 + 0.05), L1 the lighter colour's relative luminance; from 1 to 21.</summary>
        public static double Ratio(Color first, Color second)
        {
            if (first.A != 255 || second.A != 255)
                throw new ArgumentException("Contrast is defined between opaque colours; blend a translucent colour onto what is behind it first.");

            double a = RelativeLuminance(first);
            double b = RelativeLuminance(second);
            return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
        }

        /// <summary>WCAG 2.2's relative luminance of an sRGB colour.</summary>
        public static double RelativeLuminance(Color colour) =>
            0.2126 * Linear(colour.R) + 0.7152 * Linear(colour.G) + 0.0722 * Linear(colour.B);

        private static double Linear(byte channel)
        {
            double s = channel / 255.0;
            return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
    }
}
