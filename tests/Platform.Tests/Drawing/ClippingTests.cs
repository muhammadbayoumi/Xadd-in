using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.drawing;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// Clipping in world space (design-shell.md 8.2), held at grid coordinates near 2.7 million metres (#141's second
    /// box): every piece lies inside the rectangle and on the line, and nothing of the line inside the rectangle is lost.
    /// </summary>
    public class ClippingTests
    {
        private static readonly Point2 Grid = new Point2(2_700_100.125, 1_234_050.25);
        private const double Slack = 1e-9;   // two steps of a double at grid coordinates

        private static Point2 P(double x, double y) => new Point2(x, y);

        private static Point2 G(double x, double y) => new Point2(Grid.X + x, Grid.Y + y);

        [Fact]
        public void A_polyline_near_grid_coordinates_is_cut_to_pieces_inside_the_rectangle_and_on_the_line_losing_nothing()
        {
            var random = new Random(338);
            for (int run = 0; run < 400; run++)
            {
                List<Point2> points = Enumerable.Range(0, random.Next(2, 12))
                    .Select(_ => G(random.NextDouble() * 100 - 50, random.NextDouble() * 100 - 50)).ToList();
                bool closed = random.Next(2) == 0;
                Bounds window = RandomWindow(random);

                IReadOnlyList<IReadOnlyList<Point2>> pieces = Clipping.Polyline(points, closed, window);

                List<(Point2, Point2)> segments = Segments(points, closed);
                foreach (IReadOnlyList<Point2> piece in pieces)
                {
                    Assert.True(piece.Count >= 2, "a piece of " + piece.Count + " point");
                    foreach (Point2 p in piece)
                    {
                        Assert.True(Inside(window, p, Slack), p + " lies outside " + window + " (run " + run + ")");
                        Assert.True(segments.Min(s => Distance(p, s)) <= Slack, p + " lies off the line (run " + run + ")");
                    }
                }

                foreach (Point2 p in points.Where(p => Inside(window, p, -Slack)))
                    Assert.True(pieces.Any(piece => piece.Contains(p)), "the point " + p + " inside the window was moved (run " + run + ")");

                // Nothing inside is lost: points along the line, well inside, lie on a piece.
                List<(Point2, Point2)> kept = pieces.SelectMany(piece => Segments(piece, false)).ToList();
                foreach ((Point2 a, Point2 b) in segments)
                {
                    for (int i = 0; i <= 40; i++)
                    {
                        var along = P(a.X + (b.X - a.X) * i / 40, a.Y + (b.Y - a.Y) * i / 40);
                        if (Inside(window, along, -1e-6))
                            Assert.True(kept.Any(s => Distance(along, s) <= 1e-8), along + " inside the window was lost (run " + run + ")");
                    }
                }
            }
        }

        [Fact]
        public void A_loop_near_grid_coordinates_keeps_exactly_the_area_inside_the_rectangle()
        {
            var random = new Random(141);
            for (int run = 0; run < 400; run++)
            {
                double x0 = random.NextDouble() * 80 - 40, y0 = random.NextDouble() * 80 - 40;
                double x1 = x0 + 1 + random.NextDouble() * 40, y1 = y0 + 1 + random.NextDouble() * 40;
                IReadOnlyList<Point2> loop = random.Next(2) == 0
                    ? new[] { G(x0, y0), G(x1, y0), G(x1, y1), G(x0, y1) }
                    : new[] { G(x0, y0), G(x0, y1), G(x1, y1), G(x1, y0) };   // either way round
                Bounds window = RandomWindow(random);

                IReadOnlyList<Point2> cut = Clipping.Loop(loop, window);

                double overlapX = Math.Min(Grid.X + x1, window.MaxX) - Math.Max(Grid.X + x0, window.MinX);
                double overlapY = Math.Min(Grid.Y + y1, window.MaxY) - Math.Max(Grid.Y + y0, window.MinY);
                double overlap = overlapX > 0 && overlapY > 0 ? overlapX * overlapY : 0;
                Assert.Equal(overlap, Math.Abs(Area(cut)), 6);
                Assert.All(cut, p => Assert.True(Inside(window, p, Slack), p + " lies outside " + window + " (run " + run + ")"));
                if (overlap > 1e-6) Assert.True(cut.Count >= 3, "run " + run);
            }
        }

        [Fact]
        public void A_closed_polyline_held_whole_comes_back_as_one_piece_ending_where_it_began()
        {
            IReadOnlyList<Point2> square = new[] { P(1, 1), P(3, 1), P(3, 3), P(1, 3) };

            IReadOnlyList<IReadOnlyList<Point2>> pieces = Clipping.Polyline(square, true, new Bounds(0, 0, 10, 10));

            Assert.Equal(new[] { P(1, 1), P(3, 1), P(3, 3), P(1, 3), P(1, 1) }, Assert.Single(pieces));
        }

        [Fact]
        public void A_closed_polyline_cut_once_comes_back_as_one_open_piece_through_its_first_point()
        {
            IReadOnlyList<Point2> square = new[] { P(1, 1), P(3, 1), P(3, 3), P(1, 3) };

            IReadOnlyList<IReadOnlyList<Point2>> pieces = Clipping.Polyline(square, true, new Bounds(0, 0, 2, 10));

            Assert.Equal(new[] { P(2, 3), P(1, 3), P(1, 1), P(2, 1) }, Assert.Single(pieces));
        }

        [Fact]
        public void A_closed_polyline_is_joined_through_its_first_point_only_where_its_first_piece_starts_there()
        {
            // The last segment ends at the first point, which rounding at a billion metres puts on the rectangle's edge;
            // the first segment finds it 2^-52 m outside, and starts its piece on the edge. The pieces stay apart.
            double past = 1 + Math.Pow(2, -52);
            IReadOnlyList<Point2> closed = new[] { P(past, 0), P(0, 0), P(-1e9, 0) };

            IReadOnlyList<IReadOnlyList<Point2>> pieces = Clipping.Polyline(closed, true, new Bounds(-10, -10, 1, 10));

            Assert.Equal(2, pieces.Count);
            Assert.Equal(P(1, 0), pieces[0][0]);
            Assert.Equal(P(past, 0), pieces[1][pieces[1].Count - 1]);
        }

        [Fact]
        public void A_line_that_touches_the_rectangle_only_at_a_corner_comes_back_as_that_point()
        {
            // The rectangle holds its edges, as Bounds does. Each line meets the corner where it enters and leaves at once,
            // the leaving edge tested first in one and last in the other.
            var square = new Bounds(0, 0, 1, 1);

            Assert.Equal(new[] { P(1, 0), P(1, 0) }, Assert.Single(Clipping.Polyline(new[] { P(0, -1), P(2, 1) }, false, square)));
            Assert.Equal(new[] { P(1, 1), P(1, 1) }, Assert.Single(Clipping.Polyline(new[] { P(2, 0), P(0, 2) }, false, square)));
        }

        [Fact]
        public void An_open_polyline_through_the_rectangle_twice_comes_back_as_two_pieces_with_its_inside_points_kept()
        {
            IReadOnlyList<Point2> zigzag = new[] { P(-1, 1), P(2, 1), P(2, 5), P(-1, 5), P(-1, 5.5), P(1, 5.5) };

            IReadOnlyList<IReadOnlyList<Point2>> pieces = Clipping.Polyline(zigzag, false, new Bounds(0, 0, 4, 6));

            Assert.Equal(2, pieces.Count);
            Assert.Equal(new[] { P(0, 1), P(2, 1), P(2, 5), P(0, 5) }, pieces[0]);
            Assert.Equal(new[] { P(0, 5.5), P(1, 5.5) }, pieces[1]);
            Assert.Empty(Clipping.Polyline(new[] { P(-1, 7), P(1, 7) }, false, new Bounds(0, 0, 4, 6)));
            Assert.Equal(new[] { P(0, 6), P(4, 6) }, Assert.Single(Clipping.Polyline(new[] { P(-1, 6), P(5, 6) }, false, new Bounds(0, 0, 4, 6))));
        }

        [Fact]
        public void Nothing_comes_back_for_an_empty_rectangle_or_fewer_points_than_a_line_or_an_area_needs()
        {
            IReadOnlyList<Point2> square = new[] { P(1, 1), P(3, 1), P(3, 3), P(1, 3) };

            Assert.Empty(Clipping.Polyline(square, true, Bounds.Empty));
            Assert.Empty(Clipping.Loop(square, Bounds.Empty));
            Assert.Empty(Clipping.Polyline(new[] { P(1, 1) }, true, new Bounds(0, 0, 10, 10)));
            Assert.Empty(Clipping.Polyline(new Point2[0], false, new Bounds(0, 0, 10, 10)));
            Assert.Empty(Clipping.Loop(new[] { P(1, 1), P(2, 2) }, new Bounds(0, 0, 10, 10)));
            Assert.Empty(Clipping.Loop(square, new Bounds(5, 5, 9, 9)));
        }

        [Fact]
        public void A_loop_around_the_rectangle_becomes_the_rectangle_and_one_inside_it_stays_as_it_is()
        {
            IReadOnlyList<Point2> around = new[] { P(-5, -5), P(15, -5), P(15, 15), P(-5, 15) };
            IReadOnlyList<Point2> inside = new[] { P(1, 1), P(3, 1), P(2, 3) };

            IReadOnlyList<Point2> cut = Clipping.Loop(around, new Bounds(0, 0, 10, 4));

            Assert.Equal(40, Math.Abs(Area(cut)), 12);
            Assert.Equal(new Bounds(0, 0, 10, 4), Bounds.Of(cut));
            Assert.Equal(inside, Clipping.Loop(inside, new Bounds(0, 0, 10, 4)));
        }

        [Fact]
        public void Clipping_refuses_a_missing_list_and_neighbours_too_far_apart_for_their_difference()
        {
            IReadOnlyList<Point2> far = new[] { P(-double.MaxValue, 0), P(double.MaxValue, 0), P(0, 1) };
            IReadOnlyList<Point2> farUp = new[] { P(0, double.MaxValue), P(0, -double.MaxValue), P(1, 0) };

            Assert.Equal("points", Assert.Throws<ArgumentNullException>(() => Clipping.Polyline(null, false, Bounds.Empty)).ParamName);
            Assert.Equal("loop", Assert.Throws<ArgumentNullException>(() => Clipping.Loop(null, Bounds.Empty)).ParamName);
            Assert.Equal("points", Assert.Throws<ArgumentOutOfRangeException>(() => Clipping.Polyline(far, false, new Bounds(0, 0, 1, 1))).ParamName);
            Assert.Equal("points", Assert.Throws<ArgumentOutOfRangeException>(() => Clipping.Polyline(far, false, Bounds.Empty)).ParamName);
            Assert.Equal("loop", Assert.Throws<ArgumentOutOfRangeException>(() => Clipping.Loop(far, new Bounds(0, 0, 1, 1))).ParamName);
            Assert.Equal("loop", Assert.Throws<ArgumentOutOfRangeException>(() => Clipping.Loop(far, Bounds.Empty)).ParamName);
            Assert.Equal("points", Assert.Throws<ArgumentOutOfRangeException>(() => Clipping.Polyline(farUp, false, new Bounds(0, 0, 1, 1))).ParamName);
            Assert.Equal("loop", Assert.Throws<ArgumentOutOfRangeException>(() => Clipping.Loop(farUp, new Bounds(0, 0, 1, 1))).ParamName);
        }

        internal static Bounds RandomWindow(Random random)
        {
            double x = random.NextDouble() * 80 - 40, y = random.NextDouble() * 80 - 40;
            return new Bounds(Grid.X + x, Grid.Y + y, Grid.X + x + 1 + random.NextDouble() * 60, Grid.Y + y + 1 + random.NextDouble() * 60);
        }

        internal static bool Inside(Bounds window, Point2 p, double slack) =>
            p.X >= window.MinX - slack && p.X <= window.MaxX + slack && p.Y >= window.MinY - slack && p.Y <= window.MaxY + slack;

        internal static List<(Point2, Point2)> Segments(IReadOnlyList<Point2> points, bool closed)
        {
            var segments = new List<(Point2, Point2)>();
            for (int i = 0; i + 1 < points.Count; i++) segments.Add((points[i], points[i + 1]));
            if (closed && points.Count > 1) segments.Add((points[points.Count - 1], points[0]));
            return segments;
        }

        /// <summary>How far a point is from a segment, computed from the segment's start so grid coordinates stay exact.</summary>
        internal static double Distance(Point2 p, (Point2 A, Point2 B) s)
        {
            double dx = s.B.X - s.A.X, dy = s.B.Y - s.A.Y, px = p.X - s.A.X, py = p.Y - s.A.Y;
            double length = dx * dx + dy * dy;
            double t = length == 0 ? 0 : Math.Max(0, Math.Min(1, (px * dx + py * dy) / length));
            double ex = px - t * dx, ey = py - t * dy;
            return Math.Sqrt(ex * ex + ey * ey);
        }

        /// <summary>The signed area, by the shoelace formula about the first point.</summary>
        internal static double Area(IReadOnlyList<Point2> loop)
        {
            double sum = 0;
            for (int i = 1; i + 1 < loop.Count; i++)
                sum += (loop[i].X - loop[0].X) * (loop[i + 1].Y - loop[0].Y) - (loop[i + 1].X - loop[0].X) * (loop[i].Y - loop[0].Y);
            return sum / 2;
        }
    }
}
