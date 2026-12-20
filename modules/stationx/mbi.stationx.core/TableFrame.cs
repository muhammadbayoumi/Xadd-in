using System;

namespace mbi.stationx.core
{
    /// <summary>
    /// The one conversion between the frame an engineer reads a table in and the core's math frame (design 4.1;
    /// facts-geometry 1.1). A table holds a start direction as an azimuth in decimal degrees clockwise from north, a
    /// horizontal radius with its turn, and a signed lateral offset; the core holds a heading in radians
    /// counter-clockwise from +E, a curvature positive to the left, and a lateral offset positive to the left.
    /// Nothing else converts. Each method takes finite numbers only: a NaN or an infinity is a caller's mistake and
    /// is refused.
    /// </summary>
    public sealed class TableFrame
    {
        /// <summary>
        /// The frame StationX's tables are written in (owner's answer D-X3): a signed lateral offset is positive to
        /// the right, looking toward increasing stations.
        /// </summary>
        public static readonly TableFrame Default = new TableFrame(offsetPositiveRight: true);

        /// <summary>Creates a frame for tables whose signed lateral offsets are positive to the chosen side.</summary>
        /// <param name="offsetPositiveRight">
        /// True when a signed lateral offset in the tables is positive to the right, looking toward increasing
        /// stations; false when it is positive to the left, as in the core.
        /// </param>
        public TableFrame(bool offsetPositiveRight)
        {
            OffsetPositiveRight = offsetPositiveRight;
        }

        /// <summary>
        /// True when a signed lateral offset in the tables is positive to the right, looking toward increasing
        /// stations.
        /// </summary>
        public bool OffsetPositiveRight { get; }

        /// <summary>
        /// A start direction typed as an azimuth, as the core's heading: π/2 - azimuth. Any finite azimuth is taken,
        /// negative or above 360 included, and the heading is continuous: it is never reduced to one turn.
        /// </summary>
        /// <param name="azimuthDegrees">Decimal degrees, clockwise from north.</param>
        public double HeadingFromAzimuth(double azimuthDegrees)
        {
            Check.Finite(azimuthDegrees, nameof(azimuthDegrees));
            return Math.PI / 2 - azimuthDegrees * Math.PI / 180.0;
        }

        /// <summary>
        /// The core's heading as the azimuth a table shows: 90 - the heading in degrees, reduced to [0, 360). A
        /// result that rounds to 360 becomes 0, so 360 is never returned.
        /// </summary>
        /// <param name="heading">Radians, counter-clockwise from +E; continuous, not reduced to one turn.</param>
        public double AzimuthFromHeading(double heading)
        {
            Check.Finite(heading, nameof(heading));
            double azimuth = (90.0 - heading * 180.0 / Math.PI) % 360.0;
            if (azimuth < 0.0) azimuth += 360.0;
            return azimuth == 360.0 ? 0.0 : azimuth;
        }

        /// <summary>
        /// A horizontal radius with its turn, as the core's curvature in 1/m: +1/R for a left turn, -1/R for a right
        /// one. A blank radius is positive infinity and gives 0 for either turn. A radius that is not a positive
        /// number, and a turn that is neither side, are refused: the reader raises C-04 before it calls this.
        /// </summary>
        /// <param name="radius">Metres, greater than 0; positive infinity for a blank radius.</param>
        /// <param name="turn">The side the curve turns to, looking toward increasing stations.</param>
        public double CurvatureFromRadius(double radius, Side turn)
        {
            if (turn != Side.Left && turn != Side.Right)
                throw new ArgumentOutOfRangeException(nameof(turn), turn, "Unknown side.");
            if (double.IsPositiveInfinity(radius)) return 0.0;
            if (!(radius > 0.0))
                throw new ArgumentOutOfRangeException(nameof(radius), radius, "Radius must be greater than 0.");
            return turn == Side.Left ? 1.0 / radius : -1.0 / radius;
        }

        /// <summary>
        /// The core's curvature as the horizontal radius a table shows, 1 / |κ| metres, and its turn. A curvature of
        /// exactly 0 gives positive infinity and <see cref="Side.Left"/>: callers show no turn for an infinite radius.
        /// </summary>
        /// <param name="curvature">1/m, positive to the left.</param>
        /// <param name="turn">
        /// <see cref="Side.Left"/> when the curvature is positive, <see cref="Side.Right"/> when it is negative.
        /// </param>
        public double RadiusFromCurvature(double curvature, out Side turn)
        {
            Check.Finite(curvature, nameof(curvature));
            if (curvature == 0.0)
            {
                turn = Side.Left;
                return double.PositiveInfinity;
            }
            turn = curvature > 0.0 ? Side.Left : Side.Right;
            return 1.0 / Math.Abs(curvature);
        }

        /// <summary>
        /// A signed lateral offset as a table types it, in the core's sense: its negative when
        /// <see cref="OffsetPositiveRight"/> is true, and the same when it is false.
        /// </summary>
        /// <param name="tableOffset">
        /// Metres from the road axis, positive to the right unless the frame says the left.
        /// </param>
        public double LateralToCore(double tableOffset)
        {
            Check.Finite(tableOffset, nameof(tableOffset));
            return OffsetPositiveRight ? -tableOffset : tableOffset;
        }

        /// <summary>
        /// The core's lateral offset as a table shows it: the inverse of <see cref="LateralToCore"/>.
        /// </summary>
        /// <param name="coreOffset">Metres from the road axis, positive to the left.</param>
        public double LateralToTable(double coreOffset)
        {
            Check.Finite(coreOffset, nameof(coreOffset));
            return OffsetPositiveRight ? -coreOffset : coreOffset;
        }
    }
}
