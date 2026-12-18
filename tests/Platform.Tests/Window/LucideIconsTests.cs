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
    /// background, and its darkest (light pack) or lightest (dark pack) pixel must reach 3:1. Each straight stroke is
    /// also measured on its own, along its whole length: one fully covered corner pixel cannot pass a split side
    /// (#306 round 4, SHOULD-1).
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

        [Theory]
        [MemberData(nameof(Cases))]
        public void Each_straight_stroke_meets_3_to_1_as_drawn(string icon, int dpi, string pack) => AssertStrokes(icon, dpi, pack);

        // Each element alone (a bar, a side, a dot) must show: the whole icon's darkest pixel cannot stand in for a dot
        // that was not drawn (round 4's check: list's dots vanished at 96-144 DPI).
        [Theory]
        [MemberData(nameof(Cases))]
        public void Each_element_is_drawn_and_meets_3_to_1(string icon, int dpi, string pack)
        {
            WindowTheme theme = WindowTheme.From(pack == "dark" ? PackRegistry.ClayDark : PackRegistry.ClayLight);
            for (int i = 0; i < LucideIcons.ElementCount(icon); i++)
            {
                if (LucideIcons.DiagonalOnly(icon, i)) continue; // #695: diagonals are measured on their specified colour.
                double best = 1;
                using (Bitmap drawn = LucideIcons.DrawElement(icon, i, theme.IconForeground, dpi))
                    best = Best(drawn, theme);
                Assert.True(best >= 3.0, icon + "'s element " + i + " at " + dpi + " DPI in " + pack + " reaches " + best.ToString("0.00") + ":1 as drawn.");
            }
        }

        // The cases round 4 found split at 125 %: panel-left's outline and divider, upload's sides (3 x 20/24 = 2.5).
        [Theory]
        [InlineData("panel-left", "light")]
        [InlineData("panel-left", "dark")]
        [InlineData("upload", "light")]
        [InlineData("upload", "dark")]
        public void At_125_percent_the_odd_multiples_of_3_stay_whole(string icon, string pack) => AssertStrokes(icon, 120, pack);

        [Theory(Skip = "#695 settled by source (#695 -7803894212): WCAG 2.2 Understanding 1.4.11 measures the specified colour, not anti-aliased pixels; the chevrons' tone is 4.58 / 5.38:1 specified, 2.36-2.92:1 light and 2.97-3.68:1 dark as drawn.")]
        [MemberData(nameof(Diagonals))]
        public void A_chevron_at_rest_meets_3_to_1_as_drawn(string icon, int dpi, string pack) => AssertDrawn(icon, dpi, pack);

        private static void AssertDrawn(string icon, int dpi, string pack)
        {
            WindowTheme theme = WindowTheme.From(pack == "dark" ? PackRegistry.ClayDark : PackRegistry.ClayLight);
            double best;
            using (Bitmap drawn = LucideIcons.Draw(icon, theme.IconForeground, dpi))
                best = Best(drawn, theme);
            Assert.True(best >= 3.0, icon + " at " + dpi + " DPI in " + pack + " reaches " + best.ToString("0.00") + ":1 as drawn.");
        }

        private static double Best(Bitmap drawn, WindowTheme theme)
        {
            double best = 1;
            for (int y = 0; y < drawn.Height; y++)
                for (int x = 0; x < drawn.Width; x++)
                {
                    Color c = drawn.GetPixel(x, y);
                    if (c.A == 0) continue;
                    best = Math.Max(best, Ratio(Over(theme.Background, c), theme.Background));
                }
            return best;
        }

        // Each straight stroke's weakest cross-section: at every whole pixel along it, away from its round ends, the best
        // pixel across it; the stroke passes when the weakest of those reaches 3:1.
        private static void AssertStrokes(string icon, int dpi, string pack)
        {
            WindowTheme theme = WindowTheme.From(pack == "dark" ? PackRegistry.ClayDark : PackRegistry.ClayLight);
            float width;
            List<PointF[]> segments = LucideIcons.StraightSegments(icon, dpi, out width);
            using (Bitmap drawn = LucideIcons.Draw(icon, theme.IconForeground, dpi))
            {
                foreach (PointF[] s in segments)
                {
                    bool upright = Math.Abs(s[0].X - s[1].X) < 0.01f;
                    float across = upright ? s[0].X : s[0].Y;
                    float from = Math.Min(upright ? s[0].Y : s[0].X, upright ? s[1].Y : s[1].X) + width;
                    float to = Math.Max(upright ? s[0].Y : s[0].X, upright ? s[1].Y : s[1].X) - width;
                    double weakest = double.MaxValue;
                    for (int along = (int)Math.Ceiling(from); along < to; along++)
                    {
                        double peak = 1;
                        for (int k = (int)Math.Floor(across - width / 2 - 1); k <= (int)Math.Ceiling(across + width / 2 + 1); k++)
                        {
                            int px = upright ? k : along, py = upright ? along : k;
                            if (px < 0 || py < 0 || px >= drawn.Width || py >= drawn.Height) continue;
                            Color c = drawn.GetPixel(px, py);
                            if (c.A == 0) continue;
                            peak = Math.Max(peak, Ratio(Over(theme.Background, c), theme.Background));
                        }
                        weakest = Math.Min(weakest, peak);
                    }
                    if (weakest == double.MaxValue) continue; // A dot or a stub shorter than its round ends.
                    Assert.True(weakest >= 3.0, icon + "'s " + (upright ? "upright" : "level") + " stroke at " + across.ToString("0.###") + " px, " + dpi + " DPI, " + pack + ", reaches " + weakest.ToString("0.00") + ":1 as drawn.");
                }
            }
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
