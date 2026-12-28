// ExcelTables.cs: the Excel half of the platform's table reader (design 3.1, 3.6.3, 4.2.4; owner decision D-S7 A).
// It fills WorkbookNames and RawTable from Excel alone: every rule stays in the pure halves of mbi.platform.

using System;
using System.Collections.Generic;
using mbi.platform.editing;
using mbiXaddin.Infrastructure.Interop;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>
    /// Reads a workbook's names and one table of it on Excel's thread: the one class that fills
    /// <see cref="WorkbookNames"/> and <see cref="RawTable"/> from Excel, and holds no COM object after
    /// it returns. The rules stay in <c>mbi.platform</c> (design 3.6.3, 4.2.4). Reading leaves Excel's
    /// undo list alone (SP-E1 Q2).
    /// </summary>
    internal static class ExcelTables
    {
        /// <summary>
        /// Reads the workbook's sheets, tables and defined names for the planners, on Excel's thread: the name of every
        /// worksheet and then of every chart sheet; every table with the sheet that holds it; and every defined name
        /// without the prefix of its sheet, twice when a sheet and the workbook each define one.
        /// </summary>
        /// <param name="workbook">The workbook read. It is the caller's and is not released.</param>
        /// <exception cref="ArgumentNullException"><paramref name="workbook"/> is <c>null</c>.</exception>
        public static WorkbookNames ReadNames(Excel.Workbook workbook)
        {
            if (workbook == null) throw new ArgumentNullException(nameof(workbook));

            var sheetNames = new List<string>();
            var tables = new List<WorkbookTable>();

            Excel.Sheets worksheets = null;
            try
            {
                worksheets = workbook.Worksheets;
                int worksheetCount = worksheets.Count;
                for (int i = 1; i <= worksheetCount; i++)
                {
                    Excel.Worksheet worksheet = null;
                    try
                    {
                        worksheet = (Excel.Worksheet)worksheets[i];
                        sheetNames.Add(worksheet.Name);
                        AddTables(worksheet, tables);
                    }
                    finally { ComInterop.Release(worksheet); }
                }
            }
            finally { ComInterop.Release(worksheets); }

            Excel.Sheets charts = null;
            try
            {
                charts = workbook.Charts;
                int chartCount = charts.Count;
                for (int i = 1; i <= chartCount; i++)
                {
                    Excel.Chart chart = null;
                    try
                    {
                        chart = (Excel.Chart)charts[i];
                        sheetNames.Add(chart.Name);
                    }
                    finally { ComInterop.Release(chart); }
                }
            }
            finally { ComInterop.Release(charts); }

            var definedNames = new List<string>();
            Excel.Names names = null;
            try
            {
                names = workbook.Names;
                int nameCount = names.Count;
                for (int i = 1; i <= nameCount; i++)
                {
                    Excel.Name name = null;
                    try
                    {
                        name = names.Item(i);
                        definedNames.Add(WithoutSheet(name.Name));
                    }
                    finally { ComInterop.Release(name); }
                }
            }
            finally { ComInterop.Release(names); }

            return new WorkbookNames(sheetNames, tables, definedNames);
        }

        /// <summary>
        /// Reads the table named <paramref name="tableName"/> from the workbook, on Excel's thread. It is the first
        /// table in the workbook whose name equals that, ignoring case (design 3.6.2): its header row is read once,
        /// its body once and its body's formula flag once (design 3.6.3), and Excel's values reach
        /// <see cref="RawTable"/> exactly as Excel gave them, since their shapes are checked there. A table whose
        /// header row is switched off is found but not read.
        /// </summary>
        /// <param name="workbook">The workbook read. It is the caller's and is not released.</param>
        /// <param name="tableName">The Excel table's name.</param>
        /// <returns>
        /// The table with its sheet for <see cref="ExcelTableReadStatus.Read"/>; the sheet alone for
        /// <see cref="ExcelTableReadStatus.HeaderRowHidden"/>; and nothing, for
        /// <see cref="ExcelTableReadStatus.Missing"/>.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="workbook"/> is <c>null</c>.</exception>
        /// <exception cref="ArgumentException"><paramref name="tableName"/> is <c>null</c> or white space.</exception>
        public static ExcelTableRead ReadTable(Excel.Workbook workbook, string tableName)
        {
            if (workbook == null) throw new ArgumentNullException(nameof(workbook));
            if (string.IsNullOrWhiteSpace(tableName))
            {
                throw new ArgumentException("A table name is required.", nameof(tableName));
            }

            Excel.Sheets worksheets = null;
            try
            {
                worksheets = workbook.Worksheets;
                int worksheetCount = worksheets.Count;
                for (int i = 1; i <= worksheetCount; i++)
                {
                    Excel.Worksheet worksheet = null;
                    try
                    {
                        worksheet = (Excel.Worksheet)worksheets[i];
                        Excel.ListObjects listObjects = null;
                        try
                        {
                            listObjects = worksheet.ListObjects;
                            int tableCount = listObjects.Count;
                            for (int j = 1; j <= tableCount; j++)
                            {
                                Excel.ListObject listObject = null;
                                try
                                {
                                    listObject = listObjects[j];
                                    string name = listObject.Name;
                                    if (string.Equals(name, tableName, StringComparison.OrdinalIgnoreCase))
                                    {
                                        return Read(worksheet, listObject, name);
                                    }
                                }
                                finally { ComInterop.Release(listObject); }
                            }
                        }
                        finally { ComInterop.Release(listObjects); }
                    }
                    finally { ComInterop.Release(worksheet); }
                }
            }
            finally { ComInterop.Release(worksheets); }

            return new ExcelTableRead(ExcelTableReadStatus.Missing, null, null);
        }

        /// <summary>
        /// Reads the table on its worksheet, on Excel's thread: the header row once, the body once and the
        /// body's formula flag once (design 3.6.3), and its formulas where it has some, each into a value that
        /// holds no COM object. What Excel gave reaches <see cref="RawTable"/> untouched, so the shapes are checked in one place. The
        /// worksheet and the table are the caller's and are not released.
        /// </summary>
        private static ExcelTableRead Read(Excel.Worksheet worksheet, Excel.ListObject listObject, string name)
        {
            if (!listObject.ShowHeaders)
            {
                return new ExcelTableRead(ExcelTableReadStatus.HeaderRowHidden, null, worksheet.Name);
            }

            string sheetName = worksheet.Name;
            int headerRow = 0, columnCount = 0, rowCount = 0;
            object headerValue2 = null, bodyValue2 = null, hasFormula = null, bodyFormula = null;
            Excel.Range header = null;
            Excel.Range columns = null;
            Excel.Range body = null;
            Excel.Range rows = null;
            try
            {
                header = listObject.HeaderRowRange;
                headerRow = header.Row;
                columns = header.Columns;
                columnCount = columns.Count;
                headerValue2 = header.Value2;

                // Excel gives no body to a table without a data row (SP-E1 Q8, #128).
                body = listObject.DataBodyRange;
                if (body != null)
                {
                    rows = body.Rows;
                    rowCount = rows.Count;
                    bodyValue2 = body.Value2;
                    hasFormula = body.HasFormula;

                    // Which cells hold one is asked only where some do.
                    if (!(hasFormula is bool all) || all) bodyFormula = body.Formula;
                }

                return new ExcelTableRead(
                    ExcelTableReadStatus.Read,
                    new RawTable(name, headerRow, columnCount, headerValue2, rowCount, bodyValue2, hasFormula, bodyFormula, (row, column) => HoldsFormula(body, row, column)),
                    sheetName);
            }
            finally
            {
                ComInterop.Release(rows);
                ComInterop.Release(body);
                ComInterop.Release(columns);
                ComInterop.Release(header);
            }
        }

        // One cell of a table's body, or of a row of it: asked by itself where its formula reads as its value does.
        internal static bool HoldsFormula(Excel.Range body, int row, int column)
        {
            Excel.Range cells = null, cell = null;
            try
            {
                cells = body.Cells;
                cell = (Excel.Range)cells[row + 1, column + 1];
                return cell.HasFormula is bool holds && holds;
            }
            finally
            {
                ComInterop.Release(cell);
                ComInterop.Release(cells);
            }
        }

        /// <summary>
        /// Adds every table on the worksheet to <paramref name="tables"/>, each under its name and its sheet's, on
        /// Excel's thread. The worksheet is the caller's and is not released.
        /// </summary>
        private static void AddTables(Excel.Worksheet worksheet, List<WorkbookTable> tables)
        {
            string sheetName = worksheet.Name;
            Excel.ListObjects listObjects = null;
            try
            {
                listObjects = worksheet.ListObjects;
                int tableCount = listObjects.Count;
                for (int i = 1; i <= tableCount; i++)
                {
                    Excel.ListObject listObject = null;
                    try
                    {
                        listObject = listObjects[i];
                        tables.Add(new WorkbookTable(listObject.Name, sheetName));
                    }
                    finally { ComInterop.Release(listObject); }
                }
            }
            finally { ComInterop.Release(listObjects); }
        }

        /// <summary>
        /// A defined name without the prefix of its sheet, as Excel spells it, read on Excel's thread: "Sheet1!Area"
        /// gives "Area", and "Area" stays "Area". A name Excel did not give is passed on as it is, for
        /// <see cref="WorkbookNames"/> to report.
        /// </summary>
        private static string WithoutSheet(string name)
        {
            if (name == null) return null;
            int last = name.LastIndexOf('!');
            return last < 0 ? name : name.Substring(last + 1);
        }
    }
}
