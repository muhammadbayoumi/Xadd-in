// TableWriteMap.cs: how one write, insert or delete lands on an Excel table, planned from the table as it was read just
// before (SH-4's write half, #139; #1277 part 1, #1278). Pure, so the tests compile it beside TableReadMap.cs;
// ExcelTableStore reads, asks it for a plan, and carries the plan out through COM.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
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
        public TableRowInsert(int position, bool atEnd, bool intoInsertRow, int sheetRow, IReadOnlyList<TableCellWrite> cells)
        {
            Position = position;
            AtEnd = atEnd;
            IntoInsertRow = intoInsertRow;
            SheetRow = sheetRow;
            Cells = cells;
        }

        /// <summary>The <c>ListRows.Add</c> position, from 1, when <see cref="AtEnd"/> is false.</summary>
        public int Position { get; }

        /// <summary>
        /// The row goes under the last one: <c>ListRows.Add</c> is called without a position, the one call that also fills a
        /// table's insert row (8cf0da8d).
        /// </summary>
        public bool AtEnd { get; }

        /// <summary>
        /// The table has no data row, so the new row takes the empty insert row a table created with no rows shows, and the
        /// cells under the table do not move (8cf0da8d).
        /// </summary>
        public bool IntoInsertRow { get; }

        /// <summary>The sheet row the new row ends on.</summary>
        public int SheetRow { get; }

        /// <summary>
        /// The cells given a value, each with <see cref="TableCellWrite.BodyRow"/> 1. The others are left to Excel, so a
        /// calculated column keeps its formula.
        /// </summary>
        public IReadOnlyList<TableCellWrite> Cells { get; }
    }

    /// <summary>A plan for one store call: what to change, or why nothing may be changed.</summary>
    internal sealed class TableWritePlan
    {
        private static readonly IReadOnlyList<TableCellWrite> NoCells = new ReadOnlyCollection<TableCellWrite>(new TableCellWrite[0]);
        private static readonly IReadOnlyList<TableRowInsert> NoInserts = new ReadOnlyCollection<TableRowInsert>(new TableRowInsert[0]);
        private static readonly IReadOnlyList<int> NoDeletes = new ReadOnlyCollection<int>(new int[0]);
        private static readonly IReadOnlyList<RowRef> NoRows = new ReadOnlyCollection<RowRef>(new RowRef[0]);

        private TableWritePlan(WriteResult refusal, IReadOnlyList<TableCellWrite> cells, IReadOnlyList<TableRowInsert> inserts,
                               IReadOnlyList<int> deletes, IReadOnlyList<RowRef> inserted)
        {
            Refusal = refusal;
            Cells = cells ?? NoCells;
            Inserts = inserts ?? NoInserts;
            Deletes = deletes ?? NoDeletes;
            Inserted = inserted ?? NoRows;
        }

        /// <summary>Why nothing may be changed; <c>null</c> when the plan holds.</summary>
        public WriteResult Refusal { get; }

        /// <summary>The cells a write sets.</summary>
        public IReadOnlyList<TableCellWrite> Cells { get; }

        /// <summary>The rows an insert adds, in the order they are added.</summary>
        public IReadOnlyList<TableRowInsert> Inserts { get; }

        /// <summary>The <c>ListRows</c> positions a delete removes, from 1, the lowest row first so none moves under another.</summary>
        public IReadOnlyList<int> Deletes { get; }

        /// <summary>The rows an insert adds, as <see cref="WriteResult.Inserted"/> names them.</summary>
        public IReadOnlyList<RowRef> Inserted { get; }

        public static TableWritePlan Refused(WriteResult refusal) => new TableWritePlan(refusal, null, null, null, null);

        public static TableWritePlan ForCells(IReadOnlyList<TableCellWrite> cells) =>
            new TableWritePlan(null, new ReadOnlyCollection<TableCellWrite>(cells.ToList()), null, null, null);

        public static TableWritePlan ForInserts(IReadOnlyList<TableRowInsert> inserts, IReadOnlyList<RowRef> inserted) =>
            new TableWritePlan(null, null, new ReadOnlyCollection<TableRowInsert>(inserts.ToList()), null,
                               new ReadOnlyCollection<RowRef>(inserted.ToList()));

        public static TableWritePlan ForDeletes(IReadOnlyList<int> deletes) =>
            new TableWritePlan(null, null, null, new ReadOnlyCollection<int>(deletes.ToList()), null);
    }

    /// <summary>
    /// Plans a write, an insert or a delete on a table from the table as the store read it just before, keeping
    /// <see cref="ITableStore"/>'s promises as <see cref="InMemoryTableStore"/> keeps them: a row is proved by its key at its
    /// sheet row (else <see cref="WriteOutcome.Moved"/>), a cell by the value the window saw (else
    /// <see cref="WriteOutcome.Conflict"/>), a column by its header, trimmed and ignoring case, the first column winning (else
    /// <see cref="WriteOutcome.Missing"/>). A plan that cannot prove all of it changes nothing.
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
            foreach (CellWrite write in writes)
            {
                if (write == null) throw new ArgumentException("A write is missing.", nameof(writes));
                RowSnapshot row;
                WriteResult refused = Prove(table, write.Row, out row);
                if (refused != null) return TableWritePlan.Refused(refused);
                int column = ColumnOf(table, write.Header);
                if (column < 0) return TableWritePlan.Refused(NoColumn(write.Header));
                if (row[write.Header] != write.Expected)
                {
                    return TableWritePlan.Refused(WriteResult.Fail(WriteOutcome.Conflict, "'" + write.Header + "' on row " +
                        Number(write.Row.SheetRow) + " no longer holds the value the window saw."));
                }
                cells.Add(new TableCellWrite(write.Row.SheetRow - table.HeaderRow, column + 1, ExcelValues.ToValue2(write.Value)));
            }
            return TableWritePlan.ForCells(cells);
        }

        /// <summary>
        /// Plans an insert at a body position counted from 0 (the table's body as read, blank rows included); values under
        /// headers the table lacks are dropped, and only the cells given a value are written.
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
                    if (column < 0 || kept.ContainsKey(table.Headers[column])) continue;
                    kept.Add(table.Headers[column], value.Value);
                    if (!value.Value.IsBlank) cells.Add(new TableCellWrite(1, column + 1, ExcelValues.ToValue2(value.Value)));
                }

                int at = position + i;
                int sheetRow = table.HeaderRow + 1 + at;
                inserts.Add(new TableRowInsert(at + 1, position == body, body == 0 && i == 0, sheetRow,
                                               new ReadOnlyCollection<TableCellWrite>(cells)));
                inserted.Add(new RowRef(TableReading.KeyOf(schema, kept), sheetRow));
            }
            return TableWritePlan.ForInserts(inserts, inserted);
        }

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

        private static WriteResult NoColumn(string header) =>
            WriteResult.Fail(WriteOutcome.Missing, "The table has no column '" + header + "'.");

        private static string Number(int number) => number.ToString(CultureInfo.InvariantCulture);
    }
}
