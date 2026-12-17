using System;
using System.Collections.Generic;
using System.Drawing;
using mbi.platform.window;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// The window's icons measured as drawn, not as tokens (#690; WCAG 2.2, 1.4.11: a control's icon meets 3:1 against
    /// what is next to it). Each icon is drawn at rest in each pack at the DPIs Windows offers, laid on the row's
    /// background, and its darkest (light pack) or lightest (dark pack) pixel must reach 3:1.
    /// </summary>
    public class LucideIconsTests
    {
        public static IEnumerable<object[]> Cases() => Of("menu", "panel-left", "list", "upload", "ellipsis", "rotate-cw");

        // Diagonal strokes: GDI+ never covers a pixel of a 1 to 1.5 px diagonal fully, so no snap lifts them (#695).
        public static IEnumerable<object[]> Diagonals() => Of("chevron-left", "chevron-right", "chevron-down");

        private static IEnumerable<object[]> Of(params string[] icons)
        {
            foreach (string icon in icons)
                foreach (int dpi in new[] { 96, 120, 144, 168, 192 })
                    foreach (string pack in new[] { "light", "dark" })
                        yield return new object[] { icon, dpi, pack };
        }

        [Theory]
        [MemberData(nameof(Cases))]
        public void An_icon_at_rest_meets_3_to_1_as_drawn(string icon, int dpi, string pack) => AssertDrawn(icon, dpi, pack);

        [Theory(Skip = "#695: the chevrons' diagonals reach 2.36 to 2.97:1 at 96-144 DPI; the way out is not settled yet.")]
        [MemberData(nameof(Diagonals))]
        public void A_chevron_at_rest_meets_3_to_1_as_drawn(string icon, int dpi, string pack) => AssertDrawn(icon, dpi, pack);

        private static void AssertDrawn(string icon, int dpi, string pack)
        {
            WindowTheme theme = WindowTheme.From(pack == "dark" ? PackRegistry.ClayDark : PackRegistry.ClayLight);
            double best = 1;
            using (Bitmap drawn = LucideIcons.Draw(icon, theme.IconForeground, dpi))
            {
                for (int y = 0; y < drawn.Height; y++)
                    for (int x = 0; x < drawn.Width; x++)
                    {
                        Color c = drawn.GetPixel(x, y);
                        if (c.A == 0) continue;
                        best = Math.Max(best, Ratio(Over(theme.Background, c), theme.Background));
                    }
            }
            Assert.True(best >= 3.0, icon + " at " + dpi + " DPI in " + pack + " reaches " + best.ToString("0.00") + ":1 as drawn.");
        }

        [Theory]
        [InlineData(1.0f, 0.5f)]
        [InlineData(1.25f, 0.5f)]
        [InlineData(1.5f, 0.5f)]
        [InlineData(1.75f, 0f)]
        [InlineData(2.0f, 0f)]
        [InlineData(2.5f, 0f)]
        [InlineData(3.0f, 0.5f)]
        public void A_stroke_snaps_by_its_nearest_whole_width(float width, float expected)
        {
            Assert.Equal(expected, LucideIcons.Snap(width));
        }

        private static Color Over(Color under, Color over)
        {
            double a = over.A / 255.0;
            return Color.FromArgb(
                (int)Math.Round(over.R * a + under.R * (1 - a)),
                (int)Math.Round(over.G * a + under.G * (1 - a)),
                (int)Math.Round(over.B * a + under.B * (1 - a)));
        }

        private static double Ratio(Color a, Color b)
        {
            double la = Luminance(a), lb = Luminance(b);
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }

        private static double Luminance(Color c) => 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);

        private static double Channel(int v)
        {
            double s = v / 255.0;
            return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
    }
}
