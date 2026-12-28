using System;
using System.Collections.Generic;
using mbi.platform.editing;

namespace mbi.platform.window
{
    /// <summary>A row begun with Add, as its first name goes to the project.</summary>
    public sealed class RowCopied
    {
        internal RowCopied(RowSnapshot source, IReadOnlyDictionary<string, CellValue> values)
        {
            Source = source;
            Values = values;
        }

        /// <summary>The source as read now, or null if it has left the table.</summary>
        public RowSnapshot Source { get; }

        /// <summary>The values being sent, including the new name.</summary>
        public IReadOnlyDictionary<string, CellValue> Values { get; }

        /// <summary>Raised only once the project has written the whole batch.</summary>
        public event Action Written;

        internal void TellWritten() => Written?.Invoke();
    }

    /// <summary>A row to insert in another table in the same step.</summary>
    public sealed class RowBeside
    {
        /// <summary>Gives the destination and the values by header.</summary>
        public RowBeside(string tableId, int position, IReadOnlyDictionary<string, CellValue> values)
        {
            TableId = tableId;
            Position = position;
            Values = values;
        }

        /// <summary>The destination table.</summary>
        public string TableId { get; }

        /// <summary>The position in the table before the batch.</summary>
        public int Position { get; }

        /// <summary>The values by header.</summary>
        public IReadOnlyDictionary<string, CellValue> Values { get; }
    }

    /// <summary>
    /// What a page's fill is asked with (<c>TableEdits.Attach</c>): the table as the service last read it, and the rows
    /// the window sent as <c>InsertRow</c> that the read does not hold yet.
    /// </summary>
    public sealed class NewRowRead
    {
        /// <summary>Creates what one fill is asked with.</summary>
        internal NewRowRead(TableSnapshot table, IReadOnlyList<NewRowPlaced> placed)
        {
            Table = table;
            Placed = placed;
        }

        /// <summary>The table as the service last read it, or <c>null</c> when it holds none.</summary>
        public TableSnapshot Table { get; }

        /// <summary>
        /// The rows this table sent as <c>InsertRow</c> that <see cref="Table"/> does not hold yet, in the order sent: those
        /// still waiting for Excel, and those sent before this row in the same gesture, a paste's. None where the read holds
        /// them all. Each keeps the place it was sent to; a new row's place is counted in the read's rows, where a placed row
        /// at or above it goes first (<see cref="NewRowFill.Position"/>).
        /// </summary>
        public IReadOnlyList<NewRowPlaced> Placed { get; }
    }

    /// <summary>A row the window sent as <c>InsertRow</c> that the read does not hold yet (<see cref="NewRowRead.Placed"/>).</summary>
    public sealed class NewRowPlaced
    {
        /// <summary>Creates one placed row.</summary>
        internal NewRowPlaced(IReadOnlyDictionary<string, CellValue> values, int position)
        {
            Values = values;
            Position = position;
        }

        /// <summary>Every value the row was sent with, the page's filled ones included, by the schema's headers.</summary>
        public IReadOnlyDictionary<string, CellValue> Values { get; }

        /// <summary>
        /// The body position the row was sent to, as <see cref="NewRowFill.Position"/> counts it: in the rows of the read the
        /// row was sent against.
        /// </summary>
        public int Position { get; }
    }

    /// <summary>What a page is asked with as the user deletes rows (<c>TableEdits.Attach</c>).</summary>
    public sealed class RowsDeleted
    {
        internal RowsDeleted(TableSnapshot table, IReadOnlyList<RowSnapshot> deleted, IReadOnlyList<RowSnapshot> left)
        {
            Table = table;
            Deleted = deleted;
            Left = left;
        }

        /// <summary>The table as the service last read it, the deleted rows included.</summary>
        public TableSnapshot Table { get; }

        /// <summary>The rows this gesture deletes.</summary>
        public IReadOnlyList<RowSnapshot> Deleted { get; }

        /// <summary>The rows left, in sheet order.</summary>
        public IReadOnlyList<RowSnapshot> Left { get; }
    }

    /// <summary>One cell a page sets on a row left by a delete (<c>TableEdits.Attach</c>).</summary>
    public sealed class RowSet
    {
        /// <summary>Creates the set of <paramref name="header"/> on <paramref name="row"/>.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="row"/> or <paramref name="header"/> is null.</exception>
        public RowSet(RowSnapshot row, string header, CellValue value)
        {
            Row = row ?? throw new ArgumentNullException(nameof(row));
            Header = header ?? throw new ArgumentNullException(nameof(header));
            Value = value;
        }

        /// <summary>The row, one of <see cref="RowsDeleted.Left"/>.</summary>
        public RowSnapshot Row { get; }

        /// <summary>The column's header.</summary>
        public string Header { get; }

        /// <summary>The value the cell takes.</summary>
        public CellValue Value { get; }
    }

    /// <summary>
    /// What a page gives a row the window adds (<c>TableEdits.Attach</c>): the values of the columns it fills itself,
    /// sent with the row's insert, and the row's place in the table. The row sends nothing until the user types a value.
    /// </summary>
    public sealed class NewRowFill
    {
        /// <summary>Creates the fill of one row.</summary>
        /// <param name="values">
        /// The values by header, matched trimmed and ignoring case. Each is sent as it is given, over a value typed under the
        /// same header.
        /// </param>
        /// <param name="position">
        /// The body position the row goes to, counted from 0 in the rows of the read (<see cref="NewRowRead.Table"/>), as a
        /// batch's places are (<see cref="RowInsert.Position"/>); the read's row count appends. A row the window sent earlier,
        /// to this place or above it, that Excel did not write yet is written first and goes above this row; rows of one
        /// gesture sent to one place go in the order sent. Below 0 or past the table's end, the row goes to its end.
        /// </param>
        /// <exception cref="ArgumentNullException"><paramref name="values"/> is null.</exception>
        public NewRowFill(IReadOnlyDictionary<string, CellValue> values, int position)
        {
            Values = values ?? throw new ArgumentNullException(nameof(values));
            Position = position;
        }

        /// <summary>The values by header, as the page gives them.</summary>
        public IReadOnlyDictionary<string, CellValue> Values { get; }

        /// <summary>
        /// The body position the row goes to, counted from 0 in the rows of the read (<see cref="NewRowRead.Table"/>); below 0
        /// or past the table's end, the row goes to its end.
        /// </summary>
        public int Position { get; }
    }
}
