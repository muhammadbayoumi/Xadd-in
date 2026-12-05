using System;

namespace mbi.stationx.core
{
    /// <summary>The three horizontal elements of phase 1 (owner ruling R9).</summary>
    public enum ElementKind
    {
        /// <summary>A straight: curvature 0.</summary>
        Straight = 0,

        /// <summary>A circular arc: one curvature, not 0.</summary>
        Arc = 1,

        /// <summary>A clothoid: curvature linear in length, from the start curvature to the end curvature.</summary>
        Clothoid = 2,
    }

    /// <summary>
    /// One element of the road axis in the math frame: curvature in 1/m, positive when the axis turns left
    /// (counter-clockwise), 0 for an infinite radius (facts-geometry 1.1).
    /// </summary>
    public sealed class HorizontalElement
    {
        /// <summary>Creates an element. Whether its fields fit its kind is checked when the axis is built.</summary>
        public HorizontalElement(ElementKind kind, double length, double startCurvature, double endCurvature,
                                 SourceRef source)
        {
            if (kind != ElementKind.Straight && kind != ElementKind.Arc && kind != ElementKind.Clothoid)
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown element kind.");
            Kind = kind;
            Length = Check.Finite(length, nameof(length));
            StartCurvature = Check.Finite(startCurvature, nameof(startCurvature));
            EndCurvature = Check.Finite(endCurvature, nameof(endCurvature));
            Source = source;
        }

        /// <summary>Straight, arc or clothoid.</summary>
        public ElementKind Kind { get; }

        /// <summary>Length along the axis, metres; must be greater than 0 (H-03).</summary>
        public double Length { get; }

        /// <summary>Curvature at the start, 1/m, positive to the left.</summary>
        public double StartCurvature { get; }

        /// <summary>Curvature at the end, 1/m, positive to the left; equals the start for a straight and an arc.</summary>
        public double EndCurvature { get; }

        /// <summary>The row the element came from.</summary>
        public SourceRef Source { get; }
    }

    /// <summary>Where the road axis starts: its station, its point (also the local origin) and its heading.</summary>
    public sealed class AlignmentStart
    {
        /// <summary>Creates the start of a road axis.</summary>
        /// <param name="station">The start station, metres.</param>
        /// <param name="point">The start point; every computation runs relative to it (design 4.4.3).</param>
        /// <param name="heading">Radians, counter-clockwise from +E.</param>
        /// <param name="source">The cells the start came from.</param>
        public AlignmentStart(double station, PlanPoint point, double heading, SourceRef source)
        {
            Station = Check.Finite(station, nameof(station));
            Check.Finite(point.E, nameof(point));
            Check.Finite(point.N, nameof(point));
            Point = point;
            Heading = Check.Finite(heading, nameof(heading));
            Source = source;
        }

        /// <summary>The start station, metres.</summary>
        public double Station { get; }

        /// <summary>The start point, also the local origin.</summary>
        public PlanPoint Point { get; }

        /// <summary>Radians, counter-clockwise from +E.</summary>
        public double Heading { get; }

        /// <summary>The cells the start came from.</summary>
        public SourceRef Source { get; }
    }

    /// <summary>The road axis at one station.</summary>
    public sealed class AxisState
    {
        internal AxisState(double station, PlanPoint point, double heading, double curvature, int elementIndex)
        {
            Station = station;
            Point = point;
            Heading = heading;
            Curvature = curvature;
            ElementIndex = elementIndex;
        }

        /// <summary>The station, metres.</summary>
        public double Station { get; }

        /// <summary>The axis point.</summary>
        public PlanPoint Point { get; }

        /// <summary>
        /// Radians, counter-clockwise from +E. Continuous along the axis: the start heading plus the turn so far,
        /// never reduced to one turn.
        /// </summary>
        public double Heading { get; }

        /// <summary>1/m, positive to the left. At an element boundary, the element ahead's.</summary>
        public double Curvature { get; }

        /// <summary>The 0-based element the station belongs to; a boundary belongs to the element ahead.</summary>
        public int ElementIndex { get; }
    }

    /// <summary>A point's station and offset on the road axis: the foot of its perpendicular.</summary>
    public sealed class StationOffset
    {
        internal StationOffset(double station, double offset, int elementIndex)
        {
            Station = station;
            Offset = offset;
            ElementIndex = elementIndex;
        }

        /// <summary>The station of the foot, metres.</summary>
        public double Station { get; }

        /// <summary>The signed distance from the foot, metres, positive to the left.</summary>
        public double Offset { get; }

        /// <summary>The 0-based element of the foot.</summary>
        public int ElementIndex { get; }
    }
}
