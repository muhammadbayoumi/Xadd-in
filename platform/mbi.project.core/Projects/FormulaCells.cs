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
        private readonly HashSet<(int Row, int Column)> _cells;
        private readonly bool[] _isOwn;

        internal FormulaCells(TableSnapshot table, TableSchema schema) : this(table.HasFormulas, !table.HasFormulas || table.Formulas != null, table.Headers, schema)
        {
            if (table.Formulas != null) _cells.UnionWith(table.Formulas.Select(f => (f.SheetRow - table.HeaderRow - 1, f.Column)));
        }

        /// <param name="table">A table of the workbook's file.</param>
        /// <param name="cells">The file's cells with a formula, of any table.</param>
        /// <param name="schema">The table.</param>
        internal FormulaCells(TableContent table, IEnumerable<FormulaCell> cells, TableSchema schema) : this(true, true, table.Headers, schema) =>
            _cells.UnionWith(cells.Where(c => c.TableId == table.TableId).Select(c => (c.SheetRow - table.HeaderRow - 1, c.Column)));

        private FormulaCells(bool hasAny, bool tells, IEnumerable<string> headers, TableSchema schema)
        {
            HasAny = hasAny;
            Tells = tells;
            _isOwn = headers.Select(h => schema.FindColumn(TableHeaders.Normalize(h)) == null).ToArray();
            _cells = new HashSet<(int Row, int Column)>();
        }

        /// <summary>Whether a cell of the table can hold one.</summary>
        internal bool HasAny { get; }

        /// <summary>Whether it is known which.</summary>
        internal bool Tells { get; }

        /// <summary>
        /// Whether a cell holds one. Where nobody can tell, every cell of the user's own columns counts as one: rather a note that is not written than a
        /// formula that is written over.
        /// </summary>
        internal bool Holds(int row, int column) => Tells ? _cells.Contains((row, column)) : IsKeptOut(column);

        /// <summary>Whether nothing is written into a column, also in a row that comes: one of the user's own, where nobody can tell the formulas. One behind the table's own is the product's, and comes with its first value.</summary>
        internal bool IsKeptOut(int column) => !Tells && HasAny && column < _isOwn.Length && _isOwn[column];
    }
}
