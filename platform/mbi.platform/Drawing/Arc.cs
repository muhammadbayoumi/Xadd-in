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
        /// <exception cref="ArgumentOutOfRangeException">The radius is not over 0, an angle is not finite, or the sweep is 0 or more than a full turn.</exception>
        /// <exception cref="ArgumentException">The stroke is empty.</exception>
        public Arc(EntityRef entity, Point2 centre, double radius, double startAngle, double sweepAngle, StrokeStyle stroke)
            : base(entity, BoundsOf(centre, Require.Positive(radius, nameof(radius)), Require.Finite(startAngle, nameof(startAngle)), Sweep(sweepAngle)))
        {
            Centre = centre;
            Radius = radius;
            StartAngle = startAngle;
            SweepAngle = sweepAngle;
            Stroke = Require.Stroke(stroke, nameof(stroke));
        }

        /// <summary>The centre.</summary>
        public Point2 Centre { get; }

        /// <summary>The radius, in metres.</summary>
        public double Radius { get; }

        /// <summary>Where the arc starts, in radians.</summary>
        public double StartAngle { get; }

        /// <summary>How far it turns, in radians: positive counter-clockwise, at most a full turn either way.</summary>
        public double SweepAngle { get; }

        /// <summary>How the arc is drawn.</summary>
        public StrokeStyle Stroke { get; }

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

        private static double Sweep(double sweepAngle)
        {
            Require.Finite(sweepAngle, nameof(sweepAngle));
            if (sweepAngle == 0 || Math.Abs(sweepAngle) > FullTurn)
                throw new ArgumentOutOfRangeException(nameof(sweepAngle), sweepAngle, "The sweep is not 0 and at most a full turn either way.");
            return sweepAngle;
        }
    }
}
