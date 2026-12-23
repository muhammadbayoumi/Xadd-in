using System;
using System.Collections.Generic;

namespace mbi.platform.drawing
{
    /// <summary>
    /// An arc dimension (#1328 part a2, decision 5): the length of an arc of a circle, <see cref="Radius"/> metres round
    /// <see cref="Centre"/>, from <see cref="StartAngle"/> turning <see cref="SweepAngle"/> radians, shown on an arc of
    /// the same centre, angles and sweep <see cref="Offset"/> metres out from it, with extension lines, the dimension
    /// style's ticks at both ends and the module's text standing outside that arc at its middle, turned along it to
    /// read, over a halo. The text is the module's, from its model, never measured from the drawing. Its parts are laid
    /// out for each view (<see cref="Parts"/>), as a <see cref="Dimension"/>'s are.
    /// </summary>
    public sealed class ArcDimension : Primitive
    {
        /// <summary>Creates an arc dimension.</summary>
        /// <param name="entity">What the dimension stands for; empty for drawing only.</param>
        /// <param name="centre">The centre of the measured arc.</param>
        /// <param name="radius">The radius of the measured arc, in metres: over 0 and at most <see cref="Scene.MostSize"/>.</param>
        /// <param name="startAngle">Where the measured arc starts, in radians from the x axis, counter-clockwise as the y axis points up.</param>
        /// <param name="sweepAngle">How far it turns, in radians: positive counter-clockwise and negative clockwise; not 0, and under a full turn either way, as a full turn has no two ends.</param>
        /// <param name="offset">Where the dimension arc lies from the measured arc, in metres: its radius is the radius and the offset together, over 0 and at most <see cref="Scene.MostSize"/>, so a positive offset puts it outside the measured arc; 0 on the measured arc itself.</param>
        /// <param name="text">The text, as the module gives it.</param>
        /// <param name="size">The height of the text's capitals, over 0 and at most <see cref="Scene.MostSize"/>, in <paramref name="unit"/>, as <see cref="Label.Size"/>. It is drawn with.</param>
        /// <param name="unit">The unit of <paramref name="size"/>.</param>
        /// <param name="role">The colour role of every part.</param>
        /// <exception cref="ArgumentException">The dimension arc is shorter than the least length a dimension takes, or the text or the role is null, empty or white space.</exception>
        /// <exception cref="ArgumentOutOfRangeException">A coordinate of the centre passes <see cref="Scene.MostCoordinate"/>, the radius or the size is out of range, the start angle is not finite or passes <see cref="Scene.MostAngle"/>, the sweep is not finite, is 0, or is a full turn or more either way, the offset is not finite or leaves the dimension arc's radius out of range, or the unit is undefined.</exception>
        public ArcDimension(EntityRef entity, Point2 centre, double radius, double startAngle, double sweepAngle, double offset,
                            string text, double size, SizeUnit unit, string role)
            : base(entity, WorldBounds(centre, radius, startAngle, sweepAngle, offset, text, size, unit, role))
        {
            Centre = centre;
            Radius = radius;
            StartAngle = startAngle;
            SweepAngle = sweepAngle;
            Offset = offset;
            Text = text;
            Size = size;
            Unit = unit;
            Role = role;
        }

        /// <summary>The centre of the measured arc and of the dimension arc.</summary>
        public Point2 Centre { get; }

        /// <summary>The radius of the measured arc, in metres.</summary>
        public double Radius { get; }

        /// <summary>Where the measured arc starts, in radians: counter-clockwise from the x axis, as the y axis points up.</summary>
        public double StartAngle { get; }

        /// <summary>How far it turns, in radians: positive counter-clockwise, negative clockwise, and under a full turn either way.</summary>
        public double SweepAngle { get; }

        /// <summary>
        /// Where the dimension arc lies from the measured arc, in metres: its radius is <see cref="Radius"/> and the
        /// offset together, so a positive offset puts it outside the measured arc, and 0 on the measured arc itself.
        /// </summary>
        public double Offset { get; }

        /// <summary>The text, as the module gives it.</summary>
        public string Text { get; }

        /// <summary>The height of the text's capitals, in <see cref="Unit"/>, as <see cref="Label.Size"/>.</summary>
        public double Size { get; }

        /// <summary>The unit of <see cref="Size"/>.</summary>
        public SizeUnit Unit { get; }

        /// <summary>The colour role of every part.</summary>
        public string Role { get; }

        // The furthest a line or a tick reaches past the arcs in the bounds: an extension line's 6 DIP past the dimension
        // arc and half its 1 DIP, or a tick's 4 DIP along each axis and half its 1.6. Then the text with its halo, from an
        // anchor Label.HaloDip off the arc's middle, which lies in the bounds: the term is the halo's band, Label.HaloDip,
        // and the anchor's lift, the same again, as a straight dimension's. A size on the device adds to the reach and
        // not to the world bounds.
        internal override double DeviceReach(ViewTransform view)
            => Math.Max(view.PixelsOf(Math.Max(DimensionLayout.OvershootDip + DimensionLayout.LineWidthDip / 2,
                                               DimensionLayout.TickDip * Math.Sqrt(2) + DimensionLayout.TickWidthDip / 2), SizeUnit.Device),
                       view.PixelsOf(Label.Reach(Text, Size), Unit) + 2 * view.PixelsOf(Label.HaloDip, SizeUnit.Device));

        /// <summary>
        /// The polylines, the arc and the label that draw this dimension in <paramref name="view"/>, each carrying its
        /// entity: an extension line at each end of the measured arc, the dimension arc, a tick at each of its ends,
        /// and the text with a halo, standing outside the arc at its middle. The renderer, the hit test and a sheet's
        /// scene and page draw these.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="view"/> is null.</exception>
        public IReadOnlyList<Primitive> Parts(ViewTransform view)
        {
            if (view == null) throw new ArgumentNullException(nameof(view));

            // Zoomed so far out that an overshoot's 6 DIP, the furthest a part reaches past the arcs in either axis,
            // carries a point past the scene's edge, the dimension is far under a pixel: it draws nothing (#1208 gate,
            // MUST-1). The measured arc's two ends and the dimension arc's are held, and its middle too: an arc's
            // middle can lie outside the rectangle of its ends, where a straight line's cannot, and its text's anchor
            // stands 2 DIP out from there.
            double drawn = Radius + Offset, end = StartAngle + SweepAngle;
            double far = Math.Max(Far(Arc.PointAt(Centre, Radius, StartAngle)), Far(Arc.PointAt(Centre, Radius, end)));
            far = Math.Max(far, Math.Max(Far(Arc.PointAt(Centre, drawn, StartAngle)), Far(Arc.PointAt(Centre, drawn, end))));
            far = Math.Max(far, Far(Arc.PointAt(Centre, drawn, StartAngle + SweepAngle / 2)));
            double past = DimensionLayout.OvershootDip * view.Dpi / 96 / Math.Min(view.Scale, view.ScaleUp);
            if (far + past > Scene.MostCoordinate) return new Primitive[0];
            return DimensionLayout.ArcParts(Entity, Centre, Radius, StartAngle, SweepAngle, Offset, Text, Size, Unit, Role, view);
        }

        private static double Far(Point2 point) => Math.Max(Math.Abs(point.X), Math.Abs(point.Y));

        // The checks, each after the ones before it, then the bounds: the rectangle of the measured arc joined with the
        // dimension arc's. A text sized in metres adds its box, as a world-sized label's bounds hold its own: about the
        // dimension arc's middle, as its anchor stands Label.HaloDip, a device length, off it, within the box's reach.
        private static Bounds WorldBounds(Point2 centre, double radius, double startAngle, double sweepAngle, double offset,
                                          string text, double size, SizeUnit unit, string role)
        {
            Require.Point(centre, nameof(centre));
            Require.Size(radius, nameof(radius));
            Require.Angle(startAngle, nameof(startAngle));

            // A full turn has no two ends, so none is taken, where an arc of the scene keeps one as the full turn.
            if (sweepAngle == 0 || Math.Abs(Require.Finite(sweepAngle, nameof(sweepAngle))) >= Arc.FullTurn)
                throw new ArgumentOutOfRangeException(nameof(sweepAngle), sweepAngle, "The sweep is not 0 and under a full turn either way.");

            // With that radius and sweep the two ends of each arc are finite points.
            Require.Finite(offset, nameof(offset));
            double drawn = radius + offset;
            if (!(drawn > 0 && drawn <= Scene.MostSize))
                throw new ArgumentOutOfRangeException(nameof(offset), offset, "The dimension arc's radius, the radius and the offset together, is over 0 and at most " + Scene.MostSize + ".");
            if (drawn * Math.Abs(sweepAngle) < DimensionLayout.LeastLength)
                throw new ArgumentException("An arc dimension's arc has a length: its radius and sweep together are at least " + DimensionLayout.LeastLength + " m.", nameof(sweepAngle));

            Require.Text(text, nameof(text));
            Require.Size(size, nameof(size));
            Require.Defined(unit, nameof(unit));
            Require.Text(role, nameof(role));

            Bounds bounds = Arc.BoundsOf(centre, radius, startAngle, sweepAngle).Union(Arc.BoundsOf(centre, drawn, startAngle, sweepAngle));
            if (unit != SizeUnit.World) return bounds;

            Point2 middle = Arc.PointAt(centre, drawn, startAngle + sweepAngle / 2);
            double reach = Label.Reach(text, size);
            return bounds.Union(Bounds.Of(middle).Inflate(reach, reach));
        }
    }
}
