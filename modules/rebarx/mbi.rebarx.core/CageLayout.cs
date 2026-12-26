using System;
using System.Collections.Generic;
using System.Linq;

namespace mbi.rebarx.core
{
    /// <summary>
    /// Positions around the spiral, in clockwise turns from the top of the section.
    /// At each change the turns are indexed by the occupied place keys in ascending order.
    /// </summary>
    public sealed class CageLayout
    {
        // A lap or a bar extending past a zone change can bring the adjacent layout into a cut.
        // Index by the actual count and depth. The same count can hold different places.
        private readonly Dictionary<int, List<(double From, double To, double[] Turns)>> _layouts =
            new Dictionary<int, List<(double From, double To, double[] Turns)>>();

        internal CageLayout() { }

        // Slots belong to physical places, not to rows in the cutting schedule. At a drop
        // keep the angles chosen above. At a rise only new places fill gaps (#1692).
        internal void Plan(IReadOnlyList<(double From, HashSet<int> Places, bool Reset)> changes)
        {
            if (changes.Count <= 1) return; // The whole cage is one uniform circle.
            var angles = new Dictionary<int, double>();
            for (int i = 0; i < changes.Count; i++)
            {
                var (from, places, reset) = changes[i];
                if (reset) angles.Clear();
                foreach (int key in angles.Keys.Where(k => !places.Contains(k)).ToArray()) angles.Remove(key);
                if (places.Count == 0) continue;

                var keys = places.OrderBy(k => k).ToArray();
                if (places.Count > angles.Count)
                {
                    var added = keys.Where(k => !angles.ContainsKey(k)).ToArray();
                    double[] slots = angles.Count == 0
                        ? Enumerable.Range(0, keys.Length).Select(k => (double)k / keys.Length).ToArray()
                        : Insert(angles.Values.ToArray(), keys.Length);
                    Assign(added, slots, changes, i, angles);
                }
                if (!_layouts.TryGetValue(keys.Length, out var list))
                    _layouts.Add(keys.Length, list = new List<(double, double, double[])>());
                double to = i + 1 < changes.Count ? changes[i + 1].From : double.PositiveInfinity;
                list.Add((from, to, keys.Select(k => angles[k]).ToArray()));
            }
        }

        // Decide who stands in each new slot before measuring the lap above a stop.
        // Bars that arrive together may stop at several different depths.
        private static void Assign(int[] keys, double[] slots, IReadOnlyList<(double From, HashSet<int> Places, bool Reset)> changes,
                                   int start, Dictionary<int, double> angles)
        {
            bool firstDrop = true;
            for (int j = start + 1; j < changes.Count && !changes[j].Reset; j++)
            {
                var below = changes[j].Places;
                int keep = keys.Count(below.Contains);
                if (keep == 0) break;
                if (keep == keys.Length) continue;

                var selected = new bool[slots.Length];
                int next = 0;
                for (int k = 0; k < keep; k++)
                {
                    // Every other place for 26 -> 13. On a later drop the remaining
                    // slots can be uneven, so choose by angle, reserving one per bar left.
                    if (firstDrop) next = k * slots.Length / keep;
                    else
                    {
                        double target = slots[0] + (double)k / keep;
                        while (next < slots.Length - (keep - k) &&
                               Math.Abs(slots[next + 1] - target) + 1e-12 < Math.Abs(slots[next] - target)) next++;
                    }
                    selected[next++] = true;
                }
                var stopping = keys.Where(k => !below.Contains(k)).ToArray();
                int stop = 0;
                for (int k = 0; k < slots.Length; k++)
                    if (!selected[k]) angles.Add(stopping[stop++], slots[k]);
                slots = slots.Where((t, k) => selected[k]).ToArray();
                keys = keys.Where(below.Contains).ToArray();
                firstDrop = false;
            }
            for (int k = 0; k < keys.Length; k++) angles.Add(keys[k], slots[k]);
        }

        // Fill each gap once before putting two in any gap. On later increases, take the larger
        // free gaps first. Break equal gaps evenly around the circle, including the closing gap.
        private static double[] Insert(double[] held, int count)
        {
            var sorted = held.OrderBy(t => t).ToArray();
            int n = sorted.Length;
            var gaps = Enumerable.Range(0, n).Select(i => (i + 1 < n ? sorted[i + 1] : sorted[0] + 1) - sorted[i]).ToArray();
            var perGap = Enumerable.Repeat((count - n) / n, n).ToArray();
            int extra = (count - n) % n;
            foreach (var equal in Enumerable.Range(0, n).GroupBy(k => Math.Round(gaps[k], 12)).OrderByDescending(g => g.Key))
            {
                if (extra == 0) break;
                int[] choices = equal.ToArray();
                int take = Math.Min(extra, choices.Length);
                for (int i = 0; i < take; i++) perGap[choices[i * choices.Length / take]]++;
                extra -= take;
            }
            var result = new List<double>(count - n);
            for (int i = 0; i < n; i++)
                for (int j = 1; j <= perGap[i]; j++)
                    result.Add((sorted[i] + gaps[i] * j / (perGap[i] + 1)) % 1);
            result.Sort();
            return result.ToArray();
        }

        internal double[] TurnsAt(double at, int count, bool activeOnly = false)
        {
            if (!_layouts.TryGetValue(count, out var list)) return null;
            int lo = 0, hi = list.Count;
            while (hi - lo > 1)
            {
                int middle = (lo + hi) / 2;
                if (list[middle].From <= at + BarCutting.Tolerance) lo = middle;
                else hi = middle;
            }
            var layout = list[lo];
            // A detail may span several stretches. A zone's nominal count, however, can
            // occur only elsewhere when a stop runs on or an addition starts early.
            if (activeOnly && (at + BarCutting.Tolerance < layout.From || at + BarCutting.Tolerance >= layout.To)) return null;
            return layout.Turns;
        }

        /// <summary>Whether the cut has fixed positions inherited from a change in the number of bars.</summary>
        public bool HasFixedPositions(double at, int count) => TurnsAt(at, count) != null;

        /// <summary>Centre angle of an occupied place in radians at a cut, measured from the positive x axis.</summary>
        public double AngleAt(double at, int index, int count)
        {
            double[] turns = TurnsAt(at, count);
            return Math.PI / 2 - 2 * Math.PI * (turns == null ? (double)index / count : turns[index]);
        }

        /// <summary>Angular separation of two touching bars on the same circle, in radians.</summary>
        public static double ContactAngle(double radius, double first, double second) =>
            2 * Math.Asin((first + second) / (4 * radius));

        internal double MinimumChord(double at, int count, double diameter)
        {
            double[] turns = TurnsAt(at, count, activeOnly: true);
            if (turns == null) return diameter * Math.Sin(Math.PI / count);
            double[] sorted = turns.OrderBy(t => t).ToArray();
            double gap = 1 + sorted[0] - sorted[count - 1];
            for (int i = 1; i < count; i++) gap = Math.Min(gap, sorted[i] - sorted[i - 1]);
            return diameter * Math.Sin(Math.PI * gap);
        }

        // For identical bundles the gap between place centres loses one contact angle
        // per additional bar. Measure the remaining chord between the two facing bars.
        internal static double UniformGap(double inner, double bar, int places, int bundle)
        {
            double diameter = inner - bar;
            double angle = Math.PI / places;
            if (bundle > 1)
            {
                if (diameter < bar) return 0;
                angle -= (bundle - 1) * ContactAngle(diameter / 2, bar, bar) / 2;
            }
            return diameter * Math.Sin(Math.Max(0, angle)) - bar;
        }

        // Match the section's side-by-side lap pieces, each place's as sizes and how many of each stand together. Only
        // adjacent places compete for clearance. Contact within one place is intentional.
        internal static double MinimumGap(double[] turns, double inner, List<(double Bar, int Count)>[] bars)
        {
            int[] order = turns == null ? null : Enumerable.Range(0, turns.Length).OrderBy(i => turns[i]).ToArray();
            var radii = bars.Select(group => (inner - group.Max(size => size.Bar)) / 2).ToArray();
            var half = new double[bars.Length];
            for (int i = 0; i < bars.Length; i++)
            {
                for (int j = 0; j < bars[i].Count; j++)
                {
                    (double bar, int count) = bars[i][j];
                    if (j > 0 && !Beside(bars[i][j - 1].Bar, bar, 1) || !Beside(bar, bar, count - 1)) return 0;
                }

                // Bars that already go once round the circle leave no room, however many more there are (#1903).
                bool Beside(double first, double second, int times)
                {
                    if (times == 0) return true;
                    if (radii[i] <= 0 || first + second > 4 * radii[i]) return false;
                    double angle = ContactAngle(radii[i], first, second) / 2;
                    for (int n = 0; n < times && half[i] < 2 * Math.PI; n++) half[i] += angle;
                    return true;
                }
            }
            double minimum = double.PositiveInfinity;
            for (int k = 0; k < bars.Length; k++)
            {
                int next = (k + 1) % bars.Length;
                int a = order == null ? k : order[k], b = order == null ? next : order[next];
                double step = turns == null ? 1.0 / bars.Length : turns[b] - turns[a] + (next == 0 ? 1 : 0);
                double delta = 2 * Math.PI * step - half[a] - half[b];
                double clearance = (bars[a].Last().Bar + bars[b][0].Bar) / 2;
                double distance = delta <= 0 ? 0 : Math.Sqrt(Math.Pow(radii[a] - radii[b], 2)
                    + 4 * radii[a] * radii[b] * Math.Pow(Math.Sin(delta / 2), 2));
                minimum = Math.Min(minimum, distance - clearance);
            }
            return minimum;
        }
    }
}
