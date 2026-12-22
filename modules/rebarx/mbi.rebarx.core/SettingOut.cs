using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace mbi.rebarx.core
{
    /// <summary>
    /// Which piles the drawing sheet's setting-out table lists (#1132, the owner's answer at #1132 -7888654155: three
    /// choices in Settings, the first the default).
    /// </summary>
    public enum SettingOutPiles
    {
        /// <summary>The piles the type's key plan shows (<see cref="PileSchedule.KeyPlan"/>): the default, the owner's first choice.</summary>
        KeyPlanPiles = 0,

        /// <summary>Every pile of the project.</summary>
        Project = 1,

        /// <summary>The piles of the sheet's own type.</summary>
        Type = 2,
    }

    /// <summary>
    /// The grid the setting-out table's E and N are on. The default is WGS 84 / UTM zone 38N, the project's grid in the
    /// owner's words «احنا شغاللين بنظام WGS 84 UTM zone 38N» (#1132 -7886665769). Other grids may follow.
    /// </summary>
    public enum CoordinateGrid
    {
        /// <summary>WGS 84 / UTM zone 38N, EPSG:32638: the default.</summary>
        Wgs84UtmZone38N = 0,
    }

    /// <summary>The name and the EPSG code of each <see cref="CoordinateGrid"/>.</summary>
    public static class CoordinateGrids
    {
        /// <summary>The grid's name as a drawing states it.</summary>
        /// <param name="grid">The grid.</param>
        /// <returns>"WGS 84 / UTM zone 38N" for <see cref="CoordinateGrid.Wgs84UtmZone38N"/>.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="grid"/> is not one of the enum's values.</exception>
        public static string Name(CoordinateGrid grid)
        {
            switch (grid)
            {
                case CoordinateGrid.Wgs84UtmZone38N: return "WGS 84 / UTM zone 38N";
                default: throw new ArgumentOutOfRangeException(nameof(grid), grid, "Not a coordinate grid.");
            }
        }

        /// <summary>The grid's EPSG code.</summary>
        /// <param name="grid">The grid.</param>
        /// <returns>32638 for <see cref="CoordinateGrid.Wgs84UtmZone38N"/>.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="grid"/> is not one of the enum's values.</exception>
        public static int Epsg(CoordinateGrid grid)
        {
            switch (grid)
            {
                case CoordinateGrid.Wgs84UtmZone38N: return 32638;
                default: throw new ArgumentOutOfRangeException(nameof(grid), grid, "Not a coordinate grid.");
            }
        }
    }

    /// <summary>
    /// The rows of the drawing sheet's setting-out table (#1132): each pile's mark, E, N, cut-off and toe, chosen by
    /// <see cref="SettingOutPiles"/>.
    /// </summary>
    public static class SettingOut
    {
        /// <summary>
        /// The piles of the setting-out table on <paramref name="type"/>'s sheet, in the piles table's order. A pile
        /// without both its coordinates has no place on the ground and is left out under every choice, as the key plan
        /// leaves it out.
        /// </summary>
        /// <param name="schedule">The project's schedule.</param>
        /// <param name="type">The type whose sheet the table is on: one of the schedule's types.</param>
        /// <param name="piles">Which piles the table lists.</param>
        /// <returns>
        /// The piles; null under <see cref="SettingOutPiles.KeyPlanPiles"/> when an Error blocks the key plan
        /// (<see cref="PileSchedule.KeyPlan"/> is null).
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="schedule"/> or <paramref name="type"/> is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="piles"/> is not one of the enum's values.</exception>
        public static IReadOnlyList<SchedulePile> Rows(PileSchedule schedule, PileTypeSchedule type, SettingOutPiles piles)
        {
            if (schedule == null) throw new ArgumentNullException(nameof(schedule));
            if (type == null) throw new ArgumentNullException(nameof(type));
            var rows = new List<SchedulePile>();
            switch (piles)
            {
                case SettingOutPiles.KeyPlanPiles:
                    IReadOnlyList<KeyPlanPile> plan = schedule.KeyPlan(type);
                    if (plan == null) return null;
                    foreach (KeyPlanPile pile in plan) rows.Add(pile.Pile);
                    break;
                case SettingOutPiles.Project:
                case SettingOutPiles.Type:
                    foreach (SchedulePile pile in schedule.Piles)
                    {
                        if (!pile.Row.HasCoordinates) continue;
                        if (piles == SettingOutPiles.Type && !string.Equals(pile.TypeMark, type.Mark, StringComparison.Ordinal))
                            continue;
                        rows.Add(pile);
                    }
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(piles), piles, "Not a choice of setting-out piles.");
            }
            return new ReadOnlyCollection<SchedulePile>(rows);
        }
    }
}
