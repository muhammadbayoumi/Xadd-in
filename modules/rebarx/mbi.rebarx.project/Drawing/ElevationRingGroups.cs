using System;
using System.Collections.Generic;
using System.Linq;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>
    /// One annotation of the elevation. Run holds the count and spacings for one occurrence.
    /// Rings holds all its possible leader targets, including the other occurrences.
    /// </summary>
    internal sealed class ElevationRingGroup
    {
        internal ElevationRingGroup(int number, RingZoneRow zone, bool split,
                                    (string Mark, CageRing[] Rings, string First, string Last) run)
        {
            FirstZone = LastZone = number;
            Zone = zone;
            To = zone.To;
            Split = split;
            Run = run;
            Rings = run.Rings;
        }

        internal ElevationRingGroup(List<ElevationRingGroup> runs, int start, int end)
        {
            var first = runs[start];
            var last = runs[end - 1];
            FirstZone = first.FirstZone;
            LastZone = last.LastZone;
            Zone = first.Zone;
            To = last.To;
            Run = first.Run;
            Rings = runs.GetRange(start, end - start).SelectMany(g => g.Rings).ToArray();
        }

        // Zone numbers are one-based within this pile type. An empty zone keeps its number.
        internal int FirstZone { get; }
        internal int LastZone { get; }
        internal int Count => LastZone - FirstZone + 1;
        internal string Range => Count == 1 ? $"{FirstZone:00}" : $"{FirstZone:00}-{LastZone:00}";
        internal string Dimension => $"{Count} \u00D7 {DetailParts.Length(Zone.To - Zone.From)} = {DetailParts.Length(To - From)}";
        internal RingZoneRow Zone { get; }
        internal double From => Zone.From;
        internal double To { get; }
        internal bool Split { get; }
        internal (string Mark, CageRing[] Rings, string First, string Last) Run { get; }
        internal CageRing[] Rings { get; }
        internal double Middle => Split ? (Rings[0].At + Rings[Rings.Length - 1].At) / 2 : (From + To) / 2;
    }

    /// <summary>Shared grouping for the elevation's ring callouts, table and zone dimensions.</summary>
    internal static class ElevationRingGroups
    {
        internal static IReadOnlyList<ElevationRingGroup> For(PileTypeSchedule type, bool group, bool cageRings = true)
        {
            var runs = new List<ElevationRingGroup>();
            int number = 0;
            foreach (var zone in PileScenes.RingZones(type))
            {
                number++;
                // Keep the existing crowded-sheet fallback. Filter before measuring a gap across cages so
                // the distance to a loose cap ring cannot be mistaken for a spacing within the cage.
                var placed = cageRings
                    ? DetailParts.CageRuns(type, zone).Where(run => !run.Rings[0].Placement.InCap)
                    : DetailParts.RingRuns(DetailParts.RingZone(type, zone).Rings.Where(r => !r.Placement.InCap), zone.Spacing);
                var visible = placed.ToArray();
                // A single ring with no other ring in this zone has no spacing to label, even in the fallback.
                if (visible.Length == 1 && visible[0].Rings.Length == 1) visible[0].First = null;
                foreach (var run in visible)
                    runs.Add(new ElevationRingGroup(number, zone, visible.Length > 1, run));
            }

            if (!group || runs.Count < 2) return runs;

            var groups = new List<ElevationRingGroup>();
            int start = 0;
            while (start < runs.Count)
            {
                int end = start + 1;
                while (end < runs.Count && runs[end - 1].LastZone + 1 == runs[end].FirstZone &&
                       Same(runs[end - 1].To, runs[end].From) && Repeats(type, runs[start], runs[end])) end++;
                groups.Add(end == start + 1 ? runs[start] : new ElevationRingGroup(runs, start, end));
                start = end;
            }
            return groups;
        }

        private static bool Same(double a, double b) => Math.Abs(a - b) <= BarCutting.Tolerance;

        private static bool Repeats(PileTypeSchedule type, ElevationRingGroup first, ElevationRingGroup next)
        {
            if (first.Split || next.Split || first.Run.Mark != next.Run.Mark || first.Rings.Length != next.Rings.Length ||
                first.Run.First != next.Run.First || first.Run.Last != next.Run.Last ||
                !Same(first.Zone.Bar, next.Zone.Bar) || !Same(first.Zone.Spacing, next.Zone.Spacing) ||
                !Same(first.To - first.From, next.To - next.From)) return false;

            // As in DetailParts.CageRuns, the first cage reaching a ring owns it, even in a lap.
            // A fallback run that crosses a joint must not absorb a neighbouring zone.
            PileCage Owner(CageRing ring) => type.Cages.FirstOrDefault(c => c.To + BarCutting.Tolerance >= ring.At);
            if (Owner(first.Rings[0]) != Owner(next.Rings[next.Rings.Length - 1])) return false;

            // Check unrounded positions relative to each zone's top. Comparing text alone loses the offset,
            // sub-millimetre differences and the actual last gap in a zone of evenly spread rings.
            for (int i = 0; i < first.Rings.Length; i++)
                if (!Same(first.Rings[i].At - first.From, next.Rings[i].At - next.From) ||
                    !Same(first.Rings[i].Diameter, next.Rings[i].Diameter)) return false;
            return true;
        }
    }
}
