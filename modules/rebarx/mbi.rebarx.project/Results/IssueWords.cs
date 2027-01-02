using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;

namespace mbi.rebarx.ui.results
{
    /// <summary>
    /// The core issues that have words: the cutting notices K-04, K-05 and K-06, in the words #1447's proposal gave them
    /// (the owner's «Build as proposed (Rec.)», issuecomment-7950120655), taken out of the paused messages plan (#296) as
    /// #706 took its parts. Each has a title and a line under it. Lengths read in mm with a thousands separator, and a bar
    /// with its bar-shapes reference's letter, H25 under BS 8666 (#1386). K-04's line goes on with its suggestion, where the
    /// core gives one (<see cref="Suggestion"/>). K-07 to K-09, on the project's steel and concrete grades, have words too
    /// (#1527, #1800), and so has K-10, on a bundle of three's lap (#1580). Z-01, the zones that do not cover their cage, has
    /// the owner's sentence (#1769 -7989192499), the one concept v26 shows. So have the rules that warn and let the drawing go
    /// on, or stop it where bars run into each other (#1839; <see cref="FindingWords"/>), and those on piles,
    /// caps and bundles (#1851; <see cref="PileWords"/>). An issue whose words fail keeps its rule id
    /// and data (<see cref="BbsSummary.Item"/>).
    /// </summary>
    internal static class IssueWords
    {
        /// <summary>
        /// The issue's title and line, when its rule has words. An issue whose data lacks a value the words need, or holds a
        /// number that does not read, has none, and keeps its rule id and data. Z-01's words need the project the issue is of.
        /// <paramref name="drawn"/> tells whether a pile type is drawn (<see cref="PileScenes.DrawnOf"/>); null for a project whose types all are.
        /// <paramref name="scheduled"/> gives the type as it was calculated (<see cref="BbsSchedule.TypeOf"/>); null likewise.
        /// </summary>
        internal static bool TryWord(Issue issue, BarShapeReference reference, out string title, out string detail,
                                     PileProject project = null, Func<string, bool> drawn = null, Func<string, PileTypeSchedule> scheduled = null)
        {
            title = null;
            detail = null;
            if (issue == null) return false;
            var data = new Reader(issue);
            bool autoProjection = project != null && double.IsNaN(project.Preferences.Projection);
            switch (issue.RuleId)
            {
                case PileRules.LastBarHalfLap:
                    title = "Bar " + data.Text(CuttingKeys.Mark) + " adds only " + data.Mm(CuttingKeys.Excess) + " mm: "
                            + data.Mm(CuttingKeys.Lap) + " of its " + data.Mm(CuttingKeys.Length) + " mm is lap.";
                    detail = Run(data, reference) + Suggestion(data, reference);
                    break;
                case PileRules.LapOnLap:
                    string mark = data.Text(CuttingKeys.Mark), above = data.Text(CuttingKeys.Lapped), beside = data.Text(CuttingKeys.Beside);
                    bool same = above == beside, shared = mark == above || mark == beside;
                    title = (shared ? "One " + mark + " bar" : "Bar " + mark) + " laps "
                          + (same ? "two " + (shared ? "other " : "") + above + " bars" : above + " and " + beside)
                          + " at once, from " + data.Mm(CuttingKeys.From) + " to " + data.Mm(CuttingKeys.To) + " mm.";
                    detail = same ? "Its lap with one overlaps its lap with the other."
                                  : "Its lap with " + above + " overlaps its lap with " + beside + ".";
                    break;
                case PileRules.RunOverStock:
                    // A whole last bar shares the mark of the preceding whole bars, including in a staggered run.
                    int laps = data.Count(CuttingKeys.Laps);
                    if (laps < 1)
                    {
                        data.Fail();
                        break;
                    }
                    List<string> where = Enumerable.Range(1, laps).Select(
                        j => "from " + data.Mm(CuttingKeys.LapFrom(j)) + " to " + data.Mm(CuttingKeys.LapTo(j))).ToList();
                    string first = data.Text(CuttingKeys.First), last = data.Text(CuttingKeys.Last);
                    if (!data.Has(CuttingKeys.Full) && first == last)
                        title = "Bars " + first + " lap each other " + And(where) + " mm.";
                    else if (laps == 1) title = "Bars " + first + " and " + last + " lap " + where[0] + " mm.";
                    else if (data.Has(CuttingKeys.Full))
                    {
                        string full = data.Text(CuttingKeys.Full);
                        title = "Bars " + first + " and " + full + " lap " + where[0] + " mm, ";
                        if (full == last) title += "and bars " + full + " lap each other " + And(where.Skip(1).ToList()) + " mm.";
                        else title += (laps == 2 ? "" : "bars " + full + " lap each other " + And(where.Skip(1).Take(laps - 2).ToList()) + " mm, ")
                                    + "and bars " + full + " and " + last + " " + where[laps - 1] + " mm.";
                    }
                    else title = "Bars " + first + " lap each other " + And(where.Take(laps - 1).ToList()) + " mm, and bars "
                                 + first + " and " + last + " " + where[laps - 1] + " mm.";
                    detail = Run(data, reference);
                    break;
                case PileRules.ZonesDoNotCover:
                    if (Past(issue, project, out double total, out double whole))
                    {
                        title = FindingWords.PastTitle(data.Text("type"), new[] { data.Text("role") }, total, whole);
                        detail = FindingWords.ZoneDifference(data, total, whole, data.Text("role"));
                        break;
                    }
                    title = Covered(data, project);
                    if (title == null) goto default;
                    detail = FindingWords.ZoneDifference(data, data.Number("from"), data.Number("to"), data.Text("role"));
                    break;
                case PileRules.AutomaticProjection:
                    title = data.Text("type") + " uses " + data.Mm("length") + " mm above cut-off for " + data.Mm("bar") + " mm bars.";
                    detail = (data.Has("available") ? "The thinnest cap has only " + data.Mm("available")
                              + " mm above cut-off. Check the bar end and top cover. " : "")
                             + "Blank Bar projection uses ACI 318-25 tension Ld with fy " + data.Strength(GradeKeys.Steel)
                             + " MPa and f'c " + data.Strength(GradeKeys.Concrete)
                             + " MPa. Check the cap concrete, cover and spacing. This assumes straight uncoated vertical bars in normal-weight concrete and the pile head layout.";
                    break;
                case PileRules.SteelGradeUnknown:
                    title = "RebarX has no laps for steel grade " + data.Text(GradeKeys.Grade) + ".";
                    detail = "The blank laps are those of fy " + data.Strength(GradeKeys.Steel) + ". Type the laps, or a grade such as "
                             + PilePreferences.DefaultSteelGrade + ".";
                    if (autoProjection)
                    {
                        title = "RebarX cannot read steel grade " + data.Text(GradeKeys.Grade) + ".";
                        detail = "Automatic development length and any blank laps use fy " + data.Strength(GradeKeys.Steel)
                                 + " MPa. Check Steel grade in Settings.";
                    }
                    break;
                case PileRules.ConcreteGradeUnusable:
                    if (data.Text(GradeKeys.Problem) == GradeKeys.Unread)
                    {
                        title = "RebarX cannot read concrete grade " + data.Text(GradeKeys.Grade) + ".";
                        detail = "The blank laps are those of f'c " + data.Strength(GradeKeys.Concrete)
                                 + " MPa. Type the laps, or a grade such as C30/37.";
                        if (autoProjection) detail = "Automatic development length and any blank laps use f'c "
                                                     + data.Strength(GradeKeys.Concrete) + " MPa. Check Concrete grade in Settings.";
                        break;
                    }
                    title = "Concrete grade " + data.Text(GradeKeys.Grade) + " is f'c " + data.Strength(GradeKeys.Concrete) + " MPa, under ACI 318-25's least, "
                            + data.Strength(GradeKeys.Least) + ".";
                    detail = (autoProjection ? "Automatic development length and any blank laps use this strength." : "The blank laps are worked out for it.") + (data.Text(GradeKeys.Cube) == "true"
                             ? " One number is read as a cube's strength; type a pair, such as C20/25, to give the cylinder's." : "");
                    break;
                case PileRules.ConcreteGradeAsCube:
                    title = "Concrete grade " + data.Text(GradeKeys.Grade) + " is read as a cube's strength.";
                    detail = (autoProjection ? "Automatic development length and any blank laps use f'c " : "The blank laps are those of f'c ") + data.Strength(GradeKeys.Concrete)
                             + " MPa. Type a pair, such as C30/37, to give the cylinder's.";
                    break;
                case PileRules.BundleLapShort:
                {
                    double bar = data.Number(BundleLapKeys.Bar);
                    // Up to two places, never down: the number is one to type.
                    string asked = (Math.Ceiling(data.Number(BundleLapKeys.Asked) / bar * 100 - 1e-6) / 100).ToString("0.##", CultureInfo.InvariantCulture);
                    title = "The lap in " + data.Text(BundleLapKeys.Type) + "'s bundles of three is shorter than ACI 318-25 asks.";
                    detail = BarShapes.TypeAndSize(bar, reference) + " laps " + data.Mm(BundleLapKeys.Lap) + " mm; ACI asks for "
                             + data.Mm(BundleLapKeys.Asked) + " mm" + (data.Text(BundleLapKeys.Fits) == "true"
                                 ? ". Type " + asked + " bar diameters as the Longitudinal lap, or leave it blank."
                                 : ", too long to stagger in " + data.Mm(BundleLapKeys.Stock) + " mm stock bars. Use longer stock, smaller bars or pairs.");
                    break;
                }
                default:
                    drawn = drawn ?? (type => true);
                    if (!FindingWords.TryWord(issue, data, reference, scheduled ?? (type => null), out title, out detail)
                        && !PileWords.TryWord(issue, data, project, drawn, out title, out detail)) return false;
                    break;
            }
            if (data.Failed)
            {
                title = null;
                detail = null;
                return false;
            }
            return true;
        }

        /// <summary>
        /// Z-01's sentence: how far down the type's zones of the issue's kind reach, of its cage, in metres to the millimetre
        /// (#1769 -7989192499). Zones run from the top with no gap (each starts where the last ends), so their reach is what
        /// they cover. It is null for what the sentence would tell wrongly: a gap or an overlap between two zones, a type the
        /// project does not hold once. Use millimetres if the lengths round to the same value in metres.
        /// </summary>
        private static string Covered(Reader data, PileProject project)
        {
            string role = data.Text("role");
            if (data.Text("problem") != "uncovered" || !Reach(data.Text("type"), role, project, out double reach, out double cage)) return null;
            string covered = Metres(reach), whole = Metres(cage);
            if (reach >= cage || !data.Same("to", cage)) return null;
            if (covered == whole) return FindingWords.PastTitle(data.Text("type"), new[] { role }, reach, cage);
            return (role == "longitudinal" ? "Longitudinal" : role == "spiral" ? "Spiral" : "Ring") + " zones cover " + covered + " m of the " + whole + " m cage.";
        }

        /// <summary>
        /// Whether a Z-01 says that a type's zones of one kind add up to more than its cage, and the two lengths, mm (#1839). It
        /// is false where they read the same to the millimetre, and for a type the project does not hold once.
        /// </summary>
        internal static bool Past(Issue issue, PileProject project, out double total, out double cage)
        {
            total = cage = 0;
            return issue.RuleId == PileRules.ZonesDoNotCover
                   && issue.Data.TryGetValue("problem", out string problem) && problem == "beyond"
                   && issue.Data.TryGetValue("type", out string type) && issue.Data.TryGetValue("role", out string role)
                   && Reach(type, role, project, out total, out cage) && total > cage && Metres(total) != Metres(cage);
        }

        // How far down a type's zones of one kind reach, and its cage length, mm.
        private static bool Reach(string type, string role, PileProject project, out double reach, out double cage)
        {
            reach = cage = 0;
            string mark = PileMarks.Normalize(type);
            IEnumerable<PileZoneRow> zones = project == null ? null : role == "longitudinal" ? project.Longitudinal
                : role == "spiral" ? project.Spiral : role == "ring" ? (IEnumerable<PileZoneRow>)project.Rings : null;
            List<PileTypeRow> types = project?.Types.Where(t => PileMarks.Comparer.Equals(PileMarks.Normalize(t.Mark), mark)).ToList();
            List<double> reaches = zones?.Where(z => PileMarks.Comparer.Equals(PileMarks.Normalize(z.Type), mark)).Select(z => z.To).ToList();
            if (reaches == null || types.Count != 1 || reaches.Count == 0) return false;
            cage = types[0].CageLength;
            reach = reaches.Max();
            return true;
        }

        /// <summary>A length in mm as metres, to the millimetre: 21.7.</summary>
        private static string Metres(double mm)
        {
            return (mm / 1000).ToString("0.###", CultureInfo.InvariantCulture);
        }

        /// <summary>The run and the stock it is cut from, K-04's and K-06's line.</summary>
        private static string Run(Reader data, BarShapeReference reference)
        {
            return "The " + data.Bar(CuttingKeys.Bar, reference) + " bars run " + data.Mm(CuttingKeys.Run) + " mm with "
                   + data.Mm(CuttingKeys.Stock) + " mm stock bars.";
        }

        /// <summary>
        /// K-04's suggestion, where the core gives one (#1447): how far to raise the run's lap with the bars below the size
        /// change, and where it then runs, the zones' Lengths left as typed (the owner, -7965792946, as a suggestion,
        /// -7965930660), with the change in the type's kg a pile, and each run the rise cuts from more stock bars (question 3,
        /// -7958877657). The owner confirmed the words for #1447's two runs (-7965998991), then those for a run cut as more
        /// than one bar, "To cut them as two bars", and for a run two stock bars or more held, "cut from three stock bars
        /// instead of two" (#1595's review, -7979059092); the words for one line, and for lines that change size or reach the
        /// bottom, are the session's own. None without the core's. In a
        /// pile made in more than one cage it gives the resulting lengths whether or not the joint moves (#1222).
        /// </summary>
        private static string Suggestion(Reader data, BarShapeReference reference)
        {
            if (!data.Has(CuttingKeys.Rise)) return "";
            int bars = data.Count(CuttingKeys.RaisedBars);
            if (bars < 1) data.Fail();
            var words = new StringBuilder(" To cut them as " + (bars == 1 ? "one bar" : Spelled(bars) + " bars")
                                          + ", raise their lap with the " + data.Bar(CuttingKeys.NextBar, reference)
                                          + " bars by " + data.Mm(CuttingKeys.Rise) + " mm"
                                          + (data.Has(CuttingKeys.Raised) ? " instead of " + data.Typed(CuttingKeys.Raised) + " mm" : "") + ", so that it runs from "
                                          + data.Mm(CuttingKeys.RaisedFrom) + " to " + data.Mm(CuttingKeys.RaisedTo) + " mm ("
                                          + data.Kg(CuttingKeys.Kg) + " kg a pile).");
            int longer = data.Count(CuttingKeys.Longer);
            for (int j = 1; j <= longer && !data.Failed; j++)
            {
                int lines = data.Count(CuttingKeys.LongerLines(j)), held = data.Count(CuttingKeys.LongerHeld(j));
                string end = data.Text(CuttingKeys.LongerEnd(j));
                string at = " at zone " + Whole(data.Count(CuttingKeys.LongerZone(j))) + "'s end";
                bool one = lines == 1;
                string how;
                if (end == CuttingKeys.Stops) how = (one ? "stops" : "stop") + at;
                else if (end == CuttingKeys.ChangesSize) how = (one ? "changes size" : "change size") + at;
                else if (end == CuttingKeys.ReachesBottom) how = one ? "reaches the bottom of the cage" : "reach the bottom of the cage";
                else
                {
                    data.Fail();
                    break;
                }
                int cut = data.Count(CuttingKeys.LongerBars(j));
                if (held < 1 || cut <= held)
                {
                    data.Fail();
                    break;
                }
                // A run one stock bar held is now longer than one. A run that more held can need one more without being longer
                // than they cover, where the rise moves a bundle's staggered first bar, so it is told by the stock bars it
                // takes (#1595's review; the owner's words, -7979059092).
                words.Append(" Then the " + data.Bar(CuttingKeys.LongerBar(j), reference)
                             + (one ? " bar on the one line that " + how + " runs "
                                    : " bars on the " + Whole(lines) + " lines that " + how + " run ")
                             + data.Mm(CuttingKeys.LongerRun(j)) + " mm, "
                             + (held == 1 ? "longer than one stock bar"
                                          : "cut from " + Spelled(cut) + " stock bars instead of " + Spelled(held)) + ".");
            }
            if (data.Has(CuttingKeys.Cages))
                words.Append(" With this change the cages are "
                             + And(Enumerable.Range(1, data.Count(CuttingKeys.Cages)).Select(j => data.Mm(CuttingKeys.Cage(j))).ToList()) + " mm long.");
            // Where to type the number (#1628), the owner's «أ نضيفها» on #1628.
            words.Append(" Enter " + data.Mm(CuttingKeys.Rise) + " in " + RebarXTables.HeaderOf(PileTables.Longitudinal, PileTables.RaiseLapBy)
                         + ", in " + RebarXTables.Words(PileTables.Longitudinal) + ".");
            return words.ToString();
        }

        private static string Whole(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>A count of bars, one to nine in words, as the sentence reads them, and more in figures.</summary>
        private static string Spelled(int value)
        {
            string[] words = { "one", "two", "three", "four", "five", "six", "seven", "eight", "nine" };
            return value >= 1 && value <= 9 ? words[value - 1] : Whole(value);
        }

        /// <summary>Parts joined as a sentence lists them: "a", "a and b", "a, b and c".</summary>
        internal static string And(IList<string> parts)
        {
            if (parts.Count < 2) return string.Concat(parts);
            return string.Join(", ", parts.Take(parts.Count - 1)) + " and " + parts[parts.Count - 1];
        }

        /// <summary>An issue's data, read for words: a value it lacks, or a number that does not read, fails the words.</summary>
        internal sealed class Reader
        {
            private readonly Issue _issue;

            internal Reader(Issue issue)
            {
                _issue = issue;
            }

            internal bool Failed { get; private set; }

            internal void Fail()
            {
                Failed = true;
            }

            /// <summary>Whether the issue holds the value; a value an issue may lack, as K-04's suggestion, is asked first.</summary>
            internal bool Has(string key)
            {
                return _issue.Data.ContainsKey(key);
            }

            internal string Text(string key)
            {
                string value;
                if (_issue.Data.TryGetValue(key, out value)) return value;
                Failed = true;
                return "";
            }

            /// <summary>A length in mm, with a thousands separator: 12,500; a tenth where there is one.</summary>
            internal string Mm(string key)
            {
                double value = Number(key);
                return Failed ? "" : Millimetres(value);
            }

            internal static string Millimetres(double value) => value.ToString("#,0.#", CultureInfo.InvariantCulture);

            internal double ParseNumber(string text)
            {
                double value;
                if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                    && !double.IsNaN(value) && !double.IsInfinity(value)) return value;
                Failed = true;
                return 0;
            }

            /// <summary>A length as typed, to six decimals: one of 145.04 never reads as the 145 made in its place.</summary>
            internal string Typed(string key)
            {
                double value = Number(key);
                return Failed ? "" : Typed(value);
            }

            internal static string Typed(double value) => value.ToString("#,0.######", CultureInfo.InvariantCulture);

            /// <summary>A strength, MPa, to two places: a cube of 21.2 is f'c 16.96, not 17.</summary>
            internal string Strength(string key)
            {
                double value = Number(key);
                return Failed ? "" : value.ToString("0.##", CultureInfo.InvariantCulture);
            }

            /// <summary>
            /// A change in kg to a tenth, with its sign: a minus sign (U+2212) where it is negative, as ElevationScene writes
            /// a level, and a plus where it is positive. One that rounds to nought is 0.0.
            /// </summary>
            internal string Kg(string key)
            {
                double value = Number(key);
                if (Failed) return "";
                string text = Math.Round(value, 1, MidpointRounding.AwayFromZero).ToString("#,0.0", CultureInfo.InvariantCulture);
                if (text == "0.0" || text == "-0.0") return "0.0";
                return text[0] == '-' ? "−" + text.Substring(1) : "+" + text;
            }

            internal string Bar(string key, BarShapeReference reference)
            {
                double value = Number(key);
                return Failed ? "" : BarLabels.Bar(value, reference);
            }

            internal int Count(string key)
            {
                double value = Number(key);
                if (Failed || value != Math.Floor(value) || value > int.MaxValue) Failed = true;
                return Failed ? 0 : (int)value;
            }

            /// <summary>A number that may be blank (NaN) or without end, as a value typed wrong can be.</summary>
            internal double Any(string key)
            {
                double value;
                if (double.TryParse(Text(key), NumberStyles.Float, CultureInfo.InvariantCulture, out value)) return value;
                Failed = true;
                return 0;
            }

            /// <summary>Whether the value is this number, as the core wrote it.</summary>
            internal bool Same(string key, double value)
            {
                return Number(key) == value;
            }

            internal double Number(string key) => ParseNumber(Text(key));
        }
    }
}
