using System;
using mbiXaddin.Infrastructure.Interop;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>A table's rows in Excel, as <see cref="RowsInOneCall"/> asks for them.</summary>
    internal sealed class ExcelTableRows : ITableRows
    {
        private readonly Excel.Worksheet _worksheet;
        private readonly Excel.ListObject _table;

        /// <summary>Takes a table of a sheet; both stay the caller's.</summary>
        public ExcelTableRows(Excel.Worksheet worksheet, Excel.ListObject table)
        {
            _worksheet = worksheet;
            _table = table;
        }

        /// <inheritdoc/>
        public int Count
        {
            get
            {
                Excel.ListRows rows = null;
                try
                {
                    rows = _table.ListRows;
                    return rows.Count;
                }
                finally { ComInterop.Release(rows); }
            }
        }

        /// <inheritdoc/>
        public void Add(int? position)
        {
            Excel.ListRows rows = null;
            Excel.ListRow row = null;
            try
            {
                rows = _table.ListRows;
                row = position == null ? rows.Add(Type.Missing) : rows.Add(position.Value);
            }
            finally
            {
                ComInterop.Release(row);
                ComInterop.Release(rows);
            }
        }

        /// <inheritdoc/>
        public void PushDown(int position, int count) => With(position, count, null, rows => rows.Insert(Excel.XlInsertShiftDirection.xlShiftDown, Excel.XlInsertFormatOrigin.xlFormatFromRightOrBelow));

        /// <inheritdoc/>
        public bool[,] Filled(int position, int count)
        {
            bool[,] filled = null;
            With(position, count, null, cells =>
            {
                filled = new bool[count, Columns(cells)];
                if (cells.HasFormula is bool none && !none) return;
                for (int c = 0; c < filled.GetLength(1); c++)
                {
                    int column = c;
                    object holds = null;
                    With(position, count, column, cell => holds = cell.HasFormula);
                    for (int r = 0; r < count; r++) filled[r, c] = holds is bool all ? all : ExcelTables.HoldsFormula(cells, r, c);
                }
            });
            return filled;
        }

        private static int Columns(Excel.Range cells)
        {
            Excel.Range columns = null;
            try
            {
                columns = cells.Columns;
                return columns.Count;
            }
            finally { ComInterop.Release(columns); }
        }

        /// <inheritdoc/>
        public void FillAs(int position, int count, int column, int of)
        {
            object formula = null;
            With(of, 1, column, cell => formula = cell.FormulaR1C1);
            With(position, count, column, cells => cells.FormulaR1C1 = formula);
        }

        /// <inheritdoc/>
        public void Write(TableCellBlock block)
        {
            Excel.Range body = null;
            try
            {
                body = _table.DataBodyRange;
                if (!ExcelTableStore.SetBlocks(_worksheet, body, new[] { block })) throw new InvalidOperationException("Rows that were just added are hidden.");
            }
            finally { ComInterop.Release(body); }
        }

        /// <inheritdoc/>
        public void Delete(int position, int count) => With(position, count, null, rows => rows.Delete(Excel.XlDeleteShiftDirection.xlShiftUp));

        // Some rows of the body, or one column of them.
        private void With(int position, int count, int? column, Action<Excel.Range> act)
        {
            Excel.Range body = null, cells = null, first = null, last = null, range = null;
            try
            {
                body = _table.DataBodyRange;
                cells = body.Cells;
                first = (Excel.Range)cells[position, column + 1 ?? 1];
                last = (Excel.Range)cells[position + count - 1, column + 1 ?? Columns(body)];
                range = _worksheet.Range[first, last];
                act(range);
            }
            finally
            {
                ComInterop.Release(range);
                ComInterop.Release(last);
                ComInterop.Release(first);
                ComInterop.Release(cells);
                ComInterop.Release(body);
            }
        }
    }
}
