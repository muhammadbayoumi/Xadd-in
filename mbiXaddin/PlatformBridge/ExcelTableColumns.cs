using System;
using mbi.platform.editing;
using mbiXaddin.Infrastructure.Engines;
using mbiXaddin.Infrastructure.Interop;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>A table's columns in Excel, as <see cref="NewColumns"/> asks for them. On Excel's thread.</summary>
    internal sealed class ExcelTableColumns : ITableColumns
    {
        private readonly Excel.Worksheet _worksheet;
        private readonly Excel.ListObject _table;

        /// <summary>Takes a table of a sheet; both stay the caller's.</summary>
        public ExcelTableColumns(Excel.Worksheet worksheet, Excel.ListObject table)
        {
            _worksheet = worksheet;
            _table = table;
        }

        /// <inheritdoc/>
        public string SheetName => _worksheet.Name;

        /// <inheritdoc/>
        public bool IsProtected => _worksheet.ProtectContents;

        /// <inheritdoc/>
        public bool HasRoom
        {
            get
            {
                SheetRange own = RangeOf(_table);
                if (own.LastColumn >= RawTable.SheetColumns) return false;
                Excel.ListObjects tables = null;
                Excel.Range used = null;
                try
                {
                    tables = _worksheet.ListObjects;
                    for (int i = 1; i <= tables.Count; i++)
                    {
                        Excel.ListObject other = null;
                        try
                        {
                            other = tables[i];
                            if (NewColumns.IsInTheWay(own, RangeOf(other))) return false;
                        }
                        finally { ComInterop.Release(other); }
                    }
                    used = _worksheet.UsedRange;
                    int last = Placed(used).LastColumn;
                    return last <= own.LastColumn || IsEmpty(own.FirstRow, own.LastColumn + 1, own.LastRow, last);
                }
                finally
                {
                    ComInterop.Release(used);
                    ComInterop.Release(tables);
                }
            }
        }

        /// <inheritdoc/>
        public void Add()
        {
            Excel.ListColumns columns = null;
            Excel.ListColumn column = null;
            try
            {
                columns = _table.ListColumns;
                column = columns.Add(Type.Missing);
            }
            finally
            {
                ComInterop.Release(column);
                ComInterop.Release(columns);
            }
        }

        /// <inheritdoc/>
        public void Name(string header) => WithLast(column => column.Name = header);

        /// <inheritdoc/>
        public void Look(ColumnDraft draft)
        {
            SheetRange own = RangeOf(_table);
            Excel.ListRows rows = null;
            int count;
            try
            {
                rows = _table.ListRows;
                count = rows.Count;
            }
            finally { ComInterop.Release(rows); }

            // A table with no row has one all the same, the row a new one is typed in, as where the table is made. A row of totals is none of them.
            ExcelTableSheet.Look(_worksheet, own.FirstRow, own.LastColumn, own.FirstRow + Math.Max(1, count), draft);
        }

        /// <inheritdoc/>
        public void Delete() => WithLast(column => column.Delete());

        private void WithLast(Action<Excel.ListColumn> act)
        {
            Excel.ListColumns columns = null;
            Excel.ListColumn column = null;
            try
            {
                columns = _table.ListColumns;
                column = columns[columns.Count];
                act(column);
            }
            finally
            {
                ComInterop.Release(column);
                ComInterop.Release(columns);
            }
        }

        private bool IsEmpty(int firstRow, int firstColumn, int lastRow, int lastColumn)
        {
            bool isEmpty = false;
            Excel.Application app = null;
            Excel.WorksheetFunction functions = null;
            try
            {
                app = _worksheet.Application;
                functions = app.WorksheetFunction;
                WorksheetRenderer.WithRange(_worksheet, firstRow, firstColumn, lastRow, lastColumn, cells => isEmpty = functions.CountA(cells) == 0);
                return isEmpty;
            }
            finally
            {
                ComInterop.Release(functions);
                ComInterop.Release(app);
            }
        }

        private static SheetRange RangeOf(Excel.ListObject table)
        {
            Excel.Range range = null;
            try
            {
                range = table.Range;
                return Placed(range);
            }
            finally { ComInterop.Release(range); }
        }

        private static SheetRange Placed(Excel.Range range)
        {
            Excel.Range rows = null, columns = null;
            try
            {
                rows = range.Rows;
                columns = range.Columns;
                int row = range.Row, column = range.Column;
                return new SheetRange(row, row + rows.Count - 1, column, column + columns.Count - 1);
            }
            finally
            {
                ComInterop.Release(columns);
                ComInterop.Release(rows);
            }
        }
    }
}
