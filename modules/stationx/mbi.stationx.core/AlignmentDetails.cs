using System;

namespace mbi.stationx.core
{
    public sealed partial class HorizontalAlignment
    {
        /// <summary>Geometry for one row in alignment order. The first element has index zero.</summary>
        /// <exception cref="ArgumentOutOfRangeException">There is no element with that index.</exception>
        public AlignmentDetails Details(int index)
        {
            if (index < 0 || index >= _kinds.Length) throw new ArgumentOutOfRangeException(nameof(index));

            PlanPoint? centre = null;
            if (_kinds[index] == ElementKind.Arc)
            {
                // Same signed left normal as CentreRadius. Translate back to survey coordinates only once.
                double radius = 1.0 / _k1[index];
                double east = _originE + (_startX[index] - radius * _startSin[index]);
                double north = _originN + (_startY[index] + radius * _startCos[index]);
                if (Math.Abs(east) <= double.MaxValue && Math.Abs(north) <= double.MaxValue)
                    centre = new PlanPoint(east, north);
            }

            // ElementEnds[i+1] carries the next element's curvature. Use this element's own k2 even
            // at a discontinuity, and the original length even if adding it to the station lost precision.
            return new AlignmentDetails(_kinds[index], ElementEnds[index], ElementEnds[index + 1],
                                        _lengths[index], _k1[index], _k2[index], centre);
        }
    }

    /// <summary>Unrounded element geometry for the table and calculation report.</summary>
    public sealed class AlignmentDetails
    {
        internal AlignmentDetails(ElementKind kind, AxisState start, AxisState end, double length,
                                  double k1, double k2, PlanPoint? centre)
        {
            Kind = kind;
            Start = start;
            End = end;
            Length = length;
            Centre = centre;
            StartRadius = Radius(k1);
            EndRadius = Radius(k2);
            StartAzimuth = TableFrame.Default.AzimuthFromHeading(start.Heading);
            EndAzimuth = TableFrame.Default.AzimuthFromHeading(end.Heading);

            // Integrate the linear curvature. Subtracting wrapped azimuths loses the sense of a turn
            // through north, and subtracting two large headings loses a small deflection.
            double turn = 0.5 * (k1 * length + k2 * length);
            Deflection = turn == 0.0 ? 0.0 : -turn * 180.0 / Math.PI;
            if (kind == ElementKind.Clothoid)
            {
                // A² = L / |change in curvature|. Take the roots first to keep a large finite A.
                double a = Math.Sqrt(length) / Math.Sqrt(Math.Abs(k2 - k1));
                if (a > 0.0 && a <= double.MaxValue) ClothoidA = a;
            }
        }

        private static double? Radius(double curvature)
        {
            double value = TableFrame.Default.RadiusFromCurvature(curvature, out _);
            return double.IsInfinity(value) ? (double?)null : value;
        }

        /// <summary>The kind used by the alignment calculation.</summary>
        public ElementKind Kind { get; }

        /// <summary>State of the alignment at the element's start.</summary>
        public AxisState Start { get; }

        /// <summary>State at the end station. At a joint its curvature belongs to the next element.</summary>
        public AxisState End { get; }

        /// <summary>Length along this element in metres.</summary>
        public double Length { get; }

        /// <summary>Start azimuth, degrees clockwise from north in [0, 360).</summary>
        public double StartAzimuth { get; }

        /// <summary>End azimuth, degrees clockwise from north in [0, 360).</summary>
        public double EndAzimuth { get; }

        /// <summary>Change of direction in degrees, positive clockwise. A full turn keeps its sign and magnitude.</summary>
        public double Deflection { get; }

        /// <summary>Start radius in metres, null for a straight tangent or an unrepresentable radius.</summary>
        public double? StartRadius { get; }

        /// <summary>This element's end radius in metres, null at a straight tangent or outside the numeric range.</summary>
        public double? EndRadius { get; }

        /// <summary>Arc centre in world coordinates. Null for other elements or outside the numeric range.</summary>
        public PlanPoint? Centre { get; }

        /// <summary>Clothoid parameter A in metres. Null for other elements or outside the numeric range.</summary>
        public double? ClothoidA { get; }
    }
}
