using System;

namespace mbi.stationx.core
{
    /// <summary>The vertical curves of phase 1 (owner ruling R10).</summary>
    public enum VerticalCurveKind
    {
        /// <summary>No curve: an interior PVI without one is an angle point (V-08).</summary>
        None = 0,

        /// <summary>A symmetric parabola of horizontal length L, centred on the PVI.</summary>
        SymmetricParabola = 1,

        /// <summary>Two parabolas joined at the PVI with a common tangent: L1 before it, L2 after it.</summary>
        UnsymmetricParabola = 2,

        /// <summary>An exact circle of radius R tangent to both grade lines, never replaced by a parabola.</summary>
        Circular = 3,
    }

    /// <summary>The curve a PVI carries. Lengths are horizontal (facts-geometry 2.1).</summary>
    public sealed class VerticalCurve
    {
        private VerticalCurve(VerticalCurveKind kind, double length, double lengthBefore, double lengthAfter,
                              double radius)
        {
            Kind = kind;
            Length = length;
            LengthBefore = lengthBefore;
            LengthAfter = lengthAfter;
            Radius = radius;
        }

        /// <summary>No curve.</summary>
        public static readonly VerticalCurve None = new VerticalCurve(VerticalCurveKind.None, 0, 0, 0, 0);

        /// <summary>A symmetric parabola of horizontal length <paramref name="length"/>, metres.</summary>
        public static VerticalCurve Parabola(double length)
        {
            Check.Finite(length, nameof(length));
            return new VerticalCurve(VerticalCurveKind.SymmetricParabola, length, length / 2, length / 2, 0);
        }

        /// <summary>An unsymmetric parabola: horizontal lengths before and after the PVI, metres.</summary>
        public static VerticalCurve Unsymmetric(double lengthBefore, double lengthAfter)
        {
            Check.Finite(lengthBefore, nameof(lengthBefore));
            Check.Finite(lengthAfter, nameof(lengthAfter));
            return new VerticalCurve(VerticalCurveKind.UnsymmetricParabola, lengthBefore + lengthAfter,
                                     lengthBefore, lengthAfter, 0);
        }

        /// <summary>An exact circle of radius <paramref name="radius"/>, metres.</summary>
        public static VerticalCurve Circular(double radius)
        {
            Check.Finite(radius, nameof(radius));
            return new VerticalCurve(VerticalCurveKind.Circular, 0, 0, 0, radius);
        }

        /// <summary>The kind of curve.</summary>
        public VerticalCurveKind Kind { get; }

        /// <summary>Total horizontal length of a parabola, metres; 0 for a circle (its length follows from the grades).</summary>
        public double Length { get; }

        /// <summary>Horizontal length before the PVI, metres; half the length for a symmetric parabola; 0 for a circle.</summary>
        public double LengthBefore { get; }

        /// <summary>Horizontal length after the PVI, metres; half the length for a symmetric parabola; 0 for a circle.</summary>
        public double LengthAfter { get; }

        /// <summary>The circle's radius, metres; 0 for the other kinds.</summary>
        public double Radius { get; }
    }

    /// <summary>A point of vertical intersection: a station, an elevation and the curve around it.</summary>
    public sealed class Pvi
    {
        /// <summary>Creates a PVI.</summary>
        public Pvi(double station, double elevation, VerticalCurve curve, SourceRef source)
        {
            Station = Check.Finite(station, nameof(station));
            Elevation = Check.Finite(elevation, nameof(elevation));
            Curve = Check.NotNull(curve, nameof(curve));
            Source = source;
        }

        /// <summary>Station, metres.</summary>
        public double Station { get; }

        /// <summary>Elevation, metres.</summary>
        public double Elevation { get; }

        /// <summary>The curve around it; <see cref="VerticalCurve.None"/> when there is none.</summary>
        public VerticalCurve Curve { get; }

        /// <summary>The row the PVI came from.</summary>
        public SourceRef Source { get; }
    }

    /// <summary>The profile at one station.</summary>
    public readonly struct ProfilePoint
    {
        internal ProfilePoint(double elevation, double gradeBehind, double gradeAhead, bool isAnglePoint)
        {
            Elevation = elevation;
            GradeBehind = gradeBehind;
            GradeAhead = gradeAhead;
            IsAnglePoint = isAnglePoint;
        }

        /// <summary>Elevation of the road axis, metres.</summary>
        public double Elevation { get; }

        /// <summary>dz/ds just before the station.</summary>
        public double GradeBehind { get; }

        /// <summary>dz/ds just after the station; differs from <see cref="GradeBehind"/> only at an angle point.</summary>
        public double GradeAhead { get; }

        /// <summary>True at an interior PVI with no curve where the grade changes.</summary>
        public bool IsAnglePoint { get; }
    }

    /// <summary>Where a vertical curve lies, for the results and the drawings.</summary>
    public sealed class VerticalCurveInfo
    {
        internal VerticalCurveInfo(int pviIndex, Pvi pvi, double startStation, double startElevation,
                                   double endStation, double endElevation, double? tangentLength, double? arcLength)
        {
            PviIndex = pviIndex;
            Pvi = pvi;
            StartStation = startStation;
            StartElevation = startElevation;
            EndStation = endStation;
            EndElevation = endElevation;
            TangentLength = tangentLength;
            ArcLength = arcLength;
        }

        /// <summary>The PVI's index in <see cref="VerticalProfile.Pvis"/> (ordered by station).</summary>
        public int PviIndex { get; }

        /// <summary>The PVI that carries the curve.</summary>
        public Pvi Pvi { get; }

        /// <summary>The curve's kind.</summary>
        public VerticalCurveKind Kind
        {
            get { return Pvi.Curve.Kind; }
        }

        /// <summary>Where the curve starts, metres.</summary>
        public double StartStation { get; }

        /// <summary>Elevation where the curve starts, metres.</summary>
        public double StartElevation { get; }

        /// <summary>Where the curve ends, metres.</summary>
        public double EndStation { get; }

        /// <summary>Elevation where the curve ends, metres.</summary>
        public double EndElevation { get; }

        /// <summary>A circle's tangent length along the grade lines, metres; null for a parabola.</summary>
        public double? TangentLength { get; }

        /// <summary>A circle's length along the arc, metres; null for a parabola.</summary>
        public double? ArcLength { get; }
    }
}
