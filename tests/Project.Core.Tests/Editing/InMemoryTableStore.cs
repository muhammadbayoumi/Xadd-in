using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.hosting;

namespace mbi.platform.editing
{
    /// <summary>
    /// A workbook's tables for a test or a sample: a project's own (<see cref="ProjectTables"/>), with what only a test needs
    /// around them: the user, who types, sorts and deletes behind the window's back, and an Excel that refuses.
    /// </summary>
    public sealed class InMemoryTableStore : ITableStore
    {
        private readonly ProjectTables _tables;
        private WriteOutcome _failWith;
        private int _failCount;

        public InMemoryTableStore(IContentHasher hasher) => _tables = new ProjectTables(hasher);

        /// <summary>How many writes were asked for, those refused included.</summary>
        public int Calls { get; private set; }

        /// <summary>Puts a table in.</summary>
        public void Add(string tableId, string excelName, int headerRow, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<CellValue>> rows)
        {
            var content = new TableContent(tableId, excelName, headerRow, headers, rows);
            if (_tables.ContentOf(tableId) != null) throw new ArgumentException("The table '" + tableId + "' is already in.", nameof(tableId));
            _tables.Put(content);
        }

        /// <summary>The user types in a cell.</summary>
        public void SetCell(string tableId, int sheetRow, string header, CellValue value) => Change(tableId, (table, rows) =>
        {
            int column = table.Headers.ToList().FindIndex(h => string.Equals(h.Trim(), header.Trim(), StringComparison.OrdinalIgnoreCase));
            if (column < 0) throw new ArgumentException("The table has no column '" + header + "'.", nameof(header));
            rows[IndexOf(table, sheetRow)][column] = value;
        });

        /// <summary>The user sorts: a row goes to another's place.</summary>
        public void MoveRow(string tableId, int fromSheetRow, int toSheetRow) => Change(tableId, (table, rows) =>
        {
            int from = IndexOf(table, fromSheetRow), to = IndexOf(table, toSheetRow);
            CellValue[] row = rows[from];
            rows.RemoveAt(from);
            rows.Insert(to, row);
        });

        /// <summary>The user deletes the table.</summary>
        public void Remove(string tableId)
        {
            Get(tableId);
            _tables.Drop(tableId);
        }

        /// <summary>Excel refuses the next writes.</summary>
        public void FailNext(WriteOutcome outcome, int count = 1)
        {
            if (outcome == WriteOutcome.Written) throw new ArgumentException("A failure needs an outcome other than Written.", nameof(outcome));
            if (count < 1) throw new ArgumentOutOfRangeException(nameof(count));
            _failWith = outcome;
            _failCount = count;
        }

        public ReadResult Read(TableSchema schema) => _tables.Read(schema);

        public WriteResult Write(TableSchema schema, IReadOnlyList<CellWrite> writes)
            => schema == null || writes == null ? _tables.Write(schema, writes) : Refused() ?? _tables.Write(schema, writes);

        public WriteResult InsertRows(TableSchema schema, int position, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows)
            => schema == null || rows == null ? _tables.InsertRows(schema, position, rows) : Refused() ?? _tables.InsertRows(schema, position, rows);

        public WriteResult DeleteRows(TableSchema schema, IReadOnlyList<RowRef> rows)
            => schema == null || rows == null ? _tables.DeleteRows(schema, rows) : Refused() ?? _tables.DeleteRows(schema, rows);

        private WriteResult Refused()
        {
            Calls++;
            if (_failCount == 0) return null;
            _failCount--;
            return WriteResult.Fail(_failWith, "Refused as asked (" + _failWith + ").");
        }

        private void Change(string tableId, Action<TableContent, List<CellValue[]>> change)
        {
            TableContent table = Get(tableId);
            List<CellValue[]> rows = table.Rows.Select(row => row.ToArray()).ToList();
            change(table, rows);
            _tables.Put(new TableContent(table.TableId, table.ExcelName, table.HeaderRow, table.Headers, rows));
        }

        private TableContent Get(string tableId)
            => _tables.ContentOf(tableId) ?? throw new ArgumentException("No table '" + tableId + "' is in the store.", nameof(tableId));

        private static int IndexOf(TableContent table, int sheetRow)
        {
            int index = sheetRow - table.HeaderRow - 1;
            return index >= 0 && index < table.Rows.Count ? index : throw new ArgumentOutOfRangeException(nameof(sheetRow));
        }
    }
}
