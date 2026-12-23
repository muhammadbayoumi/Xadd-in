using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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
        /// Whether a pile type can be drawn at all, by the core's one test (<see cref="PileTypeSchedule.DrawingStops"/>): a
        /// finding warns and the drawing goes on, with whatever bars there are (the owner's rule, #1839). It is the one rule
        /// both scenes refuse a type by and <see cref="PileDrawings"/> leaves a type out by (#465 item 1), so a type the
        /// project's drawings keep is never one a scene refuses.
        /// </summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <returns><c>true</c> unless its drawing stops.</returns>
        internal static bool Drawable(PileTypeSchedule type)
        {
            return !type.DrawingStops;
        }

        /// <summary>
        /// The type's longitudinal zones that have bars to draw: none where the bar type is left out (#1839), as its rows may
        /// then hold a blank or a value no bar can have. Every drawing reads a type's zones here and in the two below.
        /// </summary>
        internal static IReadOnlyList<LongitudinalZoneRow> LongitudinalZones(PileTypeSchedule type)
            => type.IsBlocked(BarRole.Longitudinal) ? new LongitudinalZoneRow[0] : type.LongitudinalZones;

        /// <summary>The type's spiral zones that have bars to draw (<see cref="LongitudinalZones"/>).</summary>
        internal static IReadOnlyList<SpiralZoneRow> SpiralZones(PileTypeSchedule type)
            => type.IsBlocked(BarRole.Spiral) ? new SpiralZoneRow[0] : type.SpiralZones;

        /// <summary>
        /// The type's spiral stretches, in mark order: the bars the core made in one zone that run alike, each zone's in one
        /// cage (<see cref="CageZone.Marks"/>, #1532, #1222). A stretch's bars are its full stock bars and its last one, each
        /// with the stretch's start, end, bar and pitch, so it is drawn with its first bar and named by all its marks. A zone
        /// that made no bar, or whose bar type is left out, has no stretch.
        /// </summary>
        internal static IReadOnlyList<(ScheduleBar Bar, IReadOnlyList<string> Marks)> SpiralStretches(PileTypeSchedule type)
            => type.Zones.Where(zone => zone.Table == PileTables.Spiral && zone.Marks != null)
                   .SelectMany(zone => type.Bars.Where(bar => zone.Marks.Contains(bar.Mark)).GroupBy(bar => bar.From))
                   .Select(run => (run.First(), (IReadOnlyList<string>)run.Select(bar => bar.Mark).ToArray())).ToArray();

        /// <summary>The type's ring zones that have bars to draw (<see cref="LongitudinalZones"/>).</summary>
        internal static IReadOnlyList<RingZoneRow> RingZones(PileTypeSchedule type)
            => type.IsBlocked(BarRole.Ring) ? new RingZoneRow[0] : type.RingZones;

        /// <summary>
        /// Why the elevation refuses a pile type, or <c>null</c> when it draws it: its drawing stops (<see cref="Drawable"/>),
        /// or it has no cage length that can be used; then a cage too short for the elevation's proportion
        /// (<see cref="Scene.TakesExaggeration"/>). It is the one list of refusals <see cref="ElevationScene.Draw"/> throws on
        /// and <see cref="PileDrawings.Draw"/> leaves a type out by (#540 item 1), so a refusal added to it is known to both.
        /// </summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <returns>The reason it is not drawn, or <c>null</c>.</returns>
        internal static PileLeftOutReason? Refusal(PileTypeSchedule type)
        {
            if (type.BarsCollide) return PileLeftOutReason.BarsCollide;
            if (!type.SpiralInsideDiameter.HasValue || !(type.Row.CageLength > 0 && type.Row.CageLength <= PileTables.MaxCageLength))
                return PileLeftOutReason.SizeMissing;
            if (!Drawable(type)) return PileLeftOutReason.Error;
            if (!Scene.TakesExaggeration(ElevationScene.Exaggeration(type.Row))) return PileLeftOutReason.Proportion;
            return null;
        }

        /// <summary>Whether a mark is of a type of the schedule whose cage is drawn (<see cref="Refusal"/>), for the words of its findings.</summary>
        internal static Func<string, bool> DrawnOf(PileSchedule schedule)
        {
            var drawn = new HashSet<string>(schedule.Types.Where(t => Refusal(t) == null).Select(t => t.Mark), PileMarks.Comparer);
            return drawn.Contains;
        }

        /// <summary>Whether <see cref="Refusal"/> refuses the type on every drawing, not for the elevation's own proportion.</summary>
        internal static bool Stops(PileTypeSchedule type)
        {
            PileLeftOutReason? refusal = Refusal(type);
            return refusal != null && refusal != PileLeftOutReason.Proportion;
        }

        /// <summary>
        /// Why a type whose cage is shorter than its pile is wide has no drawing, in words for the user, or null for a longer
        /// cage: it is most likely typed in metres, as 9 for 9,000 (docs/rebarx/cases, case 13; #1839). The limit is the core's
        /// for its Warning of the same slip (<see cref="PileRules.CageShorterThanDiameter"/>), this session's own.
        /// </summary>
        internal static string ShortCage(PileTypeSchedule type)
            => type.Row.CageLength < type.Row.Diameter
               ? "its Cage length, " + type.Row.CageLength.ToString("#,0.######", CultureInfo.InvariantCulture) + " mm, is too short to draw. Lengths are in mm"
               : null;

        /// <summary>
        /// Whether the type's number of piles is known: false where it is 0 for want of one that can be used, not because 0 was
        /// typed (<see cref="PileTypeSchedule.Piles"/>, #1839).
        /// </summary>
        internal static bool PilesKnown(this PileTypeSchedule type) => type.Piles > 0 || type.Row.Piles == 0;
    }
}
