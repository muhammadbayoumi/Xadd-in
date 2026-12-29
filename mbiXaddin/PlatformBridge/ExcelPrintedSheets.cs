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

        internal static bool IsProtected(Excel.Workbook workbook, string name)
        {
            Excel.Worksheet sheet = null;
            try
            {
                sheet = ExcelResultSheetReader.FindWorksheet(workbook, name);
                return sheet != null && (sheet.ProtectContents || sheet.ProtectDrawingObjects || sheet.ProtectScenarios);
            }
            finally { ComInterop.Release(sheet); }
        }

        internal sealed class ExcelPrintedSteps : IPrintedSteps
        {
            private readonly Excel.Workbook _workbook;
            private readonly PrintedSheet _form;
            private Excel.Worksheet _sheet;
            private string _added;

            internal ExcelPrintedSteps(Excel.Workbook workbook, PrintedSheet form)
            {
                _workbook = workbook;
                _form = form;
            }

            void IPrintedSteps.Open(string name, bool create)
            {
                if (!create)
                {
                    _sheet = ExcelResultSheetReader.FindWorksheet(_workbook, name);
                    if (_sheet == null) throw new InvalidOperationException("The printed sheet is missing.");
                    return;
                }

                object active = _workbook.ActiveSheet;
                try
                {
                    _sheet = WorksheetRenderer.AddProjectSheet(_workbook, name);
                    _added = name;
                }
                finally
                {
                    try { active?.GetType().InvokeMember("Activate", BindingFlags.InvokeMethod, null, active, null); }
                    catch (Exception) { /* Excel may refuse activation. */ }
                    finally { ComInterop.Release(active); }
                }
                _added = _sheet.Name;
                if (_added != name) throw new InvalidOperationException("Could not name the printed sheet.");
            }

            string IPrintedSteps.Added => _added;
            string IPrintedSteps.RemoveMark() => LocalMark(_sheet, remove: true);

            void IPrintedSteps.FilterOff()
            {
                if (_sheet.AutoFilterMode) _sheet.AutoFilterMode = false;
            }

            void IPrintedSteps.Clear()
            {
                Excel.Range cells = null;
                try { cells = _sheet.Cells; cells.UnMerge(); }
                finally { ComInterop.Release(cells); }

                // With the tables that the user made on it: one keeps a filter of its own, and takes no merged cell.
                WorksheetRenderer.ClearSheet(_sheet);
            }

            void IPrintedSteps.ResetBreaks() => _sheet.ResetAllPageBreaks();
            void IPrintedSteps.Formats() => Formats(_sheet, _form);
            void IPrintedSteps.Values(object[,] values) => With(_sheet, Area(_form), r => r.Value2 = values);
            void IPrintedSteps.Sizes() => Sizes(_sheet, _form);
            void IPrintedSteps.Merges() => Merges(_sheet, _form);
            void IPrintedSteps.Looks() => Looks(_sheet, _form);
            string IPrintedSteps.Address(SheetRange range) => Address(range);
            void IPrintedSteps.Line(string address, PrintedSide side, PrintedBorder weight) =>
                With(_sheet, address, r => Edge(r, side, weight));
            void IPrintedSteps.Page() => Page(_sheet, _form);
            void IPrintedSteps.PrintSize() => PrintSize(_sheet, _form);
            void IPrintedSteps.Breaks() => Breaks(_sheet, _form);
            void IPrintedSteps.SetMark(string mark) => SetMark(_sheet, mark);
            void IPrintedSteps.Delete() => _sheet.Delete();
            void IDisposable.Dispose() => ComInterop.Release(_sheet);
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
            foreach (string batch in PrintedWrite.Batch(addresses)) With(sheet, batch, apply);
        }

        private static void Formats(Excel.Worksheet sheet, PrintedSheet form)
        {
            foreach (var group in form.Cells.GroupBy(c => c.Value.Kind == CellKind.Text ? ResultColumn.TextFormat : c.NumberFormat))
                if (group.Key != null)
                    Batch(sheet, group.Select(c => Address(c.Range)), r => r.NumberFormat = group.Key);
        }

        private static void Sizes(Excel.Worksheet sheet, PrintedSheet form)
        {
            foreach (var group in form.ColumnsMm.Select((mm, i) => new { Mm = mm, Address = ExportNaming.GetColumnLetter(i + 1) + "1" })
                                               .GroupBy(c => PrintedSheet.RowPoints(c.Mm)))
            {
                string[] addresses = group.Select(c => c.Address).ToArray();
                PrintedWrite.FitWidth(PrintedSheet.ColumnWidth(group.First().Mm), group.Key, width =>
                {
                    Batch(sheet, addresses, r => r.ColumnWidth = width);

                    // One column's: Excel gives the sum of several.
                    double actual = 0;
                    With(sheet, addresses[0], r => actual = Convert.ToDouble(r.Width));
                    return actual;
                });
            }
            foreach (var group in form.RowsMm.Select((mm, i) => new { Height = Math.Min(409.5, PrintedSheet.RowPoints(mm)), Row = i + 1 })
                                            .GroupBy(r => r.Height))
                Batch(sheet, group.Select(row => "A" + row.Row), r => r.RowHeight = group.Key);
        }

        private static void Merges(Excel.Worksheet sheet, PrintedSheet form)
        {
            foreach (PrintedCell cell in form.Cells.Where(c => !Single(c.Range)))
                With(sheet, Address(cell.Range), r => r.Merge());
        }

        private static void Looks(Excel.Worksheet sheet, PrintedSheet form)
        {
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
        }

        private static void Edge(Excel.Range range, PrintedSide side, PrintedBorder style)
        {
            Excel.XlBordersIndex index = side == PrintedSide.Left ? Excel.XlBordersIndex.xlEdgeLeft
                : side == PrintedSide.Right ? Excel.XlBordersIndex.xlEdgeRight
                : side == PrintedSide.Top ? Excel.XlBordersIndex.xlEdgeTop : Excel.XlBordersIndex.xlEdgeBottom;
            Excel.Borders borders = null;
            Excel.Border edge = null;
            try
            {
                borders = range.Borders;
                edge = borders[index];
                edge.LineStyle = Excel.XlLineStyle.xlContinuous;
                edge.Weight = style == PrintedBorder.Thin ? Excel.XlBorderWeight.xlThin : Excel.XlBorderWeight.xlMedium;
                edge.Color = style == PrintedBorder.Thin ? 0x8C8C8C : 0;
            }
            finally { ComInterop.Release(edge, borders); }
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
                    page.Zoom = form.PrintPercent;
                    page.PrintArea = Area(form);
                }
                finally { app.PrintCommunication = true; }
            }
            finally { ComInterop.Release(page, app); }
        }

        // Only from 100%: another size is the user's own.
        private static void PrintSize(Excel.Worksheet sheet, PrintedSheet form)
        {
            Excel.PageSetup page = null;
            try
            {
                page = sheet.PageSetup;
                if (page.Zoom is double zoom && zoom == 100) page.Zoom = form.PrintPercent;
            }
            finally { ComInterop.Release(page); }
        }

        private static void Breaks(Excel.Worksheet sheet, PrintedSheet form)
        {
            int row = 1;
            foreach (int rows in form.PageRows.Take(form.PageRows.Count - 1))
            {
                row += rows;
                With(sheet, row + ":" + row, r => r.PageBreak = (int)Excel.XlPageBreak.xlPageBreakManual);
            }
        }
    }
}
