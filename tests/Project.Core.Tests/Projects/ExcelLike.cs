using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.projects;
using Platform.Tests.Editing;

namespace Platform.Tests.ProjectList
{
    /// <summary>
    /// A workbook that answers as Excel's store does: a blank row is in no read and cannot be proved, so it cannot be deleted or written to; a call can
    /// be refused after some of its rows or cells, since the store makes it of several; and a column can fill itself in a new row. Each row has a number
    /// of its own that no value tells, as a row of a sheet has its height and its comments.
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

        /// <summary>How much of the refused call is done before it: rows that go, cells that are written, and for a row that comes the row, then each of its cells.</summary>
        internal int Done;

        /// <summary>What happens there as a call is refused, such as a macro of the user's.</summary>
        internal Action Refusing = () => { };

        /// <summary>A read of this table is refused.</summary>
        internal string BusyTable;

        /// <summary>What happens there once a call went through.</summary>
        internal Action Went = () => { };

        /// <summary>Whether the column with the formula is worked out again after every call, in every row. Else only a new row has it.</summary>
        internal bool WorksOut;

        /// <summary>The column that fills itself in a new row, and with what.</summary>
        internal (string TableId, string Header, Func<RowSnapshot, CellValue> Of)? Formula;

        /// <summary>The number of each row, in the sheet's order.</summary>
        internal IReadOnlyList<int> Numbers(string tableId) => _rows[tableId].ToList();

        internal List<RowSnapshot> Rows(string tableId) => _store.Read(_schemas[tableId]).Snapshot.Rows.ToList();

        private bool IsRefused(string call)
        {
            Calls.Add(call);
            return RefuseAt > 0 && --RefuseAt == 0;
        }

        private WriteResult Yes(TableSchema schema, WriteResult result)
        {
            if (WorksOut && Formula.Value.TableId == schema.TableId)
                foreach (RowSnapshot row in Rows(schema.TableId)) _store.SetCell(schema.TableId, row.SheetRow, Formula.Value.Header, Formula.Value.Of(row));
            Went();
            return result;
        }

        private WriteResult No()
        {
            Refusing();
            return WriteResult.Fail(Refusal, "Excel says no.");
        }

        public ReadResult Read(TableSchema schema)
        {
            if (schema.TableId == BusyTable) return ReadResult.Fail(WriteOutcome.Busy, "A cell is being edited.");
            ReadResult read = _store.Read(schema);
            if (!read.Found || Formula == null || Formula.Value.TableId != schema.TableId) return read;
            TableSnapshot table = read.Snapshot;
            return ReadResult.Of(new TableSnapshot(table.TableId, table.ExcelName, table.Headers, table.Rows, table.Problems, true, table.Fingerprint, table.HeaderRow, table.BodyRowCount));
        }

        // Neither can be proved: a blank row, or one with another key.
        private bool IsThere(TableSchema schema, RowRef row) => Rows(schema.TableId).Any(s => s.SheetRow == row.SheetRow && TableReading.KeyComparer.Equals(s.Key, row.Key));

        public WriteResult Write(TableSchema schema, IReadOnlyList<CellWrite> writes)
        {
            bool isRefused = IsRefused("write " + schema.TableId + " " + writes.Count);
            if (writes.Any(w => !IsThere(schema, w.Row))) return WriteResult.Fail(WriteOutcome.Moved, "The key is no longer on its row.");
            CellWrite[] now = (isRefused ? writes.Take(Done) : writes).Select(w => new CellWrite(w.Row, w.Header, w.Expected, w.IsHeld ? w.Value : Typed(w.Value))).ToArray();
            WriteResult result = now.Length == 0 ? WriteResult.Written : _store.Write(schema, now);
            return isRefused ? No() : Yes(schema, result);
        }

        public WriteResult InsertRows(TableSchema schema, int position, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows)
        {
            if (!IsRefused("insert " + schema.TableId + " " + rows.Count)) return Yes(schema, Insert(schema, position, rows));
            int left = Done;
            foreach (IReadOnlyDictionary<string, CellValue> row in rows)
            {
                if (left-- <= 0) break;
                Dictionary<string, CellValue> cells = row.Take(left).ToDictionary(c => c.Key, c => c.Value);
                Insert(schema, position++, new[] { cells });
                left -= row.Count;
            }
            return No();
        }

        // Excel reads a text that is typed: 007 is 7.
        private static CellValue Typed(CellValue value) =>
            value.Kind == CellKind.Text && double.TryParse(value.Text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double number) ? CellValue.FromNumber(number) : value;

        private WriteResult Insert(TableSchema schema, int position, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows)
        {
            if (rows.Count == 0) return WriteResult.Written;
            WriteResult result = _store.InsertRows(schema, position, rows);
            if (result.Outcome != WriteOutcome.Written) return result;
            _rows[schema.TableId].InsertRange(position, rows.Select(_ => ++_next));
            if (Formula == null || Formula.Value.TableId != schema.TableId) return result;
            foreach (RowSnapshot row in Rows(schema.TableId).Where(r => result.Inserted.Any(n => n.SheetRow == r.SheetRow) && r[Formula.Value.Header].IsBlank).ToList())
                _store.SetCell(schema.TableId, row.SheetRow, Formula.Value.Header, Formula.Value.Of(row));
            return result;
        }

        public WriteResult DeleteRows(TableSchema schema, IReadOnlyList<RowRef> rows)
        {
            bool isRefused = IsRefused("delete " + schema.TableId + " " + rows.Count);
            if (rows.Any(r => !IsThere(schema, r))) return WriteResult.Fail(WriteOutcome.Moved, "The key is no longer on its row.");
            int header = _store.Read(schema).Snapshot.HeaderRow;

            // The lowest first.
            foreach (RowRef row in rows.OrderByDescending(r => r.SheetRow).Take(isRefused ? Done : rows.Count))
            {
                _store.DeleteRows(schema, new[] { row });
                _rows[schema.TableId].RemoveAt(row.SheetRow - header - 1);
            }
            return isRefused ? No() : Yes(schema, WriteResult.Written);
        }

        /// <summary>Whether a row of the table's body holds something.</summary>
        internal bool IsFilled(string tableId, int row) => Rows(tableId).Any(r => r.SheetRow == _store.Read(_schemas[tableId]).Snapshot.HeaderRow + 1 + row);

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

        internal void AddsColumn(string tableId, int at, string header)
        {
            TableContent table = OpenProject.ContentOf(_store.Read(_schemas[tableId]).Snapshot);
            IEnumerable<T> With<T>(IEnumerable<T> all, T one) => all.Take(at).Concat(new[] { one }).Concat(all.Skip(at));
            _store.Remove(tableId);
            _store.Add(tableId, table.ExcelName, table.HeaderRow, With(table.Headers, header).ToList(), table.Rows.Select(r => With(r, CellValue.FromText(header + "!")).ToArray()).ToList());
        }
    }
}
