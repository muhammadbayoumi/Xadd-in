using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>One cross-section of a pile type, cut at <see cref="At"/> down from the top of the cage.</summary>
    public sealed class SectionCut
    {
        internal SectionCut(string letter, double at, LongitudinalZoneRow longitudinal, SpiralZoneRow spiral, RingZoneRow ring, bool atLap = false)
        {
            Letter = letter;
            At = at;
            AtLap = atLap;
            Longitudinal = longitudinal;
            Spiral = spiral;
            Ring = ring;
        }

        /// <summary>The section's letter, assigned in order as spreadsheet columns (A to Z, then AA, AB, and so on).</summary>
        public string Letter { get; }

        /// <summary>Where the section is cut, mm down from the top of the cage.</summary>
        public double At { get; }

        /// <summary>The section deliberately shows a lap, or its entire zone is lapped.</summary>
        public bool AtLap { get; }

        /// <summary>The longitudinal zone that holds <see cref="At"/>, or <c>null</c> where none does.</summary>
        public LongitudinalZoneRow Longitudinal { get; }

        /// <summary>The spiral zone that holds <see cref="At"/>, or <c>null</c> where none does.</summary>
        public SpiralZoneRow Spiral { get; }

        /// <summary>The ring zone that holds <see cref="At"/>, or <c>null</c> where none does.</summary>
        public RingZoneRow Ring { get; }
    }

    /// <summary>
    /// Decides where a pile type's cross-sections are cut and how they are lettered (plan #310, part R2c). A section is
    /// drawn wherever what a cross-section shows changes: the longitudinal bars' count or size, the spiral's size or pitch,
    /// or the ring's size.
    /// </summary>
    public static class PileSections
    {
        /// <summary>
        /// A pile type's cuts, from its cage's length and the zone rows of the bar types it has (#1839), less each spiral or ring zone that made
        /// no bar, such as one that ends above the first ring's level (#1561): it has nothing to cut or to detail.
        /// </summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <returns>The cuts, in order down the cage; empty when no level is kept.</returns>
        internal static IReadOnlyList<SectionCut> CutsOf(PileTypeSchedule type)
        {
            return PlanCuts(type.Row.CageLength, PileScenes.LongitudinalZones(type),
                        PileScenes.SpiralZones(type).Where(zone => !Empty(type, PileTables.Spiral, zone)),
                        PileScenes.RingZones(type).Where(zone => !Empty(type, PileTables.Rings, zone)), type.Laps,
                        LowestSteel(type), type);
        }

        /// <summary>
        /// The lowest level a section may cut at: the spiral's end where the toe raised it (#1561), so that it shows steel that is there; else
        /// the cage's, as where a spiral is typed short of it.
        /// </summary>
        private static double LowestSteel(PileTypeSchedule type)
        {
            double cage = type.Row.CageLength, spiral = type.Zones.SelectMany(z => z.SpiralStretches).Select(z => z.To).DefaultIfEmpty(cage).Max();
            return cage - spiral <= PilePreferences.LastTransverseAboveToe + BarCutting.Tolerance ? Math.Min(cage, spiral) : cage;
        }

        /// <summary>Whether the core placed no bar in a zone whose bar type is not left out (<see cref="CageZone.Marks"/>).</summary>
        internal static bool Empty(PileTypeSchedule type, string table, PileZoneRow zone)
        {
            return type.Zones.Any(z => z.Table == table && z.From == zone.From && z.To == zone.To && z.Marks != null && z.Marks.Count == 0);
        }

        /// <summary>
        /// A spiral zone's bars, in mark order, as the core lists them on it (<see cref="CageZone.Placements"/>), those of every cage
        /// it runs through (#1222). A section and its detail both read them here, so a cut above the first turn
        /// (<see cref="PilePreferences.FirstTransverseBelowHead"/>, #1561) still shows its zone's spiral.
        /// </summary>
        internal static IEnumerable<BarPlacement> SpiralBars(PileTypeSchedule type, SpiralZoneRow zone)
        {
            return type.Zones.Where(z => z.Table == PileTables.Spiral && z.From == zone.From && z.To == zone.To && z.Placements != null).SelectMany(z => z.Placements);
        }

        /// <summary>Cuts a pile type's cross-sections along its cage and letters them in order.</summary>
        /// <param name="cageLength">The cage's length, mm.</param>
        /// <param name="longitudinal">The pile type's longitudinal zone rows, in order.</param>
        /// <param name="spiral">The pile type's spiral zone rows, in order.</param>
        /// <param name="rings">The pile type's ring zone rows, in order.</param>
        /// <returns>The cuts, in order down the cage; empty when no level is kept.</returns>
        /// <exception cref="ArgumentNullException">A list is null.</exception>
        /// <exception cref="ArgumentException">A list holds a null row.</exception>
        public static IReadOnlyList<SectionCut> Cuts(double cageLength, IEnumerable<LongitudinalZoneRow> longitudinal,
                                                     IEnumerable<SpiralZoneRow> spiral, IEnumerable<RingZoneRow> rings)
            => PlanCuts(cageLength, longitudinal, spiral, rings, Array.Empty<CageLap>(), cageLength);

        private static IReadOnlyList<SectionCut> PlanCuts(double cageLength, IEnumerable<LongitudinalZoneRow> longitudinal,
                                                      IEnumerable<SpiralZoneRow> spiral, IEnumerable<RingZoneRow> rings,
                                                      IReadOnlyList<CageLap> laps, double lowest, PileTypeSchedule type = null)
        {
            List<LongitudinalZoneRow> longRows = Copy(longitudinal, nameof(longitudinal));
            List<SpiralZoneRow> spiralRows = Copy(spiral, nameof(spiral));
            List<RingZoneRow> ringRows = Copy(rings, nameof(rings));

            // Through the reading the elevation uses too, given the rows copied above so that the arguments are read once.
            IReadOnlyList<double> levels = Levels(cageLength, longRows, spiralRows, ringRows);
            var positions = new List<(double At, bool AtLap)>();
            // The upper cage owns its foot. Overlapping steel inside a joint is
            // excluded below, just like an internal splice in a single cage.
            var ends = type?.Cages.Select(c => c.To).Where(to => to > 0 && to < lowest).ToList() ?? new List<double>();
            ends.Add(lowest);
            double top = 0;
            bool once = type?.CageSections == CageSections.SameSteelOnce;
            SectionKey? last = null;
            var shown = new List<SectionKey>();
            foreach (double foot in ends)
            {
                if (!once) last = null;
                var stretches = new List<(double From, double To, SectionKey Key)>();
                double start = top;
                foreach (double end in levels.Where(level => level > top && level < foot).Concat(new[] { foot }))
                {
                    if (end - start <= BarCutting.Tolerance) continue;
                    double mid = (start + end) / 2;
                    var key = new SectionKey(ZoneAt(longRows, mid), ZoneAt(spiralRows, mid), ZoneAt(ringRows, mid));
                    double left = start;
                    foreach (var lap in laps)
                    {
                        if (lap.From >= end) break;
                        if (lap.From - left > BarCutting.Tolerance) stretches.Add((left, lap.From, key));
                        left = Math.Max(left, lap.To);
                    }
                    if (end - left > BarCutting.Tolerance) stretches.Add((left, end, key));
                    start = end;
                }

                if (stretches.Count == 0 && foot - top > BarCutting.Tolerance)
                    positions.Add(OrdinaryCut(top, foot, Array.Empty<(double, double)>()));
                for (int i = 0; i < stretches.Count;)
                {
                    int first = i++;
                    var key = stretches[first].Key;
                    while (i < stretches.Count && key.SameAs(stretches[i].Key)) i++;
                    // Once: also where the same steel comes back after another, in this cage or a lower one.
                    if (once ? !shown.Any(key.SameAs) : !last.HasValue || !key.SameAs(last.Value))
                        positions.Add(OrdinaryCut(top, foot, stretches.GetRange(first, i - first).Select(s => (s.From, s.To))));
                    last = key;
                    shown.Add(key);
                }
                top = foot;
            }

            // A forced cut can lie in the same lap but above the added bars. Only reuse a cut
            // that shows the actual stretch with the smallest gap.
            foreach (var lap in laps)
                if (lap.SectionAt.HasValue && lap.SectionAt.Value > 0 && lap.SectionAt.Value < cageLength
                    && !positions.Any(p => p.AtLap && lap.ShowsTightestGap(p.At)))
                    positions.Add((lap.SectionAt.Value, true));

            var cuts = positions.OrderBy(p => p.At).Select((p, i) => new SectionCut(ColumnLetter(i), p.At,
                ZoneAt(longRows, p.At), ZoneAt(spiralRows, p.At), ZoneAt(ringRows, p.At), p.AtLap)).ToList();
            return new ReadOnlyCollection<SectionCut>(cuts);
        }

        // The first stretch with 200 mm on each side wins. Otherwise retain the
        // longest, breaking ties towards the head. Only an entirely lapped cage
        // needs a compulsory cut inside the lap.
        internal static (double At, bool AtLap) OrdinaryCut(double top, double foot, IEnumerable<(double From, double To)> clear)
        {
            double longest = 0, at = (top + foot) / 2;
            foreach (var span in clear)
            {
                double length = span.To - span.From;
                if (length <= longest) continue;
                at = (span.From + span.To) / 2;
                longest = length;
                if (length >= 400) break;
            }
            return (at, longest == 0);
        }

        /// <summary>
        /// The levels between which a pile type's cross-sections are cut, the list <see cref="Cuts"/> reads: the top of the
        /// cage, and where each zone ends short of the cage's bottom; two ends within the core's tolerance
        /// (<see cref="BarCutting.Tolerance"/>) are one, and they come shallowest first. The elevation writes them as its
        /// levels too.
        /// </summary>
        /// <param name="cageLength">The cage's length, mm.</param>
        /// <param name="longitudinal">The pile type's longitudinal zone rows, in order.</param>
        /// <param name="spiral">The pile type's spiral zone rows, in order.</param>
        /// <param name="rings">The pile type's ring zone rows, in order.</param>
        /// <returns>The levels, mm down from the top of the cage, shallowest first; empty when no level is kept.</returns>
        /// <exception cref="ArgumentNullException">A list is null.</exception>
        /// <exception cref="ArgumentException">A list holds a null row.</exception>
        internal static IReadOnlyList<double> Levels(double cageLength, IEnumerable<LongitudinalZoneRow> longitudinal,
                                                     IEnumerable<SpiralZoneRow> spiral, IEnumerable<RingZoneRow> rings)
        {
            return CollectLevels(cageLength, Copy(longitudinal, nameof(longitudinal)), Copy(spiral, nameof(spiral)),
                                 Copy(rings, nameof(rings)));
        }

        private static List<T> Copy<T>(IEnumerable<T> rows, string name) where T : PileZoneRow
        {
            if (rows == null) throw new ArgumentNullException(name);
            var list = new List<T>(rows);
            if (list.Contains(null)) throw new ArgumentException("A list holds a null row.", name);
            return list;
        }

        private static List<double> CollectLevels(double cageLength, List<LongitudinalZoneRow> longitudinal,
                                                  List<SpiralZoneRow> spiral, List<RingZoneRow> rings)
        {
            double limit = cageLength - BarCutting.Tolerance;
            var candidates = new List<double>();
            if (0.0 < limit) candidates.Add(0.0);
            AddEnds(candidates, longitudinal, limit);
            AddEnds(candidates, spiral, limit);
            AddEnds(candidates, rings, limit);
            if (candidates.Count == 0) return candidates;

            candidates.Sort();
            var kept = new List<double>(candidates.Count);
            for (int i = 0; i < candidates.Count; i++)
            {
                double level = candidates[i];
                if (kept.Count == 0 || level - kept[kept.Count - 1] > BarCutting.Tolerance)
                    kept.Add(level);
            }
            return kept;
        }

        private static void AddEnds<T>(List<double> levels, List<T> zones, double limit) where T : PileZoneRow
        {
            for (int i = 0; i < zones.Count; i++)
            {
                double to = zones[i].To;
                if (to < limit) levels.Add(to);
            }
        }

        private static T ZoneAt<T>(List<T> zones, double at) where T : PileZoneRow
        {
            for (int i = 0; i < zones.Count; i++)
            {
                T zone = zones[i];
                if (zone.From <= at && at < zone.To) return zone;
            }
            return null;
        }

        private static string ColumnLetter(int index)
        {
            char[] buffer = new char[8];
            int pos = buffer.Length;
            int n = index + 1;
            while (n > 0)
            {
                n--;
                buffer[--pos] = (char)('A' + (n % 26));
                n /= 26;
            }
            return new string(buffer, pos, buffer.Length - pos);
        }

        private readonly struct SectionKey
        {
            private readonly double? _longCount;
            private readonly double? _longBar;
            private readonly double _bundle;
            private readonly double? _spiralBar;
            private readonly double? _spiralPitch;
            private readonly double? _ringBar;

            public SectionKey(LongitudinalZoneRow longitudinal, SpiralZoneRow spiral, RingZoneRow ring)
            {
                _longCount = longitudinal == null ? (double?)null : longitudinal.Count;
                _longBar = longitudinal == null ? (double?)null : longitudinal.Bar;
                _bundle = longitudinal?.BarsPerBundle > 1 ? longitudinal.BarsPerBundle : 1;
                _spiralBar = spiral == null ? (double?)null : spiral.Bar;
                _spiralPitch = spiral == null ? (double?)null : spiral.Pitch;
                _ringBar = ring == null ? (double?)null : ring.Bar;
            }

            public bool SameAs(SectionKey other)
            {
                return Nullable.Equals(_longCount, other._longCount)
                    && Nullable.Equals(_longBar, other._longBar)
                    && _bundle == other._bundle
                    && Nullable.Equals(_spiralBar, other._spiralBar)
                    && Nullable.Equals(_spiralPitch, other._spiralPitch)
                    && Nullable.Equals(_ringBar, other._ringBar);
            }
        }
    }
}
