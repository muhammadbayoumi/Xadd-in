using System;

namespace mbi.stationx.core
{
    /// <summary>
    /// One crossfall row (owner ruling R12) in the math frame. Each slope is measured outward from the crown and is
    /// positive when the surface rises away from it; the crown offset is positive to the left (facts-geometry 3.1).
    /// A one-slope row is a plane through the road axis: right slope = -left slope.
    /// </summary>
    public sealed class SurfaceRow
    {
        /// <summary>Creates a row.</summary>
        public SurfaceRow(double station, double leftSlope, double rightSlope, double crownOffset, double surfacing,
                          SourceRef source)
        {
            Station = Check.Finite(station, nameof(station));
            LeftSlope = Check.Finite(leftSlope, nameof(leftSlope));
            RightSlope = Check.Finite(rightSlope, nameof(rightSlope));
            CrownOffset = Check.Finite(crownOffset, nameof(crownOffset));
            Surfacing = Check.Finite(surfacing, nameof(surfacing));
            Source = source;
        }

        /// <summary>Station, metres.</summary>
        public double Station { get; }

        /// <summary>Left slope, a fraction, outward from the crown, positive rising away.</summary>
        public double LeftSlope { get; }

        /// <summary>Right slope, a fraction, outward from the crown, positive rising away.</summary>
        public double RightSlope { get; }

        /// <summary>The crown's offset from the road axis, metres, positive to the left.</summary>
        public double CrownOffset { get; }

        /// <summary>The surfacing's thickness, metres; 0 or more (X-04).</summary>
        public double Surfacing { get; }

        /// <summary>The row the values came from.</summary>
        public SourceRef Source { get; }
    }

    /// <summary>The road surface's values at one station, each linear between the rows.</summary>
    public readonly struct SurfaceAt
    {
        internal SurfaceAt(double leftSlope, double rightSlope, double crownOffset, double surfacing)
        {
            LeftSlope = leftSlope;
            RightSlope = rightSlope;
            CrownOffset = crownOffset;
            Surfacing = surfacing;
        }

        /// <summary>Left slope, a fraction, outward from the crown, positive rising away.</summary>
        public double LeftSlope { get; }

        /// <summary>Right slope, a fraction, outward from the crown, positive rising away.</summary>
        public double RightSlope { get; }

        /// <summary>The crown's offset from the road axis, metres, positive to the left.</summary>
        public double CrownOffset { get; }

        /// <summary>The surfacing's thickness, metres.</summary>
        public double Surfacing { get; }
    }
}
