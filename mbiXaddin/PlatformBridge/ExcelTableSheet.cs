// ExcelTableSheet.cs: the Excel half of one table's sheet, as P2b creates it (design 4.2.2, 4.2.7 step 2; D-S7 A).
// It copies a TableSheetDraft into Excel: every value is decided and tested in mbi.platform.

using System;
using System.Collections.Generic;
using mbi.platform.editing;
using mbiXaddin.Infrastructure.Engines;
using mbiXaddin.Infrastructure.Interop;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>Creates one table's sheet in a workbook from its draft (design 4.2.2, 4.2.7 step 2).</summary>
    internal static class ExcelTableSheet
    {
        /// <summary>
        /// Creates one table's sheet at the end of the workbook as its draft says (design 4.2.2, 4.2.7 step 2), on
        /// Excel's thread. The new sheet's name is added to <paramref name="createdSheets"/> as soon as the sheet exists,
        /// so that the caller can delete it if any later step throws. It writes the draft's starting rows into the table's
        /// body (<see cref="TableSheetDraft.StartingValues"/>), after the columns' number formats. It activates the new
        /// sheet to freeze its panes. The caller holds Excel's fast-write scope (<see cref="WorksheetRenderer.BeginFastWrite"/>)
        /// around it. The workbook is the caller's and is not released.
        /// </summary>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="InvalidOperationException">The sheet could not be named, or the table has no body row.</exception>
        public static void Create(Excel.Workbook workbook, TableSheetDraft draft, ICollection<string> createdSheets)
        {
            if (workbook == null) throw new ArgumentNullException(nameof(workbook));
            if (draft == null) throw new ArgumentNullException(nameof(draft));
            if (createdSheets == null) throw new ArgumentNullException(nameof(createdSheets));

            Excel.Worksheet sheet = null;
            try
            {
                sheet = WorksheetRenderer.AddSheetAtEnd(workbook, draft.SheetName);
                createdSheets.Add(sheet.Name);

                // AddSheetAtEnd keeps Excel's automatic name when the name is refused; design 4.2.4 never keeps it.
                if (!string.Equals(sheet.Name, draft.SheetName, StringComparison.Ordinal))
                    throw new InvalidOperationException("The sheet '" + draft.SheetName + "' could not be named.");

                WriteLine(sheet, draft.TitleRow, draft.Title);
                WriteLine(sheet, draft.DescriptionRow, draft.Description);

                int n = draft.Columns.Count;
                var headers = new object[1, n];
                for (int i = 0; i < n; i++) headers[0, i] = draft.Columns[i].Header;
                WorksheetRenderer.WithRange(sheet, draft.HeaderRow, 1, draft.HeaderRow, n, r => r.Value2 = headers);

                WorksheetRenderer.WithRange(sheet, draft.HeaderRow, 1, draft.TableLastRow, n, r => AddTable(sheet, r, draft));

                // After the number formats, so a text column formatted "@" takes its text as written and does not parse it
                // as if typed (#303's facts table, Q8): the call the result writer writes its values with.
                if (draft.StartingRowCount > 0)
                    WorksheetRenderer.WriteDataBlock(sheet, draft.FirstBodyRow, draft.StartingValues);

                foreach (ColumnDraft c in draft.Columns) SetWidth(sheet, draft.HeaderRow, c);

                WorksheetRenderer.FreezePanesAt(sheet, draft.FreezeAnchor);
            }
            finally
            {
                ComInterop.Release(sheet);
            }
        }

        // A null or empty line writes nothing.
        private static void WriteLine(Excel.Worksheet sheet, int row, string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            WorksheetRenderer.WithCell(sheet, row, 1, cell => cell.Value2 = line);
        }

        // The table over the header row and the starting rows, named as the draft says, and each column's format and in-cell list. A refused
        // name throws to the caller: Excel's automatic name is never kept (design 4.2.4).
        private static void AddTable(Excel.Worksheet sheet, Excel.Range range, TableSheetDraft draft)
        {
            Excel.ListObjects listObjects = null;
            Excel.ListObject listObject = null;
            Excel.ListColumns listColumns = null;
            try
            {
                listObjects = sheet.ListObjects;
                listObject = listObjects.Add(Excel.XlListObjectSourceType.xlSrcRange, range, Type.Missing,
                                             Excel.XlYesNoGuess.xlYes);
                listObject.Name = draft.TableName;

                listColumns = listObject.ListColumns;
                foreach (ColumnDraft c in draft.Columns) FormatColumn(listColumns, c, draft.TableName);
            }
            finally
            {
                ComInterop.Release(listColumns);
                ComInterop.Release(listObject);
                ComInterop.Release(listObjects);
            }
        }

        private static void FormatColumn(Excel.ListColumns listColumns, ColumnDraft c, string tableName)
        {
            Excel.ListColumn listColumn = null;
            Excel.Range body = null;
            Excel.Validation validation = null;
            try
            {
                listColumn = listColumns[c.Column];
                body = listColumn.DataBodyRange;
                if (body == null)
                    throw new InvalidOperationException("The table '" + tableName + "' was created without a body row.");

                if (c.NumberFormat != null) body.NumberFormat = c.NumberFormat;

                // The list is a typing aid only (design 4.2.3): a warning, blanks allowed; the column's check is the guard.
                if (c.ChoiceList != null)
                {
                    validation = body.Validation;
                    validation.Delete();
                    validation.Add(Excel.XlDVType.xlValidateList, Excel.XlDVAlertStyle.xlValidAlertWarning, Type.Missing,
                                   c.ChoiceList, Type.Missing);
                    validation.IgnoreBlank = true;
                    validation.InCellDropdown = true;
                }
            }
            finally
            {
                ComInterop.Release(validation);
                ComInterop.Release(body);
                ComInterop.Release(listColumn);
            }
        }

        // A width the schema gives, or else the column fitted to its header cell alone, so that the title and
        // description lines do not widen column A.
        private static void SetWidth(Excel.Worksheet sheet, int headerRow, ColumnDraft c)
        {
            if (c.Width.HasValue)
            {
                double width = c.Width.Value;
                WorksheetRenderer.WithColumn(sheet, c.Column, col => col.ColumnWidth = width);
                return;
            }

            WorksheetRenderer.WithCell(sheet, headerRow, c.Column, cell =>
            {
                Excel.Range columns = null;
                try
                {
                    columns = cell.Columns;
                    columns.AutoFit();
                }
                finally
                {
                    ComInterop.Release(columns);
                }
            });
        }
    }
}
