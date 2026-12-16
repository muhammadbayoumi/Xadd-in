using System;
using System.Collections.Generic;
using System.Drawing;

namespace mbi.platform.drawing
{
    /// <summary>
    /// The size, in device pixels, of a label's text drawn <paramref name="emPixels"/> pixels to the em, as the canvas lays
    /// it out with its font (design-shell.md 8.4): the width of its longest line, and the height of all its lines. The scene
    /// measures no fonts, so the hit test asks the canvas.
    /// </summary>
    public delegate SizeF TextMeasure(Label label, double emPixels);

    /// <summary>
    /// Hit-testing in the drawing (design-shell.md 8.3): which shape a point of the scene picks in a view
    /// (<see cref="Pick"/>), and how far, in device pixels, the point lies from what a shape draws
    /// (<see cref="Distance"/>).
    /// </summary>
    public static class HitTesting
    {
        /// <summary>How far, in device pixels, the point is from what the shape draws in the view; 0 on it.</summary>
        /// <param name="shape">The shape, of any kind.</param>
        /// <param name="view">The view the shape is drawn in.</param>
        /// <param name="point">A point of the scene, each coordinate within <see cref="Scene.MostCoordinate"/>.</param>
        /// <param name="measure">How the canvas measures a label's text. It is asked only for a label, but never null.</param>
        /// <returns>The distance in device pixels: 0 on what the shape draws.</returns>
        /// <remarks>
        /// A label's box is the size <paramref name="measure"/> gives, its alignment point on the anchor, turned by its direction on the
        /// device about the anchor, as Graphics.DrawString places text at a point with a StringFormat's Alignment and
        /// LineAlignment; it is never squashed. Strokes are measured from their centre lines less half their width, so ends
        /// and corners count as round: a flat end is reached up to half the pen's width early. A filled area is 0 inside by
        /// the even-odd rule. An arc is measured on its chords, flattened to 0.01 pixel near the point.
        /// </remarks>
        /// <exception cref="ArgumentNullException">The shape, the view or the measure is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">A coordinate of the point passes <see cref="Scene.MostCoordinate"/>.</exception>
        /// <exception cref="InvalidOperationException">The measure gives a width or a height that is negative, NaN or infinite, or the shape is of a kind with no hit test.</exception>
        public static double Distance(Primitive shape, ViewTransform view, Point2 point, TextMeasure measure)
        {
            if (shape == null) throw new ArgumentNullException(nameof(shape));
            if (view == null) throw new ArgumentNullException(nameof(view));
            if (measure == null) throw new ArgumentNullException(nameof(measure));
            Require.Point(point, nameof(point));

            return Measure(shape, view, point, measure, double.PositiveInfinity);
        }

        /// <summary>
        /// The shape a point picks in a view (design-shell.md 8.3): of the shapes whose ink lies within the tolerance of
        /// the point, the one in the layer of the highest <see cref="Layer.HitPriority"/>, then the nearest, then the
        /// one drawn last. A shape with an empty <see cref="Primitive.Entity"/> is drawing only, and is never picked.
        /// </summary>
        /// <param name="scene">The scene, its layers in drawing order.</param>
        /// <param name="view">The view the scene is drawn in, at the scene's vertical exaggeration.</param>
        /// <param name="point">
        /// A point of the scene, each coordinate within <see cref="Scene.MostCoordinate"/>: where the pointer is, through
        /// <see cref="ViewTransform.ToWorld"/>.
        /// </param>
        /// <param name="tolerancePixels">
        /// How far from a shape's ink, in device pixels, the point still picks it: 0 or more, and at most
        /// <see cref="ViewTransform.MostMargin"/>.
        /// </param>
        /// <param name="measure">How the canvas measures a label's text. It is asked only for a label, but never null.</param>
        /// <returns>The shape picked, or null when no shape is within the tolerance.</returns>
        /// <remarks>
        /// A shape is a candidate when its bounds, grown by its reach on the device as culling grows them, and then
        /// by the tolerance, hold the point; only a candidate is measured, and an arc only within the tolerance of the
        /// point. A module that draws lines over an area puts the area in a layer of lower priority: otherwise a point
        /// a few pixels off a line, inside the area, picks the area.
        /// </remarks>
        /// <exception cref="ArgumentNullException">The scene, the view or the measure is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// A coordinate of the point passes <see cref="Scene.MostCoordinate"/>, or the tolerance is negative, not finite
        /// or over <see cref="ViewTransform.MostMargin"/>.
        /// </exception>
        /// <exception cref="ArgumentException">The view's vertical exaggeration is not the scene's.</exception>
        /// <exception cref="InvalidOperationException">
        /// The measure gives a width or a height that is negative, NaN or infinite, or a shape is of a kind with no
        /// hit test.
        /// </exception>
        public static Primitive Pick(Scene scene, ViewTransform view, Point2 point, double tolerancePixels, TextMeasure measure)
        {
            if (scene == null) throw new ArgumentNullException(nameof(scene));
            if (view == null) throw new ArgumentNullException(nameof(view));
            if (measure == null) throw new ArgumentNullException(nameof(measure));
            Require.Point(point, nameof(point));
            Require.Margin(tolerancePixels, nameof(tolerancePixels));
            if (view.VerticalExaggeration != scene.VerticalExaggeration)
                throw new ArgumentException("The view draws y " + view.VerticalExaggeration + " times x, and the scene "
                                            + scene.VerticalExaggeration + " times.", nameof(view));

            Primitive best = null;
            Layer bestLayer = null;
            double bestDistance = 0;
            foreach (Layer layer in scene.Layers)
            {
                foreach (Primitive shape in layer.Primitives)
                {
                    if (shape.Entity.IsEmpty) continue;

                    // Only a candidate is measured: its bounds grown by its reach on the device, then by the tolerance.
                    Bounds grown = Culling.Grown(shape, view)
                        .Inflate(tolerancePixels / view.Scale, tolerancePixels / view.ScaleUp);
                    if (!grown.Contains(point)) continue;
                    double distance = Measure(shape, view, point, measure, tolerancePixels);
                    if (distance > tolerancePixels) continue;

                    // The `<=` gives a tie to the shape drawn last.
                    if (best == null || layer.HitPriority > bestLayer.HitPriority
                        || (layer.HitPriority == bestLayer.HitPriority && distance <= bestDistance))
                    {
                        best = shape;
                        bestLayer = layer;
                        bestDistance = distance;
                    }
                }
            }
            return best;
        }

        /// <summary>
        /// The distance <see cref="Distance"/> gives, without its checks. An arc is measured in a window round the
        /// point grown by the distance to the arc's start or by <paramref name="most"/> and half the pen, whichever is
        /// less, and 1 pixel more: a distance up to <paramref name="most"/> is right to 0.01 pixel, and one past it
        /// comes out past <paramref name="most"/>, less 0.01 pixel.
        /// </summary>
        /// <param name="shape">The shape, of any kind.</param>
        /// <param name="view">The view the shape is drawn in.</param>
        /// <param name="point">A point of the scene, each coordinate within <see cref="Scene.MostCoordinate"/>.</param>
        /// <param name="measure">How the canvas measures a label's text. It is asked only for a label, but never null.</param>
        /// <param name="most">
        /// How far from the shape's ink, in device pixels, the distance must be right: infinity for every distance.
        /// </param>
        private static double Measure(Primitive shape, ViewTransform view, Point2 point, TextMeasure measure, double most)
        {
            switch (shape)
            {
                case Marker marker: return MarkerDistance(marker, point, view);
                case Label label: return LabelDistance(label, point, view, measure);
                case Symbol symbol: return SymbolDistance(symbol, point, view);
                case Polyline line: return PolylineDistance(line, point, view);
                case Polygon area: return PolygonDistance(area, point, view);
                case Arc arc: return ArcDistance(arc, point, view, most);
                default: throw new InvalidOperationException("No hit test for " + shape.GetType().Name + ".");
            }
        }

        /// <summary>
        /// How far the point is from a marker, which keeps its shape on the device in every unit (#141 part 2's decision
        /// 2): a dot's disc, a ring's circle, and a cross's two arms. The circle and the arms are drawn with the pen
        /// <see cref="Marker.OutlineWidth"/> wide, centred on themselves.
        /// </summary>
        private static double MarkerDistance(Marker marker, Point2 point, ViewTransform view)
        {
            double u, v;
            Offsets(point, marker.Point, view, out u, out v);
            double r = marker.Radius(view);
            double o = Marker.HalfPen(view);
            double d = Math.Sqrt(u * u + v * v);
            switch (marker.Kind)
            {
                case MarkerKind.Dot: return Math.Max(0, d - r);
                case MarkerKind.Ring: return Math.Max(0, Math.Abs(d - r) - o);
                case MarkerKind.Cross:
                    // The arms are the segments from (-r, 0) to (r, 0) and from (0, -r) to (0, r), in (u, v).
                    return Math.Max(0, Math.Min(Hypot(Math.Max(Math.Abs(u) - r, 0), v),
                                                Hypot(u, Math.Max(Math.Abs(v) - r, 0))) - o);
                default: throw new InvalidOperationException("No hit test for a marker of kind " + marker.Kind + ".");
            }
        }

        /// <summary>
        /// How far the point is from a label's box, in the label's own frame: a runs along the text from the anchor and b
        /// down it, so the box is a rectangle with the label's alignment point (a corner, the middle of an edge, or the
        /// centre) on (0, 0). The canvas's size is a float, taken into double without loss.
        /// </summary>
        /// <exception cref="InvalidOperationException">The measure gives a width or a height that is negative, NaN or infinite.</exception>
        private static double LabelDistance(Label label, Point2 point, ViewTransform view, TextMeasure measure)
        {
            double u, v;
            Offsets(point, label.Anchor, view, out u, out v);
            double em = view.PixelsOf(label.Size, label.Unit);
            SizeF box = measure(label, em);
            if (NoSize(box.Width) || NoSize(box.Height))
                throw new InvalidOperationException("The measure gives no size for the label \"" + label.Text + "\": "
                                                    + box.Width + " by " + box.Height + " pixels.");

            double width = box.Width, height = box.Height;
            double turn = view.ToDeviceAngle(label.Angle), down = -v;   // radians clockwise; the device's y axis runs down
            double a = u * Math.Cos(turn) + down * Math.Sin(turn);
            double b = -u * Math.Sin(turn) + down * Math.Cos(turn);
            double aFrom, aTo, bFrom, bTo;
            switch (label.Alignment)
            {
                case LabelAlignment.TopLeft: aFrom = 0; aTo = width; bFrom = 0; bTo = height; break;
                case LabelAlignment.TopCentre: aFrom = -width / 2; aTo = width / 2; bFrom = 0; bTo = height; break;
                case LabelAlignment.TopRight: aFrom = -width; aTo = 0; bFrom = 0; bTo = height; break;
                case LabelAlignment.MiddleLeft: aFrom = 0; aTo = width; bFrom = -height / 2; bTo = height / 2; break;
                case LabelAlignment.Centre: aFrom = -width / 2; aTo = width / 2; bFrom = -height / 2; bTo = height / 2; break;
                case LabelAlignment.MiddleRight: aFrom = -width; aTo = 0; bFrom = -height / 2; bTo = height / 2; break;
                case LabelAlignment.BottomLeft: aFrom = 0; aTo = width; bFrom = -height; bTo = 0; break;
                case LabelAlignment.BottomCentre: aFrom = -width / 2; aTo = width / 2; bFrom = -height; bTo = 0; break;
                case LabelAlignment.BottomRight: aFrom = -width; aTo = 0; bFrom = -height; bTo = 0; break;
                default: throw new InvalidOperationException("No box for a label aligned " + label.Alignment + ".");
            }
            return Hypot(Math.Max(Math.Max(aFrom - a, a - aTo), 0), Math.Max(Math.Max(bFrom - b, b - bTo), 0));
        }

        /// <summary>How far the point is from a symbol: from the square it is drawn in, its size in pixels on each side of the anchor.</summary>
        private static double SymbolDistance(Symbol symbol, Point2 point, ViewTransform view)
        {
            double u, v;
            Offsets(point, symbol.Anchor, view, out u, out v);
            // How far it is drawn from its anchor on each axis: the reach culling grows its bounds by.
            double s = symbol.DeviceReach(view);
            return Hypot(Math.Max(Math.Abs(u) - s, 0), Math.Max(Math.Abs(v) - s, 0));
        }

        /// <summary>
        /// How far the point is from a polyline: from its centre line, each segment from point to point and the closing one
        /// where it is closed, less half its stroke's width.
        /// </summary>
        private static double PolylineDistance(Polyline line, Point2 point, ViewTransform view)
            => Math.Max(0, PathDistance(line.Points, line.Closed, point, view) - Primitive.HalfWidth(line.Stroke, view));

        /// <summary>
        /// How far the point is from a polygon: 0 where its fill holds the point (<see cref="Holds"/>); otherwise from the
        /// centre lines of its loops, the outer one and each hole, less half its stroke's width, which is 0 with no stroke.
        /// </summary>
        private static double PolygonDistance(Polygon area, Point2 point, ViewTransform view)
        {
            if (area.FillRole != null && Holds(area, point))
                return 0;

            double least = PathDistance(area.Outer, true, point, view);
            foreach (IReadOnlyList<Point2> hole in area.Holes)
                least = Math.Min(least, PathDistance(hole, true, point, view));
            return Math.Max(0, least - Primitive.HalfWidth(area.Stroke, view));
        }

        /// <summary>
        /// Whether an area's fill holds the point, by the even-odd rule over every loop, the outer one and each hole, each
        /// taken closed: the answer flips for each edge from p to q whose ends lie on different sides of the point's level,
        /// where the edge crosses that level right of the point. In the scene's own coordinates, as the exaggeration turns
        /// no inside into an outside.
        /// </summary>
        private static bool Holds(Polygon area, Point2 point)
        {
            bool inside = false;
            for (int loop = 0; loop <= area.Holes.Count; loop++)
            {
                // Loop 0 is the outer one; those after it are the holes.
                IReadOnlyList<Point2> points = loop == 0 ? area.Outer : area.Holes[loop - 1];
                for (int i = 0; i < points.Count; i++)
                {
                    // The edge from p to q, the last point's back to the first.
                    Point2 p = points[i], q = points[i + 1 == points.Count ? 0 : i + 1];
                    if ((p.Y > point.Y) != (q.Y > point.Y)
                        && point.X < p.X + (point.Y - p.Y) * (q.X - p.X) / (q.Y - p.Y))
                        inside = !inside;
                }
            }
            return inside;
        }

        /// <summary>
        /// How far the point is from an arc, measured on its chords, less half its stroke's width. The arc is flattened to
        /// 0.01 pixel only inside a window reaching 1 pixel more than the less of the distance from the point to the
        /// arc's start and of <paramref name="most"/> and half the stroke's width: the start is on the arc, so that
        /// distance bounds the arc's own from above, and every chord left coarse lies outside the window, further still.
        /// So the answer is within 0.01 pixel of the arc up to <paramref name="most"/> (<see cref="Measure"/>), and past
        /// it comes out past it, less 0.01 pixel.
        /// </summary>
        private static double ArcDistance(Arc arc, Point2 point, ViewTransform view, double most)
        {
            double h = Primitive.HalfWidth(arc.Stroke, view);
            Point2 start = Arc.PointAt(arc.Centre, arc.Radius, arc.StartAngle);
            double toStart = SegmentDistance(point, start, start, view);
            double grow = Math.Min(toStart, most + h) + 1;
            Bounds window = Bounds.Of(point).Inflate(grow / view.Scale, grow / view.ScaleUp);
            IReadOnlyList<Point2> points = Flattening.Arc(arc.Centre, arc.Radius, arc.StartAngle, arc.SweepAngle, view, window,
                                                          Flattening.SmallestTolerance);
            return Math.Max(0, PathDistance(points, false, point, view) - h);
        }

        /// <summary>
        /// How far the point is from the segment from <paramref name="a"/> to <paramref name="b"/> on the device: the
        /// length of what is left of the offset to <paramref name="a"/> once its part along the segment is taken away, that
        /// part held to the segment's length. A segment of no length is a point.
        /// </summary>
        private static double SegmentDistance(Point2 point, Point2 a, Point2 b, ViewTransform view)
        {
            double pu, pv, du, dv;
            Offsets(point, a, view, out pu, out pv);
            Offsets(b, a, view, out du, out dv);
            double square = du * du + dv * dv;
            double t = square > 0 ? Math.Max(0, Math.Min(1, (pu * du + pv * dv) / square)) : 0;
            return Hypot(pu - t * du, pv - t * dv);
        }

        /// <summary>
        /// How far the point is from a path's centre line on the device: the least of its segments' distances, from each
        /// point to the next, and from the last point back to the first where the path is closed.
        /// </summary>
        private static double PathDistance(IReadOnlyList<Point2> points, bool closed, Point2 point, ViewTransform view)
        {
            double least = double.PositiveInfinity;
            for (int i = 1; i < points.Count; i++)
                least = Math.Min(least, SegmentDistance(point, points[i - 1], points[i], view));
            if (closed)
                least = Math.Min(least, SegmentDistance(point, points[points.Count - 1], points[0], view));
            return least;
        }

        /// <summary>
        /// How far <paramref name="point"/> is from <paramref name="centre"/> on the device: <paramref name="u"/> pixels
        /// across, to the right, and <paramref name="v"/> pixels up. In double, and never through
        /// <see cref="ViewTransform.ToDevice"/>: the difference is taken before either number grows, so grid coordinates
        /// near 2.7 million metres keep the pixel they stand for.
        /// </summary>
        private static void Offsets(Point2 point, Point2 centre, ViewTransform view, out double u, out double v)
        {
            u = (point.X - centre.X) * view.Scale;
            v = (point.Y - centre.Y) * view.ScaleUp;
        }

        /// <summary>The length of a vector given across and up, in device pixels.</summary>
        private static double Hypot(double across, double up) => Math.Sqrt(across * across + up * up);

        /// <summary>Whether a size the canvas gives is no size at all: negative, NaN or infinite.</summary>
        private static bool NoSize(double value) => value < 0 || double.IsNaN(value) || double.IsInfinity(value);
    }
}
