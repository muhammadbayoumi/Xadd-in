using System;
using System.Drawing;

namespace mbi.platform.designsystem
{
    /// <summary>
    /// How a pack's translucent role is drawn with GDI+, which fills opaque: laid over what is under it. The one blend the
    /// window's colours (<c>WindowTheme</c>) and the drawing palettes (<c>DrawingPalettes</c>) both use.
    /// </summary>
    internal static class PackColours
    {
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
    }
}
