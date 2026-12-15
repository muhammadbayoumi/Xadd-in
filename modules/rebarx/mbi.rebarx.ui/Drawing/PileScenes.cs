using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>
    /// What both of RebarX's views read alike from the core's computation.
    /// </summary>
    internal static class PileScenes
    {
        /// <summary>
        /// The radius of the spiral's centre line, in mm: half of the spiral's inside diameter plus the spiral's bar. It is
        /// the circle the core winds a helix on (<c>PileScheduleBuilder.cs:915</c>, <c>HelixTurn(inner + ds, pitch)</c>) and
        /// the R2 drawing page's (<c>build.py:131</c>), settled for both views by #422 item 2. It is read from the inside
        /// diameter, not from how the core writes a helix's A.
        /// </summary>
        /// <param name="type">The pile type's schedule, for the spiral's inside diameter.</param>
        /// <param name="spiral">A spiral bar of the type, for its size.</param>
        /// <returns>The spiral's inside diameter plus the bar, over two.</returns>
        internal static double SpiralRadius(PileTypeSchedule type, ScheduleBar spiral)
        {
            return (type.SpiralInsideDiameter.Value + spiral.Bar) / 2;
        }

        /// <summary>
        /// Whether a pile type can be drawn at all: no Error stopped a bar type of it, and its spiral's inside diameter is
        /// known. It is the one rule both scenes refuse a type by and <see cref="PileDrawings"/> leaves a type out by (#465
        /// item 1), so a type the project's drawings keep is never one a scene refuses for an Error.
        /// </summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <returns><c>true</c> when no bar type of it is blocked and its spiral's inside diameter is known.</returns>
        internal static bool Drawable(PileTypeSchedule type)
        {
            return type.Blocked.Count == 0 && type.SpiralInsideDiameter.HasValue;
        }
    }
}
