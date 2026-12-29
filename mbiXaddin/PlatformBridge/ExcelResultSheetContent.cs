// ExcelResultSheetContent.cs: writes a result sheet's cells, tables, stamp and page setup in Excel (P3c, #303; design 4.6).
// Every cell, range and format comes from mbi.platform's ResultSheetWrite; this only copies it into the sheet.

using System;
using System.Linq;
using mbi.platform.editing;
using mbiXaddin.Infrastructure.Engines;
using mbiXaddin.Infrastructure.Interop;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>
    /// Writes step 7 of a result sheet plan as <see cref="ResultSheetWrite"/> decides it, on Excel's thread, inside the
    /// caller's <c>WorksheetRenderer.BeginFastWrite</c> scope. Text cells are formatted "@" before any value is written,
    /// since a string written through <c>Value2</c> is parsed as if typed (#303's facts table, Q8). Nothing here activates
    /// or selects, sets a width, a style or a filter: Excel's defaults stay until the design study (#310 -7651189388; the
    /// owner on #303, «العرض الافتراضي حتى دراسة التصميم»).
    /// </summary>
    internal static class ExcelResultSheetContent
    {
        /// <summary>
        /// The text formats, the values in blocks, the tables (a kept one found, any other created over its header and body)
        /// with their total rows, then the number formats. The stamp is written apart, last (<see cref="WriteStamp"/>). Runs on
        /// Excel's thread, inside the caller's fast-write scope.
        /// </summary>
        public static void Write(Excel.Worksheet sheet, ResultSheetWrite write)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            if (write == null) throw new ArgumentNullException(nameof(write));

            foreach (SheetRange text in write.TextRanges)
                WithRange(sheet, text, r => r.NumberFormat = ResultColumn.TextFormat);

            // The headers are written before any table is created over them, so a new table takes them (no "Column1").
            foreach (SheetValues values in write.Values)
                WorksheetRenderer.WriteDataBlock(sheet, values.Range.FirstRow, values.Value2);

            // Every table is there before any total row shows: showing one moves the cells under its table down a row, in that
            // table's columns alone, unless a table under it holds them. The titles and headers of the tables still to be
            // created moved so, and the next write refused the sheet (#1765). ShowTotals puts back what moved (#1856).
            foreach (ResultTableWrite table in write.Tables)
                EnsureTable(sheet, table);
            foreach (ResultTableWrite table in write.Tables.Where(t => t.TotalRow != 0))
                ShowTotals(sheet, table);

            // NumberFormat takes Excel's English codes, which ResultColumn holds; never NumberFormatLocal.
            foreach (SheetFormat format in write.NumberFormats)
                WithRange(sheet, format.Range, r => r.NumberFormat = format.NumberFormat);
        }

        /// <summary>
        /// The stamp, written last as literal text into the cells <see cref="Write"/> formatted "@": <paramref name="cells"/>
        /// is <see cref="ResultStamp.Cells"/>' result, made once the output fingerprint is known. Runs on Excel's thread, inside
        /// the caller's fast-write scope.
        /// </summary>
        public static void WriteStamp(Excel.Worksheet sheet, ResultSheetWrite write, string[,] cells)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            if (write == null) throw new ArgumentNullException(nameof(write));
            if (cells == null) throw new ArgumentNullException(nameof(cells));
            SheetRange stamp = write.StampRange;
            if (cells.GetLength(0) != stamp.LastRow - stamp.FirstRow + 1 || cells.GetLength(1) != stamp.LastColumn - stamp.FirstColumn + 1)
                throw new ArgumentException("The stamp's cells do not fit its range.", nameof(cells));

            WorksheetRenderer.WriteDataBlock(sheet, stamp.FirstRow, ResultSheetWrite.StampValue2(cells));
        }

        /// <summary>
        /// The page setup, set on every write (design 4.6 rule 4) between <c>PrintCommunication</c> False and True
        /// (facts-excel 6.4; Q11): orientation, one page wide or Excel's default 100% scale (#303 lane call 6), and the print
        /// title rows. Paper, margins, print area, header, footer and page breaks are left alone (#343 item 6). Returns
        /// <c>null</c>, or the exception that stopped it: the results already written stand, and the caller reports it (the
        /// owner on #303). Runs on Excel's thread, inside the caller's fast-write scope.
        /// </summary>
        public static Exception ApplyPageSetup(Excel.Worksheet sheet, ResultPageSetup setup, ResultSheetWrite write)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            if (setup == null) throw new ArgumentNullException(nameof(setup));
            if (write == null) throw new ArgumentNullException(nameof(write));

            Excel.Application app = null;
            Excel.PageSetup pageSetup = null;
            Exception failed = null;
            try
            {
                app = sheet.Application;
                app.PrintCommunication = false;
                pageSetup = sheet.PageSetup;
                pageSetup.Orientation = setup.Orientation == ResultOrientation.Landscape
                    ? Excel.XlPageOrientation.xlLandscape
                    : Excel.XlPageOrientation.xlPortrait;
                if (setup.FitToPageWidth)
                {
                    // Zoom False hands the scaling to FitToPagesWide and FitToPagesTall: one page wide, as tall as it takes.
                    pageSetup.Zoom = false;
                    pageSetup.FitToPagesWide = 1;
                    pageSetup.FitToPagesTall = false;
                }
                else
                {
                    pageSetup.Zoom = 100;
                }
                pageSetup.PrintTitleRows = write.PrintTitleRows;
            }
            catch (Exception ex)
            {
                failed = ex;
            }
            finally
            {
                // True commits the cached settings; its own failure must not hide the first one.
                if (app != null)
                {
                    try { app.PrintCommunication = true; }
                    catch (Exception ex) { if (failed == null) failed = ex; }
                }
                ComInterop.Release(pageSetup, app);
            }
            return failed;
        }

        // The table of the write on the sheet: a kept one must be there already, any other is created and named.
        private static void EnsureTable(Excel.Worksheet sheet, ResultTableWrite write)
        {
            Excel.ListObject table = null;
            try
            {
                if (write.IsKept)
                {
                    table = Find(sheet, write.Name);
                }
                else
                {
                    table = Create(sheet, write.Range);
                    // A refused name throws to the caller, and Excel's automatic name is never kept (design 4.2.4): the table
                    // goes back to a plain range holding the values written, without the default style Unlist would leave.
                    try { table.Name = write.Name; }
                    catch (Exception)
                    {
                        try { table.TableStyle = ""; table.Unlist(); }
                        catch (Exception) { /* the name's refusal is what is reported */ }
                        throw;
                    }
                }
            }
            finally { ComInterop.Release(table); }
        }

        // Shows the table's total row and writes the module's totals in it.
        private static void ShowTotals(Excel.Worksheet sheet, ResultTableWrite write)
        {
            Excel.ListObject table = null;
            try
            {
                table = Find(sheet, write.Name);
                // The row a total row takes is emptied first; Excel then writes its own label and SUBTOTAL there, which the
                // module's totals replace.
                WorksheetRenderer.WithRange(sheet, write.TotalRow, 1, write.TotalRow, write.Range.LastColumn, r => r.ClearContents());
                ExcelResultSheetSteps.TurnTotals(sheet, table, true);
                WorksheetRenderer.WriteDataBlock(sheet, write.TotalRow, write.TotalValues);
            }
            finally { ComInterop.Release(table); }
        }

        // The table of that name on the sheet, which must hold it; the caller releases it.
        private static Excel.ListObject Find(Excel.Worksheet sheet, string name) =>
            ExcelResultSheetReader.FindTable(sheet, name) ?? throw new InvalidOperationException("The table '" + name + "' is not on the sheet.");

        // A table over a header and body already written; the caller releases it.
        private static Excel.ListObject Create(Excel.Worksheet sheet, SheetRange range)
        {
            Excel.ListObject table = null;
            WithRange(sheet, range, r =>
            {
                Excel.ListObjects listObjects = null;
                try
                {
                    listObjects = sheet.ListObjects;
                    table = listObjects.Add(Excel.XlListObjectSourceType.xlSrcRange, r, Type.Missing, Excel.XlYesNoGuess.xlYes);
                }
                finally { ComInterop.Release(listObjects); }
            });
            return table;
        }

        private static void WithRange(Excel.Worksheet sheet, SheetRange range, Action<Excel.Range> body) =>
            WorksheetRenderer.WithRange(sheet, range.FirstRow, range.FirstColumn, range.LastRow, range.LastColumn, body);
    }
}
