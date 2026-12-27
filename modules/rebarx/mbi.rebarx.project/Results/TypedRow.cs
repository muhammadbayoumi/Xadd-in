using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.results
{
    /// <summary>
    /// The new row the user is typing: added in this window, and not left yet. Its blank cells are not wrong, only not typed
    /// yet, so each is information, which marks nothing and is not counted; a wrong value in it is told as in any row. The row
    /// is judged in full once it is left, or a press needs it (#1916).
    /// </summary>
    internal sealed class TypedRow : IEquatable<TypedRow>
    {
        private static readonly IReadOnlyList<Issue> NoIssues = new Issue[0];

        /// <param name="tableId">The table the row is in.</param>
        /// <param name="sheetRow">The row's number on the sheet.</param>
        internal TypedRow(string tableId, int sheetRow)
        {
            TableId = tableId ?? throw new ArgumentNullException(nameof(tableId));
            SheetRow = sheetRow;
        }

        internal string TableId { get; }

        internal int SheetRow { get; }

        public bool Equals(TypedRow other) => other != null && TableId == other.TableId && SheetRow == other.SheetRow;

        public override bool Equals(object obj) => Equals(obj as TypedRow);

        public override int GetHashCode() => TableId.GetHashCode() * 31 + SheetRow;

        /// <summary>
        /// The findings with those on the row's blank cells as information. One that only the table's own check gives is added
        /// so, for it to take that finding's place (<see cref="Validator"/>). A blank name that another row lacks too stays as
        /// it is, as the finding is that row's as well.
        /// </summary>
        /// <param name="findings">The findings, each with its issues.</param>
        /// <param name="snapshot">The tables they are of.</param>
        /// <param name="typed">The row; null for none.</param>
        internal static IReadOnlyList<(Finding Finding, IReadOnlyList<Issue> Issues)> Quiet(
            IReadOnlyList<(Finding Finding, IReadOnlyList<Issue> Issues)> findings, WorkbookSnapshot snapshot, TypedRow typed)
        {
            TableSnapshot table;
            if (typed == null || !snapshot.Tables.TryGetValue(typed.TableId, out table)) return findings;

            // A blank Pile count, which only RebarX tells, is not missed yet (#1915) in the type being typed, nor in any type while
            // the pile being typed is the first, as it is not a list of piles yet.
            bool firstPile = typed.TableId == PileTables.Piles && table.Rows.Count == 1 && table.Rows[0].SheetRow == typed.SheetRow;
            Func<SourceRef, bool> notYet = count => firstPile || typed.TableId == PileTables.Types && count.Row >= 0 && count.Row < table.Rows.Count
                                                                 && table.Rows[count.Row].SheetRow == typed.SheetRow;
            if (!firstPile && typed.TableId != PileTables.Types && !table.Problems.Any(p => p.SheetRow == typed.SheetRow && IsBlank(p))) return findings;

            // The table's problems of other rows, on the same place, keep a finding as it is.
            var others = new HashSet<(string, string, string)>(table.Problems.Where(p => p.SheetRow != typed.SheetRow && IsBlank(p)).Select(PlaceOf));
            List<TableProblem> own = table.Problems.Where(p => p.SheetRow == typed.SheetRow && IsBlank(p) && !others.Contains(PlaceOf(p))).ToList();
            var blanks = new Dictionary<string, Finding>(StringComparer.Ordinal);
            foreach (Finding finding in TableFindings.Of(table, RebarXSections.SectionOf(typed.TableId)))
                if (own.Any(p => p.RuleId == finding.RuleId && p.Key != null && finding.Subjects.Contains(TableEntities.Cell(typed.TableId, p.Key, p.Header))))
                    blanks[finding.Key] = finding;

            var quiet = new List<(Finding, IReadOnlyList<Issue>)>(findings.Count + blanks.Count);
            foreach ((Finding Finding, IReadOnlyList<Issue> Issues) one in findings)
                quiet.Add(blanks.Remove(one.Finding.Key) || IsNoCount(one, notYet) ? (AsInfo(one.Finding), one.Issues) : one);
            quiet.AddRange(blanks.Values.Select(finding => (AsInfo(finding), NoIssues)));
            return quiet;
        }

        private static bool IsNoCount((Finding Finding, IReadOnlyList<Issue> Issues) one, Func<SourceRef, bool> notYet) =>
            one.Finding.RuleId == PileRules.ValueImpossible && one.Issues.Count > 0
            && one.Issues.All(i => i.Cells.Any(c => c.Table == PileTables.Types && c.Column == PileTables.PileCount && notYet(c))
                                   && i.Data.TryGetValue("value", out string value) && value == "NaN");

        private static bool IsBlank(TableProblem problem) => problem.Kind == TableProblemKind.MissingValue || problem.Kind == TableProblemKind.MissingKey;

        private static (string, string, string) PlaceOf(TableProblem problem) => (problem.RuleId, problem.Key?.ToUpperInvariant(), problem.Header);

        private static Finding AsInfo(Finding finding) =>
            new Finding(finding.RuleId, Severity.Info, finding.Title, finding.Detail, finding.SectionId, finding.Subjects, null, null);
    }
}
