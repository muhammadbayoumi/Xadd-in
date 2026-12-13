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
    /// Arcs turned into chords for a view (design-shell.md 8.2): within the tolerance wherever they can show, and only as
    /// many as the view needs, so a deep zoom on a large circle stays cheap.
    /// </summary>
    public class FlatteningTests
    {
        private static readonly Point2 Grid = new Point2(2_700_100.125, 1_234_050.25);
        private static readonly Size Screen = new Size(800, 600);
        private static readonly StrokeStyle Line = new StrokeStyle("drawing.structure", LineKind.Solid, 1, SizeUnit.Device);

        private static Point2 P(double x, double y) => new Point2(x, y);

        private static Point2 At(Point2 centre, double radius, double angle) =>
            new Point2(centre.X + radius * Math.Cos(angle), centre.Y + radius * Math.Sin(angle));

        [Fact]
        public void Every_chord_that_can_show_strays_from_its_arc_no_more_than_the_tolerance_at_grid_coordinates()
        {
            var random = new Random(149);
            for (int run = 0; run < 300; run++)
            {
                var centre = new Point2(Grid.X + random.NextDouble() * 40 - 20, Grid.Y + random.NextDouble() * 40 - 20);
                double radius = Math.Pow(10, random.NextDouble() * 3 - 0.5);             // 0.3 m to 300 m
                double start = random.NextDouble() * 20 - 10;
                double sweep = (random.NextDouble() * 2 - 1) * 2 * Math.PI;
                if (sweep == 0) continue;
                double ve = new[] { 0.3, 1, 2 }[random.Next(3)];
                var view = new ViewTransform(Math.Pow(10, random.NextDouble() * 4 + 1), ve, Grid, Screen, 96);   // 10 to 100,000 px/m
                Bounds window = view.VisibleWorld(16);
                double tolerance = new[] { 0.25, 1, 0.01 }[random.Next(3)];

                IReadOnlyList<Point2> points = Flattening.Arc(centre, radius, start, sweep, view, window, tolerance);

                Assert.Equal(At(centre, radius, start), points[0]);
                Assert.Equal(At(centre, radius, start + sweep), points[points.Count - 1]);
                double turned = 0;
                for (int i = 0; i + 1 < points.Count; i++)
                {
                    double from = Math.Atan2(points[i].Y - centre.Y, points[i].X - centre.X);
                    double step = Math.Atan2(points[i + 1].Y - centre.Y, points[i + 1].X - centre.X) - from;
                    step -= 2 * Math.PI * Math.Round((step - sweep / (points.Count - 1)) / (2 * Math.PI));
                    turned += step;
                    Assert.True(Math.Sign(step) == Math.Sign(sweep), "a chord turns back (run " + run + ")");
                    if (!new Arc(default(EntityRef), centre, radius, from, step, Line).Bounds.Intersects(window)) continue;
                    double strays = radius * (1 - Math.Cos(step / 2)) * view.Scale * Math.Max(1, ve);
                    Assert.True(strays <= tolerance * (1 + 1e-6) + 1e-6,
                        "a chord strays " + strays + " px, over " + tolerance + " (run " + run + ", point " + i + ")");
                }

                Assert.Equal(sweep, turned, 6);
            }
        }

        [Fact]
        public void A_deep_zoom_on_a_large_circle_costs_chords_only_where_it_shows()
        {
            // A circle 300 m across seen at 100,000 px a metre: a turn is 1.9e8 px, the device 800.
            var centre = new Point2(Grid.X - 150, Grid.Y);
            var view = new ViewTransform(100_000, 1, Grid, Screen, 96);

            IReadOnlyList<Point2> points = Flattening.Arc(centre, 150, 0, 2 * Math.PI, view, view.VisibleWorld(16), 0.25);

            Assert.InRange(points.Count, 3, 200);
            Assert.Equal(points[0], points[points.Count - 1]);
            Assert.NotEmpty(Clipping.Polyline(points, false, view.VisibleWorld(0)));   // and it shows
        }

        [Fact]
        public void A_full_turn_ends_exactly_where_it_began_and_a_clockwise_sweep_runs_clockwise()
        {
            var view = new ViewTransform(40, 1, P(0, 0), Screen, 96);

            IReadOnlyList<Point2> circle = Flattening.Arc(P(1, 2), 3, 0.7, -2 * Math.PI, view, view.VisibleWorld(0), 0.25);
            IReadOnlyList<Point2> quarter = Flattening.Arc(P(0, 0), 2, Math.PI / 2, -Math.PI / 2, view, view.VisibleWorld(0), 0.25);

            Assert.Equal(circle[0], circle[circle.Count - 1]);
            Assert.Equal(At(P(1, 2), 3, 0.7), circle[0]);
            Assert.Equal(At(P(0, 0), 2, Math.PI / 2), quarter[0]);
            Assert.Equal(At(P(0, 0), 2, 0), quarter[quarter.Count - 1]);
            Assert.All(quarter, p => Assert.True(p.X >= -1e-12 && p.Y >= -1e-12, p + " leaves the first quadrant"));
            Assert.Equal(quarter.OrderByDescending(p => p.Y).ToList(), quarter);
        }

        [Fact]
        public void An_arc_out_of_the_window_is_one_chord_a_quarter_turn()
        {
            var view = new ViewTransform(1000, 1, P(0, 0), Screen, 96);

            IReadOnlyList<Point2> away = Flattening.Arc(P(500, 500), 10, 0, 2 * Math.PI, view, view.VisibleWorld(16), 0.25);

            Assert.Equal(5, away.Count);
        }

        [Fact]
        public void Flattening_takes_the_arcs_own_ranges_and_a_tolerance_of_at_least_the_smallest()
        {
            var view = new ViewTransform(10, 1, P(0, 0), Screen, 96);
            Bounds w = view.VisibleWorld(0);

            Assert.Equal("view", Assert.Throws<ArgumentNullException>(() => Flattening.Arc(P(0, 0), 1, 0, 1, null, w, 1)).ParamName);
            Assert.Equal("centre", Refused(() => Flattening.Arc(P(2e9, 0), 1, 0, 1, view, w, 1)));
            Assert.Equal("radius", Refused(() => Flattening.Arc(P(0, 0), 0, 0, 1, view, w, 1)));
            Assert.Equal("radius", Refused(() => Flattening.Arc(P(0, 0), 2e9, 0, 1, view, w, 1)));
            Assert.Equal("startAngle", Refused(() => Flattening.Arc(P(0, 0), 1, 2e6, 1, view, w, 1)));
            Assert.Equal("sweepAngle", Refused(() => Flattening.Arc(P(0, 0), 1, 0, 0, view, w, 1)));
            Assert.Equal("sweepAngle", Refused(() => Flattening.Arc(P(0, 0), 1, 0, 7, view, w, 1)));
            Assert.Equal("sweepAngle", Refused(() => Flattening.Arc(P(0, 0), 1, 0, double.NaN, view, w, 1)));
            Assert.Equal("tolerancePixels", Refused(() => Flattening.Arc(P(0, 0), 1, 0, 1, view, w, 0.0099)));
            Assert.Equal("tolerancePixels", Refused(() => Flattening.Arc(P(0, 0), 1, 0, 1, view, w, double.NaN)));
            Assert.Equal(0.01, Flattening.SmallestTolerance);
            Assert.NotEmpty(Flattening.Arc(P(0, 0), 1, 0, 2 * Math.PI * (1 + 1e-10), view, w, Flattening.SmallestTolerance));
        }

        private static string Refused(Action act) => Assert.Throws<ArgumentOutOfRangeException>(act).ParamName;
    }
}
