using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;

namespace mbi.platform.projects
{
    /// <summary>
    /// Which cells of an open workbook's table hold a formula (#1956, section 4.1). Its value is worked out there, so nothing is written over it, and another
    /// value of it is no change of the user's. The rows are those of <see cref="OpenProject.ContentOf"/>, blank ones too.
    /// </summary>
    internal sealed class FormulaCells
    {
        // By row, the formula of each column relative to the row, or null.
        private readonly IReadOnlyDictionary<int, string[]> _rows;
        private readonly bool[] _isOwn;

        internal FormulaCells(TableSnapshot table, TableSchema schema)
            : this(table.HasFormulas, table.TellsFormulas, Own(table.Headers, schema),
                   (table.HasFormulas ? table.Rows : new RowSnapshot[0]).ToDictionary(r => r.SheetRow - table.HeaderRow - 1, r => Enumerable.Range(0, table.Headers.Count).Select(r.FormulaAt).ToArray()))
        {
        }

        private FormulaCells(bool hasAny, bool tells, bool[] isOwn, IReadOnlyDictionary<int, string[]> rows)
        {
            HasAny = hasAny;
            Tells = tells;
            _isOwn = isOwn;
            _rows = rows;
        }

        private static bool[] Own(IEnumerable<string> headers, TableSchema schema) => headers.Select(h => schema.FindColumn(TableHeaders.Normalize(h)) == null).ToArray();

        /// <summary>A table with none.</summary>
        internal static FormulaCells None { get; } = new FormulaCells(false, true, new bool[0], new Dictionary<int, string[]>());

        /// <summary>
        /// Where the formulas of the open workbook stand in its file, which tells only values: in the row of the same name, under the same header.
        /// </summary>
        /// <param name="book">The workbook's table as these cells were read.</param>
        /// <param name="file">The table as its file has it.</param>
        /// <param name="keys">Gives the names of a table's rows.</param>
        /// <param name="schema">The table.</param>
        internal FormulaCells InFile(TableContent book, TableContent file, Func<TableContent, IReadOnlyList<string>> keys, TableSchema schema)
        {
            Dictionary<string, int> Once(TableContent table) => keys(table).Select((key, row) => (Key: key, Row: row)).Where(k => k.Key.Length > 0).GroupBy(k => k.Key, TableReading.KeyComparer)
                .Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.Single().Row, TableReading.KeyComparer);
            Dictionary<string, int> there = Once(book);
            int[] columns = Enumerable.Range(0, file.Headers.Count).Select(c => BookWriting.ColumnIn(book, file, c)).ToArray();
            return new FormulaCells(HasAny, Tells, Own(file.Headers, schema), Once(file).Where(r => there.ContainsKey(r.Key)).ToDictionary(r => r.Value, r => columns.Select(c => c < 0 ? null : TextAt(there[r.Key], c)).ToArray()));
        }

        /// <summary>Whether a cell of the table holds one.</summary>
        internal bool HasAny { get; }

        /// <summary>Whether it is known which.</summary>
        internal bool Tells { get; }

        /// <summary>
        /// Whether a cell holds one. Where nobody can tell, every cell of the user's own columns counts as one: rather a note that is not written than a
        /// formula that is written over.
        /// </summary>
        internal bool Holds(int row, int column) => Tells ? TextAt(row, column) != null : IsKeptOut(column);

        /// <summary>Whether nothing is written into a column, also in a row that comes: one of the user's own, where nobody can tell the formulas.</summary>
        internal bool IsKeptOut(int column) => !Tells && HasAny && column < _isOwn.Length && _isOwn[column];

        /// <summary>The formula in a cell, relative to its row, or null.</summary>
        internal string TextAt(int row, int column)
        {
            string[] formulas;
            return _rows.TryGetValue(row, out formulas) ? formulas[column] : null;
        }
    }
}
