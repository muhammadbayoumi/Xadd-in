// TableWriteMap.cs: how one write, insert or delete lands on an Excel table, planned from the table as it was read just
// before (SH-4's write half, #139; #1277 part 1, #1278). Pure, so the tests compile it beside TableReadMap.cs;
// ExcelTableStore reads, asks it for a plan, and carries the plan out through COM.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using mbi.platform.editing;
using mbi.platform.hosting;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>One cell to set: its row in the table's body (or in the inserted row), its column in the table, both from 1.</summary>
    internal sealed class TableCellWrite
    {
        public TableCellWrite(int bodyRow, int column, object value2)
        {
            BodyRow = bodyRow;
            Column = column;
            Value2 = value2;
        }

        /// <summary>The row in <c>DataBodyRange</c>, from 1; for an inserted row's cell, always 1 (the new row's own range).</summary>
        public int BodyRow { get; }

        /// <summary>The column in the table, from 1.</summary>
        public int Column { get; }

        /// <summary>What <c>Range.Value2</c> takes (<see cref="ExcelValues.ToValue2"/>).</summary>
        public object Value2 { get; }
    }

    /// <summary>One row to add with <c>ListRows.Add</c>, in the order the plan lists them.</summary>
    internal sealed class TableRowInsert
    {
        public TableRowInsert(int position, bool atEnd, IReadOnlyList<TableCellWrite> cells, bool keepsFormulas = false)
        {
            KeepsFormulas = keepsFormulas;
            Position = position;
            AtEnd = atEnd;
            Cells = cells;
        }

        /// <summary>The <c>ListRows.Add</c> position, from 1, when <see cref="AtEnd"/> is false.</summary>
        public int Position { get; }

        /// <summary>
        /// The row goes under the last one: <c>ListRows.Add</c> is called without a position, the one call that also fills the
        /// empty insert row of a table created with no rows, so the cells under the table do not move (8cf0da8d).
        /// </summary>
        public bool AtEnd { get; }

        /// <summary>
        /// The cells given a value, each with <see cref="TableCellWrite.BodyRow"/> 1. The others are left to Excel, so a
        /// calculated column keeps its formula.
        /// </summary>
        public IReadOnlyList<TableCellWrite> Cells { get; }

        /// <summary>Whether a cell that Excel filled with a formula as it added the row keeps that: see <see cref="RowCells.LeavesFilled"/>.</summary>
        public bool KeepsFormulas { get; }
    }

    /// <summary>
    /// A rectangle of planned cells, set with one <c>Range.Value2</c> array write: its top-left corner in the body (or in the
    /// inserted row), both from 1, and its values as a 0-based [row, column] array.
    /// </summary>
    internal sealed class TableCellBlock
    {
        public TableCellBlock(int bodyRow, int column, object[,] values)
        {
            BodyRow = bodyRow;
            Column = column;
            Values = values;
        }

        /// <summary>The top row, from 1.</summary>
        public int BodyRow { get; }

        /// <summary>The left column, from 1.</summary>
        public int Column { get; }

        /// <summary>The values, [row, column] from 0.</summary>
        public object[,] Values { get; }

        public int Rows => Values.GetLength(0);

        public int Columns => Values.GetLength(1);
    }

    /// <summary>A plan for one store call: what to change, or why nothing may be changed.</summary>
    internal sealed class TableWritePlan
    {
        private static readonly IReadOnlyList<TableCellWrite> NoCells = new ReadOnlyCollection<TableCellWrite>(new TableCellWrite[0]);
        private static readonly IReadOnlyList<TableRowInsert> NoInserts = new ReadOnlyCollection<TableRowInsert>(new TableRowInsert[0]);
        private static readonly IReadOnlyList<int> NoDeletes = new ReadOnlyCollection<int>(new int[0]);
        private static readonly IReadOnlyList<RowRef> NoRows = new ReadOnlyCollection<RowRef>(new RowRef[0]);

        private static readonly IReadOnlyList<ColumnSpec> NoColumns = new ReadOnlyCollection<ColumnSpec>(new ColumnSpec[0]);

        private TableWritePlan(WriteResult refusal, IReadOnlyList<TableCellWrite> cells, IReadOnlyList<TableRowInsert> inserts,
                               IReadOnlyList<int> deletes, IReadOnlyList<RowRef> inserted, IReadOnlyList<ColumnSpec> newColumns = null)
        {
            NewColumns = newColumns ?? NoColumns;
            Refusal = refusal;
            Cells = cells ?? NoCells;
            Inserts = inserts ?? NoInserts;
            Deletes = deletes ?? NoDeletes;
            Inserted = inserted ?? NoRows;
        }

        /// <summary>Why nothing may be changed; <c>null</c> when the plan holds.</summary>
        public WriteResult Refusal { get; }

        /// <summary>
        /// The product's columns that the table lacks and the plan's cells need, in the order they are added behind the table's own (#2643). They are added
        /// before anything else; the cells count them in already.
        /// </summary>
        public IReadOnlyList<ColumnSpec> NewColumns { get; }

        /// <summary>The cells a write sets.</summary>
        public IReadOnlyList<TableCellWrite> Cells { get; }

        /// <summary>The rows an insert adds, in the order they are added.</summary>
        public IReadOnlyList<TableRowInsert> Inserts { get; }

        /// <summary>The <c>ListRows</c> positions a delete removes, from 1, the lowest row first so none moves under another.</summary>
        public IReadOnlyList<int> Deletes { get; }

        /// <summary>The rows an insert adds, as <see cref="WriteResult.Inserted"/> names them.</summary>
        public IReadOnlyList<RowRef> Inserted { get; }

        public static TableWritePlan Refused(WriteResult refusal) => new TableWritePlan(refusal, null, null, null, null);

        public static TableWritePlan ForCells(IReadOnlyList<TableCellWrite> cells, IReadOnlyList<ColumnSpec> newColumns) =>
            new TableWritePlan(null, new ReadOnlyCollection<TableCellWrite>(cells.ToList()), null, null, null, newColumns);

        public static TableWritePlan ForInserts(IReadOnlyList<TableRowInsert> inserts, IReadOnlyList<RowRef> inserted, IReadOnlyList<ColumnSpec> newColumns) =>
            new TableWritePlan(null, null, new ReadOnlyCollection<TableRowInsert>(inserts.ToList()), null,
                               new ReadOnlyCollection<RowRef>(inserted.ToList()), newColumns);

        public static TableWritePlan ForDeletes(IReadOnlyList<int> deletes) =>
            new TableWritePlan(null, null, null, new ReadOnlyCollection<int>(deletes.ToList()), null);
    }

    /// <summary>
    /// Plans a write, an insert or a delete on a table from the table as the store read it just before, keeping
    /// <see cref="ITableStore"/>'s promises as <see cref="ProjectTables"/> keeps them: a row is proved by its key at its
    /// sheet row (else <see cref="WriteOutcome.Moved"/>), a cell by the value the window saw (else
    /// <see cref="WriteOutcome.Conflict"/>), a column by its header, trimmed and ignoring case, the first column winning (else
    /// <see cref="WriteOutcome.Missing"/>). A column of the product that the table lacks comes with its first value
    /// (<see cref="TableWritePlan.NewColumns"/>). A plan that cannot prove all of it changes nothing.
    /// </summary>
    internal static class TableWriteMap
    {
        /// <summary>A write to a workbook the host no longer holds, or that was closed under it.</summary>
        internal static WriteResult Closed { get; } = WriteResult.Fail(WriteOutcome.Missing, "The workbook is closed.");

        /// <summary>Plans a write of cells, all or none.</summary>
        internal static TableWritePlan Write(ReadResult read, TableSchema schema, IReadOnlyList<CellWrite> writes)
        {
            if (read == null) throw new ArgumentNullException(nameof(read));
            if (schema == null) throw new ArgumentNullException(nameof(schema));
            if (writes == null) throw new ArgumentNullException(nameof(writes));
            if (!read.Found) return TableWritePlan.Refused(NotRead(read));

            TableSnapshot table = read.Snapshot;
            var cells = new List<TableCellWrite>();
            var more = new List<ColumnSpec>();
            foreach (CellWrite write in writes)
            {
                if (write == null) throw new ArgumentException("A write is missing.", nameof(writes));
                RowSnapshot row;
                WriteResult refused = Prove(table, write.Row, out row);
                if (refused != null) return TableWritePlan.Refused(refused);
                int column = ColumnOf(table, write.Header);
                ColumnSpec missing = column < 0 ? schema.ColumnToAdd(write.Header) : null;
                if (column < 0 && missing == null) return TableWritePlan.Refused(NoColumn(write.Header));
                if (missing != null ? !write.Expected.IsBlank : row[write.Header] != write.Expected)
                {
                    return TableWritePlan.Refused(WriteResult.Fail(WriteOutcome.Conflict, "'" + write.Header + "' on row " +
                        Number(write.Row.SheetRow) + " no longer holds the value the window saw."));
                }
                if (missing != null)
                {
                    if (write.Value.IsBlank) continue;
                    column = PlaceOf(table, missing, more);
                }
                if (write.IsHeld && table.HoldsFormula(write.Row.SheetRow, column))
                {
                    // It came since the project looked, as from a macro. Its value can be the same.
                    return TableWritePlan.Refused(WriteResult.Fail(WriteOutcome.Conflict, "'" + write.Header + "' on row " + Number(write.Row.SheetRow) + " holds a formula by now."));
                }
                cells.Add(new TableCellWrite(write.Row.SheetRow - table.HeaderRow, column + 1, Value2Of(write.Value, write.IsHeld, schema.FindColumn(write.Header))));
            }
            return TableWritePlan.ForCells(cells, more);
        }

        /// <summary>
        /// Plans an insert at a body position counted from 0 (the table's body as read, blank rows included). A value under a column of the product that the
        /// table lacks brings it; one under another header the table lacks is dropped. Only the cells given a value are written.
        /// </summary>
        internal static TableWritePlan Insert(ReadResult read, TableSchema schema, int position,
                                              IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows)
        {
            if (read == null) throw new ArgumentNullException(nameof(read));
            if (schema == null) throw new ArgumentNullException(nameof(schema));
            if (rows == null) throw new ArgumentNullException(nameof(rows));
            if (!read.Found) return TableWritePlan.Refused(NotRead(read));

            TableSnapshot table = read.Snapshot;
            int body = table.BodyRowCount;
            if (position < 0 || position > body)
                return TableWritePlan.Refused(WriteResult.Fail(WriteOutcome.Missing, "The table has no body position " + Number(position) + "."));

            var inserts = new List<TableRowInsert>();
            var inserted = new List<RowRef>();
            var more = new List<ColumnSpec>();
            for (int i = 0; i < rows.Count; i++)
            {
                IReadOnlyDictionary<string, CellValue> values = rows[i];
                if (values == null) throw new ArgumentException("A row is missing.", nameof(rows));

                // The value each of the table's columns takes, the first column under a header winning, as a read matches them.
                var kept = new Dictionary<string, CellValue>(StringComparer.OrdinalIgnoreCase);
                var cells = new List<TableCellWrite>();
                foreach (KeyValuePair<string, CellValue> value in values)
                {
                    if (value.Key == null) throw new ArgumentException("A header is missing.", nameof(rows));
                    int column = ColumnOf(table, value.Key);
                    ColumnSpec missing = column < 0 && !value.Value.IsBlank ? schema.ColumnToAdd(value.Key) : null;
                    if (missing != null) column = PlaceOf(table, missing, more);
                    string header = missing?.Header ?? (column < 0 ? null : table.Headers[column]);
                    if (header == null || kept.ContainsKey(header)) continue;
                    kept.Add(header, value.Value);
                    if (!value.Value.IsBlank) cells.Add(new TableCellWrite(1, column + 1, Value2Of(value.Value, values is RowCells, schema.FindColumn(value.Key))));
                }

                foreach ((int column, CellValue value) in RowCells.NamelessOf(values, table.Headers))
                    cells.Add(new TableCellWrite(1, column + 1, Value2Of(value, true, null)));

                int at = position + i;
                int sheetRow = table.HeaderRow + 1 + at;
                inserts.Add(new TableRowInsert(at + 1, position == body, new ReadOnlyCollection<TableCellWrite>(cells), values is RowCells held && held.LeavesFilled));
                inserted.Add(new RowRef(TableReading.KeyOf(schema, kept), sheetRow));
            }
            return TableWritePlan.ForInserts(inserts, inserted, more);
        }

        // What a cell held, such as a deleted row's that comes back, has each text written as the text it was, in any column: Excel would read a 1-01
        // as a date (#2010).
        private static object Value2Of(CellValue value, bool isHeld, ColumnSpec spec) =>
            isHeld && value.Kind == CellKind.Text && !value.IsBlank ? "'" + value.Text : ToValue2(value, spec);

        /// <summary>What of a row's cells is written where Excel filled some with a formula as it added the row: those it left.</summary>
        /// <param name="cells">The planned cells of the row.</param>
        /// <param name="filled">Whether a column, counted from 0, has one.</param>
        internal static IReadOnlyList<TableCellWrite> Beside(IReadOnlyList<TableCellWrite> cells, Func<int, bool> filled) => cells.Where(cell => !filled(cell.Column - 1)).ToList();

        /// <summary>Plans a delete of rows, all or none, the lowest first.</summary>
        internal static TableWritePlan Delete(ReadResult read, TableSchema schema, IReadOnlyList<RowRef> rows)
        {
            if (read == null) throw new ArgumentNullException(nameof(read));
            if (schema == null) throw new ArgumentNullException(nameof(schema));
            if (rows == null) throw new ArgumentNullException(nameof(rows));
            if (!read.Found) return TableWritePlan.Refused(NotRead(read));

            TableSnapshot table = read.Snapshot;
            var positions = new SortedSet<int>();
            foreach (RowRef row in rows)
            {
                if (row == null) throw new ArgumentException("A row is missing.", nameof(rows));
                RowSnapshot found;
                WriteResult refused = Prove(table, row, out found);
                if (refused != null) return TableWritePlan.Refused(refused);
                positions.Add(row.SheetRow - table.HeaderRow);
            }
            return TableWritePlan.ForDeletes(positions.Reverse().ToList());
        }

        /// <summary>
        /// What <c>Range.Value2</c> is given for a value (<see cref="ExcelValues.ToValue2"/>), with text Excel would not keep as
        /// typed written as text: a text that starts with <c>=</c>, <c>+</c>, <c>-</c> or <c>@</c> and is not a finite number, which
        /// Excel would read as a formula (and refuse for good when it is a bad one, <see cref="ExcelRefusals.OutcomeOf"/>), or
        /// one that starts with an apostrophe, which Excel would drop. It gets a leading apostrophe, Excel's mark for text, which
        /// a read does not give back, so the cell reads as the text the window wrote. In a text column every text gets it:
        /// Excel would read a name such as 1-01 as a date and 007 as 7, by rules that follow the computer's region (#1768).
        /// </summary>
        /// <param name="value">The value.</param>
        /// <param name="spec">Its column, or <c>null</c> when the schema has none under that header.</param>
        internal static object ToValue2(CellValue value, ColumnSpec spec = null)
        {
            // An error's Int32 is what a read gives. Written back it is a number, -2146826246 for #N/A; its wrapper is the error (#2010).
            if (value.Kind == CellKind.Error) return new ErrorWrapper((int)ExcelValues.ToValue2(value));
            object value2 = ExcelValues.ToValue2(value);
            string text = value2 as string;
            if (string.IsNullOrEmpty(text)) return value2;
            if (spec != null && spec.Type == ColumnType.Text) return "'" + text;
            char first = text[0];
            if (first == '\'') return "'" + text;
            if (first != '=' && first != '+' && first != '-' && first != '@') return value2;
            double number;
            // Infinity and NaN parse here but are no number of Excel's, so "-Infinity" would be read as a formula.
            if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number) &&
                !double.IsInfinity(number) && !double.IsNaN(number)) return value2;
            return "'" + text;
        }

        /// <summary>
        /// The planned cells as rectangles, each one <c>Range.Value2</c> write: the cells of a row in runs of next columns,
        /// and runs of the same columns on next rows joined, so a rectangular paste is one block. A cell planned twice takes
        /// its last value, as writing them one by one would leave it. Blank columns between runs are never written, so a
        /// calculated column an insert skips keeps its formula.
        /// </summary>
        internal static IReadOnlyList<TableCellBlock> Blocks(IReadOnlyList<TableCellWrite> cells)
        {
            if (cells == null) throw new ArgumentNullException(nameof(cells));

            var last = new Dictionary<long, TableCellWrite>();
            foreach (TableCellWrite cell in cells) last[Place(cell.BodyRow, cell.Column)] = cell;
            List<TableCellWrite> ordered = last.Values.OrderBy(c => c.BodyRow).ThenBy(c => c.Column).ToList();

            // Runs of next columns in one row: row, first column, values.
            var runs = new List<KeyValuePair<TableCellWrite, List<object>>>();
            foreach (TableCellWrite cell in ordered)
            {
                if (runs.Count > 0)
                {
                    KeyValuePair<TableCellWrite, List<object>> run = runs[runs.Count - 1];
                    if (run.Key.BodyRow == cell.BodyRow && run.Key.Column + run.Value.Count == cell.Column)
                    {
                        run.Value.Add(cell.Value2);
                        continue;
                    }
                }
                runs.Add(new KeyValuePair<TableCellWrite, List<object>>(cell, new List<object> { cell.Value2 }));
            }

            // Runs of the same columns on next rows make one block.
            var blocks = new List<KeyValuePair<TableCellWrite, List<List<object>>>>();
            var open = new Dictionary<long, int>();
            foreach (KeyValuePair<TableCellWrite, List<object>> run in runs)
            {
                long span = Place(run.Key.Column, run.Value.Count);
                int index;
                if (open.TryGetValue(span, out index))
                {
                    KeyValuePair<TableCellWrite, List<List<object>>> block = blocks[index];
                    if (block.Key.BodyRow + block.Value.Count == run.Key.BodyRow)
                    {
                        block.Value.Add(run.Value);
                        continue;
                    }
                }
                open[span] = blocks.Count;
                blocks.Add(new KeyValuePair<TableCellWrite, List<List<object>>>(run.Key, new List<List<object>> { run.Value }));
            }

            var result = new List<TableCellBlock>(blocks.Count);
            foreach (KeyValuePair<TableCellWrite, List<List<object>>> block in blocks)
            {
                var values = new object[block.Value.Count, block.Value[0].Count];
                for (int r = 0; r < block.Value.Count; r++)
                    for (int c = 0; c < block.Value[r].Count; c++)
                        values[r, c] = block.Value[r][c];
                result.Add(new TableCellBlock(block.Key.BodyRow, block.Key.Column, values));
            }
            return new ReadOnlyCollection<TableCellBlock>(result);
        }

        private static long Place(int a, int b) => ((long)a << 32) | (uint)b;

        /// <summary>
        /// A call that ended in a COM error: a code that means the workbook was closed under it is <see cref="Closed"/>; any
        /// other goes through <see cref="ExcelRefusals.OutcomeOf"/>, <paramref name="lockedCell"/> saying whether a target
        /// cell is locked on a protected sheet (Busy and Locked wait; they are not errors).
        /// </summary>
        internal static WriteResult Error(int hresult, bool lockedCell)
        {
            if (AnchorRules.MeansClosed(hresult)) return Closed;
            WriteOutcome outcome = ExcelRefusals.OutcomeOf(hresult, lockedCell);
            return WriteResult.Fail(outcome, "Excel refused the write (0x" + hresult.ToString("X8", CultureInfo.InvariantCulture) + ").");
        }

        /// <summary>A write to locked cells of a protected sheet, or an insert or delete on one: it waits until it is unprotected.</summary>
        internal static WriteResult Locked(string sheetName) =>
            WriteResult.Fail(WriteOutcome.Locked, "The sheet '" + sheetName + "' is protected.");

        /// <summary>
        /// A column that the table lacks has no room. Excel moves what stands to the right of a table, in the table's rows only: a list beside it would be torn
        /// apart, and another table is refused with the code of a busy Excel (<see cref="ExcelRefusals"/>), so that the edit would wait for good.
        /// </summary>
        internal static WriteResult NoRoom(string header, string sheetName) => WriteResult.Fail(WriteOutcome.NoColumn,
            "The column '" + header + "' has no room on the sheet '" + sheetName + "': something stands to the right of the table, or the sheet ends there. Make room, then try again.");

        /// <summary>
        /// Whether Excel takes a plan's rows now. Under the table's own filter it takes none out, and lets them in at the table's end only (#2697, seen in Excel on 2026-12-29).
        /// Under any other filter on the sheet it takes ours out, and the rows at the same height out of a table beside it too, without a word (#3209, seen on 2026-12-30).
        /// </summary>
        /// <param name="plan">What is to go in.</param>
        /// <param name="isTableFiltered">Whether the table's own filter hides rows. Asked only where it decides.</param>
        /// <param name="isSheetFiltered">Whether any filter on the sheet hides rows, the table's own among them. Asked only where it decides.</param>
        internal static bool TakesRows(TableWritePlan plan, Func<bool> isTableFiltered, Func<bool> isSheetFiltered)
        {
            if (plan.Deletes.Count > 0) return !isSheetFiltered();
            return plan.Inserts.All(insert => insert.AtEnd) || !isTableFiltered();
        }

        /// <summary>
        /// A filter is on, and what was asked for would not go in right (#2697): cells of several rows at once, some hidden and some not, a row to delete, or one to add
        /// above the end. Nothing was written.
        /// </summary>
        /// <param name="sheetName">The table's sheet.</param>
        internal static WriteResult RowsHidden(string sheetName) => WriteResult.Fail(WriteOutcome.RowsHidden,
            "The sheet '" + sheetName + "' is filtered in Excel, so this could go into the wrong rows. Clear the filters on that sheet, then try again.");

        /// <summary>Excel refused to add a column, and gives no reason.</summary>
        internal static WriteResult NotAdded(string header, string sheetName) => WriteResult.Fail(WriteOutcome.NoColumn,
            "Excel did not add the column '" + header + "' on the sheet '" + sheetName + "'. If a cell is being edited there, finish it. If cells to the right of the table are merged, unmerge them. Then try again.");

        // A table not read: its read's outcome and detail.
        private static WriteResult NotRead(ReadResult read) => WriteResult.Fail(read.Outcome, read.Detail);

        // The row still holding its key at its sheet row; otherwise Moved.
        private static WriteResult Prove(TableSnapshot table, RowRef row, out RowSnapshot found)
        {
            found = table.Rows.FirstOrDefault(r => r.SheetRow == row.SheetRow);
            if (found != null && TableReading.KeyComparer.Equals(found.Key, row.Key)) return null;
            found = null;
            return WriteResult.Fail(WriteOutcome.Moved, "The key '" + TableReading.DisplayKey(row.Key) + "' is no longer on row " +
                                                        Number(row.SheetRow) + ".");
        }

        // The first of the table's columns under a header, trimmed and ignoring case; -1 when none.
        private static int ColumnOf(TableSnapshot table, string header)
        {
            string wanted = header.Trim();
            for (int c = 0; c < table.Headers.Count; c++)
            {
                if (string.Equals(table.Headers[c], wanted, StringComparison.OrdinalIgnoreCase)) return c;
            }
            return -1;
        }

        // Where a column that the table lacks comes to stand, from 0: behind the table's own. It is put among those to add.
        private static int PlaceOf(TableSnapshot table, ColumnSpec missing, List<ColumnSpec> more)
        {
            if (!more.Contains(missing)) more.Add(missing);
            return table.Headers.Count + more.IndexOf(missing);
        }

        private static WriteResult NoColumn(string header) =>
            WriteResult.Fail(WriteOutcome.Missing, "The table has no column '" + header + "'.");

        private static string Number(int number) => number.ToString(CultureInfo.InvariantCulture);
    }
}
