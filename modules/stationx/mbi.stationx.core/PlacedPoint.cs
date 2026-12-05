using System;

namespace mbi.stationx.core
{
    /// <summary>Where a section sits: its station, its point on the secondary axis and the direction of +dX.</summary>
    public sealed class PlacementFrame
    {
        internal PlacementFrame(double station, double skew, PlanPoint origin, double direction,
                                SecondaryAxisState axis)
        {
            Station = station;
            Skew = skew;
            Origin = origin;
            Direction = direction;
            Axis = axis;
        }

        /// <summary>The road station, metres.</summary>
        public double Station { get; }

        /// <summary>Radians, positive counter-clockwise seen from above; 0 is orthogonal to the road axis.</summary>
        public double Skew { get; }

        /// <summary>B(s): the section's origin on the secondary axis.</summary>
        public PlanPoint Origin { get; }

        /// <summary>
        /// ψ = φ + π/2 + σ, radians counter-clockwise from +E: the direction of +dX, which points left at no skew
        /// (facts-geometry 4.1).
        /// </summary>
        public double Direction { get; }

        /// <summary>The secondary axis at the station.</summary>
        public SecondaryAxisState Axis { get; }
    }

    /// <summary>A section point placed in the world. A value it cannot have is null (owner ruling R4).</summary>
    public sealed class PlacedPoint
    {
        internal PlacedPoint(double dX, double dY, double? e, double? n, double? z, double? roadStation,
                             double? roadOffset)
        {
            DX = dX;
            DY = dY;
            E = e;
            N = n;
            Z = z;
            RoadStation = roadStation;
            RoadOffset = roadOffset;
        }

        /// <summary>Along the section line, metres, positive to the left at no skew (math frame).</summary>
        public double DX { get; }

        /// <summary>Vertical, metres, positive up, from the structure reference level.</summary>
        public double DY { get; }

        /// <summary>Easting, metres; null when the plan cannot be computed.</summary>
        public double? E { get; }

        /// <summary>Northing, metres; null when the plan cannot be computed.</summary>
        public double? N { get; }

        /// <summary>Elevation, metres; null when it cannot be computed.</summary>
        public double? Z { get; }

        /// <summary>The point's own road station, metres; null when it cannot be found.</summary>
        public double? RoadStation { get; }

        /// <summary>The point's own offset from the road axis, metres, positive to the left; null with the station.</summary>
        public double? RoadOffset { get; }
    }
}
