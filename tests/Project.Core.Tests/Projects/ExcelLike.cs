using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.projects;
using Platform.Tests.Editing;

namespace Platform.Tests.ProjectList
{
    /// <summary>
    /// A workbook that answers as Excel's store does: a blank row is in no read and cannot be proved, so it cannot be deleted; a call can be refused,
    /// an insert after some of its rows; and a column of the user's own can fill itself in a new row. Each row has a number of its own that no value
    /// tells, as a row of a sheet has its height and its comments.
    /// </summary>
    internal sealed class ExcelLike : ITableStore
    {
        private readonly InMemoryTableStore _store = new InMemoryTableStore(Sha256Hasher.Instance);
        private readonly Dictionary<string, List<int>> _rows = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        private readonly Dictionary<string, TableSchema> _schemas;
        private int _next;

        internal ExcelLike(ProjectFormat format, IEnumerable<TableContent> tables)
        {
            _schemas = format.Tables.ToDictionary(t => t.TableId, StringComparer.Ordinal);
            foreach (TableContent table in tables)
            {
                _store.Add(table.TableId, table.ExcelName, table.HeaderRow, table.Headers, table.Rows);
                _rows.Add(table.TableId, table.Rows.Select(_ => ++_next).ToList());
            }
        }

        /// <summary>The calls that changed something, or tried to.</summary>
        internal readonly List<string> Calls = new List<string>();

        /// <summary>The change that is refused, counted from the next one; 0 for none.</summary>
        internal int RefuseAt;

        internal WriteOutcome Refusal = WriteOutcome.Busy;

        /// <summary>A read of this table is refused.</summary>
        internal string BusyTable;

        /// <summary>The user's own column that fills itself in a new row, and with what.</summary>
        internal (string TableId, string Header, Func<RowSnapshot, CellValue> Of)? Formula;

        /// <summary>The number of each row, in the sheet's order.</summary>
        internal IReadOnlyList<int> Numbers(string tableId) => _rows[tableId].ToList();

        internal List<RowSnapshot> Rows(string tableId) => _store.Read(_schemas[tableId]).Snapshot.Rows.ToList();

        private bool IsRefused(string call)
        {
            Calls.Add(call);
            return RefuseAt > 0 && --RefuseAt == 0;
        }

        private WriteResult No => WriteResult.Fail(Refusal, "Excel says no.");

        public ReadResult Read(TableSchema schema) => schema.TableId == BusyTable ? ReadResult.Fail(WriteOutcome.Busy, "A cell is being edited.") : _store.Read(schema);

        public WriteResult Write(TableSchema schema, IReadOnlyList<CellWrite> writes) => IsRefused("write " + schema.TableId + " " + writes.Count) ? No : _store.Write(schema, writes);

        public WriteResult InsertRows(TableSchema schema, int position, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows)
        {
            bool isRefused = IsRefused("insert " + schema.TableId + " " + rows.Count);
            WriteResult result = Insert(schema, position, isRefused ? rows.Take(rows.Count / 2).ToList() : rows);
            return isRefused ? No : result;
        }

        private WriteResult Insert(TableSchema schema, int position, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows)
        {
            if (rows.Count == 0) return WriteResult.Written;
            WriteResult result = _store.InsertRows(schema, position, rows);
            if (result.Outcome != WriteOutcome.Written) return result;
            _rows[schema.TableId].InsertRange(position, rows.Select(_ => ++_next));
            if (Formula != null && Formula.Value.TableId == schema.TableId)
                foreach (RowRef row in result.Inserted) _store.SetCell(schema.TableId, row.SheetRow, Formula.Value.Header, Formula.Value.Of(Rows(schema.TableId).Single(r => r.SheetRow == row.SheetRow)));
            return result;
        }

        public WriteResult DeleteRows(TableSchema schema, IReadOnlyList<RowRef> rows)
        {
            if (IsRefused("delete " + schema.TableId + " " + rows.Count)) return No;
            List<RowSnapshot> read = Rows(schema.TableId);
            if (rows.Any(r => !read.Any(s => s.SheetRow == r.SheetRow && TableReading.KeyComparer.Equals(s.Key, r.Key)))) return WriteResult.Fail(WriteOutcome.Moved, "The key is no longer on its row.");
            int header = _store.Read(schema).Snapshot.HeaderRow;
            WriteResult result = _store.DeleteRows(schema, rows);
            if (result.Outcome == WriteOutcome.Written) foreach (int row in rows.Select(r => r.SheetRow - header - 1).OrderByDescending(r => r)) _rows[schema.TableId].RemoveAt(row);
            return result;
        }

        // ---- What the user does there

        internal void Type(string tableId, int row, string header, CellValue value) => _store.SetCell(tableId, _store.Read(_schemas[tableId]).Snapshot.HeaderRow + 1 + row, header, value);

        internal void Type(string tableId, string key, string header, object value) =>
            _store.SetCell(tableId, Rows(tableId).Single(r => r.Key == key).SheetRow, header, value is string text ? CellValue.FromText(text) : value == null ? CellValue.Empty : CellValue.FromNumber(Convert.ToDouble(value)));

        internal void Adds(string tableId, int position, params (string Header, CellValue Value)[] cells) => Insert(_schemas[tableId], position, new[] { cells.ToDictionary(c => c.Header, c => c.Value) });

        internal void Deletes(string tableId, int row)
        {
            TableSnapshot table = _store.Read(_schemas[tableId]).Snapshot;
            RowSnapshot at = table.Rows.Single(r => r.SheetRow == table.HeaderRow + 1 + row);
            _store.DeleteRows(_schemas[tableId], new[] { new RowRef(at.Key, at.SheetRow) });
            _rows[tableId].RemoveAt(row);
        }

        internal void Moves(string tableId, int from, int to)
        {
            int header = _store.Read(_schemas[tableId]).Snapshot.HeaderRow;
            _store.MoveRow(tableId, header + 1 + from, header + 1 + to);
            int row = _rows[tableId][from];
            _rows[tableId].RemoveAt(from);
            _rows[tableId].Insert(to, row);
        }

        internal void Removes(string tableId) => _store.Remove(tableId);
    }
}
