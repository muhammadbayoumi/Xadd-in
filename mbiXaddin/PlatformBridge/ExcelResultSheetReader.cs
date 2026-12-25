// ExcelResultSheetReader.cs: reads a result sheet for the planner, and its tables back after a write (P3c, #303).
// It fills ExistingSheet and ResultTableCells from Excel alone: every rule stays in mbi.platform's ResultSheetPlanner.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbiXaddin.Infrastructure.Engines;
using mbiXaddin.Infrastructure.Interop;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>
    /// Reads a result sheet for the planner and its tables back after a write, on Excel's thread, and holds no COM object
    /// after a member returns, except the one a member's summary hands to its caller (design 3.6.9, Inspect; 4.6, R-02).
    /// Reading leaves Excel's undo list alone (SP-E1 Q2), and nothing here activates or selects.
    /// </summary>
    internal static class ExcelResultSheetReader
    {
        /// <summary>
        /// The worksheet named <paramref name="sheetName"/> under <see cref="StringComparison.Ordinal"/>, or <c>null</c>.
        /// Runs on Excel's thread. The worksheet returned is the caller's to release.
        /// </summary>
        public static Excel.Worksheet FindWorksheet(Excel.Workbook workbook, string sheetName)
        {
            if (workbook == null) throw new ArgumentNullException(nameof(workbook));
            if (string.IsNullOrWhiteSpace(sheetName)) throw new ArgumentException("A sheet name is required.", nameof(sheetName));

            Excel.Sheets worksheets = null;
            try
            {
                worksheets = workbook.Worksheets;
                int count = worksheets.Count;
                for (int i = 1; i <= count; i++)
                {
                    Excel.Worksheet worksheet = null;
                    try
                    {
                        worksheet = (Excel.Worksheet)worksheets[i];
                        if (string.Equals(worksheet.Name, sheetName, StringComparison.Ordinal))
                        {
                            Excel.Worksheet found = worksheet;
                            worksheet = null;
                            return found;
                        }
                    }
                    finally { ComInterop.Release(worksheet); }
                }
                return null;
            }
            finally { ComInterop.Release(worksheets); }
        }

        /// <summary>
        /// The table on <paramref name="sheet"/> named <paramref name="tableName"/>, Excel's table names ignoring case, or
        /// <c>null</c>. It walks the sheet's tables rather than <c>ListObjects[name]</c>, whose handling of case was never
        /// measured (#374 item 11). Runs on Excel's thread. The table returned is the caller's to release.
        /// </summary>
        public static Excel.ListObject FindTable(Excel.Worksheet sheet, string tableName)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            if (string.IsNullOrWhiteSpace(tableName)) throw new ArgumentException("A table name is required.", nameof(tableName));

            Excel.ListObjects listObjects = null;
            try
            {
                listObjects = sheet.ListObjects;
                int count = listObjects.Count;
                for (int i = 1; i <= count; i++)
                {
                    Excel.ListObject listObject = null;
                    try
                    {
                        listObject = listObjects[i];
                        if (string.Equals(listObject.Name, tableName, StringComparison.OrdinalIgnoreCase))
                        {
                            Excel.ListObject found = listObject;
                            listObject = null;
                            return found;
                        }
                    }
                    finally { ComInterop.Release(listObject); }
                }
                return null;
            }
            finally { ComInterop.Release(listObjects); }
        }

        /// <summary>
        /// The planner's <c>inspect</c>: the sheet named <paramref name="sheetName"/> (the spelling
        /// <see cref="ExcelTables.ReadNames"/> gave) as the planner reads it: A1:C7's <c>Value2</c>, its tables in header-row
        /// order, and the last row of its used range. A chart sheet of that name reads as an empty sheet with no table, so the
        /// planner moves on to "(2)" (#343 item 21). Each table whose header row is switched off is added to
        /// <paramref name="headerRowHidden"/>; the writer refuses to write over it (#303, P3c answer 4). Runs on Excel's thread.
        /// </summary>
        public static ExistingSheet Inspect(Excel.Workbook workbook, string sheetName, ICollection<string> headerRowHidden)
        {
            if (workbook == null) throw new ArgumentNullException(nameof(workbook));
            if (string.IsNullOrWhiteSpace(sheetName)) throw new ArgumentException("A sheet name is required.", nameof(sheetName));
            if (headerRowHidden == null) throw new ArgumentNullException(nameof(headerRowHidden));

            Excel.Worksheet worksheet = null;
            try
            {
                worksheet = FindWorksheet(workbook, sheetName);
                if (worksheet == null)
                {
                    if (!HasChart(workbook, sheetName))
                        throw new InvalidOperationException("The workbook has no sheet named '" + sheetName + "'.");
                    return new ExistingSheet(sheetName, new object[ResultStampRead.Rows, ResultStampRead.Columns], new ExistingTable[0], 0);
                }

                object stamp = null;
                WorksheetRenderer.WithRange(worksheet, 1, 1, ResultStampRead.Rows, ResultStampRead.Columns, r => stamp = r.Value2);
                List<ExistingTable> tables = ReadTablePlaces(worksheet, headerRowHidden)
                    .OrderBy(t => t.HeaderRow).ThenBy(t => t.FirstColumn).ToList();
                return new ExistingSheet(worksheet.Name, stamp, tables, LastUsedRow(worksheet));
            }
            finally { ComInterop.Release(worksheet); }
        }

        /// <summary>
        /// The tables named <paramref name="tableNames"/>, in that order, as Excel gives them back after a write, for the output
        /// fingerprint (<see cref="ResultFingerprints.Of"/>): the whole <c>ListObject.Range</c>, header row first and total row
        /// last, in one <c>Value2</c> read per table, under the name Excel has for it (#343 item 2). Runs on Excel's thread.
        /// </summary>
        public static IReadOnlyList<ResultTableCells> ReadTables(Excel.Worksheet sheet, IReadOnlyList<string> tableNames)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            if (tableNames == null) throw new ArgumentNullException(nameof(tableNames));

            var read = new List<ResultTableCells>(tableNames.Count);
            foreach (string name in tableNames)
            {
                Excel.ListObject listObject = null;
                Excel.Range range = null;
                try
                {
                    listObject = FindTable(sheet, name);
                    if (listObject == null)
                        throw new InvalidOperationException("The table '" + name + "' is not on the sheet '" + sheet.Name + "'.");
                    range = listObject.Range;
                    Size(range, out int rows, out int columns);
                    read.Add(new ResultTableCells(listObject.Name, rows, columns, range.Value2));
                }
                finally { ComInterop.Release(range, listObject); }
            }
            return read.AsReadOnly();
        }

        private static bool HasChart(Excel.Workbook workbook, string sheetName)
        {
            Excel.Sheets charts = null;
            try
            {
                charts = workbook.Charts;
                int count = charts.Count;
                for (int i = 1; i <= count; i++)
                {
                    Excel.Chart chart = null;
                    try
                    {
                        chart = (Excel.Chart)charts[i];
                        if (string.Equals(chart.Name, sheetName, StringComparison.Ordinal)) return true;
                    }
                    finally { ComInterop.Release(chart); }
                }
                return false;
            }
            finally { ComInterop.Release(charts); }
        }

        private static List<ExistingTable> ReadTablePlaces(Excel.Worksheet worksheet, ICollection<string> headerRowHidden)
        {
            var tables = new List<ExistingTable>();
            Excel.ListObjects listObjects = null;
            try
            {
                listObjects = worksheet.ListObjects;
                int count = listObjects.Count;
                for (int i = 1; i <= count; i++)
                {
                    Excel.ListObject listObject = null;
                    Excel.Range range = null;
                    try
                    {
                        listObject = listObjects[i];
                        range = listObject.Range;
                        string name = listObject.Name;
                        int firstRow = range.Row;
                        Size(range, out int rows, out int columns);
                        // With its header row hidden, a table starts at its first body row and still names its columns.
                        bool showsHeaders = listObject.ShowHeaders;
                        IReadOnlyList<string> headers = showsHeaders ? HeaderTexts(listObject, columns) : ColumnNames(listObject, columns);
                        if (!showsHeaders) headerRowHidden.Add(name);
                        // A formula typed just below an empty table can turn its total row on (#1855).
                        // Read only the first body row to distinguish it from a populated table that moved.
                        int firstColumn = range.Column;
                        bool showsTotals = listObject.ShowTotals;
                        bool blank = false;
                        if (showsHeaders && showsTotals && rows >= 3)
                            WorksheetRenderer.WithRange(worksheet, firstRow + 1, firstColumn, firstRow + 1, firstColumn + columns - 1,
                                r => blank = ExcelValues.ToGrid((object)r.Value2, 1, columns).Cast<object>().All(cell => cell == null));
                        tables.Add(new ExistingTable(name, firstRow, firstColumn, headers, firstRow + rows - 1, showsTotals, blank));
                    }
                    finally { ComInterop.Release(range, listObject); }
                }
            }
            finally { ComInterop.Release(listObjects); }
            return tables;
        }

        // The header row's texts: a string as it is, "" for an empty cell, anything else in the invariant culture.
        private static IReadOnlyList<string> HeaderTexts(Excel.ListObject listObject, int columns)
        {
            Excel.Range header = null;
            try
            {
                header = listObject.HeaderRowRange;
                object[,] grid = ExcelValues.ToGrid(header.Value2, 1, columns);
                var texts = new string[columns];
                for (int c = 0; c < columns; c++)
                {
                    object value = grid[0, c];
                    texts[c] = value as string ?? (value == null ? "" : Convert.ToString(value, CultureInfo.InvariantCulture));
                }
                return texts;
            }
            finally { ComInterop.Release(header); }
        }

        private static IReadOnlyList<string> ColumnNames(Excel.ListObject listObject, int columns)
        {
            var names = new string[columns];
            Excel.ListColumns listColumns = null;
            try
            {
                listColumns = listObject.ListColumns;
                for (int c = 1; c <= columns; c++)
                {
                    Excel.ListColumn column = null;
                    try
                    {
                        column = listColumns[c];
                        names[c - 1] = column.Name;
                    }
                    finally { ComInterop.Release(column); }
                }
            }
            finally { ComInterop.Release(listColumns); }
            return names;
        }

        // The last row of the used range; 0 for an empty sheet, whose used range is an empty A1.
        private static int LastUsedRow(Excel.Worksheet worksheet)
        {
            Excel.Range used = null;
            try
            {
                used = worksheet.UsedRange;
                Size(used, out int rows, out int columns);
                if (used.Row == 1 && rows == 1 && columns == 1 && used.Value2 == null) return 0;
                return used.Row + rows - 1;
            }
            finally { ComInterop.Release(used); }
        }

        /// <summary>A range's row and column counts, each through its own COM get. The range stays the caller's.</summary>
        internal static void Size(Excel.Range range, out int rows, out int columns)
        {
            Excel.Range rowRange = null, columnRange = null;
            try
            {
                rowRange = range.Rows;
                rows = rowRange.Count;
                columnRange = range.Columns;
                columns = columnRange.Count;
            }
            finally { ComInterop.Release(columnRange, rowRange); }
        }
    }
}
