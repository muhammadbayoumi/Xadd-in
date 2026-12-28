using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.hosting;

namespace mbi.platform.editing
{
    /// <summary>
    /// A project's tables, held in memory (#1956, task 2): the store its <see cref="EditService"/> writes to, on every host and
    /// with no workbook. A table is whole: a column the product does not know, such as one a newer build added, keeps its header
    /// and its values through every write, so it goes back to the file as it came. One that the product knows and the table lacks, such as one added since
    /// the project was made, comes with its first value, as the last (#2643). Rows stand one under the other from the row
    /// under the headers, as in a sheet, so a <see cref="RowRef"/> means the same here and there.
    /// <para>
    /// A table that something else changed, such as a file read again, is put here whole (<see cref="Put"/>); then the project marks
    /// it (<see cref="EditService.MarkChanged(ChangeOrigin, string)"/>) and the service reads it and tells its views. Used on one
    /// thread, the project's own.
    /// </para>
    /// </summary>
    public sealed class ProjectTables : ITableStore
    {
        private readonly IContentHasher _hasher;
        private readonly Dictionary<string, Table> _tables = new Dictionary<string, Table>(StringComparer.Ordinal);
        private readonly List<string> _ids = new List<string>();

        /// <summary>Creates a project with no table.</summary>
        /// <param name="hasher">What a read's fingerprint is made with.</param>
        /// <exception cref="ArgumentNullException"><paramref name="hasher"/> is null.</exception>
        public ProjectTables(IContentHasher hasher)
        {
            _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));
        }

        /// <summary>The ids of its tables, in the order they came.</summary>
        public IReadOnlyList<string> TableIds => _ids.ToList();

        /// <summary>
        /// Puts tables in, each whole, in place of the one with its id. All or none: where one is refused, nothing changes. It is no
        /// edit: Undo knows nothing of it, and the service learns of it only as its caller marks the tables.
        /// </summary>
        /// <exception cref="ArgumentException">A table is null, or two have one id.</exception>
        public void Put(params TableContent[] tables)
        {
            if (tables == null || tables.Any(t => t == null)) throw new ArgumentException("A table is missing.", nameof(tables));
            if (tables.Select(t => t.TableId).Distinct(StringComparer.Ordinal).Count() != tables.Length)
                throw new ArgumentException("Two tables have one id.", nameof(tables));
            foreach (TableContent content in tables)
            {
                var table = new Table(content.ExcelName, content.HeaderRow, content.Headers.ToArray());
                table.Rows.AddRange(content.Rows.Select(row => row.ToArray()));
                if (!_tables.ContainsKey(content.TableId)) _ids.Add(content.TableId);
                _tables[content.TableId] = table;
            }
        }

        /// <summary>Takes a table out, or does nothing where there is none.</summary>
        public void Drop(string tableId)
        {
            if (tableId != null && _tables.Remove(tableId)) _ids.Remove(tableId);
        }

        /// <summary>A table as it is now, every column and row of it, or null where there is none: what a file holds.</summary>
        public TableContent ContentOf(string tableId)
        {
            Table table;
            return tableId == null || !_tables.TryGetValue(tableId, out table) ? null
                : new TableContent(tableId, table.ExcelName, table.HeaderRow, table.Headers, table.Rows);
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

            var targets = new List<(int Index, int Column, CellValue Value)>();
            var more = new List<string>();
            foreach (CellWrite write in writes)
            {
                if (write == null) throw new ArgumentException("A write is missing.", nameof(writes));
                int index;
                refused = Prove(schema, table, write.Row, out index);
                if (refused != null) return refused;
                int column = table.ColumnOf(write.Header);
                ColumnSpec missing = column < 0 ? schema.ColumnToAdd(write.Header) : null;
                if (column < 0 && missing == null) return WriteResult.Fail(WriteOutcome.Missing, "The table has no column '" + write.Header + "'.");
                if (missing != null ? !write.Expected.IsBlank : table.Rows[index][column] != write.Expected)
                {
                    return WriteResult.Fail(WriteOutcome.Conflict, "'" + write.Header + "' on row " + Row(write.Row.SheetRow) +
                                                                   " no longer holds the value the window saw.");
                }
                if (missing == null) targets.Add((index, column, write.Value));
                else if (!write.Value.IsBlank) targets.Add((index, table.PlaceOf(missing, more), write.Value));
            }

            table.Add(more);
            foreach ((int index, int column, CellValue value) in targets) table.Rows[index][column] = value;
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

            if (rows.Contains(null)) throw new ArgumentException("A row is missing.", nameof(rows));
            var more = new List<string>();
            foreach (KeyValuePair<string, CellValue> value in rows.SelectMany(values => values).Where(v => !v.Value.IsBlank && table.ColumnOf(v.Key) < 0))
            {
                ColumnSpec missing = schema.ColumnToAdd(value.Key);
                if (missing != null) table.PlaceOf(missing, more);
            }
            table.Add(more);

            var added = new List<CellValue[]>();
            foreach (IReadOnlyDictionary<string, CellValue> values in rows)
            {
                var cells = new CellValue[table.Headers.Length];
                foreach (KeyValuePair<string, CellValue> value in values)
                {
                    int column = table.ColumnOf(value.Key);
                    if (column >= 0) cells[column] = value.Value;
                }
                foreach ((int column, CellValue value) in RowCells.NamelessOf(values, table.Headers)) cells[column] = value;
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

        // The table a write goes to, or why there is none.
        private WriteResult Begin(TableSchema schema, out Table table)
            => _tables.TryGetValue(schema.TableId, out table) ? null : WriteResult.Fail(WriteOutcome.Missing, NoTable(schema));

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

        private static string NoTable(TableSchema schema) => "The table '" + schema.DefaultName + "' is not in the project.";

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

            public string[] Headers { get; private set; }

            public List<CellValue[]> Rows { get; } = new List<CellValue[]>();

            /// <summary>Where a column that the table lacks comes to stand, behind its own; it is put among those to add.</summary>
            public int PlaceOf(ColumnSpec missing, List<string> more)
            {
                int place = more.IndexOf(missing.Header);
                if (place >= 0) return Headers.Length + place;
                more.Add(missing.Header);
                return Headers.Length + more.Count - 1;
            }

            /// <summary>Adds columns behind its own, blank in every row.</summary>
            public void Add(IReadOnlyCollection<string> headers)
            {
                if (headers.Count == 0) return;
                Headers = Headers.Concat(headers).ToArray();
                for (int r = 0; r < Rows.Count; r++) Rows[r] = Rows[r].Concat(new CellValue[headers.Count]).ToArray();
            }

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
        }
    }

    /// <summary>A whole table: its name, its headers as they stand, and its rows, the columns nobody knows included.</summary>
    public sealed class TableContent
    {
        /// <summary>Copies a table's headers and rows.</summary>
        /// <param name="tableId">Its id in the schema.</param>
        /// <param name="excelName">Its name in a workbook.</param>
        /// <param name="headerRow">The sheet row of its headers.</param>
        /// <param name="headers">Its headers, as they stand.</param>
        /// <param name="rows">Its rows, each with one value for each header.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentException">There is no name or no header, a header is null, a row has another number of values, or the rows go past a sheet's end.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="headerRow"/> is no sheet row with one under it.</exception>
        public TableContent(string tableId, string excelName, int headerRow, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<CellValue>> rows)
        {
            TableId = tableId ?? throw new ArgumentNullException(nameof(tableId));
            ExcelName = excelName ?? throw new ArgumentNullException(nameof(excelName));
            if (headers == null) throw new ArgumentNullException(nameof(headers));
            if (rows == null) throw new ArgumentNullException(nameof(rows));
            if (string.IsNullOrWhiteSpace(excelName)) throw new ArgumentException("A table needs a name.", nameof(excelName));
            if (headers.Count == 0) throw new ArgumentException("A table needs at least one column.", nameof(headers));
            if (headers.Contains(null)) throw new ArgumentException("A header is missing; a blank one is empty.", nameof(headers));
            if (headerRow < 1 || headerRow >= RawTable.LastSheetRow) throw new ArgumentOutOfRangeException(nameof(headerRow));
            HeaderRow = headerRow;
            Headers = headers.ToList().AsReadOnly();
            Rows = rows.Select(row => row != null && row.Count == headers.Count ? (IReadOnlyList<CellValue>)row.ToList().AsReadOnly()
                : throw new ArgumentException("Every row needs one value per header.", nameof(rows))).ToList().AsReadOnly();
            if (Rows.Count > RawTable.LastSheetRow - headerRow) throw new ArgumentException("The rows go past the last row of a sheet.", nameof(rows));
        }

        /// <summary>Its id in the schema.</summary>
        public string TableId { get; }

        /// <summary>Its name in a workbook.</summary>
        public string ExcelName { get; }

        /// <summary>The sheet row of its headers.</summary>
        public int HeaderRow { get; }

        /// <summary>Its headers, as they stand.</summary>
        public IReadOnlyList<string> Headers { get; }

        /// <summary>Its rows, in order, each with one value for each header.</summary>
        public IReadOnlyList<IReadOnlyList<CellValue>> Rows { get; }

        /// <summary>
        /// This table with the columns of the product that it lacks and another version of it holds something in, blank, behind its own; the table itself where
        /// there is none (<see cref="TableSchema.ColumnToAdd"/>, #2643).
        /// </summary>
        /// <param name="schema">The table.</param>
        /// <param name="other">The other version.</param>
        /// <param name="before">What both come from, or null: a column that held something there is gone here, and not new in the other.</param>
        internal TableContent WithNewColumnsOf(TableSchema schema, TableContent other, TableContent before = null)
        {
            string[] more = Enumerable.Range(0, other.Headers.Count).Where(c => other.Rows.Any(r => !r[c].IsBlank)).Select(c => schema.ColumnToAdd(other.Headers[c])?.Header)
                .Where(h => h != null && !HasColumn(h) && (before == null || !before.HoldsIn(h))).Distinct(TableHeaders.Comparer).ToArray();
            return more.Length == 0 ? this : new TableContent(TableId, ExcelName, HeaderRow, Headers.Concat(more).ToList(), Rows.Select(r => r.Concat(new CellValue[more.Length]).ToList()));
        }

        /// <summary>This table without the product's columns that hold nothing and that another version of it lacks: such a one tells nothing.</summary>
        internal TableContent WithoutBlankOnes(TableSchema schema, TableContent other)
        {
            int[] kept = Enumerable.Range(0, Headers.Count).Where(c => schema.ColumnToAdd(Headers[c]) == null || other.HasColumn(Headers[c]) || Rows.Any(r => !r[c].IsBlank)).ToArray();
            return kept.Length == Headers.Count ? this : new TableContent(TableId, ExcelName, HeaderRow, kept.Select(c => Headers[c]).ToList(), Rows.Select(r => kept.Select(c => r[c]).ToList()));
        }

        private bool HasColumn(string header) => Headers.Any(h => TableHeaders.Comparer.Equals(TableHeaders.Normalize(h), TableHeaders.Normalize(header)));

        private bool HoldsIn(string header) => Enumerable.Range(0, Headers.Count)
            .Any(c => TableHeaders.Comparer.Equals(TableHeaders.Normalize(Headers[c]), TableHeaders.Normalize(header)) && Rows.Any(r => !r[c].IsBlank));

        /// <summary>
        /// Whether the two hold the same: the same headers, and the same value in each cell, row by row. Rows that are blank at the end
        /// are no data. Its name and the row it starts on are not asked.
        /// </summary>
        /// <param name="other">The other table.</param>
        /// <param name="alike">Two values that differ and are the same all the same, or null for none.</param>
        /// <exception cref="ArgumentNullException"><paramref name="other"/> is null.</exception>
        public bool HoldsWhat(TableContent other, Func<CellValue, CellValue, bool> alike = null)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            if (ReferenceEquals(this, other)) return true;
            if (!Headers.SequenceEqual(other.Headers, StringComparer.Ordinal)) return false;
            for (int r = 0; r < Math.Max(Rows.Count, other.Rows.Count); r++)
            {
                for (int c = 0; c < Headers.Count; c++)
                {
                    CellValue mine = r < Rows.Count ? Rows[r][c] : CellValue.Empty, theirs = r < other.Rows.Count ? other.Rows[r][c] : CellValue.Empty;
                    if (!mine.Equals(theirs) && (alike == null || !alike(mine, theirs))) return false;
                }
            }
            return true;
        }
    }
}
