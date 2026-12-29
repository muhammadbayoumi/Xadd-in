using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace mbi.platform.editing
{
    /// <summary>A row as a snapshot saw it: its key and its sheet row (design 3.6.3, 3.6.4 step 3).</summary>
    public sealed class RowRef
    {
        /// <summary>Creates a row reference; the key may be "" for a row without one.</summary>
        public RowRef(string key, int sheetRow)
        {
            if (sheetRow < 1 || sheetRow > RawTable.LastSheetRow) throw new ArgumentOutOfRangeException(nameof(sheetRow));
            Key = key ?? throw new ArgumentNullException(nameof(key));
            SheetRow = sheetRow;
        }

        /// <summary>The row's key, compared with <see cref="TableReading.KeyComparer"/>.</summary>
        public string Key { get; }

        /// <summary>The row's number on the sheet, counted from 1.</summary>
        public int SheetRow { get; }
    }

    /// <summary>One cell to write, with the value the snapshot saw in it, so the store can prove nothing changed it (SR-e).</summary>
    public sealed class CellWrite
    {
        /// <summary>Creates a cell write.</summary>
        /// <param name="row">The row, as the snapshot saw it.</param>
        /// <param name="header">The column's header.</param>
        /// <param name="expected">The value the snapshot saw in the cell.</param>
        /// <param name="value">The value to write.</param>
        /// <param name="isHeld">Whether the value is one that a cell held, and not what somebody typed: <see cref="IsHeld"/>.</param>
        public CellWrite(RowRef row, string header, CellValue expected, CellValue value, bool isHeld = false)
        {
            IsHeld = isHeld;
            Row = row ?? throw new ArgumentNullException(nameof(row));
            Header = header ?? throw new ArgumentNullException(nameof(header));
            Expected = expected;
            Value = value;
        }

        /// <summary>The row, as the snapshot saw it.</summary>
        public RowRef Row { get; }

        /// <summary>The column's header, matched trimmed and ignoring case.</summary>
        public string Header { get; }

        /// <summary>The value the snapshot saw in the cell.</summary>
        public CellValue Expected { get; }

        /// <summary>The value to write.</summary>
        public CellValue Value { get; }

        /// <summary>Whether a text is written as the text it is in any column, as a deleted row's that comes back is: a spreadsheet program would read 007 as 7.</summary>
        public bool IsHeld { get; }
    }

    /// <summary>How a store call ended (design 3.6.1, 3.6.4).</summary>
    public enum WriteOutcome
    {
        /// <summary>Done: written, or for a read, read.</summary>
        Written,

        /// <summary>
        /// Excel refused the call because it was busy: a cell being edited, a calculation, a modal dialog. The edit waits,
        /// with no timer (design 3.6.4 step 5); <see cref="ExcelRefusals.OutcomeOf"/> maps the codes.
        /// </summary>
        Busy,

        /// <summary>A locked cell on a protected sheet; the edit waits until the sheet is unprotected or the edit discarded.</summary>
        Locked,

        /// <summary>A row's key is no longer at the sheet row the snapshot saw (a sort): read again once and retry.</summary>
        Moved,

        /// <summary>A cell no longer holds the value the snapshot saw: read again and report a conflict, never overwrite.</summary>
        Conflict,

        /// <summary>The table, a header or a row is gone.</summary>
        Missing,

        /// <summary>Anything else; the detail says what.</summary>
        Failed,

        /// <summary>A workbook's file cannot be saved to: it is read-only.</summary>
        ReadOnly,

        /// <summary>
        /// A column that the table lacks, and the value needs, could not be added to it (#2643): something stands in its way. The detail says what helps,
        /// in words for the user. It never waits: nothing would end that by itself.
        /// </summary>
        NoColumn,

        /// <summary>
        /// Rows of the table are hidden while a filter is on, and Excel would give the values to other rows, or takes no row in or out (#2697). Nothing was
        /// written. The detail says what helps, in words for the user. It never waits, as <see cref="NoColumn"/>.
        /// </summary>
        RowsHidden,
    }

    /// <summary>The end of a write, insert or delete.</summary>
    public sealed class WriteResult
    {
        private static readonly IReadOnlyList<RowRef> NoRows = new ReadOnlyCollection<RowRef>(new RowRef[0]);

        private WriteResult(WriteOutcome outcome, string detail, IReadOnlyList<RowRef> inserted)
        {
            Outcome = outcome;
            Detail = detail;
            Inserted = inserted;
        }

        /// <summary>A call that wrote what it was given.</summary>
        public static WriteResult Written { get; } = new WriteResult(WriteOutcome.Written, null, NoRows);

        /// <summary>A call that ended as one that wrote, where the program did not say that it did: another look tells.</summary>
        public static WriteResult WrittenUnseen { get; } = new WriteResult(WriteOutcome.Written, "The program did not say that it did it.", NoRows);

        /// <summary>How the call ended.</summary>
        public WriteOutcome Outcome { get; }

        /// <summary>A sentence for the log; <c>null</c> when written, but <see cref="WrittenUnseen"/>.</summary>
        public string Detail { get; }

        /// <summary>The rows an insert added, in order; empty for any other call.</summary>
        public IReadOnlyList<RowRef> Inserted { get; }

        /// <summary>An insert that added these rows.</summary>
        public static WriteResult WrittenRows(IReadOnlyList<RowRef> inserted)
        {
            if (inserted == null) throw new ArgumentNullException(nameof(inserted));
            return new WriteResult(WriteOutcome.Written, null, new ReadOnlyCollection<RowRef>(new List<RowRef>(inserted)));
        }

        /// <summary>A call that changed nothing, and why.</summary>
        public static WriteResult Fail(WriteOutcome outcome, string detail)
        {
            if (outcome == WriteOutcome.Written) throw new ArgumentException("A failure needs an outcome other than Written.", nameof(outcome));
            return new WriteResult(outcome, detail, NoRows);
        }
    }

    /// <summary>The end of a read: the snapshot, or why there is none.</summary>
    public sealed class ReadResult
    {
        private ReadResult(WriteOutcome outcome, TableSnapshot snapshot, string detail)
        {
            Outcome = outcome;
            Snapshot = snapshot;
            Detail = detail;
        }

        /// <summary><see cref="WriteOutcome.Written"/> when read; otherwise Busy, Missing or Failed.</summary>
        public WriteOutcome Outcome { get; }

        /// <summary>Whether the table was read.</summary>
        public bool Found => Snapshot != null;

        /// <summary>The table as it was read; <c>null</c> when it was not.</summary>
        public TableSnapshot Snapshot { get; }

        /// <summary>A sentence for the log; <c>null</c> when read.</summary>
        public string Detail { get; }

        /// <summary>A table that was read.</summary>
        public static ReadResult Of(TableSnapshot snapshot) =>
            new ReadResult(WriteOutcome.Written, snapshot ?? throw new ArgumentNullException(nameof(snapshot)), null);

        /// <summary>A table that was not read, and why.</summary>
        public static ReadResult Fail(WriteOutcome outcome, string detail)
        {
            if (outcome == WriteOutcome.Written) throw new ArgumentException("A failure needs an outcome other than Written.", nameof(outcome));
            return new ReadResult(outcome, null, detail);
        }
    }

    /// <summary>
    /// Reads a module's tables where they live, and changes nothing (design 3.6.3). It is the read half of
    /// <see cref="ITableStore"/>, on its own so a window can show the tables before the store's writes exist (SH-4's read
    /// slice, #139; RebarX R4, #310). Every member runs on the host's thread.
    /// </summary>
    public interface ITableReader
    {
        /// <summary>Reads a table: one header read, one body read, one formula flag (design 3.6.3).</summary>
        ReadResult Read(TableSchema schema);
    }

    /// <summary>
    /// Where a module's tables live: the workbook for the host, memory for the gallery and the tests (design 3.6.1). Each
    /// write is proved before it is made, and a call that cannot prove all of it changes nothing (3.6.4 step 3). Every
    /// member runs on the host's thread.
    /// </summary>
    public interface ITableStore : ITableReader
    {
        /// <summary>
        /// Writes cells, all or none. Each row must still have its key at its sheet row (else <see cref="WriteOutcome.Moved"/>),
        /// each header must be one of the table's (else <see cref="WriteOutcome.Missing"/>), and each cell must still hold its
        /// expected value (else <see cref="WriteOutcome.Conflict"/>). A column of the product that the table lacks
        /// (<see cref="TableSchema.ColumnToAdd"/>) holds nothing, and comes with its first value that is not blank, as the table's last (#2643).
        /// </summary>
        WriteResult Write(TableSchema schema, IReadOnlyList<CellWrite> writes);

        /// <summary>
        /// Inserts rows at a body position counted from 0. A value under a column of the product that the table lacks brings it, as in
        /// <see cref="Write"/>; one under any other header the table lacks is dropped. A row that is a
        /// <see cref="RowCells"/> also brings its nameless cells, each to its own column (<see cref="RowCells.NamelessOf"/>).
        /// </summary>
        WriteResult InsertRows(TableSchema schema, int position, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows);

        /// <summary>Deletes rows, all or none; each must still have its key at its sheet row (else <see cref="WriteOutcome.Moved"/>).</summary>
        WriteResult DeleteRows(TableSchema schema, IReadOnlyList<RowRef> rows);
    }

    /// <summary>
    /// A store whose tables can be closed to rows for a time, as Excel's under a filter (#2697). It is asked before the first write of an edit of several calls that adds or deletes
    /// rows and changes cells too, so that the edit goes in whole or not at all. A store that is not one takes rows always.
    /// </summary>
    public interface IRowGate
    {
        /// <summary>Whether a table takes rows in or out now: <see cref="WriteOutcome.Written"/>, or why not. It changes nothing.</summary>
        /// <param name="schema">The table.</param>
        /// <param name="isAtEnd">Whether the rows are only added, and all at the table's end.</param>
        WriteResult CanChangeRows(TableSchema schema, bool isAtEnd);
    }
}
