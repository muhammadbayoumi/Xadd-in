using System;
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
    /// Hit-testing in the drawing (design-shell.md 8.3): how far a point of the scene lies from what a shape draws in a
    /// view, in device pixels. The distance is the exact one a pick compares with its tolerance; finding the candidates
    /// by bounds, and the tolerance, come later.
    /// </summary>
    public static class HitTesting
    {
        /// <summary>How far, in device pixels, the point is from what the shape draws in the view; 0 on it.</summary>
        /// <param name="shape">The shape: a <see cref="Marker"/>, a <see cref="Label"/> or a <see cref="Symbol"/>.</param>
        /// <param name="view">The view the shape is drawn in.</param>
        /// <param name="point">A point of the scene, each coordinate within <see cref="Scene.MostCoordinate"/>.</param>
        /// <param name="measure">How the canvas measures a label's text. It is asked only for a label, but never null.</param>
        /// <returns>The distance in device pixels: 0 on what the shape draws.</returns>
        /// <remarks>
        /// A label's box is the size `measure` gives, its alignment point on the anchor, turned by its direction on the
        /// device about the anchor, as Graphics.DrawString places text at a point with a StringFormat's Alignment and
        /// LineAlignment; it is never squashed.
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

            switch (shape)
            {
                case Marker marker: return MarkerDistance(marker, point, view);
                case Label label: return LabelDistance(label, point, view, measure);
                case Symbol symbol: return SymbolDistance(symbol, point, view);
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
            double r = view.PixelsOf(marker.Size, marker.Unit) / 2;
            double o = view.PixelsOf(Marker.OutlineWidth, SizeUnit.Device) / 2;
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
            double s = view.PixelsOf(symbol.Size, SizeUnit.Device);
            return Hypot(Math.Max(Math.Abs(u) - s, 0), Math.Max(Math.Abs(v) - s, 0));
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
