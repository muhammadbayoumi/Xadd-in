using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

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
            if (headers == null) throw new ArgumentNullException(nameof(headers));
            if (rows == null) throw new ArgumentNullException(nameof(rows));
            string[] heads = headers.ToArray();
            if (heads.Any(h => h == null)) throw new ArgumentException("A header is null.", nameof(headers));

            var copy = new List<IReadOnlyList<object>>();
            foreach (IEnumerable<object> row in rows)
            {
                if (row == null) throw new ArgumentException("Row " + copy.Count + " is null.", nameof(rows));
                object[] cells = row.ToArray();
                if (cells.Length != heads.Length)
                {
                    throw new ArgumentException("Row " + copy.Count + " has " + cells.Length + " cells for "
                                                + heads.Length + " headers.", nameof(rows));
                }
                foreach (object cell in cells)
                    CheckCell(cell, nameof(rows));
                copy.Add(Array.AsReadOnly(cells));
            }
            Headers = Array.AsReadOnly(heads);
            Rows = copy.AsReadOnly();
        }

        /// <summary>The headers, in sheet order, as the table holds them.</summary>
        public IReadOnlyList<string> Headers { get; }

        /// <summary>The rows, in sheet order; each has one cell per header.</summary>
        public IReadOnlyList<IReadOnlyList<object>> Rows { get; }

        /// <summary>The index of a column, its header matched trimmed and ignoring case; -1 when there is none.</summary>
        public int ColumnOf(string header)
        {
            return ColumnOf(Headers, header);
        }

        /// <summary>The index of a header in a header row, matched trimmed and ignoring case; -1 when there is none.</summary>
        internal static int ColumnOf(IReadOnlyList<string> headers, string header)
        {
            for (int i = 0; i < headers.Count; i++)
            {
                if (Names.Same(headers[i], header)) return i;
            }
            return -1;
        }

        /// <summary>A cell by row and header; null when it is blank or the table has no such column.</summary>
        public object Cell(int row, string header)
        {
            if (row < 0 || row >= Rows.Count) throw new ArgumentOutOfRangeException(nameof(row), row, "No such row.");
            int column = ColumnOf(header);
            return column < 0 ? null : Rows[row][column];
        }

        /// <summary>Throws unless <paramref name="cell"/> is null, a string, or a finite double.</summary>
        internal static void CheckCell(object cell, string paramName)
        {
            if (cell == null || cell is string) return;
            if (!(cell is double))
                throw new ArgumentException("A cell holds a double, a string or nothing, not a " + cell.GetType().Name + ".", paramName);
            double number = (double)cell;
            if (double.IsNaN(number) || double.IsInfinity(number))
                throw new ArgumentException("A number in a cell is finite, not " + number.ToString(CultureInfo.InvariantCulture) + ".", paramName);
        }
    }
}
