using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using mbi.platform;
using mbi.platform.drawing;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// A hatched area (#141 phase 2): lines rising at 45° on the device, in the fill role's full colour,
    /// <see cref="Polygon.HatchSpacingDip"/> apart square to them and <see cref="Polygon.HatchWidthDip"/> wide, clipped to
    /// the area, where the solid fill is a translucent wash of that colour: as a shop drawing hatches a lap stretch. Each
    /// test reads the pixels a scene draws into an off-screen bitmap, as <see cref="SceneRendererTests"/> does, or the text
    /// of a picture, so a hatch of the wrong spacing, direction, colour or width, one drawn outside its area or one that
    /// slides over the drawing when the view pans, and none at all, fail.
    /// </summary>
    public class HatchTests
    {
        private static readonly Color Paper = Color.FromArgb(250, 249, 245);
        private static readonly Color Ink = Color.FromArgb(20, 20, 19);
        private static readonly Color Selected = Color.FromArgb(174, 86, 48);
        private static readonly Color Bar = Color.FromArgb(180, 68, 27);

        private static readonly DrawingPalette Palette = new DrawingPalette(Paper, Ink, Selected, new Dictionary<string, Color>
        {
            ["drawing.bar.1"] = Bar,
        });

        [Fact]
        public void An_area_is_solid_unless_made_hatched()
        {
            // The five-argument constructor fills solid; the six-argument one says how the fill is drawn.
            IReadOnlyList<Point2> loop = SquareLoop();
            Polygon five = new Polygon(default(EntityRef), loop, null, "drawing.bar.1", null);
            Polygon hatched = Square(FillPattern.Hatch45);
            Polygon solid = Square(FillPattern.Solid);

            Assert.Equal(FillPattern.Solid, five.Pattern);
            Assert.Equal(FillPattern.Hatch45, hatched.Pattern);
            Assert.Equal(FillPattern.Solid, solid.Pattern);

            // The hatch is drawn inside the area, so it adds nothing to where the area lies.
            Assert.Equal(five.Bounds, hatched.Bounds);
        }

        [Fact]
        public void A_hatch_without_a_fill_or_of_an_unknown_pattern_is_refused()
        {
            IReadOnlyList<Point2> loop = SquareLoop();
            var stroke = new StrokeStyle("drawing.structure", LineKind.Solid, 1, SizeUnit.Device);

            // A hatch is drawn in a fill role's colour, so an area that asks for one with no fill role is refused.
            Assert.Equal("pattern", Assert.Throws<ArgumentException>(() => new Polygon(default(EntityRef), loop, null, null, stroke, FillPattern.Hatch45)).ParamName);
            Assert.Equal("pattern", Assert.Throws<ArgumentOutOfRangeException>(() => new Polygon(default(EntityRef), loop, null, "drawing.bar.1", null, (FillPattern)7)).ParamName);

            // An area with neither a fill nor a stroke is refused as before, whatever pattern it asks for.
            Assert.Equal("fillRole", Assert.Throws<ArgumentException>(() => new Polygon(default(EntityRef), loop, null, null, null, FillPattern.Solid)).ParamName);
        }

        /// <summary>An opaque fill is the bar's own colour, where a solid one is a wash of it (#2953).</summary>
        [Fact]
        public void An_opaque_fill_is_its_role_s_full_colour()
        {
            using (Bitmap opaque = Draw(Scene(Square(FillPattern.Opaque)), new Point2(0, 0), 96))
            using (Bitmap solid = Draw(Scene(Square(FillPattern.Solid)), new Point2(0, 0), 96))
            {
                Assert.Equal(1, Coverage(opaque.GetPixel(50, 50)), 2);
                Assert.InRange(Coverage(solid.GetPixel(50, 50)), 0.3, 0.4);
            }
        }

        [Theory]
        [InlineData(96, 1.0)]
        [InlineData(144, 2.13)]
        public void A_hatch_draws_lines_6_DIP_apart_in_full_colour(int dpi, double ink)
        {
            // A line rising at 45° meets a row 6 x sqrt(2) px from the last, 8.49 at 96 DPI and 12.73 at 144, where a DIP is
            // 1.5 px. A pixel counts as inked from half the bar's colour: the translucent fill, 35 % of it, has a green of
            // about 186 where half is 158, so it leaves no run.
            double apart = 6 * Math.Sqrt(2) * dpi / 96;
            using (Bitmap hatched = Draw(Scene(Square(FillPattern.Hatch45)), new Point2(0, 0), dpi))
            using (Bitmap solid = Draw(Scene(Square(FillPattern.Solid)), new Point2(0, 0), dpi))
            {
                List<int> starts = Runs(hatched, 50, 12, 88);
                Assert.True(starts.Count >= 5, "Runs on row 50: " + starts.Count + ".");
                for (int i = 1; i < starts.Count; i++)
                {
                    Assert.InRange(starts[i] - starts[i - 1], apart - 1, apart + 1);
                }

                // In the bar's own colour, not the ink's or the selection's: on the row's most inked pixel each channel lies
                // the same share of its way from the paper to the bar.
                Color darkest = Enumerable.Range(12, 77).Select(x => hatched.GetPixel(x, 50)).OrderBy(c => c.G).First();
                Assert.True(BarHued(darkest), "The most inked pixel, " + darkest + ", is not the bar's colour.");

                // 1 DIP wide: the ink across one run, with a pixel on each side. At 144 DPI the pen is 1.51 px, which crosses
                // a row 1.51 x sqrt(2) = 2.13 px of ink long. At 96 DPI GDI+ draws a pen of 1 px as a hairline, as
                // SceneRenderer.Least says of 1.5 px: a line crosses a row with 1.00 px of ink, not the 1.41 of a 1 px stroke
                // at 45°, and its most inked pixel is about 70 % bar.
                foreach (int start in starts)
                {
                    double across = 0;
                    for (int x = start - 1; x <= start + 3; x++) across += Coverage(hatched.GetPixel(x, 50));
                    Assert.InRange(across, 0.9 * ink, 1.1 * ink);
                }

                Assert.Empty(Runs(solid, 50, 12, 88));
            }
        }

        [Fact]
        public void A_hatch_rises_to_the_right()
        {
            // The device's y runs down, so on a line x + y = c, 3 rows up is 3 px right. One falling to the right, x - y = c,
            // would be 3 px left: 6 px from where the rising line is.
            using (Bitmap picture = Draw(Scene(Square(FillPattern.Hatch45)), new Point2(0, 0), 96))
            {
                List<int> row = Runs(picture, 50, 12, 88);
                Assert.Contains(row, x => x >= 40);

                int x0 = row.First(x => x >= 40);
                Assert.Contains(Runs(picture, 47, 12, 88), x => Math.Abs(x - x0 - 3) <= 1);
            }
        }

        [Fact]
        public void A_hatch_stays_inside_its_area()
        {
            // The square covers pixels 10 to 90 on each axis, so 10 px of the paper lie round it: each corner of the bitmap
            // is outside it.
            using (Bitmap picture = Draw(Scene(Square(FillPattern.Hatch45)), new Point2(0, 0), 96))
            {
                Assert.True(Runs(picture, 50, 12, 88).Count >= 5, "The square is hatched inside.");

                foreach ((int x, int y) in new[] { (0, 0), (95, 0), (0, 95), (95, 95) })
                {
                    for (int dx = 0; dx < 5; dx++)
                    {
                        for (int dy = 0; dy < 5; dy++)
                        {
                            Color pixel = picture.GetPixel(x + dx, y + dy);
                            Assert.True(Near(pixel, Paper), "Pixel (" + (x + dx) + ", " + (y + dy) + ") is " + pixel + ", not the paper.");
                        }
                    }
                }
            }
        }

        [Fact]
        public void A_hole_in_a_hatched_area_is_left_empty()
        {
            // The hole lies from pixel 35 to 65 on each axis, inside the hatched square: by the even-odd rule the hatch
            // leaves it empty, so the square of 21 px round the centre is the paper.
            var hole = new[] { new Point2(-15, -15), new Point2(15, -15), new Point2(15, 15), new Point2(-15, 15) };
            using (Bitmap picture = Draw(Scene(Square(FillPattern.Hatch45, hole)), new Point2(0, 0), 96))
            {
                Assert.True(Runs(picture, 50, 12, 34).Count >= 2, "The square is hatched up to its hole.");

                for (int x = 40; x <= 60; x++)
                {
                    for (int y = 40; y <= 60; y++)
                    {
                        Color pixel = picture.GetPixel(x, y);
                        Assert.True(Near(pixel, Paper), "Pixel (" + x + ", " + y + ") is " + pixel + ", not the paper.");
                    }
                }
            }
        }

        [Theory]
        [InlineData(1, -10.0, 0.0)]
        [InlineData(1, 0.0, 10.0)]
        [InlineData(2, 0.0, 10.0)]
        public void The_hatch_stays_on_the_drawing_when_the_view_pans(double ve, double across, double up)
        {
            // The lines are in phase with the scene's origin, where it falls on the device, so they move with the drawing. The
            // second view is centred (across, up) metres from the first: the drawing moves `across` px left and up x ve px
            // down, so the first view's pixel (x, 50) is the second's (x - across, 50 + up x ve). At (-10, 0) that is pixel
            // x + 10 on row 50. Lines in phase with the device instead would stand still, and the two views would put them
            // 1.5 px or more apart.
            Scene scene = Scene(Square(FillPattern.Hatch45), ve);
            using (Bitmap first = Draw(scene, new Point2(0, 0), 96, ve))
            using (Bitmap second = Draw(scene, new Point2(across, up), 96, ve))
            {
                Assert.True(Runs(first, 50, 20, 70).Count >= 3, "The square is hatched where the two views are compared.");

                int row = 50 + (int)(up * ve), shift = (int)across;
                for (int x = 20; x <= 70; x++)
                {
                    Color a = first.GetPixel(x, 50), b = second.GetPixel(x - shift, row);
                    Assert.True(Near(a, b), "Pixel (" + x + ", 50) is " + a + "; pixel (" + (x - shift) + ", " + row + ") is " + b + ".");
                }
            }
        }

        [Fact]
        public void A_hatch_keeps_its_spacing_at_grid_coordinates()
        {
            // The square at grid coordinates, 2.7 million metres out, with the view centred on it: the phase of its lines is
            // worked out in double, so nothing of their spacing is lost there.
            var at = new Point2(2_700_100.125, 1_234_050.25);
            var square = new Polygon(default(EntityRef), new[]
            {
                new Point2(at.X - 40, at.Y - 40), new Point2(at.X + 40, at.Y - 40), new Point2(at.X + 40, at.Y + 40), new Point2(at.X - 40, at.Y + 40),
            }, null, "drawing.bar.1", null, FillPattern.Hatch45);
            using (Bitmap picture = Draw(Scene(square), at, 96))
            {
                List<int> starts = Runs(picture, 50, 12, 88);
                Assert.True(starts.Count >= 5, "Runs on row 50: " + starts.Count + ".");
                for (int i = 1; i < starts.Count; i++)
                {
                    Assert.InRange(starts[i] - starts[i - 1], 6 * Math.Sqrt(2) - 1, 6 * Math.Sqrt(2) + 1);
                }
            }
        }

        [Fact]
        public void The_hatch_picture_matches_the_committed_one()
        {
            string drawn = SvgPicture.Draw(LapStretch(), 30, "A lap stretch hatched at 45°, 6 DIP apart (#141 phase 2)");
            new XmlDocument().LoadXml(drawn);   // well formed, so a browser draws it

            // The lap is filled with the pattern its own colour names: the additions page's, 6 apart, turned 45°, 1 wide.
            Assert.Contains(" fill=\"url(#hatch-1f5fbf)\"", drawn);
            Assert.Contains("<pattern id=\"hatch-1f5fbf\" width=\"6\" height=\"6\" patternUnits=\"userSpaceOnUse\" patternTransform=\"rotate(45)\">"
                            + "<line x1=\"0\" y1=\"0\" x2=\"0\" y2=\"6\" stroke=\"#1f5fbf\" stroke-width=\"1\"/></pattern>", drawn);

            PictureCheck.WriteOrCompare("polygon-hatch", drawn);
        }

        [Fact]
        public void A_view_picture_scales_the_hatch_with_the_dpi()
        {
            // A view picture's pixel is a device pixel: at 144 DPI a DIP is 1.5 px, so the lines are 9 apart and 1.5 wide.
            string drawn = ViewPicture.Draw(LapStretch(), new ViewTransform(30, 1, new Point2(0, 6), new Size(200, 400), 144), 8, "hatch");
            new XmlDocument().LoadXml(drawn);

            string pattern = Regex.Match(drawn, @"<pattern\b[^>]*>.*?</pattern>").Value;
            Assert.True(pattern.Length > 0, "The picture defines no pattern.");
            Assert.Contains("width=\"9\" height=\"9\"", pattern);
            Assert.Contains("y2=\"9\"", pattern);
            Assert.Contains("stroke-width=\"1.5\"", pattern);
        }

        // The additions page's lap stretch (docs/platform/pages/2026-12-10-drawing-additions/build.py): a pile 1 m across
        // and 12 m long in concrete, a bar on each side, and the lap from 6 m to 7 m hatched in the lap's colour.
        [Fact]
        public void A_highlighted_area_draws_no_hatch()
        {
            // A highlight draws the area's edge in its own colour over the drawing and never its fill (task point 5), so a
            // hatched square and a solid one highlight alike. Added by the merging session (#1152 gate, SHOULD-1): no test
            // held it, and a highlight that drew the hatch passed every one.
            var view = new ViewTransform(1, 1, new Point2(0, 0), new Size(100, 100), 96);
            using (var renderer = new SceneRenderer(Palette))
            using (Bitmap blank = Paperboard())
            using (Bitmap hatched = Paperboard())
            using (Bitmap solid = Paperboard())
            {
                HighlightOn(hatched, renderer, view, Square(FillPattern.Hatch45));
                HighlightOn(solid, renderer, view, Square(FillPattern.Solid));

                Assert.True(Differ(blank, solid) > 0, "The highlight drew the area's edge.");
                Assert.Equal(0, Differ(hatched, solid));
            }
        }

        private static Bitmap Paperboard()
        {
            var bitmap = new Bitmap(100, 100);
            using (Graphics g = Graphics.FromImage(bitmap)) g.Clear(Paper);
            return bitmap;
        }

        private static void HighlightOn(Bitmap bitmap, SceneRenderer renderer, ViewTransform view, Primitive shape)
        {
            using (Graphics g = Graphics.FromImage(bitmap)) renderer.Highlight(g, view, new Primitive[] { shape }, Selected, 0);
        }

        private static int Differ(Bitmap a, Bitmap b)
        {
            int count = 0;
            for (int y = 0; y < a.Height; y++)
                for (int x = 0; x < a.Width; x++)
                    if (a.GetPixel(x, y).ToArgb() != b.GetPixel(x, y).ToArgb()) count++;
            return count;
        }

        private static Scene LapStretch()
        {
            var concrete = new Polygon(default(EntityRef), new[] { new Point2(-0.5, 0), new Point2(0.5, 0), new Point2(0.5, 12), new Point2(-0.5, 12) },
                null, "drawing.concrete", null);
            var lap = new Polygon(default(EntityRef), new[] { new Point2(-0.48, 6), new Point2(0.48, 6), new Point2(0.48, 7), new Point2(-0.48, 7) },
                null, "drawing.lap", null, FillPattern.Hatch45);
            var bar = new StrokeStyle("drawing.bar.1", LineKind.Solid, 2.5, SizeUnit.Device);
            var bars = new Primitive[]
            {
                new Polyline(default(EntityRef), new[] { new Point2(-0.33, 0), new Point2(-0.33, 12) }, false, bar),
                new Polyline(default(EntityRef), new[] { new Point2(0.33, 0), new Point2(0.33, 12) }, false, bar),
            };
            return new Scene(new Point2(0, 0), new[]
            {
                new Layer("body", "drawing.concrete", new Primitive[] { concrete, lap }, 0),
                new Layer("bars", "drawing.bar.1", bars, 0),
            }, 1, "picture:polygon-hatch");
        }

        // The square's outer loop: 80 m on each side of (0, 0).
        private static IReadOnlyList<Point2> SquareLoop()
            => new[] { new Point2(-40, -40), new Point2(40, -40), new Point2(40, 40), new Point2(-40, 40) };

        // The square, its fill drawn as `pattern` says in the bar's colour, with no outline and the holes given.
        private static Polygon Square(FillPattern pattern, params IReadOnlyList<Point2>[] holes)
            => new Polygon(default(EntityRef), SquareLoop(), holes, "drawing.bar.1", null, pattern);

        private static Scene Scene(Primitive shape, double ve = 1)
            => new Scene(new Point2(0, 0), new[] { new Layer("one", "drawing.structure", new Primitive[] { shape }, 0) }, ve, "v1");

        // 100 by 100 pixels at `dpi`, a metre a pixel, centred on `centre`: at (0, 0), world (x, y) lands on pixel (50 + x, 50 - y).
        private static Bitmap Draw(Scene scene, Point2 centre, int dpi, double ve = 1)
        {
            using (var renderer = new SceneRenderer(Palette))
            {
                return SceneRendererTests.Draw(scene, new ViewTransform(1, ve, centre, new Size(100, 100), dpi), renderer);
            }
        }

        // Where the runs on a row start, their first pixel from `from` to `to`. A run is a stretch of inked pixels with the
        // paper on both sides: each is bounded by a pixel that is not inked, so the paper shows in more than half of it.
        // Anti-aliasing leaves the pixel beside a line up to about 40 % inked, which is why the bound is read from the ink.
        private static List<int> Runs(Bitmap picture, int row, int from, int to)
        {
            var starts = new List<int>();
            bool inRun = false;
            for (int x = 0; x < picture.Width; x++)
            {
                bool inked = Inked(picture.GetPixel(x, row));
                if (inked && !inRun && x >= from && x <= to) starts.Add(x);
                inRun = inked;
            }

            return starts;
        }

        // Inked over half: the pixel's green is at most 158, halfway between the bar's 68 and the paper's 249.
        private static bool Inked(Color pixel) => pixel.G <= 158;

        // How far a pixel lies from the paper towards the bar: 0 is the paper, 1 the bar itself, and between them the share
        // of the pixel the bar covers, as SceneRendererTests.Coverage reads a stroke's coverage.
        private static double Coverage(Color pixel)
        {
            double num = 0, den = 0;
            foreach ((int p, int i, int w) in new[] { (pixel.R, Bar.R, Paper.R), (pixel.G, Bar.G, Paper.G), (pixel.B, Bar.B, Paper.B) })
            {
                num += (p - w) * (i - w);
                den += (i - w) * (i - w);
            }

            return num / den;
        }

        // Whether a pixel's ink is the bar's own colour, however much of the pixel it covers: each channel lies the same
        // share of its way from the paper to the bar. The ink's red lies 2.6 times as far as its green and the selection's
        // 1.2 times, so neither passes.
        private static bool BarHued(Color pixel)
        {
            double red = (Paper.R - pixel.R) / (double)(Paper.R - Bar.R), green = (Paper.G - pixel.G) / (double)(Paper.G - Bar.G),
                   blue = (Paper.B - pixel.B) / (double)(Paper.B - Bar.B);
            return Math.Abs(red - green) <= 0.05 && Math.Abs(blue - green) <= 0.05;
        }

        // The folder's colour tolerance: each channel within 2 of the other's.
        private static bool Near(Color a, Color b) => Math.Abs(a.R - b.R) <= 2 && Math.Abs(a.G - b.G) <= 2 && Math.Abs(a.B - b.B) <= 2;
    }
}
