using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace mbi.platform.drawing
{
    /// <summary>
    /// Where a hatched area's lines lie (#141 phase 2): lines rising at 45° on the device, <see cref="Polygon.HatchSpacingDip"/>
    /// apart square to them, in phase with the device point the scene's origin falls on, clipped to the area by the even-odd
    /// rule. Pure and in double, so the screen, the PDF writer and the CAD writer draw the same lines (#1106).
    /// </summary>
    public static class Hatching
    {
        // The shortest segment kept, in device pixels along the line's x: far under any pen, far over rounding.
        private const double LeastAlong = 1e-6;

        /// <summary>
        /// The hatch's lines over the part of <paramref name="area"/> inside <paramref name="window"/>, as segments in world
        /// coordinates, each running from its lower left end to its upper right end on the device. Empty for an area that
        /// is not hatched, or none of which lies in the window.
        /// </summary>
        /// <param name="area">The area.</param>
        /// <param name="view">The view the lines are laid out for: their spacing and phase are on its device.</param>
        /// <param name="window">The part of the scene to hatch, as the renderer clips to it.</param>
        /// <exception cref="ArgumentNullException">The area or the view is null.</exception>
        public static IReadOnlyList<(Point2 From, Point2 To)> Lines(Polygon area, ViewTransform view, Bounds window)
        {
            if (area == null) throw new ArgumentNullException(nameof(area));
            if (view == null) throw new ArgumentNullException(nameof(view));
            var lines = new List<(Point2 From, Point2 To)>();
            if (area.Pattern != FillPattern.Hatch45 || window.IsEmpty) return lines.AsReadOnly();

            List<IReadOnlyList<Point2>> loops = new[] { area.Outer }.Concat(area.Holes)
                .Select(loop => Clipping.Loop(loop, window)).Where(loop => loop.Count >= 3).ToList();
            if (loops.Count == 0) return lines.AsReadOnly();

            // ViewTransform.ToDevice's own formula, kept in double: device x runs right and device y down.
            double halfWidth = view.Device.Width / 2.0, halfHeight = view.Device.Height / 2.0;
            double Sx(Point2 p) => halfWidth + (p.X - view.WorldCentre.X) * view.Scale;
            double Sy(Point2 p) => halfHeight - (p.Y - view.WorldCentre.Y) * view.ScaleUp;
            double S(Point2 p) => Sx(p) + Sy(p);

            // Each line is sx + sy = c. c steps by the spacing times √2, from the device point the scene's (0, 0) falls on,
            // so the hatch stays on the drawing when the view pans, as SceneRenderer drew it before (#1152).
            double step = view.DeviceLength(Polygon.HatchSpacingDip, SizeUnit.Device) * Math.Sqrt(2);
            double origin = halfWidth - view.WorldCentre.X * view.Scale + halfHeight + view.WorldCentre.Y * view.ScaleUp;
            double lowest = double.PositiveInfinity, highest = double.NegativeInfinity;
            foreach (IReadOnlyList<Point2> loop in loops)
            {
                foreach (Point2 p in loop)
                {
                    double s = S(p);
                    lowest = Math.Min(lowest, s);
                    highest = Math.Max(highest, s);
                }
            }

            var crossings = new List<(double Along, Point2 At)>();
            for (double c = origin + Math.Ceiling((lowest - origin) / step) * step; c <= highest; c += step)
            {
                // An edge counts when its ends lie on either side of the line, half open: a vertex on the line counts
                // once, and an edge along it never. The crossing is worked out in the world, from where it falls on the edge.
                crossings.Clear();
                foreach (IReadOnlyList<Point2> loop in loops)
                {
                    for (int i = 0; i < loop.Count; i++)
                    {
                        Point2 p = loop[i], q = loop[(i + 1) % loop.Count];
                        double sp = S(p), sq = S(q);
                        if ((sp < c) == (sq < c)) continue;
                        double t = (c - sp) / (sq - sp);
                        crossings.Add((Sx(p) + t * (Sx(q) - Sx(p)), new Point2(p.X + t * (q.X - p.X), p.Y + t * (q.Y - p.Y))));
                    }
                }

                // Along the line by device x, which is from its lower left end to its upper right; first with second, third
                // with fourth: each pair lies inside the area by the even-odd rule.
                crossings.Sort((a, b) => a.Along.CompareTo(b.Along));
                for (int i = 0; i + 1 < crossings.Count; i += 2)
                {
                    // Two crossings that are one point up to rounding, as a vertex the line touches, or the coincident
                    // edges a window clip leaves, are no segment (#1235 gate, SHOULD-2).
                    if (crossings[i + 1].Along - crossings[i].Along > LeastAlong) lines.Add((crossings[i].At, crossings[i + 1].At));
                }
            }

            return new ReadOnlyCollection<(Point2 From, Point2 To)>(lines);
        }
    }
}
