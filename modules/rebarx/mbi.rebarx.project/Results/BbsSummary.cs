using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;

namespace mbi.rebarx.ui.results
{
    /// <summary>
    /// The summary lines of the BBS sheet (plan #310, part R3, task 4), as the page the owner answered draws them
    /// (#310 issuecomment-7651189388): the counts, whether every type is complete, each type left out, or written without some of its bars, with its rule ids, then
    /// the bundles of each type that has them, zone by zone from the top (#1501), and every finding by cell. Until the messages plan (#296) words each finding, a core issue is written as its rule id and its
    /// data, save those that have words (<see cref="IssueWords"/>), and a platform finding as the platform's own
    /// message, so none is left out.
    /// </summary>
    public static class BbsSummary
    {
        /// <summary>The line that follows the counts while nothing is left out (<see cref="BbsSchedule.IsPartial"/>).</summary>
        public const string Complete = "Every pile type is complete.";

        /// <summary>
        /// The summary of a BBS built from an input (<see cref="BbsSchedule.Of(PileInput)"/>): the issues are its schedule's,
        /// and the findings its input's, so the two always belong together. The counts cover both, each finding once at its
        /// highest severity (<see cref="BbsFindings.Count"/>, #587); the complete line follows while nothing is left out
        /// (<see cref="BbsSchedule.IsPartial"/>), as the mass tables' totals read. A BBS of a schedule alone is refused.
        /// </summary>
        public static IReadOnlyList<string> Lines(BbsSchedule bbs)
        {
            if (bbs == null) throw new ArgumentNullException(nameof(bbs));
            if (bbs.Input == null) throw new ArgumentException("The summary needs the BBS of an input.", nameof(bbs));
            PileInput input = bbs.Input;
            IReadOnlyList<Issue> issues = input.Warnings.Shown(bbs.Schedule.Issues).ToList();

            FindingCounts counts = BbsFindings.Count(input, issues);
            var lines = new List<string>
            {
                string.Format(CultureInfo.InvariantCulture, "Errors {0} · Warnings {1} · Info {2}", counts.Errors, counts.Warnings, counts.Info),
            };
            int turnedOff = input.Warnings.TurnedOff(bbs.Schedule.Issues);
            if (turnedOff > 0)
                lines.Add(turnedOff == 1 ? "1 warning is turned off in Settings."
                                         : turnedOff.ToString(CultureInfo.InvariantCulture) + " warnings are turned off in Settings.");
            if (!bbs.IsPartial) lines.Add(Complete);
            foreach (BbsLeftOut left in bbs.LeftOut)
                lines.Add(left.Mark + " is not written: " + string.Join(", ", left.RuleIds) + ".");
            foreach (PileTypeSchedule type in bbs.Written.Where(t => t.Blocked.Count > 0 || t.RingZonesLeftOut.Count > 0))
                lines.Add(type.Mark + " is written without its " + IssueWords.And(type.Blocked.Select(FindingWords.Of).Concat(RingZones(type)).ToArray()) + ": "
                          + string.Join(", ", BbsSchedule.NotCalculated(bbs.Schedule, type)) + ".");
            BarShapeReference reference = bbs.Schedule.Preferences.BarShapeReference;
            foreach (PileTypeSchedule type in bbs.Written.Where(t => PileScenes.LongitudinalZones(t).Any(z => z.BarsPerBundle > 1)))
                lines.Add(type.Mark + " has bundled main bars: "
                          + string.Join(", then ", type.LongitudinalZones.Select(z => BarLabels.Zone(z, reference))) + ".");
            // A fault the table's own check and the core both find is told once, in the core's words (#1851).
            Func<string, bool> drawn = PileScenes.DrawnOf(bbs.Schedule);
            Func<string, PileTypeSchedule> scheduled = BbsSchedule.TypeOf(bbs.Schedule);
            ISet<TableProblem> told = KeyFaults.Told(input, issues);
            IReadOnlyDictionary<Issue, TableProblem> cells = CellFaults.Told(input, issues);
            told.UnionWith(cells.Values);
            IReadOnlyDictionary<TableProblem, (string Title, string Detail)> unread = CellFaults.Unread(input, told);
            foreach (CellFindings group in BbsFindings.Group(input, issues))
            {
                List<string> said = group.Problems.Where(p => !told.Contains(p))
                                         .Select(p => unread.TryGetValue(p, out (string Title, string Detail) own) ? (own.Title + " " + own.Detail).TrimEnd('.') : p.Message.TrimEnd('.'))
                                         .Concat(group.Issues.Select(i => Item(i, reference, input.Project, KeyFaults.TitleOfRepeated(i, input), drawn, ProblemOf(i, cells), scheduled))).Distinct().ToList();
                if (said.Count > 0) lines.Add(Where(group.Cell) + ": " + string.Join("; ", said));
            }
            return lines.AsReadOnly();
        }

        // The rings a finding left out while others are written (#2975): "rings", or "rings from 6,000 to 12,000 mm".
        private static IEnumerable<string> RingZones(PileTypeSchedule type)
        {
            if (type.RingZonesLeftOut.Count == 0) yield break;
            yield return type.RingZonesLeftOut.Count == type.RingZones.Count
                ? "rings" : "rings " + BarScheduleForm.Stretches(type.RingZonesLeftOut, "#,0.##") + " mm";
        }

        /// <summary>
        /// A data value as the user typed it: the core writes numbers in G17, so -2.1 reads -2.1000000000000001; such a value
        /// is written again round-trip, and a blank (NaN) as "empty". Any other text stays as it is, so a mark that only looks
        /// like a number, such as "01" or "1E3", is never rewritten: it is rewritten only when it is exactly the G17 of its number.
        /// </summary>
        private static string Value(string value)
        {
            double number;
            if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number)
                || number.ToString("G17", CultureInfo.InvariantCulture) != value) return value;
            return double.IsNaN(number) ? "empty" : number.ToString("R", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// A data value that holds one of the line's separators, a comma, a semicolon, a parenthesis or a quote, is written
        /// in quotes, each quote in it doubled, so "pile A,1" never reads as two values (#587 item 2). Any other stays as it is.
        /// </summary>
        private static string Quoted(string value)
        {
            return value.IndexOfAny(Separators) < 0 ? value : "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        private static readonly char[] Separators = { ',', ';', '(', ')', '"' };

        private static TableProblem ProblemOf(Issue issue, IReadOnlyDictionary<Issue, TableProblem> cells)
            => cells.TryGetValue(issue, out TableProblem problem) ? problem : null;

        private static string Where(InputCell cell)
        {
            // The project's group holds an issue that cites no table; every rule of the core cites one today, so no input
            // reaches this line until a rule does.
            if (cell == null) return "Project";
            if (cell.SheetRow == 0) return cell.Header == null ? cell.ExcelName : cell.ExcelName + ", " + cell.Header;
            string row = cell.ExcelName + " row " + cell.SheetRow.ToString(CultureInfo.InvariantCulture);
            return cell.Header == null ? row : row + ", " + cell.Header;
        }

        /// <summary>
        /// A core issue in words: one that has words (<see cref="IssueWords"/>) as its title and its line,
        /// the bars' letter from <paramref name="reference"/>; any other as its rule id and severity, its data, and how many
        /// more cells it cites. The BBS sheet's lines and the window's findings (<see cref="RebarXFindings"/>) both word an
        /// issue here. Like the platform's messages on a line, it ends without a full stop.
        /// </summary>
        /// <param name="issue">The issue.</param>
        /// <param name="reference">The bar-shapes reference, for the bars' letter.</param>
        /// <param name="project">The project the issue is of, for Z-01's words.</param>
        /// <param name="named">The title that names the issue's rows (<see cref="KeyFaults.TitleOfRepeated"/>); null for the words' own.</param>
        /// <param name="drawn">Whether a pile type is drawn (<see cref="PileScenes.DrawnOf"/>); null for a project whose types all are.</param>
        /// <param name="cell">The table's own problem on the issue's cell, told with it (<see cref="CellFaults"/>); null for none.</param>
        /// <param name="scheduled">A pile type as it was calculated (<see cref="BbsSchedule.TypeOf"/>); null for a project whose types all are.</param>
        internal static string Item(Issue issue, BarShapeReference reference, PileProject project = null, string named = null, Func<string, bool> drawn = null,
                                    TableProblem cell = null, Func<string, PileTypeSchedule> scheduled = null)
        {
            string title, detail, type;
            bool worded = IssueWords.TryWord(issue, reference, out title, out detail, project, drawn, scheduled);
            if (worded && named != null) title = named;
            string titleOfCell, detailOfCell;
            if (worded && cell != null && FindingWords.OfCell(issue, cell, detail, out titleOfCell, out detailOfCell))
            {
                title = titleOfCell;
                detail = detailOfCell;
            }
            if (worded)
                // A type left out is told by its rules' ids ("P1 is not written: Z-01."), so an Error's words name the type and
                // the rule here.
                return (issue.Severity == IssueSeverity.Error ? (issue.Data.TryGetValue("type", out type) ? type + " " : "") + issue.RuleId + ": " : "")
                       + (detail == null ? title : title + " " + detail).TrimEnd('.');
            string item = issue.RuleId + " " + issue.Severity;
            if (issue.Data.Count > 0) item += " (" + string.Join(", ", issue.Data.Select(d => d.Key + " " + Quoted(Value(d.Value)))) + ")";
            int others = issue.Cells.Count - 1;
            if (others > 0) item += " and " + others.ToString(CultureInfo.InvariantCulture) + (others == 1 ? " more cell" : " more cells");
            return item;
        }
    }
}
