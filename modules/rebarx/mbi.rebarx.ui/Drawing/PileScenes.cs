using mbi.platform.drawing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>
    /// What both of RebarX's views read alike from the core's computation.
    /// </summary>
    internal static class PileScenes
    {
        /// <summary>
        /// The radius of the spiral's centre line, in mm: half the core's <see cref="BarCutting.HelixCentreDiameter"/>, the
        /// circle it winds a helix on, and the R2 drawing page's (<c>build.py:131</c>), settled for both views by #422 item 2
        /// and read from the core by #477 item 5. It is read from the inside diameter, not from how the core writes a
        /// helix's A.
        /// </summary>
        /// <param name="type">The pile type's schedule, for the spiral's inside diameter.</param>
        /// <param name="spiral">A spiral bar of the type, for its size.</param>
        /// <returns>The spiral's inside diameter plus the bar, over two.</returns>
        internal static double SpiralRadius(PileTypeSchedule type, ScheduleBar spiral)
        {
            return BarCutting.HelixCentreDiameter(type.SpiralInsideDiameter.Value, spiral.Bar) / 2;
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

        /// <summary>
        /// Why the elevation refuses a pile type, or <c>null</c> when it draws it: an Error first (<see cref="Drawable"/>),
        /// then a cage too short for the elevation's proportion (<see cref="Scene.TakesExaggeration"/>). It is the one list
        /// of refusals <see cref="ElevationScene.Draw"/> throws on and <see cref="PileDrawings.Draw"/> leaves a type out by
        /// (#540 item 1), so a refusal added to it is known to both.
        /// </summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <returns>The reason it is not drawn, or <c>null</c>.</returns>
        internal static PileLeftOutReason? Refusal(PileTypeSchedule type)
        {
            if (!Drawable(type)) return PileLeftOutReason.Error;
            if (!Scene.TakesExaggeration(ElevationScene.Exaggeration(type.Row))) return PileLeftOutReason.Proportion;
            return null;
        }
    }
}
