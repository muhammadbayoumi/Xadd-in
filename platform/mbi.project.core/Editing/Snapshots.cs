using System;
using System.Linq;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using mbi.platform.hosting;

namespace mbi.platform.editing
{
    /// <summary>One row of a table as it was read: its key, where it sits, and its values (design 3.6.1).</summary>
    public sealed class RowSnapshot
    {
        private readonly CellValue[] _cells;
        private readonly IReadOnlyDictionary<string, int> _columnOf;
        private readonly TableSchema _schema;
        private readonly string[] _formulas;

        internal RowSnapshot(string key, int sheetRow, CellValue[] cells, IReadOnlyDictionary<string, int> columnOf, TableSchema schema, string[] formulas = null)
        {
            _formulas = formulas;
            Key = key;
            SheetRow = sheetRow;
            _cells = cells;
            _columnOf = columnOf;
            _schema = schema;
        }

        /// <summary>
        /// The row's key, built from its key columns in the schema's order: in a choice column the choice the cell stands
        /// for, in the choice's own spelling; otherwise text trimmed, a number in G17 with the invariant culture, TRUE or
        /// FALSE. The parts of a key of several columns are joined by U+001F, each with a backslash doubled and a U+001F
        /// written as \x1F. "" when a key cell is blank or holds an error, when a key column is missing, and always in a
        /// table of one row. Keys compare with <see cref="TableReading.KeyComparer"/>. Rows are known by their key, never
        /// by position, because sorting and inserting move them (design 3.6.3).
        /// </summary>
        public string Key { get; }

        /// <summary>The row's number on the sheet, counted from 1.</summary>
        public int SheetRow { get; }

        /// <summary>
        /// The value under a header, matched trimmed and ignoring case, a user's own columns included; under a header that
        /// appears twice, the first column's. A column of the schema that the table lacks gives an empty value. A header in
        /// neither the table nor the schema is the module's mistake, and throws <see cref="KeyNotFoundException"/>.
        /// </summary>
        public CellValue this[string header]
        {
            get
            {
                if (header == null) throw new ArgumentNullException(nameof(header));
                int column;
                if (_columnOf.TryGetValue(TableHeaders.Normalize(header), out column)) return _cells[column];
                if (_schema.FindColumn(header) != null) return CellValue.Empty;
                throw new KeyNotFoundException("The table has no column '" + header + "'.");
            }
        }

        // The cell of a column by its place, for one no header leads to (RowCells); a blank row has none.
        internal CellValue At(int column) => column < _cells.Length ? _cells[column] : CellValue.Empty;

        /// <summary>The formula in the cell of a column, relative to its row (R1C1), or null; where the read tells (<see cref="TableSnapshot.TellsFormulas"/>).</summary>
        internal string FormulaAt(int column) => _formulas?[column];

        /// <summary>Whether a formula stands in the cell of a column, by its place in the table. Not where the read does not tell.</summary>
        public bool HoldsFormula(int column) => FormulaAt(column) != null;
    }

    /// <summary>One table as it was read, holding no COM object (design 3.6.1, 3.6.3).</summary>
    public sealed class TableSnapshot
    {
        internal TableSnapshot(string tableId, string excelName, IReadOnlyList<string> headers, IReadOnlyList<RowSnapshot> rows,
                               IReadOnlyList<TableProblem> problems, bool hasFormulas, string fingerprint, int headerRow,
                               int bodyRowCount, bool tellsFormulas = false)
        {
            TellsFormulas = tellsFormulas;
            TableId = tableId;
            ExcelName = excelName;
            HeaderRow = headerRow;
            BodyRowCount = bodyRowCount;
            Headers = headers;
            Rows = rows;
            Problems = problems;
            HasFormulas = hasFormulas;
            Fingerprint = fingerprint;
        }

        /// <summary>The schema's table id.</summary>
        public string TableId { get; }

        /// <summary>The Excel table's name as it was found.</summary>
        public string ExcelName { get; }

        /// <summary>The table's header row on the sheet, counted from 1; the body starts on the row below.</summary>
        public int HeaderRow { get; }

        /// <summary>
        /// How many rows the table's body has on the sheet, fully blank rows included, so a body position for
        /// <see cref="EditBatch.InsertRow"/> runs from 0 to this count (a row's position is its sheet row minus
        /// <see cref="HeaderRow"/> minus 1).
        /// </summary>
        public int BodyRowCount { get; }

        /// <summary>The headers in sheet order, trimmed, a user's own columns included.</summary>
        public IReadOnlyList<string> Headers { get; }

        /// <summary>The rows in sheet order. A fully blank row is skipped without a finding (design 4.2.3).</summary>
        public IReadOnlyList<RowSnapshot> Rows { get; }

        /// <summary>
        /// The row a reference to a row or a cell names (<see cref="TableEntities"/>), or <c>null</c> where the table holds none:
        /// the first with the key. Rows whose key is blank share one name, "", so of those it is the one with a problem in the
        /// column the reference names, or with any where it names none; else the first of them (#1599's gate).
        /// </summary>
        /// <param name="key">The row's key, "" for a blank one.</param>
        /// <param name="header">The column's header, or <c>null</c> for a reference to the row.</param>
        /// <exception cref="ArgumentNullException"><paramref name="key"/> is null.</exception>
        public RowSnapshot RowNamed(string key, string header)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            List<RowSnapshot> named = Rows.Where(r => TableReading.KeyComparer.Equals(r.Key, key)).ToList();
            if (key.Length > 0 || named.Count < 2) return named.FirstOrDefault();
            string column = TableHeaders.Normalize(header);
            TableProblem problem = Problems.FirstOrDefault(p => p.Key != null && p.Key.Length == 0
                && (column == null || TableHeaders.Comparer.Equals(TableHeaders.Normalize(p.Header), column)));
            return named.FirstOrDefault(r => problem != null && r.SheetRow == problem.SheetRow) ?? named[0];
        }

        /// <summary>The same read with other problems, for a view that shows only some of them.</summary>
        internal TableSnapshot With(IReadOnlyList<TableProblem> problems) =>
            new TableSnapshot(TableId, ExcelName, Headers, Rows, problems, HasFormulas, Fingerprint, HeaderRow, BodyRowCount, TellsFormulas);

        /// <summary>What is wrong: the table's own problems first, then each row's, in sheet order.</summary>
        public IReadOnlyList<TableProblem> Problems { get; }

        /// <summary>Whether any cell of the body holds a formula (SR-l).</summary>
        public bool HasFormulas { get; }

        /// <summary>Whether its rows tell which of their cells hold one (<see cref="RowSnapshot.HoldsFormula"/>). A host may know only that some do.</summary>
        internal bool TellsFormulas { get; }

        /// <summary>The fingerprint of what the schema knows of the table (design 3.6.6).</summary>
        public string Fingerprint { get; }
    }

    /// <summary>The tables of one workbook read together, with one fingerprint (design 3.6.1, 3.6.6).</summary>
    public sealed class WorkbookSnapshot
    {
        /// <summary>Creates a snapshot of tables with distinct table ids. The version is the caller's count of reads.</summary>
        public WorkbookSnapshot(IEnumerable<TableSnapshot> tables, long version, IContentHasher hasher)
        {
            if (tables == null) throw new ArgumentNullException(nameof(tables));
            if (version < 0) throw new ArgumentOutOfRangeException(nameof(version));
            if (hasher == null) throw new ArgumentNullException(nameof(hasher));

            var map = new Dictionary<string, TableSnapshot>(StringComparer.Ordinal);
            foreach (TableSnapshot table in tables)
            {
                if (table == null) throw new ArgumentException("A table is missing.", nameof(tables));
                if (map.ContainsKey(table.TableId))
                    throw new ArgumentException("Two tables have the id '" + table.TableId + "'.", nameof(tables));
                map.Add(table.TableId, table);
            }

            Tables = new ReadOnlyDictionary<string, TableSnapshot>(map);
            Fingerprint = Fingerprints.OfWorkbook(map.Values, hasher);
            Version = version;
        }

        /// <summary>The tables by table id.</summary>
        public IReadOnlyDictionary<string, TableSnapshot> Tables { get; }

        /// <summary>The fingerprint of the table fingerprints, in table id order (design 3.6.6).</summary>
        public string Fingerprint { get; }

        /// <summary>The caller's count of reads, so a newer snapshot is told from an older one.</summary>
        public long Version { get; }
    }
}
