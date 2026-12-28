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
    /// A cell left blank, or holding a value of the wrong kind, is one fault that both the table's own check and the core's
    /// V-01 find, or its V-04 for the Type of a pile or a zone: the first as an Error that says what is wrong with the cell, the second as a Warning that says what RebarX
    /// does without it. They are shown as one, the cause and then the effect, at the graver level (#334). Pure: no COM, no UI.
    /// </summary>
    internal static class CellFaults
    {
        // The table's own rules on what a cell holds. A value of the right kind but out of its range is the core's alone.
        private static readonly HashSet<string> TableRules = new HashSet<string>(StringComparer.Ordinal)
        {
            TableRuleIds.MissingValue, TableRuleIds.WrongType, TableRuleIds.ErrorValue, TableRuleIds.NotAChoice,
        };

        /// <summary>Whether a finding is on a value that can't be used: the core's V-01, or the one it was joined into.</summary>
        internal static bool IsOnAValue(Finding finding) => finding.RuleId == PileRules.ValueImpossible || TableRules.Contains(finding.RuleId);

        /// <summary>
        /// Puts one finding in the place of each two that tell one cell's fault: it takes the table's rule and subjects, so that
        /// it takes that finding's place in the set too (<see cref="Validator"/>), and the words of both
        /// (<see cref="FindingWords.OfCell"/>). <paramref name="issues"/> are each finding's, by its place: rows that share a key
        /// share a finding, which stays as it is where one of them holds a value of its own to tell.
        /// </summary>
        internal static void Join(List<(Finding Finding, Issue Issue)> findings, PileInput input, IReadOnlyList<IReadOnlyList<Issue>> issues)
        {
            var tables = new Dictionary<string, Problems>(StringComparer.Ordinal);
            for (int i = 0; i < findings.Count; i++)
            {
                Finding core = findings[i].Finding;
                TableProblem problem = ProblemOf(findings[i].Issue, input, tables, out Problems table);
                if (problem == null || issues[i].Skip(1).Any(other => ProblemOf(other, input, tables, out _) == null)) continue;
                Finding own = table.FindingOf(problem);
                string title, detail;
                if (own == null || !FindingWords.OfCell(findings[i].Issue, problem, core.Detail, out title, out detail)) continue;
                if (own.Detail != null) detail += " " + own.Detail;      // the other rows of the key
                Severity severity = own.Severity > core.Severity ? own.Severity : core.Severity;
                findings[i] = (new Finding(own.RuleId, severity, title, detail, own.SectionId, own.Subjects, own.Fixes, core.Blocks), findings[i].Issue);
            }
        }

        /// <summary>The tables' own problems the core's issues tell again, each with its issue, which the BBS sheet says once.</summary>
        internal static IReadOnlyDictionary<Issue, TableProblem> Told(PileInput input, IEnumerable<Issue> issues)
        {
            var tables = new Dictionary<string, Problems>(StringComparer.Ordinal);
            var told = new Dictionary<Issue, TableProblem>();
            foreach (Issue issue in issues)
            {
                TableProblem problem = ProblemOf(issue, input, tables, out _);
                if (problem != null) told[issue] = problem;
            }
            return told;
        }

        /// <summary>
        /// The Settings cells that may be blank and hold nothing RebarX can use, each with what RebarX does without it (#1661).
        /// They are read as blank, which the core has nothing to say of, so the table's own words would leave out the value
        /// used. The legal owner is one too, though a wrong one is nobody and not a blank (#1557). One the core does speak of is
        /// in <paramref name="told"/> (<see cref="Told"/>). Bar projection takes zero for text.
        /// </summary>
        internal static IReadOnlyDictionary<TableProblem, (string Title, string Detail)> Unread(PileInput input, IEnumerable<TableProblem> told)
        {
            var words = new Dictionary<TableProblem, (string Title, string Detail)>();
            if (!input.Tables.TryGetValue(PileTables.Settings, out TableSnapshot settings) || settings.Rows.Count == 0) return words;
            var said = new HashSet<TableProblem>(told);
            foreach (TableProblem problem in settings.Problems)
            {
                // Only the first row is read.
                if (problem.SheetRow != settings.Rows[0].SheetRow || problem.Header == null || said.Contains(problem)) continue;
                if (problem.Header == RebarXTables.LegalOwnerSpec.Header)
                {
                    words[problem] = FindingWords.LegalOwner(problem);
                    continue;
                }
                if (problem.Kind != TableProblemKind.WrongType && problem.Kind != TableProblemKind.ErrorValue) continue;
                string field = RebarXTables.CoreColumns(PileTables.Settings).FirstOrDefault(
                    column => !RebarXTables.IsLeftOut(PileTables.Settings, column) && RebarXTables.HeaderOf(PileTables.Settings, column) == problem.Header);
                if (PileInput.IsWarning(problem))
                {
                    CellValue cell = settings.Rows[0][problem.Header];
                    if (field == PileTables.Projection && cell.Kind == CellKind.Text)
                        words[problem] = FindingWords.ProjectionText(cell.Text);
                }
                else if (field != null && FindingWords.OfUnread(problem, field, input.Project.Preferences, out string title, out string detail))
                    words[problem] = (title, detail);
            }
            return words;
        }

        /// <summary>Those cells (<see cref="Unread"/>) as findings, each in the place of the table's own of its rule and cell.</summary>
        internal static IEnumerable<Finding> UnreadFindings(PileInput input, IEnumerable<Issue> issues)
        {
            IReadOnlyDictionary<TableProblem, (string Title, string Detail)> unread = Unread(input, Told(input, issues).Values);
            if (unread.Count == 0) yield break;
            var table = new Problems(input.Tables[PileTables.Settings]);
            foreach (KeyValuePair<TableProblem, (string Title, string Detail)> cell in unread)
            {
                Finding own = table.FindingOf(cell.Key);
                if (own != null)
                    yield return new Finding(own.RuleId, own.Severity, cell.Value.Title, cell.Value.Detail + (own.Detail == null ? "" : " " + own.Detail),
                                             own.SectionId, own.Subjects, own.Fixes, null);
            }
        }

        // The table's own problem on the one cell a V-01 is on, or a V-04 of a Type left blank; null for none, and for any other
        // issue. A zone's Type is part of its key, so the table calls a blank one a missing key.
        private static TableProblem ProblemOf(Issue issue, PileInput input, Dictionary<string, Problems> tables, out Problems table)
        {
            table = null;
            bool type = issue.RuleId == PileRules.UnknownType && issue.Data.TryGetValue("type", out string mark) && mark.Length == 0;
            if (!type && issue.RuleId != PileRules.ValueImpossible || issue.Cells.Count != 1) return null;
            InputCell cell = input.Find(issue.Cells[0]);
            TableSnapshot read;
            if (cell == null || cell.Header == null || cell.SheetRow <= 0 || !input.Tables.TryGetValue(cell.TableId, out read)) return null;
            if (!tables.TryGetValue(cell.TableId, out table)) tables.Add(cell.TableId, table = new Problems(read));
            TableProblem problem = table.At(cell.SheetRow, cell.Header);
            return problem != null && problem.Kind == TableProblemKind.MissingKey && !type ? null : problem;
        }

        // One table's own problems on what its cells hold, by cell, and the findings they are.
        private sealed class Problems
        {
            private readonly TableSnapshot _table;
            private readonly Dictionary<(int, string), TableProblem> _at = new Dictionary<(int, string), TableProblem>();
            private Dictionary<(string, EntityRef), Finding> _findings;

            private static bool IsOnACell(string rule) => TableRules.Contains(rule) || rule == TableRuleIds.MissingKey;

            internal Problems(TableSnapshot table)
            {
                _table = table;
                foreach (TableProblem problem in table.Problems)
                    if (problem.SheetRow > 0 && problem.Header != null && IsOnACell(problem.RuleId)) _at[(problem.SheetRow, problem.Header)] = problem;
            }

            internal TableProblem At(int row, string header) => _at.TryGetValue((row, header), out TableProblem problem) ? problem : null;

            internal Finding FindingOf(TableProblem problem)
            {
                if (_findings == null)
                {
                    _findings = new Dictionary<(string, EntityRef), Finding>();
                    foreach (Finding own in TableFindings.Of(_table, RebarXSections.SectionOf(_table.TableId)))
                        if (IsOnACell(own.RuleId) && own.Subjects.Count > 0) _findings[(own.RuleId, own.Subjects[0])] = own;
                }
                if (problem.Key == null) return null;
                return _findings.TryGetValue((problem.RuleId, TableEntities.Cell(_table.TableId, problem.Key, problem.Header)), out Finding found) ? found : null;
            }
        }
    }
}
