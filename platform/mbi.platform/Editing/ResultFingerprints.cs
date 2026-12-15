using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.hosting;

namespace mbi.platform.editing
{
    /// <summary>
    /// A result table's cells as Excel gives them back after a write: the <c>Value2</c> of its whole range, header row
    /// first and total row last (<c>ListObject.Range</c>). The host's Excel layer fills it on Excel's thread.
    /// </summary>
    public sealed class ResultTableCells
    {
        /// <summary>Creates the cells of a table.</summary>
        /// <param name="name">The Excel table's name.</param>
        /// <param name="rows">The range's rows, the header row included.</param>
        /// <param name="columns">The range's columns.</param>
        /// <param name="value2">The range's <c>Value2</c>.</param>
        public ResultTableCells(string name, int rows, int columns, object value2)
        {
            ExcelNames.CheckTableName(name, nameof(name));
            if (rows < 1 || rows > RawTable.LastSheetRow) throw new ArgumentOutOfRangeException(nameof(rows));
            if (columns < 1 || columns > RawTable.SheetColumns) throw new ArgumentOutOfRangeException(nameof(columns));

            object[,] grid = ExcelValues.ToGrid(value2, rows, columns, nameof(value2));
            var cells = new CellValue[rows, columns];
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < columns; c++)
                {
                    if (!ExcelValues.TryRead(grid[r, c], out cells[r, c]))
                        throw new ArgumentException("Value2 never gives a " + grid[r, c].GetType().Name + ".", nameof(value2));
                }
            }

            Name = name;
            Cells = cells;
        }

        /// <summary>The Excel table's name.</summary>
        public string Name { get; }

        /// <summary>The range's rows, the header row included.</summary>
        public int RowCount => Cells.GetLength(0);

        /// <summary>The range's columns.</summary>
        public int ColumnCount => Cells.GetLength(1);

        internal CellValue[,] Cells { get; }
    }

    /// <summary>The output fingerprint of a result sheet: row 4 of its stamp (design 4.6, R-02).</summary>
    public static class ResultFingerprints
    {
        /// <summary>
        /// The SHA-256 of the canonical text of the sheet's tables as read back, format "mbi.result-fingerprint/1": each
        /// table under its name, in the sheet's order, every row in the range's order, every cell as the same token an
        /// input table's fingerprint uses (design 3.6.6). Nothing depends on culture. A value changed, moved to another
        /// row or table, or turned from a number into text changes it.
        /// </summary>
        /// <param name="tables">The sheet's tables, in the sheet's order.</param>
        /// <param name="hasher">The host's hasher.</param>
        public static string Of(IReadOnlyList<ResultTableCells> tables, IContentHasher hasher)
        {
            if (tables == null || tables.Count == 0) throw new ArgumentException("A result sheet has at least one table.", nameof(tables));
            if (tables.Any(t => t == null)) throw new ArgumentException("A table is missing.", nameof(tables));
            if (hasher == null) throw new ArgumentNullException(nameof(hasher));

            return hasher.Sha256Hex(Fingerprints.ResultText(tables));
        }
    }
}
