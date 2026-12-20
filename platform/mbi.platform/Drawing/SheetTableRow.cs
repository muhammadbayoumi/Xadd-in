using System;
using System.Collections.Generic;
using System.Linq;

namespace mbi.platform.drawing
{
    /// <summary>
    /// One row of a table on paper: its height and its cells, left to right. Rows of one table may split into different
    /// cells, as a title block's do (#1106).
    /// </summary>
    public sealed class SheetTableRow
    {
        /// <summary>Creates a row. The list of cells is copied.</summary>
        /// <param name="height">The height in millimetres: over 0 and at most <see cref="Scene.MostSize"/>.</param>
        /// <param name="cells">The cells, left to right; at least one.</param>
        /// <exception cref="ArgumentNullException"><paramref name="cells"/> is null.</exception>
        /// <exception cref="ArgumentException">The list of cells is empty or holds a null cell.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The height is not over 0, not finite or too large.</exception>
        public SheetTableRow(double height, IReadOnlyList<SheetCell> cells)
        {
            Height = Require.Size(height, nameof(height));
            Cells = Require.Items(cells, nameof(cells));
            if (Cells.Count == 0) throw new ArgumentException("A row has at least one cell.", nameof(cells));
            Width = Cells.Sum(cell => cell.Width);
        }

        /// <summary>The height in millimetres.</summary>
        public double Height { get; }

        /// <summary>The cells, left to right.</summary>
        public IReadOnlyList<SheetCell> Cells { get; }

        /// <summary>The width in millimetres: the sum of the cells' widths.</summary>
        public double Width { get; }
    }
}
