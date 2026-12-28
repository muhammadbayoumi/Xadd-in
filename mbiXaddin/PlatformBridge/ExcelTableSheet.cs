// ExcelTableSheet.cs: the Excel half of one table's sheet, as P2b creates it (design 4.2.2, 4.2.7 step 2; D-S7 A).
// It copies a TableSheetDraft into Excel: every value is decided and tested in mbi.platform.

using System;
using System.Collections.Generic;
using System.Linq;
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
        /// <exception cref="InvalidOperationException">The sheet could not be named.</exception>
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

                foreach (ColumnDraft c in draft.Columns) SetWidth(sheet, draft.HeaderRow, c.Column, c);

                WorksheetRenderer.FreezePanesAt(sheet, draft.FreezeAnchor);
            }
            finally
            {
                ComInterop.Release(sheet);
            }
        }

        /// <summary>
        /// Adds a column of the product's to a table that was made before it, as the table's last one, on Excel's thread, with the format, the list and the width
        /// that it has in a new table (#2643). A column that cannot be named goes again. The caller holds Excel's fast-write scope around it.
        /// </summary>
        public static void AddColumn(Excel.Worksheet sheet, Excel.ListObject table, TableSchema schema, ColumnSpec spec)
        {
            ColumnDraft draft = TableSheetDraft.For(schema).Columns.First(c => c.Header == spec.Header);
            Excel.ListColumns columns = null;
            Excel.ListColumn column = null;
            Excel.Range all = null, rows = null;
            try
            {
                columns = table.ListColumns;
                column = columns.Add(Type.Missing);
                try
                {
                    column.Name = spec.Header;
                }
                catch (Exception)
                {
                    column.Delete();
                    throw;
                }

                // What Excel gave it of the column beside it goes: a list of that one's choices, or its number format. A table with no row has one all the same,
                // the row a new one is typed in, as where the table is made.
                all = column.Range;
                rows = all.Rows;
                int header = all.Row, at = all.Column, last = header + Math.Max(1, rows.Count - 1);
                WorksheetRenderer.WithRange(sheet, header + 1, at, last, at, body =>
                {
                    Excel.Validation validation = null;
                    try
                    {
                        validation = body.Validation;
                        validation.Delete();
                    }
                    finally { ComInterop.Release(validation); }
                    if (draft.NumberFormat == null) body.NumberFormat = "General";
                    FormatColumn(body, draft);
                });
                SetWidth(sheet, header, at, draft);
            }
            finally
            {
                ComInterop.Release(rows);
                ComInterop.Release(all);
                ComInterop.Release(column);
                ComInterop.Release(columns);
            }
        }

        // A null or empty line writes nothing.
        private static void WriteLine(Excel.Worksheet sheet, int row, string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            WorksheetRenderer.WithCell(sheet, row, 1, cell => cell.Value2 = line);
        }

        // The table over the header row and the starting rows, named as the draft says, and each column's format and in-cell
        // list. A refused name throws to the caller: Excel's automatic name is never kept (design 4.2.4). The columns are
        // formatted on the sheet's rows, not through ListColumn.DataBodyRange: a table with no starting rows has none, its
        // blank row being the insert row (design 4.2.7 step 2, "headers only"), so those rows are the draft's FormatLastRow.
        private static void AddTable(Excel.Worksheet sheet, Excel.Range range, TableSheetDraft draft)
        {
            Excel.ListObjects listObjects = null;
            Excel.ListObject listObject = null;
            try
            {
                listObjects = sheet.ListObjects;
                listObject = listObjects.Add(Excel.XlListObjectSourceType.xlSrcRange, range, Type.Missing,
                                             Excel.XlYesNoGuess.xlYes);
                listObject.Name = draft.TableName;
            }
            finally
            {
                ComInterop.Release(listObject);
                ComInterop.Release(listObjects);
            }

            foreach (ColumnDraft c in draft.Columns)
                WorksheetRenderer.WithRange(sheet, draft.FirstBodyRow, c.Column, draft.FormatLastRow, c.Column, body => FormatColumn(body, c));
        }

        private static void FormatColumn(Excel.Range body, ColumnDraft c)
        {
            Excel.Validation validation = null;
            try
            {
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
            }
        }

        // A width the schema gives, or else the column fitted to its header cell alone, so that the title and
        // description lines do not widen column A.
        private static void SetWidth(Excel.Worksheet sheet, int headerRow, int column, ColumnDraft c)
        {
            if (c.Width.HasValue)
            {
                double width = c.Width.Value;
                WorksheetRenderer.WithColumn(sheet, column, col => col.ColumnWidth = width);
                return;
            }

            WorksheetRenderer.WithCell(sheet, headerRow, column, cell =>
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
