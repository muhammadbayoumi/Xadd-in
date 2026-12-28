using System;
using System.Collections.Generic;
using System.Linq;

namespace mbi.stationx.core
{
    public static partial class ProjectReader
    {
        // The name identifies the table. A matching signature alone can only offer the user a repair.
        private static InputTable FindTable(IReadOnlyList<InputTable> tables, string name, List<Issue> issues,
                                            out int[] columns)
        {
            var layout = StationXLayout.Tables(StationXLayout.CurrentVersion).Single(t => t.Name == name);
            columns = new int[layout.Columns.Count];
            var table = NamedTable(tables, name);
            var copies = tables.Where(t => t != table && Matches(t, layout));
            if (table == null)
            {
                var offers = copies.Select(t => new FixSuggestion(SuggestionKind.RenameTable, null,
                    new[] { IssueText.Pair("from", t.Name), IssueText.Pair("to", name) })).ToList();
                if (offers.Count == 0)
                    offers.Add(new FixSuggestion(SuggestionKind.RestoreTable, null, new[] { IssueText.Pair("table", name) }));
                issues.Add(new Issue("T-01", IssueSeverity.Error, new[] { new SourceRef(name, -1, null) },
                                     TableBlocks(name), null, offers));
                return null;
            }

            foreach (var copy in copies)
                issues.Add(new Issue("T-08", IssueSeverity.Info, new[] { new SourceRef(copy.Name, -1, null) }, null,
                                     new[] { IssueText.Pair("original", name) }, new[] { Navigate() }));

            var extra = table.Headers.Where(h => !layout.Columns.Any(c => SameHeader(c.Header, h))).ToList();
            bool valid = true;
            for (int i = 0; i < layout.Columns.Count; i++)
            {
                var column = layout.Columns[i];
                string header = column.Header;
                int[] matches = HeaderIndexes(table, header);
                if (matches.Length == 1)
                {
                    columns[i] = matches[0];
                    continue;
                }
                // The platform reports an absent optional column (#339). Treat it as blank. T1's mixed
                // Value column holds the version and every required setting, so cannot be omitted.
                if (matches.Length == 0 && !column.Required && column.Type != LayoutColumnType.BySetting)
                {
                    columns[i] = -1;
                    continue;
                }

                valid = false;
                var fixes = extra.Where(h => string.Equals(Letters(h), Letters(header), StringComparison.OrdinalIgnoreCase))
                    .Select(h => new FixSuggestion(SuggestionKind.RenameHeader, null,
                        new[] { IssueText.Pair("from", h), IssueText.Pair("to", header) })).ToList();
                if (fixes.Count == 0 || matches.Length > 1) fixes = new List<FixSuggestion> { Navigate() };
                issues.Add(new Issue("T-02", IssueSeverity.Error, new[] { new SourceRef(name, -1, header) },
                                     TableBlocks(name), new[] { IssueText.Pair("count", matches.Length) }, fixes));
            }

            foreach (string header in extra)
                issues.Add(new Issue("T-04", IssueSeverity.Info, new[] { new SourceRef(name, -1, header) }, null, null));

            // The snapshot knows whether a formula exists but not which cells are formulas. Never replace
            // unrelated cells with cached values just to offer a conversion.
            if (table.HasFormulas)
                issues.Add(new Issue("C-05", IssueSeverity.Warning, new[] { new SourceRef(name, -1, null) }, null,
                                     null, new[] { Navigate() }));
            return valid ? table : null;
        }

        private static IEnumerable<OutputKey> TableBlocks(string name) =>
            name == StationXLayout.ProjectTable ? AxisBlocks.Concat(GateBlocks) : AxisBlocks;

        private static InputTable NamedTable(IReadOnlyList<InputTable> tables, string name) =>
            tables.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));

        private static int[] HeaderIndexes(InputTable table, string header) =>
            Enumerable.Range(0, table.Headers.Count).Where(n => SameHeader(header, table.Headers[n])).ToArray();

        private static bool Matches(InputTable table, LayoutTable layout) =>
            layout.Columns.All(c => table.Headers.Count(h => SameHeader(c.Header, h)) == 1);

        private static bool SameHeader(string expected, string actual) =>
            string.Equals(expected, actual.Trim(), StringComparison.OrdinalIgnoreCase);

        private static string Letters(string header) => new string(header.Where(char.IsLetterOrDigit).ToArray());
    }
}
