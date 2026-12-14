using System;

namespace mbi.platform.drawing
{
    /// <summary>
    /// Part of a circle, or the whole of it, drawn with one stroke. Angles are in radians from the x axis, counter-clockwise
    /// as the y axis points up; a negative sweep runs clockwise.
    /// </summary>
    public sealed class Arc : Primitive
    {
        /// <summary>Creates an arc.</summary>
        /// <exception cref="ArgumentOutOfRangeException">A coordinate of the centre passes <see cref="Scene.MostCoordinate"/>, the radius is not over 0 and at most <see cref="Scene.MostSize"/>, the start is not finite or passes <see cref="Scene.MostAngle"/>, or the sweep is not finite, is 0, or passes a full turn by more than a relative 1e-9.</exception>
        /// <exception cref="ArgumentException">The stroke is empty.</exception>
        public Arc(EntityRef entity, Point2 centre, double radius, double startAngle, double sweepAngle, StrokeStyle stroke)
            : this(entity, Require.Stroke(stroke, nameof(stroke)), Require.Point(centre, nameof(centre)), Require.Size(radius, nameof(radius)),
                   Require.Angle(startAngle, nameof(startAngle)), Sweep(sweepAngle))
        {
        }

        private Arc(EntityRef entity, StrokeStyle stroke, Point2 centre, double radius, double startAngle, double sweepAngle)
            : base(entity, BoundsOf(centre, radius, startAngle, sweepAngle))
        {
            Centre = centre;
            Radius = radius;
            StartAngle = startAngle;
            SweepAngle = sweepAngle;
            Stroke = stroke;
        }

        /// <summary>The centre.</summary>
        public Point2 Centre { get; }

        /// <summary>The radius, in metres.</summary>
        public double Radius { get; }

        /// <summary>Where the arc starts, in radians.</summary>
        public double StartAngle { get; }

        /// <summary>
        /// How far it turns, in radians: positive counter-clockwise, at most a full turn either way. A sweep given up to a
        /// relative 1e-9 past a full turn, as a computed full circle can be, is kept as the full turn.
        /// </summary>
        public double SweepAngle { get; }

        /// <summary>How the arc is drawn.</summary>
        public StrokeStyle Stroke { get; }

        internal override double DeviceReach(ViewTransform view) => HalfWidth(Stroke, view);

        /// <summary>
        /// The exact rectangle of an arc: its two ends, and each point where it crosses the left, right, top or bottom of
        /// its circle.
        /// </summary>
        internal static Bounds BoundsOf(Point2 centre, double radius, double startAngle, double sweepAngle)
        {
            if (Math.Abs(sweepAngle) >= FullTurn)
                return new Bounds(centre.X - radius, centre.Y - radius, centre.X + radius, centre.Y + radius);

            double from = sweepAngle < 0 ? startAngle + sweepAngle : startAngle;
            double turn = Math.Abs(sweepAngle);
            Bounds result = Bounds.Of(PointAt(centre, radius, from)).Union(Bounds.Of(PointAt(centre, radius, from + turn)));
            for (int quarter = 0; quarter < 4; quarter++)
            {
                double extreme = quarter * Math.PI / 2;
                double past = ((extreme - from) % FullTurn + FullTurn) % FullTurn;
                if (past <= turn)
                    result = result.Union(Bounds.Of(PointAt(centre, radius, extreme)));
            }
            return result;
        }

        /// <summary>The point of the circle at an angle.</summary>
        internal static Point2 PointAt(Point2 centre, double radius, double angle)
            => new Point2(centre.X + radius * Math.Cos(angle), centre.Y + radius * Math.Sin(angle));

        /// <summary>A full turn, 2π radians.</summary>
        internal const double FullTurn = 2 * Math.PI;

        /// <summary>
        /// The largest sweep taken as a full turn: a full turn and a relative 1e-9 more. A full circle computed as a length
        /// over its radius can land a few units in the last place past 2π. StationX's core lets a full circle through with
        /// the same relative 1e-9 (<c>HorizontalAlignment.MostTurn</c>), so an element it accepts can always be drawn. G7 keeps
        /// the two from sharing one constant, so a test in Modules.Tests (<c>TwinRuleTests</c>) holds them together.
        /// </summary>
        internal const double MostSweep = FullTurn * (1 + 1e-9);

        /// <summary>The sweep as an arc keeps it: refused unless finite, not 0 and at most <see cref="MostSweep"/> either way; then held to a full turn.</summary>
        internal static double Sweep(double sweepAngle)
        {
            Require.Finite(sweepAngle, nameof(sweepAngle));
            if (sweepAngle == 0 || Math.Abs(sweepAngle) > MostSweep)
                throw new ArgumentOutOfRangeException(nameof(sweepAngle), sweepAngle, "The sweep is not 0 and at most a full turn either way.");
            return Math.Max(-FullTurn, Math.Min(FullTurn, sweepAngle));
        }
    }
}
