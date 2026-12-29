using System.Collections.Generic;
using System.Linq;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>The body of a table in Excel, as <see cref="BlocksInPlace"/> writes into it. A block's corner counts within the body, from 1.</summary>
    internal interface ITableBody
    {
        /// <summary>What Excel answers to whether the block's rows are hidden: false for none of them, true for all, and nothing for some.</summary>
        object RowsHidden(TableCellBlock block);

        /// <summary>Writes the block with one call.</summary>
        void Write(TableCellBlock block);
    }

    /// <summary>
    /// Puts the blocks of one plan into a table, each value in the row that it is for, or none of them (#2697). Under a filter Excel gives an array over several rows
    /// to those of them that show, from its beginning for each group, and says nothing of it: seen in Excel on 2026-12-29. The cells of one row are right there, in a
    /// hidden row too. Rows that a filter hides cannot be shown for the moment of a write: Excel leaves them hidden.
    /// </summary>
    internal static class BlocksInPlace
    {
        /// <summary>Whether each block can go in with one call. All of them are looked at before the first is written.</summary>
        internal static bool CanPut(ITableBody body, IReadOnlyList<TableCellBlock> blocks) =>
            blocks.All(block => block.Rows == 1 || (body.RowsHidden(block) is bool hidden && !hidden));

        /// <summary>Puts a block into rows that were just added, and that nobody has seen yet: row by row where one of them is hidden, as under a folded group.</summary>
        internal static void PutNew(ITableBody body, TableCellBlock block)
        {
            if (CanPut(body, new[] { block }))
            {
                body.Write(block);
                return;
            }
            for (int r = 0; r < block.Rows; r++)
            {
                var row = new object[1, block.Columns];
                for (int c = 0; c < block.Columns; c++) row[0, c] = block.Values[r, c];
                body.Write(new TableCellBlock(block.BodyRow + r, block.Column, row));
            }
        }

        /// <summary>Writes them, or nothing at all. False where a row of one of them is hidden.</summary>
        internal static bool Put(ITableBody body, IReadOnlyList<TableCellBlock> blocks)
        {
            if (!CanPut(body, blocks)) return false;
            foreach (TableCellBlock block in blocks) body.Write(block);
            return true;
        }
    }
}
