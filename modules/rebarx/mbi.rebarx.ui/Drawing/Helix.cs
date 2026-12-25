using System;
using System.Collections.Generic;
using mbi.platform.drawing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>
    /// A spiral as it is, a helix seen from the side (#1230 round 2, note 1: «يجب الرسمم يكون حقيقى حتى لو فى section»):
    /// each turn's front half runs from the left edge to the right while the bar drops half a pitch, and its back half
    /// returns, hidden. This is the owner's reference page's helix(), docs/rebarx/pages/2026-12-21-sheet-2-content/build.py
    /// (s2:391-407), with y turned up. It knows nothing of where it is drawn: sheet 2's spiral detail draws it
    /// (<see cref="DetailsScene"/>, #1373), and so does the elevation (<see cref="ElevationScene"/>, #1328 part b2).
    /// </summary>
    internal static class Helix
    {
        /// <summary>
        /// How wide a back half is drawn, as a share of a front half's width: 0.7 (s2:406). Each drawing that takes the helix
        /// draws its back halves at this share.
        /// </summary>
        internal const double BackShare = 0.7;

        private const int StepsPerHalf = 12;

        // A spiral outside the cage must reach its entered end even when it finishes part way
        // through a half turn. Return that last arc in model mm for the elevation and toe detail.
        internal static Point2[] LastPart(double radius, double from, double to, double pitch, double cage)
        {
            if (to <= cage + BarCutting.Tolerance) return Array.Empty<Point2>();
            double half = pitch / 2;
            int full = (int)Math.Floor((to - from + BarCutting.Tolerance) / half);
            double start = from + full * half;
            if (to <= start + BarCutting.Tolerance) return Array.Empty<Point2>();
            int steps = Math.Max(2, (int)Math.Ceiling(StepsPerHalf * (to - start) / half));
            var points = new Point2[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                double at = start + (to - start) * i / steps;
                points[i] = new Point2(-radius * Math.Cos(Math.PI * (full % 2 + (at - start) / half)), -at);
            }
            return points;
        }

        /// <summary>
        /// The helix's halves, as point lists. Turn k's half h (0 the front, 1 the back) is <paramref name="steps"/> + 1
        /// points; point i is at t = h + i / steps, x = centre − r cos(π t) and y = top − pitch (k + t / 2), with centre and r
        /// the middle and the half of left to right. The front halves run left to right and the back halves right to left.
        /// All lengths are in the caller's world units, y up.
        /// </summary>
        /// <param name="left">The helix's left edge.</param>
        /// <param name="right">Its right edge: past <paramref name="left"/>.</param>
        /// <param name="top">Where the first turn starts.</param>
        /// <param name="pitch">How far down one turn goes: over 0.</param>
        /// <param name="turns">How many turns: 1 or more.</param>
        /// <param name="steps">How many straight pieces a half turn is drawn in: 2 or more.</param>
        /// <returns>The front halves and the back halves, one each a turn, top turn first.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="right"/> is not past <paramref name="left"/>, the pitch is not over 0, there is no turn, or
        /// <paramref name="steps"/> is under 2.
        /// </exception>
        internal static (IReadOnlyList<Point2[]> Front, IReadOnlyList<Point2[]> Back) Of(double left, double right, double top, double pitch,
                                                                                           int turns, int steps = StepsPerHalf)
        {
            if (!(right > left)) throw new ArgumentOutOfRangeException(nameof(right), right, "The right edge is past the left edge.");
            if (!(pitch > 0)) throw new ArgumentOutOfRangeException(nameof(pitch), pitch, "The pitch is over 0.");
            if (turns < 1) throw new ArgumentOutOfRangeException(nameof(turns), turns, "A helix has a turn or more.");
            if (steps < 2) throw new ArgumentOutOfRangeException(nameof(steps), steps, "A half turn is drawn in 2 pieces or more.");

            double centre = (left + right) / 2, r = (right - left) / 2;
            var front = new List<Point2[]>(turns);
            var back = new List<Point2[]>(turns);
            for (int k = 0; k < turns; k++)
                for (int h = 0; h < 2; h++)
                {
                    var points = new Point2[steps + 1];
                    for (int i = 0; i <= steps; i++)
                    {
                        double t = h + (double)i / steps;
                        points[i] = new Point2(centre - r * Math.Cos(Math.PI * t), top - pitch * (k + t / 2));
                    }
                    (h == 0 ? front : back).Add(points);
                }
            return (front, back);
        }
    }
}
