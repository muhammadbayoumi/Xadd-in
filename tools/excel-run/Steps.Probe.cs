using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using mbi.platform.editing;
using mbi.window.pages;

namespace mbi.excelrun
{
    /// <summary>
    /// The probe: every kind of call that the steps make, once, each by itself, so that one run says what a hidden Excel in safe mode answers to all of them.
    /// It judges nothing of the add-in: a FAIL here is a call of this program that has to be made in another way.
    /// </summary>
    internal sealed partial class Steps
    {
        private void Probe()
        {
            void Try(string name, Func<string> ask)
            {
                var clock = Stopwatch.StartNew();
                try
                {
                    string answer = ask();
                    Seen(name, "", answer + " (" + clock.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s)");
                }
                // A stop is a stop here too: Excel ended, or a file changed that it should not.
                catch (Exception e) when (!(e is StopException))
                {
                    MustBeUntouched();
                    string at = string.Join(" < ", (e.StackTrace ?? "").Split('\n').Where(l => l.Contains("mbi.excelrun")).Take(3).Select(l => l.Trim().Split(new[] { " in " }, StringSplitOptions.None)[0].Replace("at mbi.excelrun.", "")));
                    _report.Case(_step, name, "an answer", e.GetType().Name + " 0x" + e.HResult.ToString("X8") + ": " + e.Message + " at " + at, false);
                }
            }
            dynamic book = null, table = null;
            TableSchema piles = Schema(Piles), settings = With("Stock length");

            Try("Excel's own list of add-ins (it is expected to refuse this in safe mode)", () => { try { return (int)App.COMAddIns.Count + " in it"; } catch (COMException e) { return "refused, 0x" + e.HResult.ToString("X8"); } });
            Try("its windows so far", () => string.Join("; ", _excel.Windows));

            Try("a workbook opened", () => { book = Open(Copy("B", "p")); return (string)book.Name + ", Saved " + (bool)book.Saved + ", ReadOnly " + (bool)book.ReadOnly + ", " + (int)book.Sheets.Count + " sheets, path " + (((string)book.Path).Length > 0); });
            Try("a table's cells", () => { table = Table((object)book, piles); List<string[]> cells = Cells((object)table); return cells.Count - 1 + " rows of " + cells[0].Length + " columns, first " + cells[1][0]; });
            Try("the add-in reads it", () => { TableSnapshot read = Read(piles); return read.Rows.Count + " rows, header row " + read.HeaderRow; });
            Try("the add-in writes a cell", () => { TableSnapshot read = Read(piles); return Of(_addin.CellsOfActive().Write(piles, new[] { new CellWrite(Ref(read.Rows[0]), "Easting", read.Rows[0]["Easting"], CellValue.FromNumber(42)) })) + "; Excel has " + Cells((object)table)[1][2]; });
            Try("the add-in adds a row", () => Of(_addin.CellsOfActive().InsertRows(piles, 1, new[] { NewRow(new Dictionary<string, CellValue> { ["Pile"] = CellValue.FromText("X1") }) })) + "; " + (int)table.ListRows.Count + " rows");
            Try("the add-in deletes a row", () => { TableSnapshot read = Read(piles); return Of(_addin.CellsOfActive().DeleteRows(piles, new[] { Ref(read.Rows[1]) })) + "; " + (int)table.ListRows.Count + " rows"; });
            Try("a column added, with a formula", () =>
            {
                dynamic column = table.ListColumns.Add();
                column.Name = "Sum";
                column.DataBodyRange.Formula = "=[@Easting]+[@Northing]";
                object all = column.DataBodyRange.HasFormula;
                column.DataBodyRange.Cells[2, 1].Value2 = 5;
                object mixed = column.DataBodyRange.HasFormula;
                return "HasFormula " + all + ", with one typed over " + (mixed == null ? "null" : mixed.GetType().Name) + ", first " + (string)column.DataBodyRange.Cells[1, 1].Formula;
            });
            Try("values written beside the table", () =>
            {
                dynamic sheet = table.Parent;
                int columns = (int)table.ListColumns.Count, row = (int)table.Range.Row, next = (int)table.Range.Column + columns;
                string area = table.Range.Address;
                sheet.Cells[row, next].Value2 = "mine";
                int now = (int)table.ListColumns.Count;
                if (now != columns) table.Resize(sheet.Range[area]);
                return "the table had " + columns + " columns, then " + now + ", and " + (int)table.ListColumns.Count + " at the end; beside it: " + Beside((object)sheet, next);
            });
            Try("cells merged", () => { dynamic sheet = table.Parent; dynamic merged = sheet.Range[sheet.Cells[12, 1], sheet.Cells[13, 2]]; merged.Merge(); merged.Cells[1, 1].Value2 = "m"; return (bool)sheet.Cells[13, 2].MergeCells + " " + (string)sheet.Cells[13, 2].MergeArea.Address; });
            Try("a row of totals", () => { table.ShowTotals = true; string totals = Totals((object)table, (int)table.ListColumns.Count); int rows = Cells((object)table).Count - 1; table.ShowTotals = false; return totals + "; " + rows + " rows without it"; });
            Try("a sheet protected and free again", () => { dynamic sheet = table.Parent; sheet.Protect(); bool was = sheet.ProtectContents; sheet.Unprotect(); return was + ", then " + (bool)sheet.ProtectContents; });
            Try("the structure protected and free again", () => { book.Protect(Type.Missing, true); bool was = book.ProtectStructure; book.Unprotect(); return was + ", then " + (bool)book.ProtectStructure; });
            Try("a column's look", () =>
            {
                dynamic one = Table((object)book, settings);
                string last = Cells((object)one)[0].Last();
                Looks((object)one, TableSheetDraft.For(settings).Columns.First(c => c.Header == last), out string seen);
                return last + ": " + seen;
            });
            Try("every row of a table deleted", () => { dynamic one = Table((object)book, settings); while ((int)one.ListRows.Count > 0) one.ListRows[1].Delete(); TableSnapshot read = Read(settings); return (int)one.ListRows.Count + " rows; its range has " + (int)one.Range.Rows.Count + "; the add-in reads " + read.Rows.Count + " of " + read.BodyRowCount; });
            Try("the workbook closed unsaved", () => { book.Close(false); return (int)App.Workbooks.Count + " open"; });

            Try("a filter that hides two rows", () => { book = Open(Copy("F", "p")); table = Table((object)book, piles); ShowAll((object)table); Filter((object)table); string wrong = FilterIsWrong((object)table); ShowAll((object)table); return (wrong ?? "2 and 4 are hidden") + "; shown again: " + FilterIsWrong((object)table); });
            Try("a filter that hides all", () => { table.Range.AutoFilter(1, "nothing is called this"); return "row 1 hidden: " + (bool)table.DataBodyRange.Rows[1].EntireRow.Hidden; });

            Try("a schedule of two pages", () => { book = Open(Copy(Path.Combine(_copies, Prepare.Made, Prepare.LongSheet), "p")); return string.Join(", ", Sheets((object)book).Where(IsForm).Select(s => NameOf(s) + " new pages at " + BreaksOf(s))); });
            Try("a sheet as a PDF", () => { string pdf = Own("p-form.pdf"); ((dynamic)Sheets((object)book).First(IsForm)).ExportAsFixedFormat(XlPdf, pdf); return Prepare.PagesOf(pdf) + " pages, " + new FileInfo(pdf).Length + " bytes"; });
            Try("all of a form's look", () => Whole(Sheets((object)book).First(IsForm)));
            Try("a copy of a form", () => { dynamic form = Sheets((object)book).First(IsForm); form.Copy(Type.Missing, form); return (string)book.ActiveSheet.Name + "; the same look: " + (Whole((object)book.ActiveSheet, false) == Whole((object)form, false)); });
            Try("a filter on a form", () => { dynamic form = Sheets((object)book).First(IsForm); form.UsedRange.AutoFilter(1); return "AutoFilterMode " + (bool)form.AutoFilterMode; });

            Try("a read-only file", () => { string path = Copy("H", "p"); File.SetAttributes(path, FileAttributes.ReadOnly); book = Open(path); bool saved = book.Saved; book.Saved = true; return "ReadOnly " + (bool)book.ReadOnly + ", Saved " + saved + " as it was opened, then " + (bool)book.Saved; });

            var events = new List<string>();
            Try("Excel's events", () =>
            {
                BeforeClose closing = (object which, ref bool stop) => { events.Add("before close"); stop |= events.Count(e => e == "before close") == 1; };
                AfterSave saved = (which, isSaved) => events.Add("after save " + isSaved);
                object app = App;
                ComEventsHelper.Combine(app, AppEvents, 0x622, closing);
                ComEventsHelper.Combine(app, AppEvents, 0xB5F, saved);
                try
                {
                    book = Open(Copy("B", "p"));
                    book.Save();
                    book.SaveCopyAs(Own("p-copy.xlsx"));
                    int open = (int)App.Workbooks.Count;
                    book.Close(false);
                    int after = (int)App.Workbooks.Count;
                    book.Close(false);
                    System.Windows.Forms.Application.DoEvents();
                    return string.Join(", ", events) + "; workbooks " + open + ", after the cancelled close " + after + ", after the next " + (int)App.Workbooks.Count;
                }
                finally
                {
                    ComEventsHelper.Remove(app, AppEvents, 0x622, closing);
                    ComEventsHelper.Remove(app, AppEvents, 0xB5F, saved);
                }
            });

            Try("a save through the window's own code into an open workbook", () =>
            {
                string path = Copy("A", "p");
                book = Open(path);
                using (var desk = new Desk(_addin, _addin.Books, Path.Combine(_work, "unsaved-p"), _excel.MustLive))
                {
                    ProjectActions one = desk.Open(path);
                    desk.Change(one.Project, b => b.Set(Types, FirstRow(one.Project, Types), Diameter(one.Project), CellValue.FromNumber(1310)));
                    string said = desk.Press(one, one.Save);
                    return said + "; the forms: " + (FormsAreWrong((object)book, Prepare.Marks(one.Project), new string[0]) ?? "as the results say") + "; the file has " + DiameterIn(path);
                }
            });
            Try("what is loaded in it at the end", () => { string wrong = SafeMode.Wrong(_excel.Id, out string seen); return (wrong == null ? "" : wrong + " ") + seen; });
            Try("its windows at the end", () => string.Join("; ", _excel.Windows));
        }
    }
}
