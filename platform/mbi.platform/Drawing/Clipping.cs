using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace mbi.platform.drawing
{
    /// <summary>
    /// Lines and areas cut to a rectangle of the scene before they are converted (design-shell.md 8.2): cut to the view
    /// grown by at most <see cref="ViewTransform.MostMargin"/>, their device coordinates stay inside the range GDI+ draws,
    /// at any zoom (<see cref="ViewTransform.ToDevice"/>). Clip to the view grown by a margin wider than any stroke, and
    /// the cut ends and the edges an area gains along the rectangle stay off screen. It takes points and a window whose
    /// coordinates are within <see cref="double.MaxValue"/> / 2 either way, as a scene's are, so no two points it works
    /// with, the crossings it makes included, are too far apart for their difference to be finite. Inside and outside
    /// are decided in double, so a point within rounding of an edge may come back on either side of it.
    /// </summary>
    public static class Clipping
    {
        /// <summary>
        /// The pieces of a polyline inside a rectangle, in order, each of two or more points. A closed polyline that the
        /// rectangle cuts comes back as open pieces; one the rectangle holds whole comes back as one piece, its first point
        /// repeated at the end, to be drawn closed so its first corner is joined like the others. Fewer than two points
        /// give no piece.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="points"/> is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Two neighbouring points are <see cref="double.MaxValue"/> or more apart on an axis.</exception>
        public static IReadOnlyList<IReadOnlyList<Point2>> Polyline(IReadOnlyList<Point2> points, bool closed, Bounds window)
        {
            if (points == null) throw new ArgumentNullException(nameof(points));
            int segments = points.Count < 2 ? 0 : closed ? points.Count : points.Count - 1;
            for (int i = 0; i < segments; i++) Run(points[i], points[(i + 1) % points.Count], nameof(points));
            var pieces = new List<List<Point2>>();
            List<Point2> piece = null;
            for (int i = 0; i < segments && !window.IsEmpty; i++)
            {
                Point2 a = points[i], b = points[(i + 1) % points.Count];
                if (!Segment(a, b, window, out Point2 from, out Point2 to))
                {
                    piece = null;
                    continue;
                }
                if (piece == null || from != a)
                {
                    piece = new List<Point2> { from };
                    pieces.Add(piece);
                }
                piece.Add(to);
                if (to != b) piece = null;
            }

            // A closed polyline cut by the rectangle: its last piece runs on into its first through the first point.
            if (closed && pieces.Count > 1 && pieces[0][0] == points[0] && piece != null && piece[piece.Count - 1] == points[0])
            {
                piece.AddRange(pieces[0].GetRange(1, pieces[0].Count - 1));
                pieces.RemoveAt(0);
            }
            return pieces.ConvertAll(p => (IReadOnlyList<Point2>)p.AsReadOnly());
        }

        /// <summary>
        /// A closed loop cut to a rectangle (Sutherland and Hodgman): the loop of the part inside, which may run along the
        /// rectangle's edges. It is empty when the loop has fewer than three points or lies wholly beyond one edge of the
        /// rectangle. A loop that meets the rectangle only along an edge or at a corner, or winds round it without entering it,
        /// can come back as a loop of no area along the rectangle's edges: a fill leaves it blank, and a stroke draws it in the
        /// margin, off screen. A loop the rectangle holds whole comes back as it is, the same list when that list is
        /// read-only. Clip each loop of a polygon the same way and fill by the even-odd rule, and the holes stay holes.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="loop"/> is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Two neighbouring points are <see cref="double.MaxValue"/> or more apart on an axis.</exception>
        public static IReadOnlyList<Point2> Loop(IReadOnlyList<Point2> loop, Bounds window)
        {
            if (loop == null) throw new ArgumentNullException(nameof(loop));
            for (int i = 0; i < loop.Count; i++) Run(loop[i], loop[(i + 1) % loop.Count], nameof(loop));
            if (window.IsEmpty) return new Point2[0];
            if (loop.Count < 3) return new Point2[0];
            if (Holds(window, loop))
            {
                if (loop is ReadOnlyCollection<Point2>) return loop;
                var copy = new Point2[loop.Count];
                for (int i = 0; i < loop.Count; i++) copy[i] = loop[i];
                return Array.AsReadOnly(copy);
            }
            List<Point2> result = Cut(loop, Side.Left, window);
            result = Cut(result, Side.Right, window);
            result = Cut(result, Side.Bottom, window);
            result = Cut(result, Side.Top, window);
            return result.Count >= 3 ? result.AsReadOnly() : (IReadOnlyList<Point2>)new Point2[0];
        }

        /// <summary>
        /// The part of segment a–b inside the rectangle (Liang and Barsky), its ends exactly a and b wherever those are
        /// inside; false when no part is inside.
        /// </summary>
        internal static bool Segment(Point2 a, Point2 b, Bounds window, out Point2 from, out Point2 to)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y;
            double enter = 0, leave = 1;
            bool inside = Edge(-dx, a.X - window.MinX, ref enter, ref leave)
                          && Edge(dx, window.MaxX - a.X, ref enter, ref leave)
                          && Edge(-dy, a.Y - window.MinY, ref enter, ref leave)
                          && Edge(dy, window.MaxY - a.Y, ref enter, ref leave);
            from = inside && enter > 0 ? new Point2(a.X + enter * dx, a.Y + enter * dy) : a;
            to = inside && leave < 1 ? new Point2(a.X + leave * dx, a.Y + leave * dy) : b;
            return inside;
        }

        /// <summary>Refuses two neighbouring points whose difference is not finite, where a crossing could not be computed.</summary>
        private static void Run(Point2 a, Point2 b, string name)
        {
            if (double.IsInfinity(b.X - a.X) || double.IsInfinity(b.Y - a.Y))
                throw new ArgumentOutOfRangeException(name, "Two neighbouring points are " + a + " and " + b + ", too far apart for their difference to be finite.");
        }

        /// <summary>One edge's test: <paramref name="p"/> is the segment's run towards the outside, <paramref name="q"/> the room inside.</summary>
        private static bool Edge(double p, double q, ref double enter, ref double leave)
        {
            if (p == 0) return q >= 0;
            double t = q / p;
            if (p < 0)
            {
                if (t > leave) return false;
                if (t > enter) enter = t;
            }
            else
            {
                if (t < enter) return false;
                if (t < leave) leave = t;
            }
            return true;
        }

        private enum Side { Left, Right, Bottom, Top }

        private static bool Keeps(Point2 point, Side side, Bounds window)
        {
            switch (side)
            {
                case Side.Left: return point.X >= window.MinX;
                case Side.Right: return point.X <= window.MaxX;
                case Side.Bottom: return point.Y >= window.MinY;
                case Side.Top: return point.Y <= window.MaxY;
                default: throw new ArgumentOutOfRangeException(nameof(side), side, "No such side.");
            }
        }

        private static Point2 Crossing(Point2 a, Point2 b, Side side, Bounds window)
        {
            switch (side)
            {
                case Side.Left: return AtX(a, b, window.MinX);
                case Side.Right: return AtX(a, b, window.MaxX);
                case Side.Bottom: return AtY(a, b, window.MinY);
                case Side.Top: return AtY(a, b, window.MaxY);
                default: throw new ArgumentOutOfRangeException(nameof(side), side, "No such side.");
            }
        }

        private static bool Holds(Bounds window, IReadOnlyList<Point2> points)
        {
            for (int i = 0; i < points.Count; i++)
            {
                Point2 p = points[i];
                if (!(Keeps(p, Side.Left, window) && Keeps(p, Side.Right, window)
                      && Keeps(p, Side.Bottom, window) && Keeps(p, Side.Top, window)))
                    return false;
            }
            return true;
        }

        private static List<Point2> Cut(IReadOnlyList<Point2> loop, Side side, Bounds window)
        {
            var result = new List<Point2>(loop.Count + 4);
            for (int i = 0; i < loop.Count; i++)
            {
                Point2 current = loop[i], previous = loop[(i + loop.Count - 1) % loop.Count];
                if (Keeps(current, side, window))
                {
                    if (!Keeps(previous, side, window)) result.Add(Crossing(previous, current, side, window));
                    result.Add(current);
                }
                else if (Keeps(previous, side, window))
                {
                    result.Add(Crossing(previous, current, side, window));
                }
            }
            return result;
        }

        private static Point2 AtX(Point2 a, Point2 b, double x) => new Point2(x, a.Y + (b.Y - a.Y) * ((x - a.X) / (b.X - a.X)));

        private static Point2 AtY(Point2 a, Point2 b, double y) => new Point2(a.X + (b.X - a.X) * ((y - a.Y) / (b.Y - a.Y)), y);
    }
}
