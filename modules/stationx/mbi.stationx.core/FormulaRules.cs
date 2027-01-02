using System;
using System.Collections.Generic;

namespace mbi.stationx.core
{
    /// <summary>
    /// Says whether a table holds formulas where StationX reads, and gives the issue when it does (design 4.2.3,
    /// 4.4.4): C-05, a Warning, only when the caller says that formula values may be stale. A formula is read through
    /// its value, which can be stale only while Excel's calculation is manual, so there each formula is reported,
    /// whether or not its value is stale now, and the issue offers to write its value over it. Nothing else changes for
    /// a formula: every other rule sees the cell's value as it saw it, so a formula that gives an error value is C-03
    /// whatever the caller says.
    /// </summary>
    internal static class FormulaRules
    {
        /// <summary>
        /// Checks a table the locator found. Returns null when formula values cannot be stale or no cell StationX reads
        /// holds a formula, and otherwise the one issue: C-05, a Warning that blocks nothing, with every such cell and
        /// the data <c>table</c>. The cells come row by row in the sheet's order, and inside a row in the layout's
        /// order of columns. A cell is StationX's to read when the layout says it reads its column and the sheet has
        /// the column by its header: a formula in a column the layout does not read, as T1's Unit, or in a column of
        /// the user's own, is not reported. Every row counts, whatever the reader makes of it.
        /// </summary>
        /// <param name="layout">The layout of the table that was located.</param>
        /// <param name="located">
        /// The table as the workbook holds it, with the place of each of the layout's columns; its table is never null.
        /// </param>
        /// <param name="valuesMayBeStale">
        /// Whether formula values may be out of date, as <see cref="ProjectReader.Read"/> was told.
        /// </param>
        internal static Issue Check(LayoutTable layout, LocatedTable located, bool valuesMayBeStale)
        {
            InputTable table = located.Table;
            // A formula whose value is up to date is as good as a typed value. The table says itself whether any cell
            // holds one.
            if (!valuesMayBeStale || !table.HasFormulas)
                return null;

            // The sheet's place of each column StationX reads and the sheet has, in the layout's order of columns.
            var columns = new List<int>();
            var headers = new List<string>();
            for (int c = 0; c < layout.Columns.Count; c++)
            {
                int at = located.ColumnIndex(layout.Columns[c].Header);
                if (layout.Columns[c].ReadByStationX && at >= 0)
                {
                    columns.Add(at);
                    headers.Add(layout.Columns[c].Header);
                }
            }

            // The cells that hold a formula, and the changes that write each one's value over it.
            var cells = new List<SourceRef>();
            var changes = new List<CellChange>();
            bool unwritable = false;
            for (int row = 0; row < table.RowCount; row++)
            {
                for (int i = 0; i < columns.Count; i++)
                {
                    if (!table.IsFormula(row, columns[i]))
                        continue;
                    var cell = new SourceRef(table.Name, row, headers[i]);
                    cells.Add(cell);
                    object raw = table.Cell(row, columns[i]);
                    if (CanBeWritten(raw))
                        changes.Add(new CellChange(cell, raw));
                    else
                        unwritable = true;
                }
            }
            if (cells.Count == 0)
                return null;

            // The values that can be written are offered together. A cell whose value cannot be written, an error
            // value or a bool, is left to the user, who is taken there after the first fix.
            var fixes = new List<FixSuggestion>();
            if (changes.Count > 0)
                fixes.Add(new FixSuggestion(SuggestionKind.ConvertToValues, changes, null));
            if (unwritable)
                fixes.Add(GoTo());
            return new Issue(Rules.Formulas, IssueSeverity.Warning, cells, null,
                             new[] { IssueText.Pair("table", layout.Name) }, fixes);
        }

        /// <summary>
        /// Whether a formula's value can be written over it, as <see cref="CellChange"/> takes a value: null, a
        /// string, or a number, which <see cref="InputTable"/> holds only when it is finite. An error value and a bool
        /// cannot.
        /// </summary>
        private static bool CanBeWritten(object raw)
        {
            return raw == null || raw is string || raw is double;
        }

        /// <summary>The fix that selects a cell, where only the user knows the value.</summary>
        private static FixSuggestion GoTo()
        {
            return new FixSuggestion(SuggestionKind.GoToCell, null, null);
        }
    }
}
