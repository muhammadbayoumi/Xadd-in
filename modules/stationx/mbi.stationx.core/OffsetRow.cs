using System;

namespace mbi.stationx.core
{
    /// <summary>One offset row of a secondary axis: a road station and the offset there (metres, positive to the left).</summary>
    public sealed class OffsetRow
    {
        /// <summary>Creates a row.</summary>
        public OffsetRow(double station, double offset, SourceRef source)
        {
            Station = Check.Finite(station, nameof(station));
            Offset = Check.Finite(offset, nameof(offset));
            Source = source;
        }

        /// <summary>Road station, metres.</summary>
        public double Station { get; }

        /// <summary>Offset from the road axis, metres, positive to the left.</summary>
        public double Offset { get; }

        /// <summary>The row the values came from.</summary>
        public SourceRef Source { get; }
    }

    /// <summary>A secondary axis at one road station (facts-geometry 1.5).</summary>
    public sealed class SecondaryAxisState
    {
        internal SecondaryAxisState(double station, double offset, double offsetRate, PlanPoint point,
                                    double turnFromRoadNormal, AxisState road)
        {
            Station = station;
            Offset = offset;
            OffsetRate = offsetRate;
            Point = point;
            TurnFromRoadNormal = turnFromRoadNormal;
            Road = road;
        }

        /// <summary>The road station, metres.</summary>
        public double Station { get; }

        /// <summary>The offset d, metres, positive to the left.</summary>
        public double Offset { get; }

        /// <summary>d' = dd/ds; 0 for a constant offset.</summary>
        public double OffsetRate { get; }

        /// <summary>B(s) = C(s) + d N(s).</summary>
        public PlanPoint Point { get; }

        /// <summary>
        /// ψB = atan2(d', 1 - κd), radians: the angle between the secondary axis's tangent and the road's, so the
        /// angle an orthogonal section line makes with the secondary axis's normal. Information only.
        /// </summary>
        public double TurnFromRoadNormal { get; }

        /// <summary>The road axis at the same station.</summary>
        public AxisState Road { get; }
    }
}
