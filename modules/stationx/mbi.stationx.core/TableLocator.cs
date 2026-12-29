using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;

namespace mbi.stationx.core
{
    /// <summary>
    /// A layout's table as the workbook holds it, and what is wrong with the table or with its headers (design 4.2.6,
    /// 4.4.4). <see cref="TableLocator.Locate"/> builds one; the reader reads the table's cells through
    /// <see cref="ColumnIndex"/>.
    /// </summary>
    public sealed class LocatedTable
    {
        private readonly LayoutTable _layout;
        private readonly int[] _sheetOf;

        /// <summary>
        /// Creates the located table. <paramref name="sheetOf"/> gives, for each of the layout's columns in the
        /// layout's order, the place of its header among the table's headers, or -1 when the column is missing.
        /// </summary>
        internal LocatedTable(LayoutTable layout, InputTable table, int[] sheetOf, IEnumerable<Issue> issues)
        {
            _layout = layout;
            Table = table;
            _sheetOf = sheetOf;
            Issues = new ReadOnlyCollection<Issue>(issues.ToList());
        }

        /// <summary>The table as the workbook holds it; null when the table is missing.</summary>
        public InputTable Table { get; }

        /// <summary>
        /// What is wrong with the table or with its headers, in this order: T-02 for each missing column in the
        /// layout's order, T-04 for each column StationX does not know in the sheet's order, then T-08 for each copy by
        /// name. A missing table (T-01) is the only issue it has.
        /// </summary>
        public IReadOnlyList<Issue> Issues { get; }

        /// <summary>
        /// The place of a layout column's header among the table's headers, 0-based; -1 when the column is missing,
        /// for a header the layout does not have, for null, and for every header when the table is missing. The
        /// header is matched to a layout column as <see cref="TableLocator.Locate"/> matches them, and when two of the
        /// table's headers match one column, the first in the sheet's order is the column.
        /// </summary>
        /// <param name="header">A header as the layout spells it; both ends are trimmed and case is ignored.</param>
        public int ColumnIndex(string header)
        {
            if (Table == null || header == null)
                return -1;
            for (int c = 0; c < _sheetOf.Length; c++)
            {
                if (TableLocator.Same(header, _layout.Columns[c].Header))
                    return _sheetOf[c];
            }
            return -1;
        }
    }

    /// <summary>
    /// Finds one of a layout's tables among the workbook's tables, matches its headers to the layout's columns and
    /// says what is wrong with either (design 4.2.6, 4.4.4): T-01, a missing table; T-02, a missing column; T-04, a
    /// column StationX does not know; T-08, a copy of the table. The header is the contract: a column is found by its
    /// header, trimmed and without case, wherever the sheet has it. No cell's value is read here: T-03 and T-05 to
    /// T-07 are the reader's and the layout gate's.
    /// </summary>
    public static class TableLocator
    {
        /// <summary>
        /// Finds the layout's table and says what is wrong with it or with its headers. The table is the one whose
        /// <see cref="InputTable.Name"/> is the layout's name without case. Its issues come in this order: T-02 for
        /// each layout column with no matching header, an Error that blocks <paramref name="blocks"/> when the table
        /// cannot be read without the column and a Warning otherwise, and none for a column StationX does not read,
        /// with a fix that renames each header near the missing one or adds the column; T-04, an Info without a fix,
        /// for each header that is no layout column and that no rename was offered for; and T-08, an Info that goes to
        /// the table, for each other table that has every layout column. When the table is missing, T-01 is the only
        /// issue: an Error that blocks <paramref name="blocks"/> and offers to rename each other table that has every
        /// needed column, or to restore an empty table when there is none.
        /// </summary>
        /// <param name="layout">The layout of the table to find.</param>
        /// <param name="tables">
        /// Every table of the workbook, StationX's and the user's, keyed by name. A table is found by its own
        /// <see cref="InputTable.Name"/>, never by its key.
        /// </param>
        /// <param name="blocks">
        /// What the table feeds: the outputs an Error blocks, read once and carried by each Error as given. Null
        /// means none.
        /// </param>
        /// <returns>
        /// The table and its issues; <see cref="LocatedTable.Table"/> is null when the table is missing.
        /// </returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="layout"/> or <paramref name="tables"/> is null.
        /// </exception>
        /// <exception cref="ArgumentException">A table inside <paramref name="tables"/> is null.</exception>
        public static LocatedTable Locate(LayoutTable layout, IReadOnlyDictionary<string, InputTable> tables,
                                          IEnumerable<OutputKey> blocks)
        {
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            if (tables == null) throw new ArgumentNullException(nameof(tables));
            var given = new List<InputTable>();
            foreach (InputTable table in tables.Values)
            {
                if (table == null)
                    throw new ArgumentException("A table of the workbook is null.", nameof(tables));
                given.Add(table);
            }

            // Every table by its own name, never by the key it is stored under, in the order of the names.
            List<InputTable> byName = given.OrderBy(t => t.Name, StringComparer.Ordinal).ToList();
            InputTable found = byName.FirstOrDefault(
                t => string.Equals(t.Name, layout.Name, StringComparison.OrdinalIgnoreCase));
            // StationX's own tables are never a candidate (T-01) and never a copy (T-08).
            List<InputTable> others = byName.Where(t => t != found && !IsOwn(t)).ToList();
            // What the table feeds, read once and carried by each Error as given; null when there is none.
            List<OutputKey> stops = blocks == null ? null : blocks.ToList();
            // Where each layout column's header is in the sheet: the first that matches, or -1 when it is missing.
            int[] sheetOf = Enumerable.Repeat(-1, layout.Columns.Count).ToArray();
            var issues = new List<Issue>();

            if (found == null)
            {
                // T-01: the table is missing, and that is the only issue. Each other table with every needed column is
                // offered for a rename; with none, an empty table is offered for restoring.
                var fixes = others.Where(t => HasEvery(t, layout, true)).Select(t => RenameTable(t.Name, layout.Name))
                                  .ToList();
                if (fixes.Count == 0)
                    fixes.Add(RestoreTable(layout.Name));
                var cells = new[] { new SourceRef(layout.Name, -1, null) };
                issues.Add(new Issue(Rules.TableMissing, IssueSeverity.Error, cells, stops,
                                     new[] { IssueText.Pair("table", layout.Name) }, fixes));
                return new LocatedTable(layout, null, sheetOf, issues);
            }

            // A header that is a layout column's; every other is an unknown column.
            var isColumn = new bool[found.Headers.Count];
            for (int c = 0; c < layout.Columns.Count; c++)
            {
                sheetOf[c] = SheetOf(found, layout.Columns[c]);
                if (sheetOf[c] >= 0)
                    isColumn[sheetOf[c]] = true;
            }

            // T-02: each missing layout column, in the layout's order. A column StationX does not read is not missed;
            // one the table cannot be read without is an Error, and any other a Warning whose cells read as empty.
            var renamed = new bool[found.Headers.Count];
            for (int c = 0; c < layout.Columns.Count; c++)
            {
                LayoutColumn column = layout.Columns[c];
                if (sheetOf[c] >= 0 || !column.ReadByStationX)
                    continue;

                // Each unknown header near the missing one is offered for a rename, in the sheet's order; with none,
                // the column is offered for adding.
                var fixes = new List<FixSuggestion>();
                for (int h = 0; h < found.Headers.Count; h++)
                {
                    if (!isColumn[h] && Near(found.Headers[h], column.Header))
                    {
                        renamed[h] = true;
                        fixes.Add(RenameHeader(layout.Name, found.Headers[h], column.Header));
                    }
                }
                if (fixes.Count == 0)
                    fixes.Add(AddColumn(layout.Name, column.Header));

                bool needed = Needed(layout, column);
                var cells = new[] { new SourceRef(found.Name, -1, null) };
                var data = new[] { IssueText.Pair("table", layout.Name), IssueText.Pair("column", column.Header) };
                issues.Add(new Issue(Rules.ColumnMissing, needed ? IssueSeverity.Error : IssueSeverity.Warning, cells,
                                     needed ? stops : null, data, fixes));
            }

            // T-04: each unknown header, in the sheet's order. An empty one is left out, and so is one a rename was
            // offered for: one cause gives one finding.
            for (int h = 0; h < found.Headers.Count; h++)
            {
                string header = found.Headers[h];
                if (isColumn[h] || renamed[h] || header.Trim().Length == 0)
                    continue;
                var cells = new[] { new SourceRef(found.Name, -1, header) };
                var data = new[] { IssueText.Pair("table", layout.Name), IssueText.Pair("column", header) };
                issues.Add(new Issue(Rules.NotUsed, IssueSeverity.Info, cells, null, data));
            }

            // T-08: each other table with every layout column is a copy, by name. It is reported, never chosen.
            foreach (InputTable copy in others.Where(t => HasEvery(t, layout, false)))
            {
                var cells = new[] { new SourceRef(copy.Name, -1, null) };
                var data = new[] { IssueText.Pair("copy", copy.Name), IssueText.Pair("table", layout.Name) };
                issues.Add(new Issue(Rules.TableCopy, IssueSeverity.Info, cells, null, data, new[] { GoTo() }));
            }
            return new LocatedTable(layout, found, sheetOf, issues);
        }

        /// <summary>
        /// Whether a header is a layout column's: both ends are trimmed, and case is ignored as Excel ignores it in
        /// names.
        /// </summary>
        internal static bool Same(string header, string layoutHeader)
        {
            return string.Equals(header.Trim(), layoutHeader.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Where a layout column's header is among the table's headers: the first that matches in the sheet's order,
        /// or -1 when the column is missing. Of two headers that match one column, the first is its column's and the
        /// other stays unknown.
        /// </summary>
        private static int SheetOf(InputTable table, LayoutColumn column)
        {
            for (int i = 0; i < table.Headers.Count; i++)
            {
                if (Same(table.Headers[i], column.Header))
                    return i;
            }
            return -1;
        }

        /// <summary>
        /// Whether the table has a header for every one of the layout's columns, or for the needed ones only: the
        /// test of a candidate for a missing table (T-01), and of a copy of a found one (T-08).
        /// </summary>
        private static bool HasEvery(InputTable table, LayoutTable layout, bool neededOnly)
        {
            foreach (LayoutColumn column in layout.Columns)
            {
                if ((!neededOnly || Needed(layout, column)) && SheetOf(table, column) < 0)
                    return false;
            }
            return true;
        }

        /// <summary>
        /// Whether the table cannot be read without the column: every row must hold its value, the column is one of
        /// the layout's key, or each of its cells takes its type from its setting, as T1's Value does.
        /// </summary>
        private static bool Needed(LayoutTable layout, LayoutColumn column)
        {
            return column.Required || layout.Key.Contains(column.Header) || column.Type == LayoutColumnType.BySetting;
        }

        /// <summary>Whether the table carries the name of a table StationX gives its own, without case.</summary>
        private static bool IsOwn(InputTable table)
        {
            return StationXLayout.Tables(StationXLayout.CurrentVersion).Any(
                layout => string.Equals(layout.Name, table.Name, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Whether two headers are near: their loose forms are equal and not empty.</summary>
        private static bool Near(string header, string layoutHeader)
        {
            string loose = Loose(header);
            return loose.Length > 0 && string.Equals(loose, Loose(layoutHeader), StringComparison.Ordinal);
        }

        /// <summary>
        /// A header as its letters and digits, in upper case: trimmed; without the part from its last opening
        /// bracket to the end, when the text ends with a closing one and the bracket is not its first character; and
        /// without every character that is neither a letter nor a digit. So "Length (m)", "Length(m)", "LENGTH_" and
        /// "Len gth" are all "LENGTH", while "Lenght" is not.
        /// </summary>
        private static string Loose(string header)
        {
            string text = header.Trim();
            int open = text.LastIndexOf('(');
            if (open > 0 && text.EndsWith(")", StringComparison.Ordinal))
                text = text.Substring(0, open);
            var kept = new StringBuilder(text.Length);
            foreach (char c in text)
            {
                if (char.IsLetterOrDigit(c))
                    kept.Append(c);
            }
            return kept.ToString().ToUpperInvariant();
        }

        /// <summary>The fix that renames a table to the name the layout gives it.</summary>
        private static FixSuggestion RenameTable(string from, string to)
        {
            return new FixSuggestion(SuggestionKind.RenameTable, null,
                                     new[] { IssueText.Pair("from", from), IssueText.Pair("to", to) });
        }

        /// <summary>The fix that puts back a missing table: its headers and no rows.</summary>
        private static FixSuggestion RestoreTable(string table)
        {
            return new FixSuggestion(SuggestionKind.RestoreTable, null, new[] { IssueText.Pair("table", table) });
        }

        /// <summary>The fix that renames a header, as the table holds it, to the layout's.</summary>
        private static FixSuggestion RenameHeader(string table, string from, string to)
        {
            return new FixSuggestion(SuggestionKind.RenameHeader, null,
                                     new[] { IssueText.Pair("table", table), IssueText.Pair("from", from),
                                             IssueText.Pair("to", to) });
        }

        /// <summary>The fix that adds a missing column to the table, with the layout's header.</summary>
        private static FixSuggestion AddColumn(string table, string column)
        {
            return new FixSuggestion(SuggestionKind.AddColumn, null,
                                     new[] { IssueText.Pair("table", table), IssueText.Pair("column", column) });
        }

        /// <summary>The fix that selects a cell, with no data: T-08 goes to the copy.</summary>
        private static FixSuggestion GoTo()
        {
            return new FixSuggestion(SuggestionKind.GoToCell, null, null);
        }
    }
}
