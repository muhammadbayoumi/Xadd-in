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
    /// be refused after some of its rows or cells, since the store makes it of several; and a column can fill itself in a new row, before that takes its
    /// values. Each row has a number of its own that no value tells, as a row of a sheet has its height and its comments.
    /// </summary>
    internal sealed class ExcelLike : ITableStore
    {
        private readonly InMemoryTableStore _store = new InMemoryTableStore(Sha256Hasher.Instance);
        private readonly Dictionary<string, List<int>> _rows = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        private readonly Dictionary<string, TableSchema> _schemas;
        private readonly Dictionary<string, int> _headerRow = new Dictionary<string, int>(StringComparer.Ordinal);
        private int _next;

        internal ExcelLike(ProjectFormat format, IEnumerable<TableContent> tables)
        {
            _schemas = format.Tables.ToDictionary(t => t.TableId, StringComparer.Ordinal);
            foreach (TableContent table in tables)
            {
                _store.Add(table.TableId, table.ExcelName, table.HeaderRow, table.Headers, table.Rows);
                _rows.Add(table.TableId, table.Rows.Select(_ => ++_next).ToList());
                _headerRow.Add(table.TableId, table.HeaderRow);
            }
        }

        /// <summary>The calls that changed something, or tried to.</summary>
        internal readonly List<string> Calls = new List<string>();

        /// <summary>The change that is refused, counted from the next one; 0 for none.</summary>
        internal int RefuseAt;

        internal WriteOutcome Refusal = WriteOutcome.Busy;

        /// <summary>How much of the refused call is done before it: rows that go, cells that are written, and for a row that comes the row, then each of its cells.</summary>
        internal int Done;

        /// <summary>Whether the rows of a refused call go again, as the store takes them back where Excel lets it.</summary>
        internal bool TakesBack;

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

        // What a refused call did is worked out too.
        private WriteResult No()
        {
            WorkOut();
            Refusing();
            return WriteResult.Fail(Refusal, "Excel says no.");
        }

        public ReadResult Read(TableSchema schema)
        {
            if (schema.TableId == BusyTable) return ReadResult.Fail(WriteOutcome.Busy, "A cell is being edited.");
            ReadResult read = _store.Read(schema);
            if (!read.Found) return read;
            TableSnapshot table = read.Snapshot;
            List<(int SheetRow, int Column)> formulas = Formulas(schema.TableId).Select(f => (f.SheetRow, f.Column)).ToList();
            if (Formula?.TableId != schema.TableId && formulas.Count == 0) return read;
            return ReadResult.Of(new TableSnapshot(table.TableId, table.ExcelName, table.Headers, table.Rows, table.Problems, true, table.Fingerprint, table.HeaderRow, table.BodyRowCount, IsVague ? null : new HashSet<(int SheetRow, int Column)>(formulas)));
        }

        /// <summary>Whether it tells only that a formula is somewhere in a table, and not where.</summary>
        internal bool IsVague;

        // What the formula of each cell that has one gives, by the number of its row, wherever that is by now, and its header.
        private readonly Dictionary<(string TableId, int Row), Dictionary<string, Func<RowSnapshot, CellValue>>> _formulas = new Dictionary<(string, int), Dictionary<string, Func<RowSnapshot, CellValue>>>();

        private int NumberOf(string tableId, RowSnapshot row) => _rows[tableId][row.SheetRow - _headerRow[tableId] - 1];

        private void Puts(string tableId, int row, string header, Func<RowSnapshot, CellValue> of)
        {
            Dictionary<string, Func<RowSnapshot, CellValue>> held;
            if (!_formulas.TryGetValue((tableId, row), out held)) _formulas.Add((tableId, row), held = new Dictionary<string, Func<RowSnapshot, CellValue>>(TableHeaders.Comparer));
            held[TableHeaders.Normalize(header)] = of;
        }

        private bool Drops(string tableId, int row, string header) => _formulas.TryGetValue((tableId, row), out Dictionary<string, Func<RowSnapshot, CellValue>> held) && held.Remove(TableHeaders.Normalize(header));

        /// <summary>The user types a formula in a cell. Every formula is worked out again after each change.</summary>
        internal void Works(string tableId, string key, string header, Func<RowSnapshot, CellValue> of)
        {
            Puts(tableId, NumberOf(tableId, Rows(tableId).Single(r => r.Key == key)), header, of);
            WorkOut();
        }

        internal void Works(string tableId, int row, string header, Func<RowSnapshot, CellValue> of)
        {
            Puts(tableId, _rows[tableId][row], header, of);
            WorkOut();
        }

        // Twice, for one that goes by another's value.
        private void WorkOut()
        {
            for (int i = 0; i < 2; i++)
                foreach (string tableId in _formulas.Where(f => f.Value.Count > 0).Select(f => f.Key.TableId).Distinct().Where(id => _store.Read(_schemas[id]).Found).ToList())
                    foreach (RowSnapshot row in Rows(tableId))
                    {
                        Dictionary<string, Func<RowSnapshot, CellValue>> held;
                        if (_formulas.TryGetValue((tableId, NumberOf(tableId, row)), out held)) foreach (KeyValuePair<string, Func<RowSnapshot, CellValue>> f in held) _store.SetCell(tableId, row.SheetRow, f.Key, f.Value(row));
                    }
        }

        // Neither can be proved: a blank row, or one with another key.
        private bool IsThere(TableSchema schema, RowRef row) => Rows(schema.TableId).Any(s => s.SheetRow == row.SheetRow && TableReading.KeyComparer.Equals(s.Key, row.Key));

        public WriteResult Write(TableSchema schema, IReadOnlyList<CellWrite> writes)
        {
            bool isRefused = IsRefused("write " + schema.TableId + " " + writes.Count);
            if (writes.Any(w => !IsThere(schema, w.Row))) return WriteResult.Fail(WriteOutcome.Moved, "The key is no longer on its row.");
            if (writes.Any(w => w.IsHeld && _formulas.TryGetValue((schema.TableId, _rows[schema.TableId][w.Row.SheetRow - _headerRow[schema.TableId] - 1]), out Dictionary<string, Func<RowSnapshot, CellValue>> held) && held.ContainsKey(TableHeaders.Normalize(w.Header))))
                return WriteResult.Fail(WriteOutcome.Conflict, "It holds a formula by now.");
            CellWrite[] now = (isRefused ? writes.Take(Done) : writes).Select(w => new CellWrite(w.Row, w.Header, w.Expected, w.IsHeld ? w.Value : Typed(w.Value))).ToArray();
            foreach (CellWrite write in now)
            {
                if (Drops(schema.TableId, _rows[schema.TableId][write.Row.SheetRow - _headerRow[schema.TableId] - 1], write.Header)) WrittenOver++;
            }
            WriteResult result = now.Length == 0 ? WriteResult.Written : _store.Write(schema, now);
            return isRefused ? No() : Yes(schema, result);
        }

        public WriteResult InsertRows(TableSchema schema, int position, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows)
        {
            if (!IsRefused("insert " + schema.TableId + " " + rows.Count)) return Yes(schema, Insert(schema, position, rows));
            int left = Done;
            if (rows.Count > 1 && rows.All(r => (r as RowCells)?.LeavesFilled == true))
            {
                // They come in a few steps, blank, and take their cells then, one column of all of them after the other.
                if (left == 0 || TakesBack) return No();
                int came = left == 1 ? 1 + (rows.Count - 1) / 2 : rows.Count;
                left--;
                var come = Enumerable.Range(0, came).Select(_ => new Dictionary<string, CellValue>()).ToList();
                foreach (string header in rows.SelectMany(r => r.Keys).Distinct().ToList())
                    for (int r = 0; r < came; r++)
                        if (rows[r].ContainsKey(header) && left-- > 0) come[r].Add(header, rows[r][header]);
                Insert(schema, position, come.Select(cells => new RowCells(cells, new NamelessCell[0], true)).ToList());
                return No();
            }
            foreach (IReadOnlyDictionary<string, CellValue> row in rows)
            {
                if (left-- <= 0) break;
                Insert(schema, position++, new[] { new RowCells(row.Take(left).ToDictionary(c => c.Key, c => c.Value), new NamelessCell[0], (row as RowCells)?.LeavesFilled == true) });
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
            string filled = Formula?.TableId == schema.TableId ? Formula.Value.Header : null;

            // As the store does: Excel adds the row, and fills its column. Then the row takes its values.
            bool Leaves(IReadOnlyDictionary<string, CellValue> row) => filled != null && (row as RowCells)?.LeavesFilled == true;
            WriteResult result = _store.InsertRows(schema, position, rows.Select(r => !Leaves(r) ? r : new RowCells(r.Where(v => !TableHeaders.Comparer.Equals(v.Key, filled)).ToDictionary(v => v.Key, v => v.Value), ((RowCells)r).Nameless)).ToList());
            if (result.Outcome != WriteOutcome.Written) return result;
            _rows[schema.TableId].InsertRange(position, rows.Select(_ => ++_next));
            if (filled == null) return result;
            for (int i = 0; i < rows.Count; i++)
            {
                int number = _rows[schema.TableId][position + i], sheetRow = _headerRow[schema.TableId] + 1 + position + i;
                RowSnapshot Row() => Rows(schema.TableId).FirstOrDefault(r => r.SheetRow == sheetRow);
                if (Row() != null && !Leaves(rows[i]) && !Row()[filled].IsBlank) continue;

                // A row that holds nothing else is filled too.
                if (Row() == null) _store.SetCell(schema.TableId, sheetRow, filled, CellValue.FromText("filled"));
                CellValue gives = Formula.Value.Of(Row());
                Puts(schema.TableId, number, filled, WorksOut ? Formula.Value.Of : _ => gives);
                _store.SetCell(schema.TableId, sheetRow, filled, gives);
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
            Drops(tableId, _rows[tableId][row], header);
            _store.SetCell(tableId, _store.Read(_schemas[tableId]).Snapshot.HeaderRow + 1 + row, header, value);
            WorkOut();
        }

        internal void Type(string tableId, string key, string header, object value) =>
            Type(tableId, Rows(tableId).Single(r => r.Key == key).SheetRow - _store.Read(_schemas[tableId]).Snapshot.HeaderRow - 1, header, value is string text ? CellValue.FromText(text) : value == null ? CellValue.Empty : CellValue.FromNumber(Convert.ToDouble(value)));

        /// <summary>The cells of a table with a formula, as the workbook's file has them.</summary>
        internal IEnumerable<FormulaCell> Formulas(string tableId)
        {
            ReadResult read = _store.Read(_schemas[tableId]);
            if (!read.Found) return new FormulaCell[0];
            List<string> headers = read.Snapshot.Headers.ToList();
            Dictionary<int, int> places = _rows[tableId].Select((number, row) => (number, row)).ToDictionary(r => r.number, r => r.row);
            return _formulas.Where(f => f.Key.TableId == tableId && places.ContainsKey(f.Key.Row)).SelectMany(f => f.Value.Keys.Select(h => new FormulaCell(tableId, _headerRow[tableId] + 1 + places[f.Key.Row], headers.FindIndex(t => TableHeaders.Comparer.Equals(t, h))))).ToList();
        }

        /// <summary>Whether a formula stands in a cell.</summary>
        internal bool HasFormula(string tableId, string key, string header) => _formulas.TryGetValue((tableId, NumberOf(tableId, Rows(tableId).Single(r => r.Key == key))), out Dictionary<string, Func<RowSnapshot, CellValue>> held) && held.ContainsKey(header);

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

        internal void AddsColumn(string tableId, int at, string header) => Columns(tableId, all => all.Take(at).Concat(new[] { -1 }).Concat(all.Skip(at)), header);

        /// <summary>A column with nothing in it comes behind the others, unless the table has it.</summary>
        internal void HasColumn(string tableId, string header)
        {
            TableContent table = OpenProject.ContentOf(_store.Read(_schemas[tableId]).Snapshot);
            if (table.Headers.Contains(header)) return;
            _store.Remove(tableId);
            _store.Add(tableId, table.ExcelName, table.HeaderRow, table.Headers.Concat(new[] { header }).ToList(), table.Rows.Select(r => r.Concat(new[] { CellValue.Empty }).ToList()));
        }

        internal void RemovesColumn(string tableId, string header) => Columns(tableId, all => all.Where(c => !TableHeaders.Comparer.Equals(_store.Read(_schemas[tableId]).Snapshot.Headers[c], header)), null);

        internal void MovesColumn(string tableId, int from, int to) => Columns(tableId, all =>
        {
            List<int> left = all.Where(c => c != from).ToList();
            left.Insert(to, from);
            return left;
        }, null);

        // now: the columns by their places before, -1 for the new one.
        private void Columns(string tableId, Func<IEnumerable<int>, IEnumerable<int>> now, string added)
        {
            TableContent table = OpenProject.ContentOf(_store.Read(_schemas[tableId]).Snapshot);
            int[] columns = now(Enumerable.Range(0, table.Headers.Count).ToList()).ToArray();
            _store.Remove(tableId);
            _store.Add(tableId, table.ExcelName, table.HeaderRow, columns.Select(c => c < 0 ? added : table.Headers[c]).ToList(), table.Rows.Select(r => columns.Select(c => c < 0 ? CellValue.FromText(added + "!") : r[c]).ToArray()).ToList());
            WorkOut();
        }
    }
}
