using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace mbi.platform.editing
{
    /// <summary>A cell an edit sets: the row as the snapshot showed it, the column, and the new value.</summary>
    public sealed class CellSet
    {
        internal CellSet(string tableId, RowRef row, string header, CellValue value)
        {
            TableId = tableId;
            Row = row;
            Header = header;
            Value = value;
        }

        /// <summary>The schema's table id.</summary>
        public string TableId { get; }

        /// <summary>The row, by its key and its sheet row in <see cref="EditService.Current"/>.</summary>
        public RowRef Row { get; }

        /// <summary>The column's header, as the schema names it.</summary>
        public string Header { get; }

        /// <summary>The value to write.</summary>
        public CellValue Value { get; }
    }

    /// <summary>A row an edit inserts.</summary>
    public sealed class RowInsert
    {
        internal RowInsert(string tableId, int position, IReadOnlyDictionary<string, CellValue> values)
        {
            TableId = tableId;
            Position = position;
            Values = values;
        }

        /// <summary>The schema's table id.</summary>
        public string TableId { get; }

        /// <summary>
        /// The body position the row goes to, counted from 0 in the snapshot the batch was built on
        /// (<see cref="TableSnapshot.BodyRowCount"/> appends); the row goes before the row that sat there.
        /// </summary>
        public int Position { get; }

        /// <summary>The row's values by header; a header left out starts blank.</summary>
        public IReadOnlyDictionary<string, CellValue> Values { get; }
    }

    /// <summary>A row an edit deletes.</summary>
    public sealed class RowDelete
    {
        internal RowDelete(string tableId, RowRef row)
        {
            TableId = tableId;
            Row = row;
        }

        /// <summary>The schema's table id.</summary>
        public string TableId { get; }

        /// <summary>The row, by its key and its sheet row in <see cref="EditService.Current"/>.</summary>
        public RowRef Row { get; }
    }

    /// <summary>
    /// One user gesture (a cell, a paste, a fix, an insert, a delete): one undo step, written all at once (design 3.6.4).
    /// Rows are addressed by key and sheet row together, as <see cref="EditService.Current"/> shows them, so rows that
    /// share a blank or repeated key are told apart (#542). Every row is addressed as it was before the batch: a batch that
    /// renumbers keys sets each row's new key on the row as it was.
    /// </summary>
    public sealed class EditBatch
    {
        private readonly List<CellSet> _sets = new List<CellSet>();
        private readonly List<RowInsert> _inserts = new List<RowInsert>();
        private readonly List<RowDelete> _deletes = new List<RowDelete>();

        // Where each cell already set sits in _sets, so a paste of many cells stays linear (#555 gate).
        private readonly Dictionary<string, int> _setAt = new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>Creates an empty batch; the description names the gesture for undo and the log.</summary>
        public EditBatch(string description)
        {
            Description = description ?? throw new ArgumentNullException(nameof(description));
        }

        /// <summary>The gesture, as the undo list and the log name it.</summary>
        public string Description { get; }

        /// <summary>The cells to set, in the order first set; a cell set twice holds the later value.</summary>
        public IReadOnlyList<CellSet> Sets => new ReadOnlyCollection<CellSet>(_sets);

        /// <summary>The rows to insert, in order.</summary>
        public IReadOnlyList<RowInsert> Inserts => new ReadOnlyCollection<RowInsert>(_inserts);

        /// <summary>The rows to delete, in order.</summary>
        public IReadOnlyList<RowDelete> Deletes => new ReadOnlyCollection<RowDelete>(_deletes);

        /// <summary>
        /// Whether each table's rows are deleted before its cells are set, for cells that are right only once the rows are gone,
        /// such as the new numbers of the rows left (#1769): where Excel does not take the delete, they are not set. Otherwise the
        /// cells go first. An undo and a redo of the batch set the cells first, which their check for changes by hand rests on.
        /// </summary>
        internal bool DeletesFirst { get; set; }

        // Cell sets in other tables must succeed together with this table's edit.
        internal string PrimaryTable { get; set; }

        /// <summary>Whether the batch changes nothing.</summary>
        public bool IsEmpty => _sets.Count == 0 && _inserts.Count == 0 && _deletes.Count == 0;

        /// <summary>Sets one cell. Setting a cell again replaces the earlier value (#542 item 3).</summary>
        public EditBatch Set(string tableId, RowRef row, string header, CellValue value)
        {
            SetCell(tableId, row, header, value);
            return this;
        }

        /// <summary>
        /// <see cref="Set"/>, giving the cell's set as the batch now holds it: the part its ticket names the outcome of
        /// (<see cref="EditTicket.OutcomeOf(CellSet)"/>). Setting the cell again replaces it with another.
        /// </summary>
        internal CellSet SetCell(string tableId, RowRef row, string header, CellValue value)
        {
            if (tableId == null) throw new ArgumentNullException(nameof(tableId));
            if (row == null) throw new ArgumentNullException(nameof(row));
            if (header == null) throw new ArgumentNullException(nameof(header));
            if (_deletes.Exists(d => d.TableId == tableId && SameRow(d.Row, row)))
                throw new InvalidOperationException("The batch already deletes this row, so it cannot set a cell on it.");

            var set = new CellSet(tableId, row, header, value);
            // The key and the header compare as TableReading.KeyComparer and TableHeaders.Comparer do: ignoring case.
            string cell = tableId + "\u0000" + row.SheetRow + "\u0000" + row.Key.ToUpperInvariant() + "\u0000" +
                          TableHeaders.Normalize(header).ToUpperInvariant();
            int same;
            if (_setAt.TryGetValue(cell, out same)) _sets[same] = set;
            else
            {
                _setAt.Add(cell, _sets.Count);
                _sets.Add(set);
            }
            return set;
        }

        /// <summary>Inserts one row at a body position of the snapshot the batch is built on.</summary>
        public EditBatch InsertRow(string tableId, int position, IReadOnlyDictionary<string, CellValue> values)
        {
            if (tableId == null) throw new ArgumentNullException(nameof(tableId));
            if (values == null) throw new ArgumentNullException(nameof(values));
            if (position < 0) throw new ArgumentOutOfRangeException(nameof(position));
            var copy = new Dictionary<string, CellValue>(TableHeaders.Comparer);
            foreach (KeyValuePair<string, CellValue> value in values)
            {
                if (value.Key == null) throw new ArgumentException("A header is missing.", nameof(values));
                copy[TableHeaders.Normalize(value.Key)] = value.Value;
            }
            IReadOnlyDictionary<string, CellValue> held = new ReadOnlyDictionary<string, CellValue>(copy);
            var row = values as RowCells;   // a deleted row coming back, with the cells no header leads to
            _inserts.Add(new RowInsert(tableId, position, row == null ? held : new RowCells(held, row.Nameless)));
            return this;
        }

        /// <summary>Deletes one row.</summary>
        public EditBatch DeleteRow(string tableId, RowRef row)
        {
            if (tableId == null) throw new ArgumentNullException(nameof(tableId));
            if (row == null) throw new ArgumentNullException(nameof(row));
            if (_sets.Exists(s => s.TableId == tableId && SameRow(s.Row, row)))
                throw new InvalidOperationException("The batch already sets a cell on this row, so it cannot delete it.");
            if (!_deletes.Exists(d => d.TableId == tableId && SameRow(d.Row, row))) _deletes.Add(new RowDelete(tableId, row));
            return this;
        }

        /// <summary>Whether two references name the same row: the same key and the same sheet row.</summary>
        internal static bool SameRow(RowRef a, RowRef b) =>
            a.SheetRow == b.SheetRow && TableReading.KeyComparer.Equals(a.Key, b.Key);
    }
}
