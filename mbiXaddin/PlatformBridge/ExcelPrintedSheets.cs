using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbiXaddin.Core.Utils;
using mbiXaddin.Infrastructure.Engines;
using mbiXaddin.Infrastructure.Interop;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>Reads printed forms for the core planner and applies its decisions inside the fast write.</summary>
    internal sealed class ExcelPrintedSheets
    {
        // A matching fingerprint includes the dimensions, even for blank trailing rows and numbered destinations.
        private readonly Dictionary<string, string> _areas = new Dictionary<string, string>();

        internal ExcelPrintedSheets(IEnumerable<PrintedSheet> forms, IContentHasher hasher)
        {
            foreach (PrintedSheet form in forms) _areas[form.Fingerprint(hasher)] = Area(form);
        }

        internal IReadOnlyList<FoundPrintedSheet> Find(Excel.Workbook workbook)
        {
            var found = new List<FoundPrintedSheet>();
            Excel.Sheets sheets = null;
            try
            {
                sheets = workbook.Worksheets;
                int count = sheets.Count;
                for (int i = 1; i <= count; i++)
                {
                    Excel.Worksheet sheet = null;
                    try
                    {
                        sheet = (Excel.Worksheet)sheets[i];
                        string name = sheet.Name;
                        string mark = LocalMark(sheet);
                        found.Add(new FoundPrintedSheet(name, mark, () => Read(workbook, name, mark)));
                    }
                    finally { ComInterop.Release(sheet); }
                }
                return found;
            }
            finally { ComInterop.Release(sheets); }
        }

        private object[,] Read(Excel.Workbook workbook, string name, string mark)
        {
            if (!PrintedSheetMark.TryRead(mark, out _, out _, out string hash) || !_areas.TryGetValue(hash, out string area))
                return null;
            Excel.Worksheet sheet = null;
            Excel.Range range = null;
            try
            {
                sheet = ExcelResultSheetReader.FindWorksheet(workbook, name);
                range = sheet.Range[area];
                object value = range.Value2;
                return value as object[,] ?? new object[,] { { value } };
            }
            finally { ComInterop.Release(range, sheet); }
        }

        // Worksheet.Names contains only local names. Never resolve a missing mark against workbook names.
        private static string LocalMark(Excel.Worksheet sheet, bool remove = false)
        {
            Excel.Names names = null;
            try
            {
                names = sheet.Names;
                for (int i = names.Count; i > 0; i--)
                {
                    Excel.Name item = null;
                    try
                    {
                        item = names.Item(i);
                        string name = item.Name;
                        if (!string.Equals(name.Substring(name.LastIndexOf('!') + 1), PrintedSheetMark.Name,
                                           StringComparison.OrdinalIgnoreCase) || item.Visible) continue;
                        string formula = item.RefersTo as string;
                        if (formula == null || formula.Length < 3 || !formula.StartsWith("=\"", StringComparison.Ordinal)
                            || !formula.EndsWith("\"", StringComparison.Ordinal)) return null;
                        string mark = formula.Substring(2, formula.Length - 3).Replace("\"\"", "\"");
                        if (formula != Literal(mark)) return null;
                        if (remove) item.Delete();
                        return mark;
                    }
                    finally { ComInterop.Release(item); }
                }
                return null;
            }
            finally { ComInterop.Release(names); }
        }

        private static string Literal(string text) => "=\"" + text.Replace("\"", "\"\"") + "\"";

        private static void SetMark(Excel.Worksheet sheet, string mark)
        {
            Excel.Names names = null;
            Excel.Name item = null;
            try
            {
                names = sheet.Names;
                string local = "'" + sheet.Name.Replace("'", "''") + "'!" + PrintedSheetMark.Name;
                item = names.Add(local, Literal(mark), false);
                if (item == null) throw new InvalidOperationException("Could not set the printed sheet mark.");
            }
            finally { ComInterop.Release(item, names); }
        }

        internal static ExcelResultSheetWritten Write(Excel.Workbook workbook, PrintedSheetPlan plan, out string left)
        {
            left = null;
            bool create = plan.Action == PrintedSheetAction.Create;
            Excel.Worksheet sheet = null;
            string old = null;
            string addedName = plan.SheetName;
            Exception pageError = null;
            try
            {
                if (create)
                {
                    object active = workbook.ActiveSheet;
                    try { sheet = WorksheetRenderer.AddSheetAtEnd(workbook, plan.SheetName); }
                    finally
                    {
                        try { active?.GetType().InvokeMember("Activate", BindingFlags.InvokeMethod, null, active, null); }
                        catch (Exception) { /* Excel may refuse activation. */ }
                        finally { ComInterop.Release(active); }
                    }
                    addedName = sheet.Name;
                    if (addedName != plan.SheetName) throw new InvalidOperationException("Could not name the printed sheet.");
                }
                else
                {
                    sheet = ExcelResultSheetReader.FindWorksheet(workbook, plan.SheetName);
                    old = LocalMark(sheet, remove: true);
                    if (old == null) throw new InvalidOperationException("The printed sheet mark is missing.");
                    Excel.Range cells = null;
                    try { cells = sheet.Cells; cells.UnMerge(); cells.Clear(); }
                    finally { ComInterop.Release(cells); }
                    try { sheet.ResetAllPageBreaks(); }
                    catch (Exception ex) { pageError = ex; }
                }

                WriteForm(sheet, plan.Sheet);
                try { Page(sheet, plan.Sheet); }
                catch (Exception ex) { pageError = pageError ?? ex; }
                SetMark(sheet, plan.Mark);
                PrintedSheetMark.TryRead(plan.Mark, out _, out _, out string hash);
                return new ExcelResultSheetWritten(plan.SheetName, create,
                    !string.Equals(plan.SheetName, plan.Sheet.Name, StringComparison.OrdinalIgnoreCase), hash, null, null, pageError);
            }
            catch (Exception)
            {
                if (create && sheet != null)
                {
                    try { sheet.Delete(); }
                    catch (Exception) { left = addedName; }
                }
                else if (PrintedSheetMark.TryRead(old, out string owner, out string name, out _))
                {
                    try { SetMark(sheet, PrintedSheetMark.Text(owner, name, new string('0', 64))); }
                    catch (Exception) { /* Preserve the original write failure. */ }
                }
                throw;
            }
            finally { ComInterop.Release(sheet); }
        }

        private static string Area(PrintedSheet form) =>
            "A1:" + ExportNaming.GetColumnLetter(form.ColumnsMm.Count) + form.RowsMm.Count;

        private static string Address(SheetRange range)
        {
            string first = ExportNaming.GetColumnLetter(range.FirstColumn) + range.FirstRow;
            return Single(range) ? first : first + ":" + ExportNaming.GetColumnLetter(range.LastColumn) + range.LastRow;
        }

        private static bool Single(SheetRange range) =>
            range.FirstRow == range.LastRow && range.FirstColumn == range.LastColumn;

        private static void With(Excel.Worksheet sheet, string address, Action<Excel.Range> apply)
        {
            Excel.Range range = null;
            try { range = sheet.Range[address]; apply(range); }
            finally { ComInterop.Release(range); }
        }

        // Batch equal settings in multi-area ranges below Excel's 255-character address limit.
        private static void Batch(Excel.Worksheet sheet, IEnumerable<string> addresses, Action<Excel.Range> apply)
        {
            string batch = "";
            foreach (string address in addresses)
            {
                if (batch.Length + address.Length + 1 > 255)
                {
                    With(sheet, batch, apply);
                    batch = "";
                }
                batch = batch.Length == 0 ? address : batch + "," + address;
            }
            if (batch.Length != 0) With(sheet, batch, apply);
        }

        private static void WriteForm(Excel.Worksheet sheet, PrintedSheet form)
        {
            foreach (var group in form.Cells.GroupBy(c => c.Value.Kind == CellKind.Text ? ResultColumn.TextFormat : c.NumberFormat))
                if (group.Key != null)
                    Batch(sheet, group.Select(c => Address(c.Range)), r => r.NumberFormat = group.Key);
            With(sheet, Area(form), r => r.Value2 = form.Values());

            // Match the core's whole-pixel rounding at 96 dpi and Calibri 11 column units.
            foreach (var group in form.ColumnsMm.Select((mm, i) => new { Width = Math.Max(0, (Pixels(mm) - 5) / 7.0), Column = i + 1 })
                                               .GroupBy(c => c.Width))
                Batch(sheet, group.Select(c => ExportNaming.GetColumnLetter(c.Column) + "1"), r => r.ColumnWidth = group.Key);
            foreach (var group in form.RowsMm.Select((mm, i) => new { Height = Math.Min(409.5, Pixels(mm) * 0.75), Row = i + 1 })
                                            .GroupBy(r => r.Height))
                Batch(sheet, group.Select(row => "A" + row.Row), r => r.RowHeight = group.Key);

            foreach (PrintedCell cell in form.Cells.Where(c => !Single(c.Range)))
                With(sheet, Address(cell.Range), r => r.Merge());

            foreach (var group in form.Cells.GroupBy(c => new { c.Points, c.Alignment, c.Wraps }))
                Batch(sheet, group.Select(c => Address(c.Range)), r =>
                {
                    Excel.Font font = null;
                    try { font = r.Font; font.Name = form.Font; font.Size = group.Key.Points; }
                    finally { ComInterop.Release(font); }
                    r.HorizontalAlignment = group.Key.Alignment == PrintedAlignment.Centre ? Excel.XlHAlign.xlHAlignCenter
                        : group.Key.Alignment == PrintedAlignment.Right ? Excel.XlHAlign.xlHAlignRight : Excel.XlHAlign.xlHAlignLeft;
                    r.VerticalAlignment = Excel.XlVAlign.xlVAlignCenter;
                    r.WrapText = group.Key.Wraps;
                    r.ShrinkToFit = !group.Key.Wraps;
                });

            foreach (PrintedCell cell in form.Cells)
            {
                if (cell.Left == PrintedBorder.None && cell.Right == PrintedBorder.None
                    && cell.Top == PrintedBorder.None && cell.Bottom == PrintedBorder.None) continue;
                With(sheet, Address(cell.Range), r =>
                {
                    Excel.Borders borders = null;
                    try
                    {
                        borders = r.Borders;
                        Edge(borders, Excel.XlBordersIndex.xlEdgeLeft, cell.Left);
                        Edge(borders, Excel.XlBordersIndex.xlEdgeRight, cell.Right);
                        Edge(borders, Excel.XlBordersIndex.xlEdgeTop, cell.Top);
                        Edge(borders, Excel.XlBordersIndex.xlEdgeBottom, cell.Bottom);
                    }
                    finally { ComInterop.Release(borders); }
                });
            }
        }

        private static double Pixels(double mm) => Math.Max(1, Math.Round(mm * 96 / 25.4, MidpointRounding.AwayFromZero));

        private static void Edge(Excel.Borders borders, Excel.XlBordersIndex side, PrintedBorder style)
        {
            if (style == PrintedBorder.None) return;
            Excel.Border edge = null;
            try
            {
                edge = borders[side];
                edge.LineStyle = Excel.XlLineStyle.xlContinuous;
                edge.Weight = style == PrintedBorder.Thin ? Excel.XlBorderWeight.xlThin : Excel.XlBorderWeight.xlMedium;
                edge.Color = style == PrintedBorder.Thin ? 0x8C8C8C : 0;
            }
            finally { ComInterop.Release(edge); }
        }

        private static void Page(Excel.Worksheet sheet, PrintedSheet form)
        {
            Excel.Application app = null;
            Excel.PageSetup page = null;
            try
            {
                app = sheet.Application;
                try
                {
                    app.PrintCommunication = false;
                    page = sheet.PageSetup;
                    page.PaperSize = Excel.XlPaperSize.xlPaperA4;
                    page.Orientation = Excel.XlPageOrientation.xlPortrait;
                    page.LeftMargin = form.LeftMm * 72 / 25.4;
                    page.TopMargin = form.TopMm * 72 / 25.4;
                    page.RightMargin = page.BottomMargin = 0;
                    page.HeaderMargin = page.FooterMargin = 0;
                    page.Zoom = 100;
                    page.PrintArea = Area(form);
                }
                finally { app.PrintCommunication = true; }
            }
            finally { ComInterop.Release(page, app); }

            int row = 1;
            foreach (int rows in form.PageRows.Take(form.PageRows.Count - 1))
            {
                row += rows;
                With(sheet, row + ":" + row, r => r.PageBreak = (int)Excel.XlPageBreak.xlPageBreakManual);
            }
        }
    }
}
