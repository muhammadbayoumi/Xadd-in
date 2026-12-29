using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace mbi.platform.editing
{
    /// <summary>Lists of choices as an in-cell list takes them (design 4.2.3).</summary>
    public static class ChoiceLists
    {
        /// <summary>
        /// The longest list Excel takes typed into a validation rule, in characters, as the export engine has it
        /// (<c>mbiXaddin/Infrastructure/Engines/ExportEngine.cs</c>, <c>ApplyListDropdown</c>).
        /// </summary>
        public const int MaxInlineLength = 255;

        /// <summary>
        /// The text of an in-cell list of these choices, as the export engine's inline lists are written (design 4.2.3):
        /// the choices in their order, as written, joined by a comma. <c>null</c> when there is none to set, because there
        /// are no choices, a choice holds a comma, the first choice starts with <c>=</c> (Excel would read the list as a
        /// formula), or the text is longer than <see cref="MaxInlineLength"/>. The list is a typing aid only: the column's
        /// check is the guard (design 4.2.3).
        /// </summary>
        /// <param name="choices">The column's choices.</param>
        /// <exception cref="ArgumentNullException"><paramref name="choices"/> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="choices"/> holds a missing choice.</exception>
        public static string Inline(IReadOnlyList<string> choices)
        {
            if (choices == null) throw new ArgumentNullException(nameof(choices));
            if (choices.Any(c => c == null)) throw new ArgumentException("A choice is missing.", nameof(choices));
            if (choices.Count == 0) return null;

            // A comma separates the items of an in-cell list, so a choice holding one cannot be typed into it; and a list
            // that starts with '=' is read by Excel as a formula, not as typed choices.
            if (choices.Any(c => c.IndexOf(',') >= 0)) return null;
            if (choices[0].StartsWith("=", StringComparison.Ordinal)) return null;

            string list = string.Join(",", choices);
            return list.Length > MaxInlineLength ? null : list;
        }
    }

    /// <summary>One column of a table as it is created (design 4.2.3, 4.2.7 step 2).</summary>
    public sealed class ColumnDraft
    {
        internal ColumnDraft(int column, string header, string numberFormat, double? width, string choiceList,
                             bool choiceListLeftOut)
        {
            Column = column;
            Header = header;
            NumberFormat = numberFormat;
            Width = width;
            ChoiceList = choiceList;
            ChoiceListLeftOut = choiceListLeftOut;
        }

        /// <summary>The sheet's column, 1 for column A.</summary>
        public int Column { get; }

        /// <summary>The header written in the header row.</summary>
        public string Header { get; }

        /// <summary>The number format set on the column's body, or <c>null</c> to keep Excel's General.</summary>
        public string NumberFormat { get; }

        /// <summary>The column's width in Excel's column-width units, from 1 to 255, or <c>null</c> to fit the column to its header.</summary>
        public double? Width { get; }

        /// <summary>The in-cell list set on the column's body, as <see cref="ChoiceLists.Inline"/> gives it, or <c>null</c> for none.</summary>
        public string ChoiceList { get; }

        /// <summary>
        /// Whether the column has choices but gets no in-cell list, because <see cref="ChoiceLists.Inline"/> cannot write
        /// them (a choice holds a comma, or the list is too long); the caller reports it rather than leave it unsaid.
        /// </summary>
        public bool ChoiceListLeftOut { get; }
    }

    /// <summary>
    /// The sheet a module's table is created on, every value decided (design 4.2.2, 4.2.7 step 2): its name, the title
    /// and description lines, the table's name and header row, each column, and where the panes are frozen.
    /// </summary>
    public sealed class TableSheetDraft
    {
        private TableSheetDraft(TableSchema schema, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> startingRows)
        {
            SheetName = schema.Layout.SheetName;
            TableName = schema.DefaultName;
            Title = schema.Layout.Title;
            TitleRow = TableSheetLayout.TitleRow;
            Description = schema.Layout.Description;
            DescriptionRow = TableSheetLayout.DescriptionRow;
            HeaderRow = TableSheetLayout.HeaderRow;
            FirstBodyRow = TableSheetLayout.HeaderRow + 1;
            FreezeAnchor = "A" + FirstBodyRow.ToString(CultureInfo.InvariantCulture);
            Columns = schema.Columns.Select((spec, i) => Draft(spec, i + 1)).ToList().AsReadOnly();
            StartingRowCount = startingRows?.Count ?? 0;
            StartingValues = StartingRowCount == 0 ? null : Values(Columns, startingRows);
            TableLastRow = HeaderRow + StartingRowCount;
            FormatLastRow = Math.Max(TableLastRow, FirstBodyRow);
        }

        /// <summary>The sheet's name.</summary>
        public string SheetName { get; }

        /// <summary>The Excel table's name.</summary>
        public string TableName { get; }

        /// <summary>The title line, or <c>null</c> when the layout has none.</summary>
        public string Title { get; }

        /// <summary>The row of the title line, in column A.</summary>
        public int TitleRow { get; }

        /// <summary>The description line, or <c>null</c> when the layout has none.</summary>
        public string Description { get; }

        /// <summary>The row of the description line, in column A.</summary>
        public int DescriptionRow { get; }

        /// <summary>The table's header row.</summary>
        public int HeaderRow { get; }

        /// <summary>The first row of the table's body, right under its header row.</summary>
        public int FirstBodyRow { get; }

        /// <summary>The cell the panes are frozen at: every row above it stays in view, and no column is frozen.</summary>
        public string FreezeAnchor { get; }

        /// <summary>The table's columns, in the schema's order, from column A.</summary>
        public IReadOnlyList<ColumnDraft> Columns { get; }

        /// <summary>The number of starting rows written into the table's body when it is created; 0 when none was given.</summary>
        public int StartingRowCount { get; }

        /// <summary>
        /// The starting rows as a <c>Value2</c> write takes them: a 0-based [<see cref="StartingRowCount"/>, columns] array, each
        /// element <see cref="ExcelValues.ToValue2"/> of the row's value under that column's header, or <c>null</c> where the
        /// row names no value. <c>null</c> when <see cref="StartingRowCount"/> is 0.
        /// </summary>
        public object[,] StartingValues { get; }

        /// <summary>
        /// The last row the table is created over: <see cref="HeaderRow"/> plus <see cref="StartingRowCount"/>, so its body is
        /// exactly the starting rows. With none it is the header row alone, and Excel adds the blank row under it as the
        /// table's insert row, which is not a body row: the table has no <c>DataBodyRange</c> (design 4.2.7 step 2, "headers only").
        /// </summary>
        public int TableLastRow { get; }

        /// <summary>
        /// The last row each column's number format and in-cell list are set on, from <see cref="FirstBodyRow"/>: the
        /// table's body, or with no starting rows the blank insert row under the header, so the first row typed takes them.
        /// </summary>
        public int FormatLastRow { get; }

        /// <summary>
        /// Drafts the sheet a table is created on (design 4.2.2, 4.2.7 step 2), from its schema alone: the rows from
        /// <see cref="TableSheetLayout"/>, each column's format and width as the schema gives them, and an in-cell list
        /// for each column with choices that <see cref="ChoiceLists.Inline"/> can write. It reads nothing and writes nothing.
        /// </summary>
        /// <param name="schema">The table's schema.</param>
        /// <exception cref="ArgumentNullException"><paramref name="schema"/> is null.</exception>
        public static TableSheetDraft For(TableSchema schema) => For(schema, null);

        /// <summary>
        /// Drafts the sheet a table is created on, as <see cref="For(TableSchema)"/> does, with <paramref name="startingRows"/>
        /// to write into the table's body (<see cref="StartingValues"/>). It reads nothing and writes nothing.
        /// </summary>
        /// <param name="schema">The table's schema.</param>
        /// <param name="startingRows">
        /// The rows, in the order they are written; each maps a column's header (compared as written) to its value, and a
        /// column a row does not name is written blank. Null or empty gives none.
        /// </param>
        /// <exception cref="ArgumentNullException"><paramref name="schema"/> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="startingRows"/> holds a null row, or a header that is not one of the schema's columns.</exception>
        public static TableSheetDraft For(TableSchema schema, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> startingRows)
        {
            if (schema == null) throw new ArgumentNullException(nameof(schema));
            if (startingRows != null)
            {
                var headers = new HashSet<string>(schema.Columns.Select(c => c.Header), StringComparer.Ordinal);
                foreach (IReadOnlyDictionary<string, CellValue> row in startingRows)
                {
                    if (row == null) throw new ArgumentException("A starting row is missing.", nameof(startingRows));
                    string unknown = row.Keys.FirstOrDefault(h => !headers.Contains(h));
                    if (unknown != null)
                        throw new ArgumentException("A starting row names '" + unknown + "', which is not one of the columns of '" +
                                                    schema.DefaultName + "'.", nameof(startingRows));
                }
            }
            return new TableSheetDraft(schema, startingRows);
        }

        // Each row's values in the columns' order; a column the row does not name is null, which writes a blank cell.
        private static object[,] Values(IReadOnlyList<ColumnDraft> columns,
                                        IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows)
        {
            var values = new object[rows.Count, columns.Count];
            for (int r = 0; r < rows.Count; r++)
            {
                for (int c = 0; c < columns.Count; c++)
                {
                    CellValue cell;
                    if (rows[r].TryGetValue(columns[c].Header, out cell)) values[r, c] = ExcelValues.ToValue2(cell);
                }
            }
            return values;
        }

        /// <summary>
        /// Excel's format of a number column that gives none (#1395): General below 1000, and from there whole, with a separator
        /// between the thousands. One code cannot do both and keep a fraction: Excel shows #,##0.## of 10000 as "10,000.". So a
        /// fraction of a number of 1000 or more is in the cell and the formula bar, and is not shown.
        /// </summary>
        public const string GroupedFormat = "[<1000]General;#,##0";

        private static ColumnDraft Draft(ColumnSpec spec, int column)
        {
            string list = ChoiceLists.Inline(spec.Choices);
            bool number = spec.Type == ColumnType.Number || spec.Type == ColumnType.Integer;
            string format = spec.KeepsTyped ? ResultColumn.TextFormat : spec.NumberFormat ?? (number ? GroupedFormat : null);
            return new ColumnDraft(column, spec.Header, format, spec.Width, list,
                                   choiceListLeftOut: list == null && spec.Choices.Count > 0);
        }
    }
}
