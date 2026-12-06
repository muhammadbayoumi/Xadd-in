using System;
using System.Collections.Generic;

namespace mbi.stationx.ui
{
    /// <summary>
    /// A table as plain values, the way a sheet holds them: a header row, then rows of cells. A cell is null when it
    /// is blank, a finite <see cref="double"/> for a number, or a <see cref="string"/> for text. A grid is a copy:
    /// what it was made from can change afterwards, and it does not.
    /// </summary>
    public sealed class TableGrid
    {
        /// <summary>Copies a header row and the rows under it; each row has one cell per header.</summary>
        public TableGrid(IEnumerable<string> headers, IEnumerable<IEnumerable<object>> rows)
        {
            throw new NotImplementedException();
        }

        /// <summary>The headers, in sheet order, as the table holds them.</summary>
        public IReadOnlyList<string> Headers { get; }

        /// <summary>The rows, in sheet order; each has one cell per header.</summary>
        public IReadOnlyList<IReadOnlyList<object>> Rows { get; }

        /// <summary>The index of a column, its header matched trimmed and ignoring case; -1 when there is none.</summary>
        public int ColumnOf(string header)
        {
            throw new NotImplementedException();
        }

        /// <summary>A cell by row and header; null when it is blank or the table has no such column.</summary>
        public object Cell(int row, string header)
        {
            throw new NotImplementedException();
        }

        /// <summary>Throws unless <paramref name="cell"/> is null, a string, or a finite double.</summary>
        internal static void CheckCell(object cell, string paramName)
        {
            throw new NotImplementedException();
        }
    }
}
