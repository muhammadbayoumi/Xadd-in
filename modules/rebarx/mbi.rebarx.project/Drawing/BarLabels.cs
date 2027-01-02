using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>
    /// The words a bar of sheet 2 is labelled with, in the owner's one label form (#1230 -7905884133, round 2, note 4):
    /// «(04) 10 H25 · L = 12000» (H since #1386). A bar's mark's number comes first, in brackets (the owner on case 01's print,
    /// #1734), then its count and bar, then its length. A callout may leave an end off, never change the order (s2:384-387, label()). "s2" is
    /// docs/rebarx/pages/2026-12-21-sheet-2-content/build.py (rev 7).
    /// </summary>
    internal static class BarLabels
    {
        /// <summary>What precedes the length after the bar: a space, a middle dot, a space.</summary>
        private const string Dot = " \u00B7 ";

        /// <summary>
        /// A mark's number: the part after its last dash, as the sheet writes a mark on its own (s2:271, num()). "P1-04"
        /// gives "04"; a mark with no dash is returned whole.
        /// </summary>
        /// <param name="mark">The bar's mark, such as "P1-04".</param>
        /// <exception cref="ArgumentNullException"><paramref name="mark"/> is null.</exception>
        internal static string Number(string mark)
        {
            if (mark == null) throw new ArgumentNullException(nameof(mark));
            return mark.Substring(mark.LastIndexOf('-') + 1);
        }

        /// <summary>
        /// Marks' numbers in a title: "05, 06", and three or more that follow one another as "03–06", so a pile of several
        /// cages, with two spiral marks in each, keeps its title inside the details' box (#1222).
        /// </summary>
        internal static string Numbers(IEnumerable<string> marks)
        {
            string[] numbers = marks.Select(Number).ToArray();
            var parts = new List<string>();
            for (int first = 0, next; first < numbers.Length; first = next)
            {
                next = first + 1;
                while (next < numbers.Length && Follows(numbers[next - 1], numbers[next])) next++;
                if (next - first > 2) parts.Add(numbers[first] + "\u2013" + numbers[next - 1]);
                else parts.AddRange(numbers.Skip(first).Take(next - first));
            }
            return string.Join(", ", parts);
        }

        private static bool Follows(string number, string next)
            => int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int a)
               && int.TryParse(next, NumberStyles.None, CultureInfo.InvariantCulture, out int b) && b == a + 1;

        /// <summary>
        /// A bar's label in the one form: the mark's number in brackets, one space, then <paramref name="countAndBar"/> where it is given (such as
        /// "10 H25" or "1 H12 @2000"), then a middle dot before "L = " and the length where it is given, without grouping. A null or
        /// empty part is left out and the others keep their order. Every number is written in the invariant culture.
        /// </summary>
        /// <param name="mark">The bar's mark, such as "P1-04".</param>
        /// <param name="countAndBar">The count the label gives and the bar's size, such as "10 H25"; null or empty to leave it out.</param>
        /// <param name="length">The bar's cut length, mm; null to leave it out.</param>
        /// <exception cref="ArgumentNullException"><paramref name="mark"/> is null.</exception>
        internal static string Of(string mark, string countAndBar, int? length)
        {
            if (mark == null) throw new ArgumentNullException(nameof(mark));
            return Of(new[] { mark }, countAndBar, length);
        }

        /// <summary>
        /// The label in the one form of bars that one callout names together: their marks' numbers in the order given,
        /// a comma and a space between them, as rev 7 names a spiral zone's two bars («05, 06 T12 @100», s2:597), in one
        /// pair of brackets (#1734: «(05, 06) H12 @100»), then the parts as <see cref="Of(string, string, int?)"/> writes them.
        /// </summary>
        /// <param name="marks">The bars' marks, one or more, such as "P1-05" and "P1-06".</param>
        /// <param name="countAndBar">The count the label gives and the bars' size, such as "H12 @100"; null or empty to leave it out.</param>
        /// <param name="length">The bars' cut length, mm; null to leave it out.</param>
        /// <exception cref="ArgumentNullException"><paramref name="marks"/> or one of its marks is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="marks"/> is empty.</exception>
        internal static string Of(IReadOnlyList<string> marks, string countAndBar, int? length)
        {
            if (marks == null) throw new ArgumentNullException(nameof(marks));
            if (marks.Count == 0) throw new ArgumentException("A label names one mark or more.", nameof(marks));
            var numbers = new List<string>();
            foreach (string mark in marks) numbers.Add(Number(mark ?? throw new ArgumentNullException(nameof(marks), "A label's mark is null.")));
            string label = "(" + string.Join(", ", numbers) + ")";
            bool hasBar = !string.IsNullOrEmpty(countAndBar);
            if (hasBar) label += " " + countAndBar;
            if (length.HasValue) label += (hasBar ? Dot : " ") + "L = " + length.Value.ToString("0", CultureInfo.InvariantCulture);
            return label;
        }

        /// <summary>
        /// The label in the one form from its parts, so that every callout and column joins them alike (#1546's code quality
        /// pass, #1560): the marks' numbers, then the count and a space where a count is given, the bar, « @» and the spacing
        /// where one is given, and the length, as <see cref="Of(IReadOnlyList{string}, string, int?)"/> writes them: «(01)
        /// 20 H25», «(05, 06) H12 @100», «(09) 6 H16 @3000».
        /// </summary>
        /// <param name="marks">The bars' marks, one or more.</param>
        /// <param name="count">The count the label gives: a main bar's bar lines, or the rings of a ring zone; null to leave
        /// it out, as a spiral's label does.</param>
        /// <param name="bar">The bars' diameter, mm.</param>
        /// <param name="reference">The shape code whose steel letter the bar takes.</param>
        /// <param name="spacing">The bars' spacing or pitch, mm; null to leave it out.</param>
        /// <param name="length">The bars' cut length, mm; null to leave it out.</param>
        /// <exception cref="ArgumentNullException"><paramref name="marks"/> or one of its marks is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="marks"/> is empty.</exception>
        internal static string Of(IReadOnlyList<string> marks, int? count, double bar, BarShapeReference reference, double? spacing, int? length)
        {
            string countAndBar = (count.HasValue ? count.Value.ToString(CultureInfo.InvariantCulture) + " " : "") + Bar(bar, reference)
                                 + (spacing.HasValue ? " @" + spacing.Value.ToString(CultureInfo.InvariantCulture) : "");
            return Of(marks, countAndBar, length);
        }

        /// <summary>
        /// A longitudinal zone's bars: their count, the steel letter and the size, «26 H32», or, where the zone bundles them,
        /// its bundles by the bars of each, «13×2H32», as the owner's decision writes it (#1494 -7955087371, #1501).
        /// </summary>
        /// <param name="zone">The zone, which the core accepted.</param>
        /// <param name="reference">The project's bar-shapes reference, which gives the letter.</param>
        internal static string Zone(LongitudinalZoneRow zone, BarShapeReference reference)
        {
            bool bundled = zone.BarsPerBundle > 1;      // NaN, a blank, is single bars
            return (bundled ? Plain(zone.Count / zone.BarsPerBundle) + "\u00D7" + Plain(zone.BarsPerBundle) : Plain(zone.Count) + " ")
                   + BarShapes.SteelLetter(reference) + Plain(zone.Bar);
        }

        internal static string RingSpacing(PileTypeSchedule type, string mark, int cage, RingZoneRow zone = null)
        {
            var runs = type.RingZones.Where(z => zone == null || z.Row == zone.Row)
                .SelectMany(z => DetailParts.CageRuns(type, z))
                .Where(r => r.Mark == mark && r.First != null && DetailItem.CageAt(type, r.Rings[0].At) == cage)
                .OrderBy(r => r.Rings[0].At).Select(r => "@" + r.First).Distinct().ToArray();
            return runs.Length == 0 ? "" : " " + string.Join(", ", runs);
        }

        internal static (string Name, string Figures) Section(PileTypeSchedule type, ScheduleBar bar, int? count, SectionCut cut, string action)
        {
            string size = Bar(bar.Bar, type.ShapeReference);
            if (bar.Role == BarRole.Ring)
                return ("RING", size + RingSpacing(type, bar.Mark, DetailItem.CageAt(type, cut.At), cut.Ring));
            if (bar.Role == BarRole.Spiral)
                return ("SPIRAL", size + " @" + Plain(bar.B.Value));
            return ("MAIN BARS", count.Value.ToString(CultureInfo.InvariantCulture) + " " + size + (action == "" ? "" : " " + action));
        }

        // A wrapped callout breaks at the space following the complete mark list.
        internal static int AfterMark(string words)
        {
            int end = words.IndexOf(") ", StringComparison.Ordinal);
            return end < 0 ? -1 : end + 1;
        }

        private static string Plain(double value) => value.ToString(CultureInfo.InvariantCulture);

        // Measure within the zone. The offset to the first ring is not a spacing.
        // The elevation always names a shorter last gap; the end details do where a row is left for it (#2244).
        internal static (string First, string Last) RingGaps(IReadOnlyList<double> at, double typed)
        {
            if (at.Count < 2) return (Plain(typed), null);
            var depths = at.OrderBy(d => d).ToArray();
            // Subtract decimal millimetres so a half-millimetre tie survives the
            // binary representation of depths such as 3000.9 and 5001.4.
            decimal Gap(int i) => (decimal)depths[i] - (decimal)depths[i - 1];
            decimal first = Gap(1), last = Gap(depths.Length - 1);
            // A fractional input can leave a positive remainder that would print as LAST 0.
            string Millimetres(decimal gap) => gap < 0.5m ? gap.ToString("0.######", CultureInfo.InvariantCulture)
                                                        : Math.Round(gap, MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture);
            return (Millimetres(first), first - last > 0.5m ? Millimetres(last) : null);
        }

        /// <summary>A length in whole millimetres, a half going up, as the notes (<see cref="SheetNotes"/>) and the bar schedule round it (#1659).</summary>
        internal static double Whole(double mm) => Math.Round(mm, MidpointRounding.AwayFromZero);

        /// <summary>
        /// A lap's words: "LAP", the two bars' overlap rounded to a whole millimetre, "mm", and in brackets how many bar
        /// diameters that is, with "d": «LAP 1500 mm (60d)». The main bars beside the pile write a lap so (s2:672-678), and
        /// the elevation's lap callout writes it «as on the bars beside the pile» (s2:603-605); this is the one place both
        /// read it from.
        /// </summary>
        /// <param name="overlap">How far the two bars overlap, mm.</param>
        /// <param name="bar">
        /// The diameter the lap is sized by, mm (<see cref="CageLineLap.Bar"/>), or NaN for an overlap no lap rule sizes, which has
        /// its length alone: «LAP 1000 mm» (#1583).
        /// </param>
        internal static string Lap(double overlap, double bar)
        {
            double lap = Whole(overlap);
            // A lap typed in diameters keeps them as typed, though half a millimetre goes up: 50.5 H25s are 1263 mm, not 50.52.
            double typed = Math.Round(overlap / bar, 2);
            return double.IsNaN(bar) ? "LAP " + lap.ToString("0", CultureInfo.InvariantCulture) + " mm" : LapWords(lap, Math.Abs(typed * bar - overlap) < 1e-6 ? typed : lap / bar);
        }

        /// <summary>
        /// A ring's lap in its detail (s2:755-766): "LAP", the ring's B, the lap it is bent with, rounded to a whole millimetre
        /// as a lap's overlap is, "mm", and in brackets the lap Settings asks for, in bar diameters, which B meets: «LAP 770 mm
        /// (48Ø)» (the owner's answer on #1556, 2026-12-23; written with d since #1560). Rounded as the code says, B goes
        /// up to 5 mm, so B over the bar is no longer the lap asked for: 770 mm is 48.125 H16s.
        /// </summary>
        /// <param name="b">The ring's B, mm.</param>
        /// <param name="lapInBars">The rings' lap as Settings asks for it, in bar diameters (PileTypeSchedule.RingLapInBars).</param>
        internal static string RingLap(double b, double lapInBars)
        {
            return LapWords(Whole(b), lapInBars);
        }

        /// <summary>
        /// A spiral's splice in its detail (#1777), in the main bars' words: «LAP 600 mm (50d)». A lap at the least one,
        /// <see cref="PilePreferences.MinimumLap"/>, goes without its diameters: the laps note gives the rule's own, «48d, MIN. 300 mm»,
        /// and a second count beside it would read as another lap.
        /// </summary>
        internal static string SpiralLap(double lap, double inBars)
            => lap > PilePreferences.MinimumLap ? LapWords(Whole(lap), Math.Round(inBars, 2)) : "LAP " + Whole(lap).ToString("0", CultureInfo.InvariantCulture) + " mm";

        // A lap's words, from its length in whole millimetres and its count in bar diameters: «LAP 1500 mm (60d)».
        private static string LapWords(double length, double diameters)
        {
            return "LAP " + length.ToString("0", CultureInfo.InvariantCulture) + " mm ("
                   + diameters.ToString("g", CultureInfo.InvariantCulture) + "d)";
        }

        /// <summary>
        /// A bar's size as the sheet writes it: the reference's steel letter (<see cref="BarShapes.SteelLetter"/>, H in BS
        /// 8666:2005) and the size, H25 or H12, in the invariant culture. The owner chose H everywhere (#1386), in place of
        /// the s2 page's T.
        /// </summary>
        /// <param name="bar">The bar's diameter, mm.</param>
        /// <param name="reference">The project's bar-shapes reference, which gives the letter.</param>
        internal static string Bar(double bar, BarShapeReference reference)
        {
            return BarShapes.TypeAndSize(bar, reference);
        }
    }
}
