using System;
using System.Collections.Generic;

namespace mbi.platform.drawing
{
    /// <summary>
    /// A dimension (#141 phase 2, D3): the distance from <see cref="From"/> to <see cref="To"/>, shown on a line
    /// <see cref="Offset"/> metres to their left, with extension lines, ticks at 45° and the module's text over a halo, on
    /// the line or over a leader at <see cref="TextAt"/>. The text is the module's, from its model, never measured from the
    /// drawing, so an exaggerated elevation still reads true. Its parts are laid out for each view (<see cref="Parts"/>).
    /// </summary>
    public sealed class Dimension : Primitive
    {
        /// <summary>Creates a dimension.</summary>
        /// <param name="entity">What the dimension stands for; empty for drawing only.</param>
        /// <param name="from">The first of the two points the distance lies between.</param>
        /// <param name="to">The second of the two points: a different point, far enough from the first for the dimension line to have two ends.</param>
        /// <param name="offset">Where the dimension line lies from the two points, in metres: along the normal to the left of the line from <paramref name="from"/> to <paramref name="to"/>, so a positive offset puts it on that left; 0 on the points themselves.</param>
        /// <param name="text">The text, as the module gives it.</param>
        /// <param name="size">The text's em size, over 0 and at most <see cref="Scene.MostSize"/>, in <paramref name="unit"/>: the size of the font it is drawn with.</param>
        /// <param name="unit">The unit of <paramref name="size"/>.</param>
        /// <param name="textAt">Where the text is placed, hanging level over a leader from the middle of the line; null to lay it along the line's middle.</param>
        /// <param name="role">The colour role of every part.</param>
        /// <exception cref="ArgumentException">The two points are the same, or so close that the dimension line has no two ends, or the text or the role is null, empty or white space.</exception>
        /// <exception cref="ArgumentOutOfRangeException">A coordinate of a point passes <see cref="Scene.MostCoordinate"/>, the offset is not finite or passes <see cref="Scene.MostCoordinate"/>, the size is out of range, or the unit is undefined.</exception>
        public Dimension(EntityRef entity, Point2 from, Point2 to, double offset, string text, double size, SizeUnit unit,
                         Point2? textAt, string role)
            : base(entity, WorldBounds(from, to, offset, text, size, unit, textAt, role))
        {
            From = from;
            To = to;
            Offset = offset;
            Text = text;
            Size = size;
            Unit = unit;
            TextAt = textAt;
            Role = role;
        }

        /// <summary>The first of the two points the distance lies between.</summary>
        public Point2 From { get; }

        /// <summary>The second of the two points the distance lies between.</summary>
        public Point2 To { get; }

        /// <summary>
        /// Where the dimension line lies from the two points, in metres: along the normal to the left of the line from
        /// <see cref="From"/> to <see cref="To"/>, so a positive offset puts it on that left, and 0 on the points themselves.
        /// </summary>
        public double Offset { get; }

        /// <summary>The text, as the module gives it.</summary>
        public string Text { get; }

        /// <summary>The text's em size, in <see cref="Unit"/>: the size of the font it is drawn with.</summary>
        public double Size { get; }

        /// <summary>The unit of <see cref="Size"/>.</summary>
        public SizeUnit Unit { get; }

        /// <summary>Where the text is placed, level over a leader from the middle of the line; null when it lies along the line's middle.</summary>
        public Point2? TextAt { get; }

        /// <summary>The colour role of every part.</summary>
        public string Role { get; }

        // The furthest a line or a tick reaches past the points in the bounds: an extension line's 6 DIP past the dimension
        // line and half its 1 DIP, or a tick's 4 DIP along each axis and half its 1.6. Then the text with its halo, from an
        // anchor that lies in the bounds. A size on the device adds to the reach and not to the world bounds.
        internal override double DeviceReach(ViewTransform view)
            => Math.Max(view.PixelsOf(Math.Max(DimensionLayout.OvershootDip + DimensionLayout.LineWidthDip / 2,
                                               DimensionLayout.TickDip * Math.Sqrt(2) + DimensionLayout.TickWidthDip / 2), SizeUnit.Device),
                       view.PixelsOf(Label.Reach(Text, Size), Unit) + view.PixelsOf(Label.HaloDip, SizeUnit.Device));

        /// <summary>
        /// The polylines and the label that draw this dimension in <paramref name="view"/>, each carrying its entity:
        /// extension lines, the dimension line, two ticks, a leader when the text is placed away, and the text with a halo.
        /// The renderer, the hit test and a later export draw these.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="view"/> is null.</exception>
        public IReadOnlyList<Primitive> Parts(ViewTransform view)
        {
            if (view == null) throw new ArgumentNullException(nameof(view));

            // Zoomed so far out that an overshoot's 6 DIP, the furthest a part reaches past the points in either axis,
            // carries a point past the scene's edge, or so that the dimension line is shorter on the device than any
            // tick can take a direction from, the dimension is far under a pixel: it draws nothing (#1208 gate, MUST-1).
            (Point2 A, Point2 B) ends = DimensionLayout.Ends(From, To, Offset);
            double reach = DimensionLayout.OvershootDip * view.Dpi / 96 / Math.Min(view.Scale, view.ScaleUp);
            double far = Math.Max(Math.Max(Far(From), Far(To)), Math.Max(Far(ends.A), Far(ends.B)));
            double across = Math.Abs(ends.B.X - ends.A.X) * view.Scale, up = Math.Abs(ends.B.Y - ends.A.Y) * view.ScaleUp;
            if (far + reach > Scene.MostCoordinate || Math.Max(across, up) < LeastDevice) return new Primitive[0];
            return DimensionLayout.Parts(Entity, From, To, Offset, Text, Size, Unit, TextAt, Role, view);
        }

        // The shortest dimension, in metres, on either axis. Its ticks take their direction from the line's length on the
        // device, squared and rooted in double, and a length that underflows when squared leaves them none: the parts then
        // hold points that are not numbers. At the least scale a view draws (ViewTransform.LeastScale), the square root of
        // double.Epsilon metres is the least whose square is not 0.
        // The shortest dimension line, in device pixels, that Parts lays out: far under a pixel, and far over the
        // length whose square underflows.
        private const double LeastDevice = 1e-100;

        private static double Far(Point2 point) => Math.Max(Math.Abs(point.X), Math.Abs(point.Y));

        private static readonly double LeastLength = Math.Sqrt(double.Epsilon) / ViewTransform.LeastScale;

        // The checks, each after the ones before it, then the bounds: the rectangle of the two points, the dimension line's
        // two ends and the text's place. A text sized in metres adds its box, as a world-sized label's bounds hold its own.
        private static Bounds WorldBounds(Point2 from, Point2 to, double offset, string text, double size, SizeUnit unit,
                                          Point2? textAt, string role)
        {
            Require.Point(from, nameof(from));
            Require.Point(to, nameof(to));
            if (from == to) throw new ArgumentException("A dimension's two ends are different points.", nameof(to));

            if (Math.Abs(Require.Finite(offset, nameof(offset))) > Scene.MostCoordinate)
                throw new ArgumentOutOfRangeException(nameof(offset), offset, "The offset is within " + Scene.MostCoordinate + " m either way.");

            // Two ends a hair apart give a zero length or span, which Parts would turn into NaN points and a Polyline that
            // throws on the first paint (#1150 gate, SHOULD-2). The length is held to a bound, and not to its square's
            // underflow, which is not one answer on every build: a 32-bit Release build keeps the square in a register
            // wider than a double, where 1e-200 m squared is not 0, and took a dimension that a 64-bit build refuses.
            double across = to.X - from.X, up = to.Y - from.Y;
            if (Math.Max(Math.Abs(across), Math.Abs(up)) < LeastLength) throw new ArgumentException("A dimension's two ends are different points.", nameof(to));

            // With that length and an offset within MostCoordinate both ends are finite points. Two still round to one
            // when the points are a hair apart: the line then has no length.
            (Point2 A, Point2 B) ends = DimensionLayout.Ends(from, to, offset);
            if (ends.A == ends.B) throw new ArgumentException("A dimension's two ends are different points.", nameof(to));
            Point2 a = Require.Point(ends.A, nameof(offset)), b = Require.Point(ends.B, nameof(offset));

            Require.Text(text, nameof(text));
            Require.Size(size, nameof(size));
            Require.Defined(unit, nameof(unit));
            if (textAt.HasValue) Require.Point(textAt.Value, nameof(textAt));
            Require.Text(role, nameof(role));

            Bounds bounds = Bounds.Of(new[] { from, to, a, b });
            if (textAt.HasValue) bounds = bounds.Union(Bounds.Of(textAt.Value));
            if (unit != SizeUnit.World) return bounds;

            Point2 anchor = textAt ?? new Point2((a.X + b.X) / 2, (a.Y + b.Y) / 2);
            double reach = Label.Reach(text, size);
            return bounds.Union(Bounds.Of(anchor).Inflate(reach, reach));
        }
    }
}
