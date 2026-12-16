using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.results
{
    /// <summary>
    /// The summary lines of the BBS sheet (plan #310, part R3, task 4), as the page the owner answered draws them
    /// (#310 issuecomment-7651189388): the counts, whether every type is complete, each type left out with its rule ids, then
    /// every finding by cell. Until the messages plan (#296) words each finding, a core issue is written as its rule id and its
    /// data, and a platform finding as the platform's own message, so none is left out.
    /// </summary>
    public static class BbsSummary
    {
        /// <summary>The line that follows the counts while no Error stands.</summary>
        public const string Complete = "Every pile type is complete.";

        /// <summary>The last line while a ring is written, whose shape code waits for #231 (plan decision 5).</summary>
        public const string RingsPending = "The shape code of rings is pending.";

        /// <summary>
        /// The summary of the BBS and the input its schedule was built from. The issues are the schedule's own
        /// (<see cref="BbsSchedule.Schedule"/>). The counts cover the core's issues and the platform's findings in every table
        /// the input read: a missing optional column is a Warning, and every other platform finding an Error.
        /// </summary>
        public static IReadOnlyList<string> Lines(BbsSchedule bbs, PileInput input)
        {
            if (bbs == null) throw new ArgumentNullException(nameof(bbs));
            if (input == null) throw new ArgumentNullException(nameof(input));
            IReadOnlyList<Issue> issues = bbs.Schedule.Issues;

            // One pass over the issues and one over the platform's findings.
            int errors = issues.Count(i => i.Severity == IssueSeverity.Error);
            int warnings = issues.Count(i => i.Severity == IssueSeverity.Warning);
            int info = issues.Count(i => i.Severity == IssueSeverity.Info);
            foreach (TableProblem problem in input.Tables.Values.SelectMany(t => t.Problems))
            {
                if (problem.Kind == TableProblemKind.MissingOptionalHeader) warnings++;
                else errors++;
            }

            var lines = new List<string>
            {
                string.Format(CultureInfo.InvariantCulture, "Errors {0} · Warnings {1} · Info {2}", errors, warnings, info),
            };
            if (errors == 0) lines.Add(Complete);
            foreach (BbsLeftOut left in bbs.LeftOut)
                lines.Add(left.Mark + " is not written: " + string.Join(", ", left.RuleIds) + ".");
            foreach (CellFindings group in BbsFindings.Group(input, issues))
                lines.Add(Where(group.Cell) + ": " + string.Join("; ", group.Problems.Select(p => p.Message.TrimEnd('.')).Concat(group.Issues.Select(Item))));
            if (bbs.Written.Any(t => t.Bars.Any(b => b.Role == BarRole.Ring))) lines.Add(RingsPending);
            return lines.AsReadOnly();
        }

        private static string Where(InputCell cell)
        {
            if (cell == null) return "Project";
            if (cell.SheetRow == 0) return cell.Header == null ? cell.ExcelName : cell.ExcelName + ", " + cell.Header;
            string row = cell.ExcelName + " row " + cell.SheetRow.ToString(CultureInfo.InvariantCulture);
            return cell.Header == null ? row : row + ", " + cell.Header;
        }

        private static string Item(Issue issue)
        {
            string item = issue.RuleId + " " + issue.Severity;
            if (issue.Data.Count > 0) item += " (" + string.Join(", ", issue.Data.Select(d => d.Key + " " + d.Value)) + ")";
            int others = issue.Cells.Count - 1;
            if (others > 0) item += " and " + others.ToString(CultureInfo.InvariantCulture) + (others == 1 ? " more cell" : " more cells");
            return item;
        }
    }
}
