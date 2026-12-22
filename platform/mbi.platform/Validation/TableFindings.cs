using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;

namespace mbi.platform.validation
{
    /// <summary>
    /// Stage 1 on manual edits (STATIONX-DESIGN 3.6.8; design-shell.md 7.5): what a read found wrong in a table, as findings.
    /// A value the window refuses is shown in its editor (<see cref="EditTicket.Problems"/>); the same value typed in Excel
    /// is already in the table, so it becomes a finding with the same rule id. Pure, and cheap: one pass over the problems.
    /// </summary>
    /// <remarks>
    /// How each problem is named (#853):
    /// <list type="bullet">
    /// <item>A cell's problem names <see cref="TableEntities.Cell"/> first, the one focused, then its
    /// <see cref="TableEntities.Row"/>, so a table's row tint reads the row's findings by the row alone (#830 OPTIONAL-4).</item>
    /// <item>A row's problem, a repeated key, names the row. The rows that share a key are one finding.</item>
    /// <item>A header's problem names <see cref="TableEntities.Column"/>; a problem of the whole table, or in its header row
    /// under no header, names <see cref="TableEntities.Table"/>. Neither names a row.</item>
    /// <item>Rows without a key in a keyed table all have the key "", so they all have one reference: their problems of one
    /// rule in one column are one finding, titled by the first and naming the other rows in its detail. Each such row
    /// already has a key problem, so a tint on every one of them is right. The rows of a one-row table that holds several
    /// rows are treated the same way.</item>
    /// </list>
    /// A missing optional column is a <see cref="Severity.Warning"/> (3.6.8, #339); every other problem is an
    /// <see cref="Severity.Error"/>. A stage-1 finding blocks no result and carries no fix: the platform cannot name a
    /// module's results, and the words on a fix are the module's (#138 -7836306178, call 3); the module's stage 2 does both.
    /// </remarks>
    public static class TableFindings
    {
        /// <summary>The findings of every table of a snapshot: the tables in table-id order, each table's in its own order.</summary>
        /// <param name="snapshot">The tables that were read.</param>
        /// <param name="sectionOf">The section a table's findings count in, from its table id; null, or a null answer, for none.</param>
        /// <exception cref="ArgumentNullException"><paramref name="snapshot"/> is null.</exception>
        public static IReadOnlyList<Finding> Of(WorkbookSnapshot snapshot, Func<string, string> sectionOf)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            var findings = new List<Finding>();
            foreach (string tableId in snapshot.Tables.Keys.OrderBy(id => id, StringComparer.Ordinal))
                findings.AddRange(Of(snapshot.Tables[tableId], sectionOf == null ? null : sectionOf(tableId)));
            return findings.AsReadOnly();
        }

        /// <summary>
        /// The findings of one table, in the order of its problems (the table's own first, then each row's in sheet order);
        /// problems that one finding gathers take the place of the first of them.
        /// </summary>
        /// <param name="table">The table that was read.</param>
        /// <param name="sectionId">The section its findings count in, or null for none.</param>
        /// <exception cref="ArgumentNullException"><paramref name="table"/> is null.</exception>
        public static IReadOnlyList<Finding> Of(TableSnapshot table, string sectionId)
        {
            if (table == null) throw new ArgumentNullException(nameof(table));

            var groups = new List<List<TableProblem>>();
            var subjectsOf = new List<EntityRef[]>();
            var byKey = new Dictionary<string, List<TableProblem>>(StringComparer.Ordinal);
            foreach (TableProblem problem in table.Problems)
            {
                EntityRef[] subjects = SubjectsOf(table.TableId, problem);
                string key = Finding.KeyOf(problem.RuleId, subjects);
                if (byKey.TryGetValue(key, out List<TableProblem> group))
                {
                    group.Add(problem);
                    continue;
                }
                group = new List<TableProblem> { problem };
                byKey.Add(key, group);
                groups.Add(group);
                subjectsOf.Add(subjects);
            }

            var findings = new List<Finding>(groups.Count);
            for (int i = 0; i < groups.Count; i++)
            {
                List<TableProblem> group = groups[i];
                TableProblem first = group[0];
                Severity severity = SeverityOf(first);
                string title = first.Message;
                string detail = null;
                if (group.Count > 1)
                {
                    List<int> rows = group.Select(problem => problem.SheetRow).Distinct().ToList();   // all on the sheet: a problem off it is never gathered
                    if (first.Kind == TableProblemKind.DuplicateKey)
                        title = "The key '" + TableReading.Quote(TableReading.DisplayKey(first.Key)) + "' is on " + TableReading.NameRows(rows) + ".";
                    else
                        detail = Also(rows.Where(row => row != first.SheetRow).ToList(), group.Count - 1);
                }
                findings.Add(new Finding(first.RuleId, severity, title, detail, sectionId, subjectsOf[i], null, null));
            }
            return findings.AsReadOnly();
        }

        /// <summary>
        /// How serious a read's problem is: a Warning where <see cref="TableProblem.IsWarning"/> says so (a missing optional
        /// column, 3.6.8, #339), every other problem an Error. The one place that turns that rule into a severity (#1074); a
        /// module or a view that shows a read's problems itself asks here.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="problem"/> is null.</exception>
        public static Severity SeverityOf(TableProblem problem)
        {
            if (problem == null) throw new ArgumentNullException(nameof(problem));
            return problem.IsWarning ? Severity.Warning : Severity.Error;
        }

        /// <summary>What a problem is about (see the remarks), the one focused first.</summary>
        private static EntityRef[] SubjectsOf(string tableId, TableProblem problem)
        {
            bool hasHeader = !string.IsNullOrWhiteSpace(problem.Header);
            if (problem.Key != null)
            {
                EntityRef row = TableEntities.Row(tableId, problem.Key);
                return hasHeader ? new[] { TableEntities.Cell(tableId, problem.Key, problem.Header), row } : new[] { row };
            }
            return hasHeader ? new[] { TableEntities.Column(tableId, problem.Header) } : new[] { TableEntities.Table(tableId) };
        }

        /// <summary>The detail of a finding that gathers problems: the other rows they are on, or how many more there are.</summary>
        private static string Also(IReadOnlyList<int> otherRows, int others)
            => otherRows.Count > 0
                ? "Also on " + TableReading.NameRows(otherRows) + "."
                : others.ToString(CultureInfo.InvariantCulture) + " more like it.";
    }
}
