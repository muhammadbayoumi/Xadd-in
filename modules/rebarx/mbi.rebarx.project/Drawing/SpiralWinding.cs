using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.drawing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>Half a turn of a spiral seen from the side, in the model's mm: down from the top of the cage, its points y up.</summary>
    internal sealed class SpiralHalf
    {
        internal SpiralHalf(bool front, double from, double to, bool atPitch, Point2[] points)
        {
            Front = front;
            From = from;
            To = to;
            AtPitch = atPitch;
            Points = points;
        }

        /// <summary>Whether it runs in front, left to right; a back one returns behind the cage.</summary>
        internal bool Front { get; }
        internal double From { get; }
        internal double To { get; }

        /// <summary>Whether it drops half the zone's pitch: not one of the end's flat turns, nor of the turn that meets them.</summary>
        internal bool AtPitch { get; }
        internal IReadOnlyList<Point2> Points { get; }
    }

    /// <summary>
    /// A spiral stretch in one cage as seen from the side. Its scheduled upper and lower turns
    /// lie flat and close together at a pile end or cage joint (#1892, #1936).
    /// </summary>
    internal static class SpiralWinding
    {
        /// <summary>
        /// How far apart the flat turns are drawn, in bars: they touch each other, one bar apart, and two bars side by side print
        /// as one thick line. Four apart, an H12 at 1:20 leaves 0.7 mm clear on each side of the turn behind. The session's own number.
        /// </summary>
        internal const double ApartInBars = 4;

        /// <summary>The stretch's half turns, top down, a front one first.</summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <param name="bar">The stretch's first bar.</param>
        /// <param name="down">How many times a bar's width the drawing makes of the same length down the pile, over 1 where it is squeezed.</param>
        internal static IReadOnlyList<SpiralHalf> Of(PileTypeSchedule type, BarPlacement bar, double down = 1)
        {
            double radius = PileScenes.SpiralRadius(type, bar), step = bar.Bar.B.Value / 2, end = bar.To;      // mm
            SpiralStretch stretch = Stretch(type, bar).Part;
            int top = Halves(stretch.UpperTurns), toe = Halves(stretch.LowerTurns);
            // The flat turns never stand further apart than half the pitch, and a zone too short for them closes them up.
            double flat = Math.Min(Math.Min(bar.Bar.Bar * ApartInBars * down, bar.Bar.B.Value / 2) / 2, (end - bar.From) / (top + toe + 2));
            var halves = new List<SpiralHalf>();
            double at = bar.From;
            void Add(double drop, bool atPitch)
            {
                bool front = halves.Count % 2 == 0;
                // A half turn is a half of a helix twice as deep; a back one is that helix's second half.
                (IReadOnlyList<Point2[]> fronts, IReadOnlyList<Point2[]> backs) = Helix.Of(-radius, radius, front ? -at : -at + drop, 2 * drop, 1);
                halves.Add(new SpiralHalf(front, at, at + drop, atPitch, front ? fronts[0] : backs[0]));
                at += drop;
            }

            for (int i = 0; i < top; i++) Add(flat, false);
            double start = at;
            if (toe == 0)
            {
                for (int i = 1; start + i * step <= end + BarCutting.Tolerance; i++)
                {
                    at = start + (i - 1) * step;
                    Add(step, true);
                }
                // Continue from the last full half to the scheduled end, including at a lap joint.
                bool front = halves.Count % 2 == 0;
                Point2[] last = Helix.LastPart(radius, at, end, bar.Bar.B.Value, front);
                if (last.Length > 0) halves.Add(new SpiralHalf(front, at, end, false, last));
                return halves;
            }

            // The flat turns at the toe start in front, so an even number of half turns stands over them. They keep the pitch up from
            // the toe, and the turn that starts the zone, or its half, takes up what is left.
            double low = end - toe * flat, room = low - start;
            int count = top % 2 + 2 * (int)Math.Round((room / step - top % 2) / 2, MidpointRounding.AwayFromZero);
            count = Math.Max(count, 2 - top % 2);
            int first = Math.Min(count, 2);
            double meets = (room - (count - first) * step) / first;
            for (int i = 0; i < first; i++) Add(meets, Math.Abs(meets - step) <= BarCutting.Tolerance);
            for (int i = first; i < count; i++)
            {
                at = low - (count - i) * step;
                Add(step, true);
            }
            at = low;
            for (int i = 0; i < toe; i++) Add(flat, false);
            return halves;
        }

        /// <summary>
        /// The extra turns' words, rev 7's (s2:733-737): «+1.5 TURNS AT TOP», AT TOE, or AT TOP AND TOE for a zone with both ends;
        /// null for a zone with none.
        /// </summary>
        internal static string Words(CageZone zone) => Words(zone.TopTurns, zone.ToeTurns);

        /// <summary>Name only the ends on this stretch. A zone may continue through several cages.</summary>
        internal static string Words(PileTypeSchedule type, BarPlacement bar, EndNotes shown = null)
        {
            (CageZone zone, SpiralStretch part) = Stretch(type, bar);
            SpiralExtraTurns upper = part.UpperTurns, lower = part.LowerTurns;
            // A combined note also names the joint. Keep it whole unless
            // both locations have been accounted for.
            if (shown != null && (upper == null || shown.Turns.Contains(upper))
                && (lower == null || shown.Turns.Contains(lower))) return null;
            if (bar.InCap && upper != null && lower != null) return At(upper.Turns, "BOTH ENDS");
            bool top = upper != null && upper == zone.TopTurns, toe = lower != null && lower == zone.ToeTurns;
            if ((upper == null || top) && (lower == null || toe)) return Words(upper, lower);
            if (upper == null || lower == null) return At((upper ?? lower).Turns, "JOINT");
            // On a short spiral the toe turns can coincide with the lower joint (Z-01).
            // Identify both locations when the same bar is called out with two different counts.
            if (upper.Turns != lower.Turns)
                return At(upper.Turns, top ? "TOP" : "UPPER JOINT") + "\n" + At(lower.Turns, top ? "JOINT" : "LOWER JOINT");
            return At(upper.Turns, top ? "TOP & JOINT" : toe ? "JOINT & TOE" : "BOTH JOINTS");
        }

        /// <summary>Keep a shared note only if every mark has the same turns, including marks with none.</summary>
        internal static string[] DetailLines(PileTypeSchedule type, IReadOnlyList<BarPlacement> bars, double room)
        {
            var groups = bars.GroupBy(bar => Words(type, bar)).ToList();
            if (groups.Count == 1) return Lines(groups[0].Key, room);

            var lines = new List<string>();
            foreach (var group in groups)
            {
                if (group.Key == null) continue;
                string marks = BarLabels.Numbers(group.Select(bar => bar.Mark).Distinct());
                foreach (string line in Lines("(" + marks + ") \u00B7 " + group.Key, room))
                {
                    // Even the marks and count before "AT" can be wider than a narrow detail.
                    string rest = line;
                    while (DetailParts.Width(rest) > room)
                    {
                        int split = rest.LastIndexOf(' ');
                        while (split > 0 && DetailParts.Width(rest.Substring(0, split)) > room)
                            split = rest.LastIndexOf(' ', split - 1);
                        if (split <= 0) break;
                        lines.Add(rest.Substring(0, split));
                        rest = rest.Substring(split + 1);
                    }
                    lines.Add(rest);
                }
            }
            return lines.ToArray();
        }

        /// <summary>
        /// The words of a detail that shows the stretch between two depths, mm, and one of its ends with extra turns: «+1.5 TURNS»,
        /// under the spiral's callout, as rev 7's toe has them (s2:454); the detail itself says which end. Null where it shows none.
        /// </summary>
        internal static string Within(PileTypeSchedule type, BarPlacement bar, double from, double to, EndNotes shown = null)
        {
            SpiralStretch part = Stretch(type, bar).Part;
            SpiralExtraTurns turns = part.UpperTurns != null && part.From >= from - BarCutting.Tolerance ? part.UpperTurns
                : part.To <= to + BarCutting.Tolerance ? part.LowerTurns : null;
            if (turns != null) shown?.Turns.Add(turns);
            return turns == null ? null : Count(turns.Turns);
        }

        /// <summary>The words on one line, or on two where a line has less room, mm of paper: «+1.5 TURNS» over «AT TOP AND TOE».</summary>
        internal static string[] Lines(string words, double room)
        {
            if (words == null) return new string[0];
            if (words.Contains("\n")) return words.Split('\n').SelectMany(line => Lines(line, room)).ToArray();
            int at = words.IndexOf(" AT ", StringComparison.Ordinal);
            return DetailParts.Width(words) <= room ? new[] { words } : new[] { words.Substring(0, at), words.Substring(at + 1) };
        }

        private static string Words(SpiralExtraTurns top, SpiralExtraTurns toe)
        {
            SpiralExtraTurns turns = top ?? toe;
            if (turns == null) return null;
            string ends = top == null ? "TOE" : toe == null ? "TOP" : "TOP AND TOE";
            return At(turns.Turns, ends);
        }

        private static string Count(double turns) => "+" + turns.ToString("0.##", CultureInfo.InvariantCulture) + " TURNS";

        private static string At(double turns, string where) => Count(turns) + " AT " + where;

        private static (CageZone Zone, SpiralStretch Part) Stretch(PileTypeSchedule type, BarPlacement bar)
        {
            CageZone zone = type.Zones.First(z => z.Table == PileTables.Spiral && z.Placements != null && z.Placements.Contains(bar));
            // The schedule creates both records from the same bounds. The splice length never moves an end.
            return (zone, zone.SpiralStretches.Single(s => s.From == bar.From && s.To == bar.To));
        }

        private static int Halves(SpiralExtraTurns turns) => turns == null ? 0 : (int)Math.Round(2 * turns.Turns);
    }
}
