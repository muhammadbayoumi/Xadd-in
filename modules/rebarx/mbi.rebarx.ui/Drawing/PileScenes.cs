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
    }
}
