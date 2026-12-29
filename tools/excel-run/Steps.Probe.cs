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
    /// A call that brings a dialog, or no answer, ends that Excel; the probe writes down the dialog's words and goes on with a new one, without that call.
    /// It judges nothing of the add-in: a FAIL here is a call of this program that has to be made in another way.
    /// </summary>
    internal sealed partial class Steps
    {
        /// <summary>What the Excels of one probe share: what is told, what ended one, and which groups are through.</summary>
        private sealed class ProbeState
        {
            internal readonly HashSet<string> Told = new HashSet<string>(), Deadly = new HashSet<string>(), Through = new HashSet<string>();
            internal string Call;
        }

        private static int RunProbe(string copies, Report report)
        {
            var state = new ProbeState();
            string starter = Path.Combine(copies, Prepare.Made, Prepare.Starter);
            for (int excels = 1; ; excels++)
            {
                HiddenExcel excel = null;
                try
                {
                    // The Excel before this one may have been ended: its lines would bring a dialog to this one.
                    Traces.See(new Traces.OfExcel(), copies, Program.MayClear, report.Note);
                    excel = HiddenExcel.Start(starter, copies);
                    int number = excels;
                    excel.MustBeSafe(starter, seen => { if (number == 1) report.Note("Safe mode, by what is loaded in the process: " + seen); });
                    if (excels == 1) report.Note("Excel " + (string)excel.App.Version + " build " + Convert.ToString((object)excel.App.Build, CultureInfo.InvariantCulture) + ", on a hidden desktop.");
                    using (var addin = new AddIn((object)excel.App, line => report.Note("Logged by the add-in: " + line)))
                    {
                        var steps = new Steps(copies, report, excel, addin) { _step = "probe" };
                        steps.Probe(state);
                        excel.Limit("the end of the probe", 60);
                        string stranger = excel.CloseBooks(copies, Prepare.Starter);
                        if (stranger != null) throw new StopException("A workbook that is not of this run was open in the hidden Excel. All of it is kept in " + stranger + ".");
                        steps.Settle();
                        string late = SafeMode.Wrong(excel.Id, out string loaded);
                        report.Note("At the end: " + loaded);
                        if (late != null) throw new StopException(late);
                    }
                    report.Note("The probe went through with " + excels + " Excel(s).");
                    return report.Failed == 0 ? 0 : 1;
                }
                catch (StopException stop) when (excel?.Ended != null && state.Call != null && excels < 20)
                {
                    report.Case("probe", state.Call, "an answer", stop.Message, false);
                    state.Deadly.Add(state.Call);
                    state.Call = null;
                }
                catch (Exception e)
                {
                    report.Note("**STOPPED.** " + (excel?.Ended ?? (e is StopException ? e.Message : e.GetType().Name + ": " + e.Message + " " + e.StackTrace)) + " Nothing after this was tried.");
                    Console.Error.WriteLine("STOPPED. " + (excel?.Ended ?? e.Message));
                    return 3;
                }
                finally
                {
                    if (excel != null)
                    {
                        excel.Dispose();
                        report.Note("Excel " + excels + " showed these windows: " + string.Join("; ", excel.Windows) + ".");
                    }
                }
            }
        }

        private void Probe(ProbeState state)
        {
            void Try(string name, Func<string> ask)
            {
                if (state.Deadly.Contains(name)) return;
                // In a new Excel the calls before the one that ended the last are made again, to come to the same place; they are told once.
                bool isTold = state.Told.Contains(name);
                _excel.Limit("the call: " + name, 180);
                state.Call = name;
                var clock = Stopwatch.StartNew();
                try
                {
                    string answer = ask();
                    _excel.MustLive();
                    if (!isTold) Seen(name, "", answer + " (" + clock.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s)");
                }
                // A stop is a stop here too: Excel ended, or a file changed that it should not.
                catch (Exception e) when (!(e is StopException))
                {
                    MustBeUntouched();
                    string at = string.Join(" < ", (e.StackTrace ?? "").Split('\n').Where(l => l.Contains("mbi.excelrun")).Take(3).Select(l => l.Trim().Split(new[] { " in " }, StringSplitOptions.None)[0].Replace("at mbi.excelrun.", "")));
                    if (!isTold) _report.Case(_step, name, "an answer", e.GetType().Name + " 0x" + e.HResult.ToString("X8") + ": " + e.Message + " at " + at, false);
                }
                state.Told.Add(name);
                state.Call = null;
            }
            // Each group begins with a workbook of its own, so that a new Excel starts with the group and not with the probe.
            void Group(string name, Action calls)
            {
                if (state.Through.Contains(name)) return;
                calls();
                _excel.Limit("the end of the calls on " + name, 60);
                _excel.CloseBooks(_copies, Prepare.Starter);
                state.Through.Add(name);
            }
            dynamic book = null, table = null;
            TableSchema piles = Schema(Piles), settings = With("Stock length");

            Group("Excel itself", () =>
            {
                Try("Excel's own list of add-ins (it is expected to refuse this in safe mode)", () => { try { return (int)App.COMAddIns.Count + " in it"; } catch (COMException e) { return "refused, 0x" + e.HResult.ToString("X8"); } });
                Try("the printer in use", () => (string)App.ActivePrinter);
                Try("whether Excel puts A4 onto this country's paper (MapPaperSize)", () => ((bool)App.MapPaperSize).ToString());
            });

            Group("a workbook of ours", () =>
            {
                Try("a workbook opened", () => { book = Open(Copy("B", "p")); return "Saved " + (bool)book.Saved + ", ReadOnly " + (bool)book.ReadOnly + ", " + (int)book.Sheets.Count + " sheets"; });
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
                    return "HasFormula " + all + ", with one typed over " + (mixed == null ? "null" : mixed.GetType().Name);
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
                Try("every row of a table deleted", () => { dynamic one = Table((object)book, settings); while ((int)one.ListRows.Count > 0) one.ListRows[1].Delete(); TableSnapshot read = Read(settings); return (int)one.ListRows.Count + " rows; the add-in reads " + read.Rows.Count + " of " + read.BodyRowCount; });
            });

            Group("a filtered workbook", () =>
            {
                Try("a filter that hides two rows", () => { book = Open(Copy("F", "p")); table = Table((object)book, piles); ShowAll((object)table); Filter((object)table); string wrong = FilterIsWrong((object)table); ShowAll((object)table); return (wrong ?? "2 and 4 are hidden") + "; shown again: " + FilterIsWrong((object)table); });
                Try("rows deleted under a filter, by the add-in", () => { Filter((object)table); TableSnapshot read = Read(piles); string answer = Of(_addin.CellsOfActive().DeleteRows(piles, new[] { Ref(read.Rows[1]), Ref(read.Rows[2]) })); ShowAll((object)table); return answer + "; " + (int)table.ListRows.Count + " rows"; });
                Try("a filter that hides all", () => { table.Range.AutoFilter(1, "nothing is called this"); return "row 1 hidden: " + (bool)table.DataBodyRange.Rows[1].EntireRow.Hidden; });
            });

            // The printed form by both ways it comes to a user: in a file of ours, and written into an open workbook.
            Group("a form in a file of ours", () =>
            {
                Try("file: opened", () => { book = Open(Copy(Path.Combine(_copies, Prepare.Made, Prepare.LongSheet), "p")); return string.Join(", ", Sheets((object)book).Where(IsForm).Select(s => NameOf(s) + " new pages at " + BreaksOf(s))); });
                Form("file", () => Sheets((object)book).First(IsForm), 2);
            });
            Group("a form in an open workbook", () =>
            {
                Try("open: a save through the window's own code", () =>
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
                Form("open", () => Sheets((object)book).First(IsForm), 1);
            });

            Group("a read-only file", () => Try("a read-only file", () => { string path = Copy("H", "p"); File.SetAttributes(path, FileAttributes.ReadOnly); book = Open(path); bool saved = book.Saved; book.Saved = true; return "ReadOnly " + (bool)book.ReadOnly + ", Saved " + saved + " as it was opened, then " + (bool)book.Saved; }));

            Group("events", () => Try("Excel's events", () =>
            {
                var events = new List<string>();
                BeforeClose closing = (object which, ref bool stop) => { events.Add("before close"); stop |= events.Count(e => e == "before close") == 1; };
                AfterSave saved = (which, isSaved) => events.Add("after save " + isSaved);
                object app = App;
                ComEventsHelper.Combine(app, AppEvents, 0x622, closing);
                ComEventsHelper.Combine(app, AppEvents, 0xB5F, saved);
                try
                {
                    book = Open(Copy("B", "p"));
                    book.Save();
                    book.SaveCopyAs(Own("p-copy-" + _made + ".xlsx"));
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
            }));

            // What decides a form's pages, and what would bring all of its columns onto one: each by itself.
            void Form(string way, Func<object> which, int pages)
            {
                dynamic Sheet() => which();
                string N(object value) => value is double number ? number.ToString("0.##", CultureInfo.InvariantCulture) : Plain(value);
                string Pdf(string name)
                {
                    string pdf = Own("p-" + way + "-" + name + "-" + _made + ".pdf");
                    Sheet().ExportAsFixedFormat(XlPdf, pdf);
                    return Prepare.PagesOf(pdf) + " pages of " + Prepare.BoxOf(pdf);
                }
                Try(way + ": paper", () => "PaperSize " + N((object)Sheet().PageSetup.PaperSize) + " (9 is A4), orientation " + N((object)Sheet().PageSetup.Orientation));
                Try(way + ": margins in points", () => { dynamic p = Sheet().PageSetup; return "left " + N((object)p.LeftMargin) + ", right " + N((object)p.RightMargin) + ", top " + N((object)p.TopMargin) + ", bottom " + N((object)p.BottomMargin) + ", header " + N((object)p.HeaderMargin) + ", footer " + N((object)p.FooterMargin); });
                Try(way + ": zoom and fit", () => { dynamic p = Sheet().PageSetup; return "Zoom " + N((object)p.Zoom) + ", FitToPagesWide " + N((object)p.FitToPagesWide) + ", FitToPagesTall " + N((object)p.FitToPagesTall); });
                Try(way + ": print area", () => (string)Sheet().PageSetup.PrintArea);
                Try(way + ": titles and centring", () => { dynamic p = Sheet().PageSetup; return "\"" + (string)p.PrintTitleRows + "\", across " + (bool)p.CenterHorizontally + ", down " + (bool)p.CenterVertically; });
                Try(way + ": widths", () =>
                {
                    dynamic s = Sheet();
                    int columns = (int)s.UsedRange.Columns.Count;
                    var points = Enumerable.Range(1, columns).Select(c => (double)s.Columns[c].Width).ToList();
                    var signs = Enumerable.Range(1, columns).Select(c => (double)s.Columns[c].ColumnWidth).ToList();
                    dynamic normal = s.Parent.Styles["Normal"].Font;
                    return columns + " columns of " + N(points.Sum()) + " points = " + N(points.Sum() * 25.4 / 72) + " mm; in characters " + N(signs.Sum()) + "; each: " + string.Join(" ", points.Select(p => N(p))) + "; Normal is " + (string)normal.Name + " " + N((object)normal.Size);
                });
                Try(way + ": heights", () => { dynamic s = Sheet(); int rows = (int)s.UsedRange.Rows.Count; double all = (double)s.UsedRange.Height; return rows + " rows of " + N(all) + " points = " + N(all * 25.4 / 72) + " mm"; });
                Try(way + ": pages as it is", () => "new pages at " + BreaksOf(which()));
                Try(way + ": PDF as it is", () => Pdf("as-it-is"));
                Try(way + ": formulas and kinds", () => { dynamic used = Sheet().UsedRange; object f = used.Formula, v = used.Value2; return (f as object[,])?.Length + " and " + (v as object[,])?.Length; });
                Try(way + ": a row's page break", () => N((object)Sheet().Rows[2].PageBreak));
                Try(way + ": a cell's look", () => { dynamic c = Sheet().Cells[8, 2]; return N((object)c.NumberFormat) + "/" + N((object)c.Font.Name) + "/" + N((object)c.Font.Size) + "/" + N((object)c.Font.Bold) + "/" + N((object)c.Font.Color) + "/" + N((object)c.Interior.Color) + "/" + N((object)c.HorizontalAlignment) + "/" + N((object)c.VerticalAlignment) + "/" + N((object)c.WrapText) + "/" + (string)c.MergeArea.Address; });
                Try(way + ": a cell's lines", () => string.Join(", ", Enumerable.Range(7, 4).Select(side => { dynamic b = Sheet().Cells[8, 2].Borders[side]; return N((object)b.LineStyle) + "/" + N((object)b.Weight) + "/" + N((object)b.Color); })));
                Try(way + ": the sheet's names", () => { var names = new List<string>(); foreach (dynamic n in Sheet().Names) names.Add((string)n.Name + " " + (string)n.RefersTo); return string.Join("; ", names); });
                Try(way + ": all of its look", () => Whole(which()));
                Try(way + ": a copy of it", () => { dynamic form = which(); form.Copy(Type.Missing, form); string name = book.ActiveSheet.Name; bool same = Whole((object)book.ActiveSheet, false) == Whole((object)form, false); return name + "; the same look: " + same; });
                Try(way + ": a filter on it", () => { Sheet().UsedRange.AutoFilter(1); bool on = Sheet().AutoFilterMode; Sheet().AutoFilterMode = false; return on + ", then " + (bool)Sheet().AutoFilterMode; });

                Try(way + ": zoom 93, which the form is meant to get", () => { Sheet().PageSetup.Zoom = 93; return "new pages at " + BreaksOf(which()) + "; " + Pdf("zoom93"); });
                Try(way + ": the largest zoom with every column on one page", () =>
                {
                    dynamic p = Sheet().PageSetup;
                    for (int zoom = 100; zoom >= 80; zoom--)
                    {
                        p.Zoom = zoom;
                        string breaks = BreaksOf(which());
                        if (!breaks.Contains("between columns")) return zoom + ", with new pages at " + breaks + "; " + Pdf("zoom" + zoom);
                    }
                    return "none down to 80";
                });
                Try(way + ": one page wide, and as many down as it takes", () => { dynamic p = Sheet().PageSetup; p.Zoom = false; p.FitToPagesWide = 1; p.FitToPagesTall = false; return "new pages at " + BreaksOf(which()) + "; " + Pdf("wide1"); });
                Try(way + ": one page wide and " + pages + " down", () => { dynamic p = Sheet().PageSetup; p.Zoom = false; p.FitToPagesWide = 1; p.FitToPagesTall = pages; return "new pages at " + BreaksOf(which()) + "; " + Pdf("wide1tall"); });
                Try(way + ": the widest columns with every one on one page, at zoom 100", () =>
                {
                    dynamic s = Sheet();
                    s.PageSetup.Zoom = 100;
                    int columns = (int)s.UsedRange.Columns.Count;
                    var signs = Enumerable.Range(1, columns).Select(c => (double)s.Columns[c].ColumnWidth).ToList();
                    for (int part = 100; part >= 84; part--)
                    {
                        for (int c = 1; c <= columns; c++) s.Columns[c].ColumnWidth = signs[c - 1] * part / 100;
                        string breaks = BreaksOf(which());
                        if (!breaks.Contains("between columns")) return part + "% of the widths, with new pages at " + breaks + "; " + Pdf("narrow" + part);
                    }
                    return "none down to 84%";
                });
            }
        }
    }
}
