using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using mbi.platform.editing;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>What <see cref="NewColumns"/> asks of a table in Excel. The last column is the one that was added last.</summary>
    internal interface ITableColumns
    {
        /// <summary>The name of its sheet.</summary>
        string SheetName { get; }

        /// <summary>Whether the sheet is protected.</summary>
        bool IsProtected { get; }

        /// <summary>Whether nothing stands to the right of the table in its rows: no value, no other table, and not the sheet's end.</summary>
        bool HasRoom { get; }

        /// <summary>Adds a column behind the others, under a name of Excel's.</summary>
        void Add();

        /// <summary>Names the last column.</summary>
        void Name(string header);

        /// <summary>Gives the last column the format, the list and the width that it has in a new table, and none of its neighbour's.</summary>
        void Look(ColumnDraft draft);

        /// <summary>Takes the last column out.</summary>
        void Delete();
    }

    /// <summary>
    /// Adds the product's columns that a table lacks, as its last ones (#2643). Nothing is changed where the sheet is protected or something stands in the way,
    /// and a column that could not be made whole goes again. A refusal here is never "busy": Excel gives one code for that and for what can never be done, and the
    /// edit would wait for good, with all that come after it.
    /// </summary>
    internal static class NewColumns
    {
        /// <param name="table">The table.</param>
        /// <param name="schema">Its schema, which says how each column looks.</param>
        /// <param name="columns">The columns, in the order they are added.</param>
        /// <param name="quiet">Holds Excel's events and macros back until it is disposed: none may sort the table before its values are in.</param>
        /// <param name="write">Writes the values, once every column is there.</param>
        internal static WriteResult Put(ITableColumns table, TableSchema schema, IReadOnlyList<ColumnSpec> columns, Func<IDisposable> quiet, Func<WriteResult> write)
        {
            if (table.IsProtected) return TableWriteMap.Locked(table.SheetName);
            if (!table.HasRoom) return TableWriteMap.NoRoom(columns[0].Header, table.SheetName);
            IReadOnlyList<ColumnDraft> looks = TableSheetDraft.For(schema).Columns;
            using (quiet())
            {
                foreach (ColumnSpec column in columns)
                {
                    try
                    {
                        table.Add();
                        try
                        {
                            table.Name(column.Header);
                            table.Look(looks.First(l => l.Header == column.Header));
                        }
                        catch (Exception)
                        {
                            table.Delete();
                            throw;
                        }
                    }
                    catch (COMException refusal) when (refusal.ErrorCode == ExcelRefusals.EditMode)
                    {
                        return TableWriteMap.NotAdded(column.Header, table.SheetName);
                    }
                }
                return write();
            }
        }

        /// <summary>Whether another table stands in the way of a column behind a table: to its right, and in one of its rows.</summary>
        internal static bool IsInTheWay(SheetRange table, SheetRange other) =>
            other.FirstColumn > table.LastColumn && other.FirstRow <= table.LastRow && other.LastRow >= table.FirstRow;
    }
}
