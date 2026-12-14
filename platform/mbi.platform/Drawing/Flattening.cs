using System;
using System.Collections.Generic;

namespace mbi.platform.drawing
{
    /// <summary>
    /// Arcs turned into straight segments in the scene, before clipping, with as many segments as the view needs: the arc
    /// is halved until each piece either strays no more than a tolerance from its chord on the device, or cannot show in
    /// the window at all. A piece that cannot show stays one chord, and the chord lies inside that piece's rectangle, so
    /// it stays out of the window too and clipping removes it. A circle many times the device's size at a deep zoom so
    /// costs segments only where it shows. A circle sized in metres that keeps its shape under a vertical exaggeration
    /// (<see cref="Round"/>) is turned the same way.
    /// </summary>
    public static class Flattening
    {
        /// <summary>
        /// The points along an arc, from its start to its end. A full turn ends exactly at its first point, so it is drawn
        /// closed (<see cref="Clipping.Polyline"/>).
        /// </summary>
        /// <param name="centre">The arc's centre, each coordinate within <see cref="Scene.MostCoordinate"/>.</param>
        /// <param name="radius">Its radius, over 0 and at most <see cref="Scene.MostSize"/>.</param>
        /// <param name="startAngle">Where it starts, in radians, within <see cref="Scene.MostAngle"/>.</param>
        /// <param name="sweepAngle">How far it turns, not 0 and at most a full turn either way, as <see cref="drawing.Arc.SweepAngle"/> takes it.</param>
        /// <param name="view">The view it is drawn in, whose larger scale decides how far a chord strays.</param>
        /// <param name="window">
        /// The rectangle of the scene the arc is clipped to afterwards: the view's own, grown by a margin
        /// (<see cref="ViewTransform.VisibleWorld"/>). The arc is halved only inside it, so a window far larger than the
        /// device costs points the device never shows.
        /// </param>
        /// <param name="tolerancePixels">How far, in device pixels, a chord may stray from the arc where it shows; at least <see cref="SmallestTolerance"/>.</param>
        /// <exception cref="ArgumentNullException">The view is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">A number is out of range.</exception>
        public static IReadOnlyList<Point2> Arc(Point2 centre, double radius, double startAngle, double sweepAngle,
                                                ViewTransform view, Bounds window, double tolerancePixels)
        {
            if (view == null) throw new ArgumentNullException(nameof(view));
            Require.Point(centre, nameof(centre));
            Require.Size(radius, nameof(radius));
            Require.Angle(startAngle, nameof(startAngle));
            sweepAngle = drawing.Arc.Sweep(sweepAngle);
            if (!(Require.Finite(tolerancePixels, nameof(tolerancePixels)) >= SmallestTolerance))
                throw new ArgumentOutOfRangeException(nameof(tolerancePixels), tolerancePixels, "The tolerance is at least " + SmallestTolerance + " pixel.");

            return Turn(centre, radius, startAngle, sweepAngle, window,
                        tolerancePixels / (view.Scale * Math.Max(1, view.VerticalExaggeration))).AsReadOnly();
        }

        /// <summary>
        /// The points round a circle sized in metres that keeps its shape under a vertical exaggeration (design-shell.md
        /// 8.2, #141 part 2's decision 2): a marker's dot or ring (<see cref="Marker"/>). On the device it is a circle
        /// <paramref name="radius"/> times <see cref="ViewTransform.Scale"/> pixels from the centre at every exaggeration.
        /// In the scene it is an ellipse, <paramref name="radius"/> across and <paramref name="radius"/> over the
        /// exaggeration up. The points start at angle 0, turn anticlockwise, and end exactly at the first point, so they
        /// are drawn closed (<see cref="Clipping.Polyline"/>). An arc of the scene, which is exaggerated like any other
        /// geometry, is <see cref="Arc"/>.
        /// </summary>
        /// <param name="centre">The circle's centre, each coordinate within <see cref="Scene.MostCoordinate"/>.</param>
        /// <param name="radius">Its radius, over 0 and at most <see cref="Scene.MostSize"/>.</param>
        /// <param name="view">The view it is drawn in, whose scale decides how far a chord strays.</param>
        /// <param name="window">
        /// The rectangle of the scene the circle is clipped to afterwards: the view's own, grown by a margin
        /// (<see cref="ViewTransform.VisibleWorld"/>). The circle is halved only inside it, so a window far larger than
        /// the device costs points the device never shows.
        /// </param>
        /// <param name="tolerancePixels">How far, in device pixels, a chord may stray from the circle where it shows; at least <see cref="SmallestTolerance"/>.</param>
        /// <exception cref="ArgumentNullException">The view is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">A number is out of range.</exception>
        public static IReadOnlyList<Point2> Round(Point2 centre, double radius, ViewTransform view, Bounds window, double tolerancePixels)
        {
            if (view == null) throw new ArgumentNullException(nameof(view));
            Require.Point(centre, nameof(centre));
            Require.Size(radius, nameof(radius));
            if (!(Require.Finite(tolerancePixels, nameof(tolerancePixels)) >= SmallestTolerance))
                throw new ArgumentOutOfRangeException(nameof(tolerancePixels), tolerancePixels, "The tolerance is at least " + SmallestTolerance + " pixel.");

            // The circle is round where the exaggeration is undone about its centre: there it is flattened, against the
            // window stretched the same way, and judged at the scale across.
            double exaggeration = view.VerticalExaggeration;
            Bounds stretched = window.IsEmpty ? window
                : new Bounds(window.MinX, centre.Y + (window.MinY - centre.Y) * exaggeration,
                             window.MaxX, centre.Y + (window.MaxY - centre.Y) * exaggeration);
            List<Point2> points = Turn(centre, radius, 0, drawing.Arc.FullTurn, stretched, tolerancePixels / view.Scale);

            // Back in the scene, where the exaggeration stretches it into the circle the device shows.
            for (int i = 0; i < points.Count; i++)
                points[i] = new Point2(points[i].X, centre.Y + (points[i].Y - centre.Y) / exaggeration);
            return points.AsReadOnly();
        }

        /// <summary>
        /// The points of the circle of <paramref name="radius"/> round <paramref name="centre"/>, from
        /// <paramref name="startAngle"/> through <paramref name="sweepAngle"/>. A full turn ends exactly at its first
        /// point, so it is drawn closed (<see cref="Clipping.Polyline"/>).
        /// </summary>
        private static List<Point2> Turn(Point2 centre, double radius, double startAngle, double sweepAngle,
                                         Bounds window, double tolerance)
        {
            var points = new List<Point2> { drawing.Arc.PointAt(centre, radius, startAngle) };
            // Quarter turns at most to begin with, so every piece's rectangle is tight around it.
            int quarters = (int)Math.Ceiling(Math.Abs(sweepAngle) / (Math.PI / 2));
            double step = sweepAngle / quarters;
            for (int i = 0; i < quarters; i++)
            {
                double from = startAngle + i * step;
                double to = i == quarters - 1 ? startAngle + sweepAngle : from + step;
                Halve(centre, radius, from, to, window, tolerance, 0, points);
            }
            if (Math.Abs(sweepAngle) == drawing.Arc.FullTurn) points[points.Count - 1] = points[0];
            return points;
        }

        /// <summary>Adds the points after <paramref name="from"/> up to <paramref name="to"/>, halving where the view needs it.</summary>
        private static void Halve(Point2 centre, double radius, double from, double to, Bounds window, double tolerance,
                                  int depth, List<Point2> points)
        {
            double sweep = to - from;
            // How far the arc strays from its chord: r(1 - cos(sweep/2)), written as 2r sin²(sweep/4) to keep small sweeps exact.
            double sine = Math.Sin(sweep / 4);
            double strays = 2 * radius * sine * sine;
            if (strays <= tolerance || depth >= DeepestHalving
                || !drawing.Arc.BoundsOf(centre, radius, from, sweep).Intersects(window))
            {
                points.Add(drawing.Arc.PointAt(centre, radius, to));
                return;
            }
            double middle = from + sweep / 2;
            Halve(centre, radius, from, middle, window, tolerance, depth + 1, points);
            Halve(centre, radius, middle, to, window, tolerance, depth + 1, points);
        }

        /// <summary>
        /// The finest tolerance, in device pixels. This session's own floor: it keeps the count of points in the
        /// thousands for any window a few thousand pixels across, where a careless 10⁻⁹ would ask for millions.
        /// </summary>
        public const double SmallestTolerance = 0.01;

        /// <summary>
        /// How many times a quarter turn is halved at most: 2^30 pieces each, where a chord strays under 3e-19 of the
        /// radius, below how closely a double places a point on the arc at all (its centre plus the radius times a cosine,
        /// about 1e-16 of the radius). A guard against a loop, not a measure.
        /// </summary>
        private const int DeepestHalving = 30;
    }
}
