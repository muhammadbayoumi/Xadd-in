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
        private readonly Dictionary<int, RowSnapshot> _rows;
        private readonly bool[] _isOwn, _isColumn;

        internal FormulaCells(TableSnapshot table, TableSchema schema)
        {
            HasAny = table.HasFormulas;
            Tells = table.TellsFormulas;
            _rows = table.Rows.ToDictionary(r => r.SheetRow - table.HeaderRow - 1);
            _isOwn = table.Headers.Select(h => schema.FindColumn(h) == null).ToArray();
            _isColumn = Enumerable.Range(0, table.Headers.Count).Select(c => Tells && table.Rows.Count > 0 && table.Rows.All(r => r.HoldsFormula(c))).ToArray();
        }

        // Of a table whose cells cannot be told: only whether there is one, and which columns are the user's own.
        private FormulaCells(bool hasAny, bool[] isOwn)
        {
            HasAny = hasAny;
            _rows = new Dictionary<int, RowSnapshot>();
            _isOwn = isOwn;
            _isColumn = new bool[isOwn.Length];
        }

        /// <summary>A table with none.</summary>
        internal static FormulaCells None { get; } = new FormulaCells(false, new bool[0]);

        /// <summary>What is known of the same table by its values alone, as from its file.</summary>
        internal FormulaCells Untold() => new FormulaCells(HasAny, _isOwn);

        /// <summary>Whether a cell of the table holds one.</summary>
        internal bool HasAny { get; }

        /// <summary>Whether it is known which.</summary>
        internal bool Tells { get; }

        /// <summary>
        /// Whether a cell holds one. Where nobody can tell, every cell of the user's own columns counts as one: rather a note that is not written than a
        /// formula that is written over.
        /// </summary>
        internal bool Holds(int row, int column)
        {
            RowSnapshot cells;
            return !Tells ? HasAny && column < _isOwn.Length && _isOwn[column] : _rows.TryGetValue(row, out cells) && cells.HoldsFormula(column);
        }

        /// <summary>Whether every row has one in a column: the program fills it in a new row by itself.</summary>
        internal bool Fills(int column) => column < _isColumn.Length && _isColumn[column];
    }
}
