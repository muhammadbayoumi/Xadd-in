using System;

namespace mbi.stationx.core
{
    /// <summary>The level comparison at supports: information, never a check that fails (owner ruling R14).</summary>
    public static class LevelComparer
    {
        /// <summary>
        /// Compares a support's height from current levels with the height from the drawing (facts-geometry 5). The
        /// difference is current minus drawing (owner's answer D-X4), and it matches when it is within the tolerance,
        /// ends included (design 4.5), judged with <see cref="Precision.LevelSlack"/>. It needs no plan geometry.
        /// OutsideRange when the station lies outside the offsets, the profile or the road surface.
        /// </summary>
        /// <param name="support">The support's inputs.</param>
        /// <param name="axis">The secondary axis the support stands on.</param>
        /// <param name="verticalProfile">The road axis's profile.</param>
        /// <param name="roadSurface">The crossfall and surfacing.</param>
        /// <param name="tolerance">The matching tolerance, metres; greater than 0.</param>
        public static Evaluation<LevelComparison> Compare(SupportLevels support, SecondaryAxis axis,
                                                          VerticalProfile verticalProfile, RoadSurface roadSurface,
                                                          double tolerance)
        {
            Check.NotNull(support, nameof(support));
            Check.NotNull(axis, nameof(axis));
            Check.NotNull(verticalProfile, nameof(verticalProfile));
            Check.NotNull(roadSurface, nameof(roadSurface));
            if (!(tolerance > 0.0) || double.IsInfinity(tolerance))
                throw new ArgumentOutOfRangeException(nameof(tolerance), tolerance, "The matching tolerance must be greater than 0.");

            double s = support.Station;
            Evaluation<double> offset = axis.OffsetAt(s);
            if (!offset.IsOk) return Evaluation<LevelComparison>.FailedLike(offset);
            Evaluation<ProfilePoint> road = verticalProfile.At(s);
            if (!road.IsOk) return Evaluation<LevelComparison>.FailedLike(road);
            Evaluation<SurfaceAt> surface = roadSurface.At(s);
            if (!surface.IsOk) return Evaluation<LevelComparison>.FailedLike(surface);
            Evaluation<double> structure = StructureLevel.At(verticalProfile, roadSurface, s, offset.Value);
            if (!structure.IsOk) return Evaluation<LevelComparison>.FailedLike(structure);

            double pierTop = structure.Value - support.SuperstructureDepth - support.BearingHeight;
            double foundationTop = support.FoundingLevel + support.FoundationThickness;
            double current = pierTop - foundationTop;
            double? difference = null;
            LevelReading reading = LevelReading.NoDrawingValue;
            if (support.HeightInDrawing.HasValue)
            {
                difference = current - support.HeightInDrawing.Value;
                reading = Math.Abs(difference.Value) <= tolerance + Precision.LevelSlack
                    ? LevelReading.Matches
                    : LevelReading.Differs;
            }
            return Evaluation<LevelComparison>.Of(new LevelComparison(
                support.Support, s, road.Value.Elevation, road.Value.GradeBehind, road.Value.GradeAhead, offset.Value,
                RoadSurface.RiseOf(surface.Value, offset.Value), surface.Value.Surfacing, structure.Value, pierTop,
                foundationTop, current, support.HeightInDrawing, difference, reading));
        }
    }
}
