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

        /// <summary>Whether the formula in a new row is worked out again after every call. Else it goes on giving what it gave first.</summary>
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

        /// <summary>How many formulas were written over.</summary>
        internal int WrittenOver;

        private WriteResult Yes(TableSchema schema, WriteResult result)
        {
            WorkOut();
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
            if (!read.Found) return read;
            TableSnapshot table = read.Snapshot;
            bool Holds(RowSnapshot row, int column) => _formulas.Any(f => f.TableId == schema.TableId && TableHeaders.Comparer.Equals(f.Header, table.Headers[column]) && f.Row == NumberOf(schema.TableId, row));
            bool any = Formula?.TableId == schema.TableId || table.Rows.Any(r => Enumerable.Range(0, table.Headers.Count).Any(c => Holds(r, c)));
            if (!any) return read;
            if (IsVague) return ReadResult.Of(new TableSnapshot(table.TableId, table.ExcelName, table.Headers, table.Rows, table.Problems, true, table.Fingerprint, table.HeaderRow, table.BodyRowCount));
            Dictionary<string, int> columns = Enumerable.Range(0, table.Headers.Count).GroupBy(c => table.Headers[c], TableHeaders.Comparer).ToDictionary(g => g.Key, g => g.First(), TableHeaders.Comparer);
            List<RowSnapshot> rows = table.Rows.Select(r => new RowSnapshot(r.Key, r.SheetRow, Enumerable.Range(0, table.Headers.Count).Select(r.At).ToArray(), columns, schema, Enumerable.Range(0, table.Headers.Count).Select(c => Holds(r, c)).ToArray())).ToList();
            return ReadResult.Of(new TableSnapshot(table.TableId, table.ExcelName, table.Headers, rows, table.Problems, true, table.Fingerprint, table.HeaderRow, table.BodyRowCount, true));
        }

        /// <summary>Whether it tells only that a formula is somewhere in a table, and not where.</summary>
        internal bool IsVague;

        // The cells with a formula, each in its row, wherever that is by now.
        private readonly List<(string TableId, int Row, string Header, Func<RowSnapshot, CellValue> Of)> _formulas = new List<(string, int, string, Func<RowSnapshot, CellValue>)>();

        private int NumberOf(string tableId, RowSnapshot row) => _rows[tableId][row.SheetRow - _store.Read(_schemas[tableId]).Snapshot.HeaderRow - 1];

        /// <summary>The user types a formula in a cell. Every formula is worked out again after each change.</summary>
        internal void Works(string tableId, string key, string header, Func<RowSnapshot, CellValue> of)
        {
            RowSnapshot row = Rows(tableId).Single(r => r.Key == key);
            _formulas.Add((tableId, NumberOf(tableId, row), header, of));
            WorkOut();
        }

        // Twice, for one that goes by another's value.
        private void WorkOut()
        {
            for (int i = 0; i < 2; i++)
                foreach ((string TableId, int Row, string Header, Func<RowSnapshot, CellValue> Of) f in _formulas)
                {
                    RowSnapshot row = _store.Read(_schemas[f.TableId]).Found ? Rows(f.TableId).FirstOrDefault(r => NumberOf(f.TableId, r) == f.Row) : null;
                    if (row != null) _store.SetCell(f.TableId, row.SheetRow, f.Header, f.Of(row));
                }
        }

        // Neither can be proved: a blank row, or one with another key.
        private bool IsThere(TableSchema schema, RowRef row) => Rows(schema.TableId).Any(s => s.SheetRow == row.SheetRow && TableReading.KeyComparer.Equals(s.Key, row.Key));

        public WriteResult Write(TableSchema schema, IReadOnlyList<CellWrite> writes)
        {
            bool isRefused = IsRefused("write " + schema.TableId + " " + writes.Count);
            if (writes.Any(w => !IsThere(schema, w.Row))) return WriteResult.Fail(WriteOutcome.Moved, "The key is no longer on its row.");
            CellWrite[] now = (isRefused ? writes.Take(Done) : writes).Select(w => new CellWrite(w.Row, w.Header, w.Expected, w.IsHeld ? w.Value : Typed(w.Value))).ToArray();
            foreach (CellWrite write in now)
            {
                int number = _rows[schema.TableId][write.Row.SheetRow - _store.Read(schema).Snapshot.HeaderRow - 1];
                WrittenOver += _formulas.RemoveAll(f => f.TableId == schema.TableId && f.Row == number && TableHeaders.Comparer.Equals(f.Header, write.Header));
            }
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
            {
                _store.SetCell(schema.TableId, row.SheetRow, Formula.Value.Header, Formula.Value.Of(row));
                int number = NumberOf(schema.TableId, row);
                CellValue filled = Rows(schema.TableId).Single(r => r.SheetRow == row.SheetRow)[Formula.Value.Header];
                _formulas.Add((schema.TableId, number, Formula.Value.Header, WorksOut ? Formula.Value.Of : _ => filled));
            }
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

        internal void Type(string tableId, int row, string header, CellValue value)
        {
            // What is typed goes over a formula, and what goes by the cell is worked out again.
            int number = _rows[tableId][row];
            _formulas.RemoveAll(f => f.TableId == tableId && f.Row == number && TableHeaders.Comparer.Equals(f.Header, header));
            _store.SetCell(tableId, _store.Read(_schemas[tableId]).Snapshot.HeaderRow + 1 + row, header, value);
            WorkOut();
        }

        internal void Type(string tableId, string key, string header, object value) =>
            Type(tableId, Rows(tableId).Single(r => r.Key == key).SheetRow - _store.Read(_schemas[tableId]).Snapshot.HeaderRow - 1, header, value is string text ? CellValue.FromText(text) : value == null ? CellValue.Empty : CellValue.FromNumber(Convert.ToDouble(value)));

        /// <summary>Whether a formula stands in a cell.</summary>
        internal bool HasFormula(string tableId, string key, string header) => _formulas.Any(f => f.TableId == tableId && f.Row == NumberOf(tableId, Rows(tableId).Single(r => r.Key == key)) && f.Header == header);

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
