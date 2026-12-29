using System;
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

        /// <summary>What puts one cell back as it is now, its formula included.</summary>
        Action Keep(TableCellBlock cell);

        /// <summary>Holds Excel's events back until it is disposed.</summary>
        IDisposable HoldEvents();
    }

    /// <summary>
    /// Puts the blocks of one plan into a table, each value in the row that it is for (#2697).
    /// Where a filter hides a row of a block, Excel gives the values of one array to other rows, and says nothing of it. There each cell is a write of its own.
    /// Between two writes no macro of the workbook's may sort the table: the plan has proved the rows once, before the first. So the events are held until the last
    /// write, and the workbook and RebarX's windows hear of the change once, when every value is in.
    /// </summary>
    internal static class BlocksInPlace
    {
        /// <summary>Writes them, or throws what Excel said. A block that went in cell by cell is then as it was before: it is all there, or none of it.</summary>
        internal static void Put(ITableBody body, IReadOnlyList<TableCellBlock> blocks)
        {
            var writes = new List<KeyValuePair<TableCellBlock, bool>>();
            foreach (TableCellBlock block in blocks)
            {
                bool isCell = block.Rows == 1 && block.Columns == 1;
                IReadOnlyList<TableCellBlock> parts = TableWriteMap.Writes(block, isCell ? false : body.RowsHidden(block));
                writes.AddRange(parts.Select(part => new KeyValuePair<TableCellBlock, bool>(part, parts.Count > 1)));
            }
            if (writes.Count == 0) return;

            var back = new Stack<Action>();
            void Write(KeyValuePair<TableCellBlock, bool> write)
            {
                if (write.Value) back.Push(body.Keep(write.Key));
                body.Write(write.Key);
            }
            try
            {
                if (writes.Count > 1)
                    using (body.HoldEvents())
                        for (int i = 0; i < writes.Count - 1; i++) Write(writes[i]);
                Write(writes[writes.Count - 1]);
            }
            catch (Exception)
            {
                PutBack(body, back);
                throw;
            }
        }

        private static void PutBack(ITableBody body, Stack<Action> back)
        {
            if (back.Count == 0) return;
            try
            {
                using (body.HoldEvents())
                    while (back.Count > 0)
                    {
                        // One that Excel does not take back, such as the cell it refused, leaves the others to go.
                        try { back.Pop()(); }
                        catch (Exception) { }
                    }
            }
            catch (Exception)
            {
                // Excel takes no call by now. The refusal that began it is what is told, and the next read finds what is there.
            }
        }
    }
}
