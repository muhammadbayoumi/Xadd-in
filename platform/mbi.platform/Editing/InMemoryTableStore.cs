using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.hosting;

namespace mbi.platform.editing
{
    /// <summary>
    /// A table store in memory that keeps <see cref="ITableStore"/>'s promises with no Excel, for the edit model's tests and
    /// the window's gallery (design 3.6.1). A read goes through <see cref="TableReading.Read"/>, so it is the real read path.
    /// It can also play the user (<see cref="SetCell"/>, <see cref="MoveRow"/>, <see cref="Remove"/>) and a refusing Excel
    /// (<see cref="FailNext"/>).
    /// </summary>
    public sealed class InMemoryTableStore : ITableStore
    {
        private readonly IContentHasher _hasher;
        private readonly Dictionary<string, Table> _tables = new Dictionary<string, Table>(StringComparer.Ordinal);
        private WriteOutcome _failWith;
        private int _failCount;

        /// <summary>Creates an empty store.</summary>
        public InMemoryTableStore(IContentHasher hasher)
        {
            _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));
        }

        /// <summary>How many writes, inserts and deletes were asked for, refused or not.</summary>
        public int Calls { get; private set; }

        /// <summary>Puts a table in. Its rows sit at the sheet rows under the header row.</summary>
        public void Add(string tableId, string excelName, int headerRow, IReadOnlyList<string> headers,
                        IEnumerable<IReadOnlyList<CellValue>> rows)
        {
            if (tableId == null) throw new ArgumentNullException(nameof(tableId));
            if (excelName == null) throw new ArgumentNullException(nameof(excelName));
            if (headers == null) throw new ArgumentNullException(nameof(headers));
            if (rows == null) throw new ArgumentNullException(nameof(rows));
            if (headers.Count == 0) throw new ArgumentException("A table needs at least one column.", nameof(headers));
            if (headerRow < 1 || headerRow >= RawTable.LastSheetRow) throw new ArgumentOutOfRangeException(nameof(headerRow));
            if (_tables.ContainsKey(tableId)) throw new ArgumentException("The table '" + tableId + "' is already in.", nameof(tableId));

            var table = new Table(excelName, headerRow, headers.ToArray());
            foreach (IReadOnlyList<CellValue> row in rows)
            {
                if (row == null || row.Count != headers.Count)
                    throw new ArgumentException("Every row needs one value per header.", nameof(rows));
                table.Rows.Add(row.ToArray());
            }
            _tables.Add(tableId, table);
        }

        /// <summary>Changes one cell, as the user does by hand.</summary>
        public void SetCell(string tableId, int sheetRow, string header, CellValue value)
        {
            Table table = Get(tableId);
            int column = table.ColumnOf(header);
            if (column < 0) throw new ArgumentException("The table has no column '" + header + "'.", nameof(header));
            table.Rows[table.IndexOf(sheetRow)][column] = value;
        }

        /// <summary>Moves one row, the rows between shifting, as a sort moves them.</summary>
        public void MoveRow(string tableId, int fromSheetRow, int toSheetRow)
        {
            Table table = Get(tableId);
            int from = table.IndexOf(fromSheetRow), to = table.IndexOf(toSheetRow);
            CellValue[] row = table.Rows[from];
            table.Rows.RemoveAt(from);
            table.Rows.Insert(to, row);
        }

        /// <summary>Deletes a table, as the user does by deleting its sheet.</summary>
        public void Remove(string tableId)
        {
            Get(tableId);
            _tables.Remove(tableId);
        }

        /// <summary>The next <paramref name="count"/> writes, inserts or deletes end with this outcome and change nothing.</summary>
        public void FailNext(WriteOutcome outcome, int count = 1)
        {
            if (outcome == WriteOutcome.Written) throw new ArgumentException("A failure needs an outcome other than Written.", nameof(outcome));
            if (count < 1) throw new ArgumentOutOfRangeException(nameof(count));
            _failWith = outcome;
            _failCount = count;
        }

        /// <inheritdoc />
        public ReadResult Read(TableSchema schema)
        {
            if (schema == null) throw new ArgumentNullException(nameof(schema));
            Table table;
            if (!_tables.TryGetValue(schema.TableId, out table)) return ReadResult.Fail(WriteOutcome.Missing, NoTable(schema));

            int columns = table.Headers.Length, rows = table.Rows.Count;
            object[,] header = Block(1, columns);
            for (int c = 0; c < columns; c++) header[1, c + 1] = table.Headers[c];
            object[,] body = rows == 0 ? null : Block(rows, columns);
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < columns; c++) body[r + 1, c + 1] = ExcelValues.ToValue2(table.Rows[r][c]);
            }

            var raw = new RawTable(table.ExcelName, table.HeaderRow, columns, header, rows, body, rows == 0 ? null : (object)false);
            return ReadResult.Of(TableReading.Read(schema, raw, _hasher));
        }

        /// <inheritdoc />
        public WriteResult Write(TableSchema schema, IReadOnlyList<CellWrite> writes)
        {
            if (schema == null) throw new ArgumentNullException(nameof(schema));
            if (writes == null) throw new ArgumentNullException(nameof(writes));
            Table table;
            WriteResult refused = Begin(schema, out table);
            if (refused != null) return refused;

            var targets = new List<(int Index, int Column)>();
            foreach (CellWrite write in writes)
            {
                if (write == null) throw new ArgumentException("A write is missing.", nameof(writes));
                int index;
                refused = Prove(schema, table, write.Row, out index);
                if (refused != null) return refused;
                int column = table.ColumnOf(write.Header);
                if (column < 0) return WriteResult.Fail(WriteOutcome.Missing, "The table has no column '" + write.Header + "'.");
                if (table.Rows[index][column] != write.Expected)
                {
                    return WriteResult.Fail(WriteOutcome.Conflict, "'" + write.Header + "' on row " + Row(write.Row.SheetRow) +
                                                                   " no longer holds the value the window saw.");
                }
                targets.Add((index, column));
            }

            for (int w = 0; w < writes.Count; w++) table.Rows[targets[w].Index][targets[w].Column] = writes[w].Value;
            return WriteResult.Written;
        }

        /// <inheritdoc />
        public WriteResult InsertRows(TableSchema schema, int position, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows)
        {
            if (schema == null) throw new ArgumentNullException(nameof(schema));
            if (rows == null) throw new ArgumentNullException(nameof(rows));
            Table table;
            WriteResult refused = Begin(schema, out table);
            if (refused != null) return refused;
            if (position < 0 || position > table.Rows.Count)
                return WriteResult.Fail(WriteOutcome.Missing, "The table has no body position " + Row(position) + ".");

            var added = new List<CellValue[]>();
            foreach (IReadOnlyDictionary<string, CellValue> values in rows)
            {
                if (values == null) throw new ArgumentException("A row is missing.", nameof(rows));
                var cells = new CellValue[table.Headers.Length];
                foreach (KeyValuePair<string, CellValue> value in values)
                {
                    int column = table.ColumnOf(value.Key);
                    if (column >= 0) cells[column] = value.Value;
                }
                added.Add(cells);
            }

            table.Rows.InsertRange(position, added);
            var inserted = new List<RowRef>();
            for (int i = 0; i < added.Count; i++)
                inserted.Add(new RowRef(TableReading.KeyOf(schema, StoredValues(table, position + i)), table.HeaderRow + 1 + position + i));
            return WriteResult.WrittenRows(inserted);
        }

        /// <inheritdoc />
        public WriteResult DeleteRows(TableSchema schema, IReadOnlyList<RowRef> rows)
        {
            if (schema == null) throw new ArgumentNullException(nameof(schema));
            if (rows == null) throw new ArgumentNullException(nameof(rows));
            Table table;
            WriteResult refused = Begin(schema, out table);
            if (refused != null) return refused;

            var indexes = new SortedSet<int>();
            foreach (RowRef row in rows)
            {
                if (row == null) throw new ArgumentException("A row is missing.", nameof(rows));
                int index;
                refused = Prove(schema, table, row, out index);
                if (refused != null) return refused;
                indexes.Add(index);
            }

            foreach (int index in indexes.Reverse()) table.Rows.RemoveAt(index);
            return WriteResult.Written;
        }

        /// <summary>Counts the call, plays a refusal asked for with <see cref="FailNext"/>, and finds the table.</summary>
        private WriteResult Begin(TableSchema schema, out Table table)
        {
            Calls++;
            table = null;
            if (_failCount > 0)
            {
                _failCount--;
                return WriteResult.Fail(_failWith, "Refused as asked (" + _failWith + ").");
            }
            return _tables.TryGetValue(schema.TableId, out table) ? null : WriteResult.Fail(WriteOutcome.Missing, NoTable(schema));
        }

        /// <summary>The row's index when its key is still at its sheet row; otherwise <see cref="WriteOutcome.Moved"/>.</summary>
        private static WriteResult Prove(TableSchema schema, Table table, RowRef row, out int index)
        {
            index = row.SheetRow - table.HeaderRow - 1;
            if (index >= 0 && index < table.Rows.Count)
            {
                if (TableReading.KeyComparer.Equals(TableReading.KeyOf(schema, StoredValues(table, index)), row.Key)) return null;
            }
            return WriteResult.Fail(WriteOutcome.Moved, "The key '" + TableReading.DisplayKey(row.Key) + "' is no longer on row " +
                                                        Row(row.SheetRow) + ".");
        }

        /// <summary>
        /// A stored row's values by header, matched the way the read path matches them (<see cref="TableHeaders.Comparer"/>,
        /// first column wins), so a key built here is the key a read gives for the same row.
        /// </summary>
        private static IReadOnlyDictionary<string, CellValue> StoredValues(Table table, int index)
        {
            var values = new Dictionary<string, CellValue>(TableHeaders.Comparer);
            for (int c = 0; c < table.Headers.Length; c++)
            {
                string header = TableHeaders.Normalize(table.Headers[c]);
                if (!values.ContainsKey(header)) values.Add(header, table.Rows[index][c]);
            }
            return values;
        }

        private Table Get(string tableId)
        {
            Table table;
            if (tableId == null || !_tables.TryGetValue(tableId, out table))
                throw new ArgumentException("No table '" + tableId + "' is in the store.", nameof(tableId));
            return table;
        }

        private static string NoTable(TableSchema schema) => "The table '" + schema.DefaultName + "' is not in the workbook.";

        private static string Row(int number) => number.ToString(CultureInfo.InvariantCulture);

        private static object[,] Block(int rows, int columns) =>
            (object[,])Array.CreateInstance(typeof(object), new[] { rows, columns }, new[] { 1, 1 });

        private sealed class Table
        {
            public Table(string excelName, int headerRow, string[] headers)
            {
                ExcelName = excelName;
                HeaderRow = headerRow;
                Headers = headers;
            }

            public string ExcelName { get; }

            public int HeaderRow { get; }

            public string[] Headers { get; }

            public List<CellValue[]> Rows { get; } = new List<CellValue[]>();

            /// <summary>The first column under this header, matched as <see cref="TableHeaders"/> says; -1 when none.</summary>
            public int ColumnOf(string header)
            {
                string wanted = TableHeaders.Normalize(header);
                for (int c = 0; c < Headers.Length; c++)
                {
                    if (TableHeaders.Comparer.Equals(TableHeaders.Normalize(Headers[c]), wanted)) return c;
                }
                return -1;
            }

            public int IndexOf(int sheetRow)
            {
                int index = sheetRow - HeaderRow - 1;
                if (index < 0 || index >= Rows.Count) throw new ArgumentOutOfRangeException(nameof(sheetRow));
                return index;
            }
        }
    }
}
