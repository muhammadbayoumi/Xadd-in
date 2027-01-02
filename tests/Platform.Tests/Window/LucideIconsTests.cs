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
        public static IEnumerable<object[]> Cases() => Of("menu", "panel-left", "list", "upload", "ellipsis", "rotate-cw", "rebarx");

        // Diagonal strokes: GDI+ never covers a pixel of a 1 to 1.5 px diagonal fully, so no snap lifts them (#695).
        public static IEnumerable<object[]> Diagonals() => Of("chevron-left", "chevron-right", "chevron-down");

        private static IEnumerable<string> AllIcons => LucideIcons.Names;

        [Fact]
        public void The_frame_can_draw_every_shape_and_receives_its_own_copy()
        {
            Assert.Equal(5, LucideIcons.ShapesOf("rebarx").Count);
            Assert.Equal(3, LucideIcons.ShapesOf("menu").Count);
            Assert.NotSame(LucideIcons.ShapesOf("menu"), LucideIcons.ShapesOf("menu"));
            Assert.Empty(LucideIcons.ShapesOf("none"));
            Assert.Empty(LucideIcons.ShapesOf(null));
            foreach (string name in AllIcons)
                foreach (string shape in LucideIcons.ShapesOf(name))
                    Assert.Contains(shape.Split(' ')[0], new[] { "path", "polyline", "line", "circle", "rect" });
        }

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

        // The bitmap is the slot's size as every other part rounds it (DpiScale, half away from zero): at 99 DPI 16 is
        // 16.5 device pixels, which DpiScale makes 17 and a banker's or truncating round would make 16 (#823's gate).
        [Theory]
        [InlineData(96, 16)]
        [InlineData(99, 17)]
        [InlineData(120, 20)]
        [InlineData(144, 24)]
        [InlineData(150, 25)]
        public void An_icon_is_drawn_at_the_size_DpiScale_gives(int dpi, int expected)
        {
            using (Bitmap drawn = LucideIcons.Draw("menu", Color.Black, dpi))
            {
                Assert.Equal(expected, drawn.Width);
                Assert.Equal(expected, drawn.Height);
                Assert.Equal(mbi.platform.hosting.DpiScale.ToPixels(LucideIcons.Size, dpi), drawn.Width);
            }
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-96)]
        public void A_DPI_of_zero_or_less_is_refused(int dpi)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => LucideIcons.Draw("menu", Color.Black, dpi));
        }

        // Each element lies where its SVG puts it (lucide-static@0.436.0), worked out by hand from the SVG, not read back
        // from the code: rotate-cw's arc of radius 9 from (21,12) to (12,3), large and clockwise, is centred on (12,12),
        // so it spans 3 to 21 both ways; upload's H5 is absolute, so its base runs from 3 to 21. A flipped arc centre or
        // a relative H moves a bound (#823's gate, tests SHOULD-2).
        public static IEnumerable<object[]> ElementBounds()
        {
            yield return new object[] { "menu", 0, 4f, 12f, 20f, 12f };
            yield return new object[] { "menu", 1, 4f, 6f, 20f, 6f };
            yield return new object[] { "menu", 2, 4f, 18f, 20f, 18f };
            yield return new object[] { "panel-left", 0, 3f, 3f, 21f, 21f };
            yield return new object[] { "panel-left", 1, 9f, 3f, 9f, 21f };
            yield return new object[] { "chevron-left", 0, 9f, 6f, 15f, 18f };
            yield return new object[] { "chevron-right", 0, 9f, 6f, 15f, 18f };
            yield return new object[] { "chevron-down", 0, 6f, 9f, 18f, 15f };
            yield return new object[] { "upload", 0, 3f, 15f, 21f, 21f };
            yield return new object[] { "upload", 1, 7f, 3f, 17f, 8f };
            yield return new object[] { "upload", 2, 12f, 3f, 12f, 15f };
            yield return new object[] { "list", 0, 8f, 6f, 21f, 6f };
            yield return new object[] { "list", 1, 8f, 12f, 21f, 12f };
            yield return new object[] { "list", 2, 8f, 18f, 21f, 18f };
            yield return new object[] { "list", 3, 3f, 6f, 3.01f, 6f };
            yield return new object[] { "list", 4, 3f, 12f, 3.01f, 12f };
            yield return new object[] { "list", 5, 3f, 18f, 3.01f, 18f };
            yield return new object[] { "ellipsis", 0, 11f, 11f, 13f, 13f };
            yield return new object[] { "ellipsis", 1, 18f, 11f, 20f, 13f };
            yield return new object[] { "ellipsis", 2, 4f, 11f, 6f, 13f };
            yield return new object[] { "rotate-cw", 0, 3f, 3f, 21f, 21f };
            yield return new object[] { "rotate-cw", 1, 16f, 3f, 21f, 8f };
            // B1a's (W-S6 part 2b). An arc's extent is its centre plus its radius: a chord c under radius r puts the
            // centre sqrt(r² - (c/2)²) from it, on the side the sweep leaves.
            yield return new object[] { "plus", 0, 5f, 12f, 19f, 12f };
            yield return new object[] { "plus", 1, 12f, 5f, 12f, 19f };
            yield return new object[] { "search", 0, 3f, 3f, 19f, 19f };
            yield return new object[] { "search", 1, 16.7f, 16.7f, 21f, 21f };
            yield return new object[] { "list-filter", 0, 3f, 6f, 21f, 6f };
            yield return new object[] { "list-filter", 1, 7f, 12f, 17f, 12f };
            yield return new object[] { "list-filter", 2, 10f, 18f, 14f, 18f };
            yield return new object[] { "lock", 0, 3f, 11f, 21f, 22f };
            yield return new object[] { "lock", 1, 7f, 2f, 17f, 11f };
            yield return new object[] { "undo-2", 0, 4f, 4f, 9f, 14f };
            yield return new object[] { "undo-2", 1, 4f, 9f, 20f, 20f };
            yield return new object[] { "redo-2", 0, 15f, 4f, 20f, 14f };
            yield return new object[] { "redo-2", 1, 4f, 9f, 20f, 20f };
            yield return new object[] { "archive", 0, 2f, 3f, 22f, 8f };
            yield return new object[] { "archive", 1, 4f, 8f, 20f, 21f };
            yield return new object[] { "archive", 2, 10f, 12f, 14f, 12f };
            // r 1 over a 1.74 chord: 0.493 from it, so 1.993 and 22.007; r 2 over a 2 chord: 1.732, so 22.008 and 1.992.
            yield return new object[] { "layers-2", 0, 1.993f, 12f, 22.007f, 22.008f };
            yield return new object[] { "layers-2", 1, 1.993f, 1.992f, 22.007f, 14.008f };
            yield return new object[] { "unplug", 0, 19f, 2f, 22f, 5f };
            yield return new object[] { "unplug", 1, 2f, 19f, 5f, 22f };
            // r 2.4 over a 3.4 chord: 1.694 from it, so 21.006 and 2.994.
            yield return new object[] { "unplug", 2, 2.994f, 12f, 12f, 21.006f };
            yield return new object[] { "unplug", 3, 7.5f, 11f, 10f, 13.5f };
            yield return new object[] { "unplug", 4, 10.5f, 14f, 13f, 16.5f };
            yield return new object[] { "unplug", 5, 12f, 2.994f, 21.006f, 12f };
            // C's banners (W-S6 part 3, #903).
            yield return new object[] { "info", 0, 2f, 2f, 22f, 22f };
            yield return new object[] { "info", 1, 12f, 12f, 12f, 16f };
            yield return new object[] { "info", 2, 12f, 8f, 12.01f, 8f };
            // r 2 over the 3.47 chord from (2.25, 18) to (4, 21): its centre 0.995 off it, at (3.985, 18.998), so 1.985 at
            // its left; the top corner's r 2 over a 3.48 chord, centre 0.985 below it, so 2.985 at its top.
            yield return new object[] { "triangle-alert", 0, 1.982f, 2.986f, 21.998f, 21f };
            yield return new object[] { "triangle-alert", 1, 12f, 9f, 12f, 13f };
            yield return new object[] { "triangle-alert", 2, 12f, 17f, 12.01f, 17f };
            yield return new object[] { "circle-x", 0, 2f, 2f, 22f, 22f };
            yield return new object[] { "circle-x", 1, 9f, 9f, 15f, 15f };
            yield return new object[] { "circle-x", 2, 9f, 9f, 15f, 15f };
            yield return new object[] { "circle-check", 0, 2f, 2f, 22f, 22f };
            yield return new object[] { "circle-check", 1, 9f, 10f, 15f, 14f };
            yield return new object[] { "x", 0, 6f, 6f, 18f, 18f };
            yield return new object[] { "x", 1, 6f, 6f, 18f, 18f };
            // D, D5 and the menus G5 and G6 (W-S6 part 4, #900). globe's lens: r 14.5 over the 20 chord puts each centre
            // 10.5 off it, so each side bulges 4, to 8 and 16. folder's two r 2 corners at the tab meet y 6 and y 3 at their
            // ends, so they stay inside; external-link's and messages-square's corners are quarter circles inside their box.
            yield return new object[] { "maximize-2", 0, 15f, 3f, 21f, 9f };
            yield return new object[] { "maximize-2", 1, 3f, 15f, 9f, 21f };
            yield return new object[] { "maximize-2", 2, 14f, 3f, 21f, 10f };
            yield return new object[] { "maximize-2", 3, 3f, 14f, 10f, 21f };
            yield return new object[] { "panel-right", 0, 3f, 3f, 21f, 21f };
            yield return new object[] { "panel-right", 1, 15f, 3f, 15f, 21f };
            yield return new object[] { "panel-top", 0, 3f, 3f, 21f, 21f };
            yield return new object[] { "panel-top", 1, 3f, 9f, 21f, 9f };
            yield return new object[] { "panel-bottom", 0, 3f, 3f, 21f, 21f };
            yield return new object[] { "panel-bottom", 1, 3f, 15f, 21f, 15f };
            yield return new object[] { "app-window", 0, 2f, 4f, 22f, 20f };
            yield return new object[] { "app-window", 1, 10f, 4f, 10f, 8f };
            yield return new object[] { "app-window", 2, 2f, 8f, 22f, 8f };
            yield return new object[] { "app-window", 3, 6f, 4f, 6f, 8f };
            yield return new object[] { "monitor", 0, 2f, 3f, 22f, 17f };
            yield return new object[] { "monitor", 1, 8f, 21f, 16f, 21f };
            yield return new object[] { "monitor", 2, 12f, 17f, 12f, 21f };
            yield return new object[] { "sun", 0, 8f, 8f, 16f, 16f };
            yield return new object[] { "sun", 1, 12f, 2f, 12f, 4f };
            yield return new object[] { "sun", 2, 12f, 20f, 12f, 22f };
            yield return new object[] { "sun", 3, 4.93f, 4.93f, 6.34f, 6.34f };
            yield return new object[] { "sun", 4, 17.66f, 17.66f, 19.07f, 19.07f };
            yield return new object[] { "sun", 5, 2f, 12f, 4f, 12f };
            yield return new object[] { "sun", 6, 20f, 12f, 22f, 12f };
            yield return new object[] { "sun", 7, 4.93f, 17.66f, 6.34f, 19.07f };
            yield return new object[] { "sun", 8, 17.66f, 4.93f, 19.07f, 6.34f };
            yield return new object[] { "moon", 0, 3f, 3f, 21f, 21f };
            yield return new object[] { "save", 0, 3f, 3f, 21f, 21f };
            yield return new object[] { "save", 1, 7f, 13f, 17f, 21f };
            yield return new object[] { "save", 2, 7f, 3f, 15f, 8f };
            yield return new object[] { "excel", 0, 1f, 6f, 13f, 18f };
            yield return new object[] { "excel", 1, 5f, 9f, 9f, 15f };
            yield return new object[] { "excel", 2, 5f, 9f, 9f, 15f };
            yield return new object[] { "excel", 3, 7f, 2f, 23f, 22f };
            yield return new object[] { "excel", 4, 17f, 2f, 17f, 22f };
            yield return new object[] { "excel", 5, 13f, 8f, 23f, 8f };
            yield return new object[] { "excel", 6, 13f, 12f, 23f, 12f };
            yield return new object[] { "excel", 7, 13f, 16f, 23f, 16f };
            yield return new object[] { "external-link", 0, 15f, 3f, 21f, 9f };
            yield return new object[] { "external-link", 1, 10f, 3f, 21f, 14f };
            yield return new object[] { "external-link", 2, 3f, 6f, 18f, 21f };
            yield return new object[] { "diff", 0, 12f, 3f, 12f, 17f };
            yield return new object[] { "diff", 1, 5f, 10f, 19f, 10f };
            yield return new object[] { "diff", 2, 5f, 21f, 19f, 21f };
            yield return new object[] { "globe", 0, 2f, 2f, 22f, 22f };
            yield return new object[] { "globe", 1, 8f, 2f, 16f, 22f };
            yield return new object[] { "globe", 2, 2f, 12f, 22f, 12f };
            yield return new object[] { "folder", 0, 2f, 3f, 22f, 20f };
            yield return new object[] { "terminal", 0, 4f, 5f, 10f, 17f };
            yield return new object[] { "terminal", 1, 12f, 19f, 20f, 19f };
            yield return new object[] { "messages-square", 0, 2f, 2f, 14f, 15f };
            yield return new object[] { "messages-square", 1, 10f, 9f, 22f, 22f };
            yield return new object[] { "chevrons-right", 0, 6f, 7f, 11f, 17f };
            yield return new object[] { "chevrons-right", 1, 13f, 7f, 18f, 17f };
            yield return new object[] { "check", 0, 4f, 6f, 20f, 17f };
            // The menus G1 and G4 (W-S6 part 5, #961): each worked out from Oxygen's SVG by a sampler written apart from the
            // drawing code (every segment, an arc by SVG 1.1's endpoint-to-centre conversion), which gives globe's rows above
            // unchanged. settings' and message-circle's arcs and megaphone's handle bulge past their ends.
            yield return new object[] { "settings", 0, 2.982f, 2f, 21.018f, 22f };
            yield return new object[] { "settings", 1, 9f, 9f, 15f, 15f };
            yield return new object[] { "gauge", 0, 12f, 10f, 16f, 14f };
            yield return new object[] { "gauge", 1, 2f, 4f, 22f, 19f };
            yield return new object[] { "circle-help", 0, 2f, 2f, 22f, 22f };
            yield return new object[] { "circle-help", 1, 9.09f, 6.996f, 14.92f, 13f };
            yield return new object[] { "circle-help", 2, 12f, 17f, 12.01f, 17f };
            yield return new object[] { "message-circle", 0, 2f, 2.992f, 21.008f, 22f };
            yield return new object[] { "log-out", 0, 3f, 3f, 9f, 21f };
            yield return new object[] { "log-out", 1, 16f, 7f, 21f, 17f };
            yield return new object[] { "log-out", 2, 9f, 12f, 21f, 12f };
            yield return new object[] { "arrow-left", 0, 5f, 5f, 12f, 19f };
            yield return new object[] { "arrow-left", 1, 5f, 12f, 19f, 12f };
            yield return new object[] { "arrow-down-to-line", 0, 12f, 3f, 12f, 17f };
            yield return new object[] { "arrow-down-to-line", 1, 6f, 11f, 18f, 17f };
            yield return new object[] { "arrow-down-to-line", 2, 5f, 21f, 19f, 21f };
            yield return new object[] { "pin", 0, 12f, 17f, 12f, 22f };
            yield return new object[] { "pin", 1, 5f, 2f, 19f, 17f };
            yield return new object[] { "pencil", 0, 2f, 2f, 22f, 21.999f };
            yield return new object[] { "pencil", 1, 15f, 5f, 19f, 9f };
            yield return new object[] { "copy", 0, 8f, 8f, 22f, 22f };
            yield return new object[] { "copy", 1, 2f, 2f, 16f, 16f };
            yield return new object[] { "megaphone", 0, 3f, 6f, 21f, 18f };
            yield return new object[] { "megaphone", 1, 5.692f, 15.2f, 11.6f, 19.008f };
            yield return new object[] { "trash-2", 0, 3f, 6f, 21f, 6f };
            yield return new object[] { "trash-2", 1, 5f, 6f, 19f, 22f };
            yield return new object[] { "trash-2", 2, 8f, 2f, 16f, 6f };
            yield return new object[] { "trash-2", 3, 10f, 11f, 10f, 17f };
            yield return new object[] { "trash-2", 4, 14f, 11f, 14f, 17f };
            // Settings' sections F2 (W-S6 part 5b, #961): each worked out from Oxygen's SVG by a sampler written apart from the
            // drawing code (every segment, S reflected, an arc by SVG 1.1's endpoint-to-centre conversion), which gives globe's
            // and megaphone's rows above unchanged.
            yield return new object[] { "user", 0, 5f, 15f, 19f, 21f };
            yield return new object[] { "user", 1, 8f, 3f, 16f, 11f };
            yield return new object[] { "credit-card", 0, 2f, 5f, 22f, 19f };
            yield return new object[] { "credit-card", 1, 2f, 10f, 22f, 10f };
            yield return new object[] { "palette", 0, 13f, 6f, 14f, 7f };
            yield return new object[] { "palette", 1, 17f, 10f, 18f, 11f };
            yield return new object[] { "palette", 2, 8f, 7f, 9f, 8f };
            yield return new object[] { "palette", 3, 6f, 12f, 7f, 13f };
            yield return new object[] { "palette", 4, 2f, 2f, 21.992f, 22f };
            yield return new object[] { "accessibility", 0, 15f, 3f, 17f, 5f };
            yield return new object[] { "accessibility", 1, 13f, 12f, 19f, 19f };
            yield return new object[] { "accessibility", 2, 5f, 5f, 13.5f, 11.5f };
            yield return new object[] { "accessibility", 3, 4.022f, 14.5f, 11.12f, 20.962f };
            yield return new object[] { "accessibility", 4, 6.88f, 11.038f, 13.978f, 17.5f };
            yield return new object[] { "concierge-bell", 0, 2f, 16f, 22f, 20f };
            yield return new object[] { "concierge-bell", 1, 4f, 8f, 20f, 16f };
            yield return new object[] { "concierge-bell", 2, 12f, 4f, 12f, 8f };
            yield return new object[] { "concierge-bell", 3, 10f, 4f, 14f, 4f };
            yield return new object[] { "bell", 0, 3f, 2f, 21f, 17f };
            yield return new object[] { "bell", 1, 10.3f, 21f, 13.7f, 22.005f };
            yield return new object[] { "shield", 0, 4f, 2f, 20f, 22.003f };
            // RebarX's mark (#1027): the bars, then the broken mass, whose quadratic curves stay inside its 3-21 box.
            yield return new object[] { "rebarx", 0, 2f, 6.5f, 16.6f, 6.5f };
            yield return new object[] { "rebarx", 1, 2f, 10.5f, 13.6f, 10.5f };
            yield return new object[] { "rebarx", 2, 6.5f, 2f, 6.5f, 14.4f };
            yield return new object[] { "rebarx", 3, 11f, 2f, 11f, 12.6f };
            yield return new object[] { "rebarx", 4, 3f, 3f, 21f, 21f };
        }

        // SVG's quadratic curve, absolute and relative, becomes the cubic with its control points two thirds of the way to the
        // one control point (SVG 1.1, 8.3.7): RebarX's mark is the first icon that uses it (#1027).
        [Theory]
        [InlineData("M3 6Q9 0 15 6")]
        [InlineData("M3 6q6-6 12 0")]
        public void A_quadratic_curve_is_drawn_as_its_cubic(string d)
        {
            using (var path = new System.Drawing.Drawing2D.GraphicsPath())
            {
                SvgPath.Append(path, d);
                PointF[] p = path.PathPoints;
                var expected = new[] { new PointF(3, 6), new PointF(7, 2), new PointF(11, 2), new PointF(15, 6) };
                Assert.Equal(expected.Length, p.Length);
                for (int i = 0; i < p.Length; i++)
                {
                    Assert.InRange(p[i].X, expected[i].X - 0.001f, expected[i].X + 0.001f);
                    Assert.InRange(p[i].Y, expected[i].Y - 0.001f, expected[i].Y + 0.001f);
                }
            }
        }

        // SVG's smooth cubic curve, relative and absolute, names its second control point and its end; its first is the
        // reflection of the cubic before it about the current point (SVG 1.1, 8.3.4), or the current point after any other
        // command: palette and bell are the first icons to use it (#961).
        [Fact]
        public void A_smooth_curve_reflects_the_previous_curve_s_control_point() =>
            AssertSamePath("M2 2C2 6 6 6 6 2s4-4 4 0", "M2 2C2 6 6 6 6 2C6 -2 10 -2 10 2");

        [Fact]
        public void An_absolute_smooth_curve_reflects_too() =>
            AssertSamePath("M2 2C2 6 6 6 6 2S10 -2 10 2", "M2 2C2 6 6 6 6 2C6 -2 10 -2 10 2");

        [Fact]
        public void A_smooth_curve_after_a_line_starts_at_the_current_point() =>
            AssertSamePath("M2 2L6 2S10 6 10 2", "M2 2L6 2C6 2 10 6 10 2");

        [Fact]
        public void A_smooth_curve_after_a_smooth_curve_reflects_its_control_point() =>
            AssertSamePath("M2 2S6 6 6 2S10 -2 10 2", "M2 2C2 2 6 6 6 2C6 -2 10 -2 10 2");

        [Fact]
        public void Repeated_pairs_after_s_are_further_smooth_curves() =>
            AssertSamePath("M2 2C2 6 6 6 6 2s4-4 4 0 4 4 4 0", "M2 2C2 6 6 6 6 2C6 -2 10 -2 10 2C10 6 14 6 14 2");

        // Two paths read alike have a point each at every place, within 1e-4 of the other. Pinned to at least one point,
        // so two paths read as empty cannot pass (tests SHOULD-3).
        private static void AssertSamePath(string d, string writtenOut)
        {
            PointF[] expected = Points(writtenOut), actual = Points(d);
            Assert.NotEmpty(expected);
            Assert.Equal(expected.Length, actual.Length);
            for (int i = 0; i < expected.Length; i++)
                Assert.True(Math.Abs(actual[i].X - expected[i].X) <= 1e-4f && Math.Abs(actual[i].Y - expected[i].Y) <= 1e-4f,
                    "Point " + i + " is " + actual[i] + ", not " + expected[i] + ".");
        }

        private static PointF[] Points(string d)
        {
            using (var path = new System.Drawing.Drawing2D.GraphicsPath())
            {
                SvgPath.Append(path, d);
                return path.PathPoints;
            }
        }

        // Each of Settings' sections F2 has its glyph (#961), drawn as every icon is.
        [Theory]
        [InlineData("user")]
        [InlineData("credit-card")]
        [InlineData("palette")]
        [InlineData("accessibility")]
        [InlineData("concierge-bell")]
        [InlineData("bell")]
        [InlineData("shield")]
        public void Each_settings_glyph_draws(string name)
        {
            Assert.True(LucideIcons.Has(name));
            using (Bitmap drawn = LucideIcons.Draw(name, Color.Black, 96))
            {
                Assert.Equal(LucideIcons.Size, drawn.Width);
                Assert.Equal(LucideIcons.Size, drawn.Height);
            }
        }

        [Theory]
        [MemberData(nameof(ElementBounds))]
        public void Each_element_lies_where_its_SVG_puts_it(string icon, int index, float left, float top, float right, float bottom)
        {
            RectangleF b = LucideIcons.Bounds(icon, index);
            const float tolerance = 0.02f;
            Assert.InRange(b.Left, left - tolerance, left + tolerance);
            Assert.InRange(b.Top, top - tolerance, top + tolerance);
            Assert.InRange(b.Right, right - tolerance, right + tolerance);
            Assert.InRange(b.Bottom, bottom - tolerance, bottom + tolerance);
        }

        [Fact]
        public void Every_element_of_every_icon_has_its_bounds_listed()
        {
            var listed = new HashSet<string>();
            foreach (object[] row in ElementBounds()) listed.Add((string)row[0] + "#" + (int)row[1]);
            foreach (string icon in AllIcons)
                for (int i = 0; i < LucideIcons.ElementCount(icon); i++)
                    Assert.Contains(icon + "#" + i, listed);
        }

        // A curve that meets a snapped end keeps its tangent there: a point beside the end that shared its x (or y) before
        // the snap still shares it after, and a join written twice stays closed, at every DPI the stroke theory draws
        // (#823's gate, tests SHOULD-2; it found upload's corners opening by half a pixel).
        [Theory]
        [InlineData(96)]
        [InlineData(120)]
        [InlineData(144)]
        [InlineData(168)]
        [InlineData(192)]
        public void A_curve_keeps_its_tangent_where_it_meets_a_snapped_end(int dpi)
        {
            int checkedJoins = 0;
            foreach (string icon in AllIcons)
                for (int e = 0; e < LucideIcons.ElementCount(icon); e++)
                {
                    LucideIcons.DevicePoints(icon, e, dpi, out PointF[] scaled, out PointF[] snapped, out byte[] types);
                    // Two points written at one place (a line's end and the arc that starts there) stay one point.
                    for (int i = 1; i < types.Length; i++)
                        if ((types[i] & 0x07) != 0 && Near(scaled[i], scaled[i - 1]))
                            Assert.True(Near(snapped[i], snapped[i - 1]), icon + "#" + e + " points " + (i - 1) + " and " + i + " part at " + dpi + " DPI.");
                    // GDI+ marks a Bezier's two control points and its end alike (type 3), in threes after the point it
                    // starts from: the first control sits beside that start, the second beside the end.
                    int run = 0;
                    for (int i = 0; i < types.Length; i++)
                    {
                        if ((types[i] & 0x07) != 3) { run = 0; continue; }
                        int place = run++ % 3;
                        if (place == 2) continue;
                        int end = place == 0 ? i - 1 : i + 1;
                        if (end < 0 || end >= types.Length) continue;
                        bool moved = snapped[end] != scaled[end];
                        if (!moved) continue;
                        if (Math.Abs(scaled[i].X - scaled[end].X) < 1e-3f)
                        {
                            checkedJoins++;
                            Assert.True(Math.Abs(snapped[i].X - snapped[end].X) < 1e-3f, icon + "#" + e + " point " + i + " at " + dpi + " DPI leaves its end's x.");
                        }
                        if (Math.Abs(scaled[i].Y - scaled[end].Y) < 1e-3f)
                        {
                            checkedJoins++;
                            Assert.True(Math.Abs(snapped[i].Y - snapped[end].Y) < 1e-3f, icon + "#" + e + " point " + i + " at " + dpi + " DPI leaves its end's y.");
                        }
                    }
                }
            Assert.True(checkedJoins > 0, "No curve met a snapped end at " + dpi + " DPI, so nothing was checked.");
        }

        // Which elements the per-element check measures and which it leaves to #695 (diagonals only), worked out from the
        // SVG: a chevron and upload's arrowhead are only diagonal strokes; every other element has a level or upright
        // stroke, a dot or a curve. Pinned, so the per-element theory cannot pass by skipping everything (tests SHOULD-3).
        [Theory]
        [InlineData("menu", "fff")]
        [InlineData("panel-left", "ff")]
        [InlineData("chevron-left", "t")]
        [InlineData("chevron-right", "t")]
        [InlineData("chevron-down", "t")]
        [InlineData("upload", "ftf")]
        [InlineData("list", "ffffff")]
        [InlineData("ellipsis", "fff")]
        [InlineData("rotate-cw", "ff")]
        public void Diagonal_only_elements_are_the_SVG_s_diagonal_strokes(string icon, string expected)
        {
            Assert.Equal(expected.Length, LucideIcons.ElementCount(icon));
            for (int i = 0; i < expected.Length; i++)
                Assert.True(LucideIcons.DiagonalOnly(icon, i) == (expected[i] == 't'), icon + "'s element " + i + " is " + (expected[i] == 't' ? "" : "not ") + "diagonal only.");
        }

        private static bool Near(PointF a, PointF b) => Math.Abs(a.X - b.X) < 1e-3f && Math.Abs(a.Y - b.Y) < 1e-3f;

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
