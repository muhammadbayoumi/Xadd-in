using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// Where a hatched area's lines lie (#1161): <see cref="Hatching.Lines"/> returns them as world segments already clipped
    /// to the area, so the screen and the sheet's PDF and CAD writers draw the same hatch. Each test reads the segments
    /// against the device formula written out here, so a line of the wrong slope, spacing or phase, one that runs past the
    /// area's edge or across a hole or a notch, one broken by a vertex on it, and one outside the window, fail.
    /// </summary>
    public class HatchingTests
    {
        private static readonly Bounds Window = new Bounds(-1000, -1000, 1000, 1000);

        [Theory]
        [InlineData(1.0)]
        [InlineData(2.0)]
        public void The_lines_rise_at_45_degrees_on_the_device(double ve)
        {
            IReadOnlyList<(Point2 From, Point2 To)> lines = Hatching.Lines(Square(0, 0), View(ve: ve), Window);

            Assert.NotEmpty(lines);
            foreach ((Point2 from, Point2 to) in lines)
            {
                Assert.True(to.X > from.X, "A line runs from its lower left end.");
                Near(1 / ve, (to.Y - from.Y) / (to.X - from.X));
            }
        }

        [Theory]
        [InlineData(96.0, 19)]
        [InlineData(144.0, 13)]
        public void The_lines_are_6_DIP_apart_square_to_them(double dpi, int count)
        {
            // The square's s runs from 20 to 180 about the origin's 100, and the lines are 100 + k x step for every whole
            // k that fits: |k| <= 9 at a step of 8.485 (96 DPI), and |k| <= 6 at 12.728 (144 DPI).
            ViewTransform view = View(dpi: dpi);
            double step = 6 * Math.Sqrt(2) * dpi / 96;
            List<double> each = Hatching.Lines(Square(0, 0), view, Window).Select(line => S(view, line.From)).Distinct().ToList();

            Assert.Equal(count, each.Count);
            for (int i = 1; i < each.Count; i++) Assert.True(Math.Abs(each[i] - each[i - 1] - step) <= 1e-6, "Lines " + (i - 1) + " and " + i + " are " + (each[i] - each[i - 1]) + " apart.");
        }

        [Fact]
        public void Each_line_ends_on_the_square_s_edge()
        {
            foreach ((Point2 from, Point2 to) in Hatching.Lines(Square(0, 0), View(), Window))
            {
                Near(40, Math.Max(Math.Abs(from.X), Math.Abs(from.Y)));
                Near(40, Math.Max(Math.Abs(to.X), Math.Abs(to.Y)));
            }
        }

        [Fact]
        public void The_lines_keep_their_phase_at_grid_coordinates()
        {
            var centre = new Point2(2_700_000.25, 1_234_000.5);
            ViewTransform view = View(centre: centre);
            double step = 6 * Math.Sqrt(2);
            double origin = 50 - centre.X + 50 + centre.Y;
            IReadOnlyList<(Point2 From, Point2 To)> lines = Hatching.Lines(Square(centre.X, centre.Y), view, new Bounds(centre.X - 1000, centre.Y - 1000, centre.X + 1000, centre.Y + 1000));

            Assert.NotEmpty(lines);
            foreach ((Point2 from, Point2 _) in lines)
            {
                double k = (S(view, from) - origin) / step;
                Assert.True(Math.Abs(k - Math.Round(k)) <= 1e-6, "A line is " + k + " steps from the origin.");
            }
        }

        [Fact]
        public void A_hole_is_left_empty()
        {
            var area = new Polygon(default(EntityRef), Rectangle(-40, -40, 40, 40), new[] { Rectangle(-10, -10, 10, 10) },
                                   "drawing.bar.1", null, FillPattern.Hatch45);
            ViewTransform view = View();
            IReadOnlyList<(Point2 From, Point2 To)> lines = Hatching.Lines(area, view, Window);

            foreach ((Point2 from, Point2 to) in lines)
            {
                foreach (double f in new[] { 0.25, 0.5, 0.75 })
                {
                    double x = from.X + f * (to.X - from.X), y = from.Y + f * (to.Y - from.Y);
                    Assert.False(Math.Abs(x) < 10 && Math.Abs(y) < 10, "A line crosses the hole at (" + x + ", " + y + ").");
                }
            }

            // The line through the square's centre, s = 100, is cut in two by the hole.
            Assert.Equal(2, lines.Count(line => Math.Abs(S(view, line.From) - 100) <= 1e-6));
        }

        [Fact]
        public void A_concave_area_splits_a_line_in_two()
        {
            // An L whose notch is its upper left, x < 20 and y > -20: a line rising at 45° leaves the bottom arm, crosses
            // the notch and enters the right arm. (The task's L had its notch upper right, which no rising line crosses.)
            var area = new Polygon(default(EntityRef),
                                   new[] { P(-40, -40), P(40, -40), P(40, 40), P(20, 40), P(20, -20), P(-40, -20) },
                                   null, "drawing.bar.1", null, FillPattern.Hatch45);
            ViewTransform view = View();
            IReadOnlyList<(Point2 From, Point2 To)> lines = Hatching.Lines(area, view, Window);

            Assert.Contains(lines.GroupBy(line => Math.Round(S(view, line.From), 6)), line => line.Count() == 2);
            foreach ((Point2 from, Point2 to) in lines)
            {
                double x = (from.X + to.X) / 2, y = (from.Y + to.Y) / 2;
                Assert.False(x < 20 && y > -20, "A line crosses the notch at (" + x + ", " + y + ").");
            }
        }

        [Fact]
        public void A_vertex_or_an_edge_on_a_line_breaks_nothing()
        {
            // The vertex (0, 0) lies on the line s = 100, and the edge from it to (20, 20) lies along that line.
            var diamond = new Polygon(default(EntityRef), new[] { P(0, 0), P(20, 20), P(40, 0), P(20, -20) },
                                      null, "drawing.bar.1", null, FillPattern.Hatch45);
            IReadOnlyList<(Point2 From, Point2 To)> lines = Hatching.Lines(diamond, View(), Window);

            Assert.NotEmpty(lines);
            foreach ((Point2 from, Point2 to) in lines)
            {
                Assert.False(double.IsNaN(from.X) || double.IsNaN(from.Y) || double.IsNaN(to.X) || double.IsNaN(to.Y));
                Assert.NotEqual(from, to);
                double x = (from.X + to.X) / 2, y = (from.Y + to.Y) / 2;
                // Inside the closed diamond |x - 20| + |y| <= 20.
                Assert.True(Math.Abs(x - 20) + Math.Abs(y) <= 20 + 1e-9, "A line's middle (" + x + ", " + y + ") is outside the diamond.");
            }

            // The edge along s = 100 counts never, so no segment lies along it (half open: an edge whose two ends are
            // on the line has both on the same side).
            ViewTransform view = View();
            Assert.DoesNotContain(lines, line => Math.Abs(S(view, line.From) - 100) <= 1e-9 && Math.Abs(S(view, line.To) - 100) <= 1e-9);

            // A vertex that touches s = 100 from one side, its neighbours both below it in s, gives two crossings at one
            // point: dropped, not a segment of zero length.
            var touching = new Polygon(default(EntityRef), new[] { P(0, 0), P(0, 20), P(-10, 10) }, null, "drawing.bar.1", null, FillPattern.Hatch45);
            Assert.All(Hatching.Lines(touching, view, Window), line => Assert.NotEqual(line.From, line.To));

            // At coordinates that do not interpolate exactly, two crossings can be one point up to rounding: no segment
            // either (#1235 gate, SHOULD-2: this triangle gave one 1.78e-15 m long).
            var rounded = new Polygon(default(EntityRef), new[] { P(-0.37, 4.68), P(-14.696, -14.696), P(-30, -20) }, null, "drawing.bar.1", null, FillPattern.Hatch45);
            Assert.All(Hatching.Lines(rounded, view, Window), line => Assert.True(Math.Abs(line.To.X - line.From.X) > 1e-9, "A segment is " + (line.To.X - line.From.X) + " m long."));
        }

        [Fact]
        public void The_screen_puts_no_hatch_ink_outside_an_area_without_an_outline()
        {
            // The square, with no stroke, covers pixels 10 to 89 each way. A pen's end at the unsnapped edge once inked 62
            // pixels past it (#1235 gate, SHOULD-1); the renderer clips the hatch to the area's snapped path.
            var paper = Color.FromArgb(250, 249, 245);
            var palette = new DrawingPalette(paper, Color.FromArgb(20, 20, 19), Color.FromArgb(174, 86, 48),
                                             new Dictionary<string, Color> { ["drawing.bar.1"] = Color.FromArgb(180, 68, 27) });
            var scene = new Scene(new Point2(0, 0), new[] { new Layer("one", "drawing.bar.1", new Primitive[] { Square(0, 0) }, 0) }, 1, "v1");
            using (var renderer = new SceneRenderer(palette))
            using (Bitmap picture = SceneRendererTests.Draw(scene, View(), renderer))
            {
                for (int x = 0; x < 100; x++)
                {
                    for (int y = 0; y < 100; y++)
                    {
                        if (x >= 10 && x <= 89 && y >= 10 && y <= 89) continue;
                        Color at = picture.GetPixel(x, y);
                        Assert.True(Math.Abs(at.R - paper.R) <= 2 && Math.Abs(at.G - paper.G) <= 2 && Math.Abs(at.B - paper.B) <= 2,
                                    "Pixel (" + x + ", " + y + "), outside the square, is " + at + ".");
                    }
                }
            }
        }

        [Fact]
        public void Only_the_part_in_the_window_is_hatched()
        {
            IReadOnlyList<(Point2 From, Point2 To)> lines = Hatching.Lines(Square(0, 0), View(), new Bounds(0, -1000, 1000, 1000));

            Assert.NotEmpty(lines);
            foreach ((Point2 from, Point2 to) in lines)
            {
                Assert.True(from.X >= -1e-9 && to.X >= -1e-9, "A line reaches x = " + Math.Min(from.X, to.X) + ", left of the window.");
            }
        }

        [Fact]
        public void Nothing_to_hatch_gives_no_lines()
        {
            var solid = new Polygon(default(EntityRef), Rectangle(-40, -40, 40, 40), null, "drawing.bar.1", null, FillPattern.Solid);
            Assert.Empty(Hatching.Lines(solid, View(), Window));
            Assert.Empty(Hatching.Lines(Square(0, 0), View(), Bounds.Empty));
            Assert.Empty(Hatching.Lines(Square(0, 0), View(), new Bounds(500, 500, 600, 600)));
            Assert.Equal("area", Assert.Throws<ArgumentNullException>(() => Hatching.Lines(null, View(), Window)).ParamName);
            Assert.Equal("view", Assert.Throws<ArgumentNullException>(() => Hatching.Lines(Square(0, 0), null, Window)).ParamName);
        }

        // A metre a pixel on a 100 x 100 device, as HatchTests.Draw makes it.
        private static ViewTransform View(double ve = 1, Point2? centre = null, double dpi = 96)
            => new ViewTransform(1, ve, centre ?? new Point2(0, 0), new Size(100, 100), dpi);

        // The square: 80 m across about (x, y), hatched in "drawing.bar.1", with no stroke.
        private static Polygon Square(double x, double y)
            => new Polygon(default(EntityRef), Rectangle(x - 40, y - 40, x + 40, y + 40), null, "drawing.bar.1", null, FillPattern.Hatch45);

        private static Point2[] Rectangle(double left, double bottom, double right, double top)
            => new[] { P(left, bottom), P(right, bottom), P(right, top), P(left, top) };

        // sx + sy of a world point: ViewTransform.ToDevice's formula in double.
        private static double S(ViewTransform view, Point2 p)
            => view.Device.Width / 2.0 + (p.X - view.WorldCentre.X) * view.Scale
               + view.Device.Height / 2.0 - (p.Y - view.WorldCentre.Y) * view.ScaleUp;

        private static Point2 P(double x, double y) => new Point2(x, y);

        private static void Near(double expected, double actual)
            => Assert.True(Math.Abs(expected - actual) <= 1e-9, "Expected " + expected.ToString("R") + ", got " + actual.ToString("R") + ".");
    }
}
