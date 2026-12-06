using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Xml.Linq;
using Excel = Microsoft.Office.Interop.Excel;

namespace SpE1
{
    /// <summary>Questions 8 and 14, the rewrite's cost from question 11, SP-X2 and SP-X5. Each runs in its own new workbook.</summary>
    internal static class Suites
    {
        public static string Run(Excel.Application app, string name, string outDir, string where = "")
        {
            Directory.CreateDirectory(outDir);
            Directory.CreateDirectory(Path.Combine(outDir, "work"));
            var md = new Md();
            var sw = Stopwatch.StartNew();
            bool alerts = app.DisplayAlerts;
            app.DisplayAlerts = false;   // the suites delete sheets and overwrite their own files in out\work
            try
            {
                switch (name)
                {
                    case "q8": Q8(app, md); break;
                    case "x5": X5(app, md, outDir); break;
                    case "q14": Q14(app, md, outDir); break;
                    case "q11": Q11(app, md, 5, new[] { 2000, 10000 }, new[] { "UserSheet" }); break;
                    case "q11quick": Q11(app, md, 1, new[] { 2000 }, new[] { "UserSheet" }); break;
                    case "q11visible": Q11(app, md, 3, new[] { 2000 }, new[] { "UserSheet", PointsSheet }); break;
                    case "x2": X2(app, md); break;
                    default: return "unknown suite " + name;
                }
            }
            finally { app.DisplayAlerts = alerts; }
            md.P("");
            md.P("_Suite " + name + " ran in " + sw.ElapsedMilliseconds + " ms, in-process on Excel's " + where + ", Excel " + app.Version + " build " + app.Build +
                 (Environment.Is64BitProcess ? ", 64-bit" : ", 32-bit") + ", Excel " + (app.Visible ? "visible" : "hidden") + "._");
            var path = Path.Combine(outDir, name + ".md");
            md.Save(path);
            return path;
        }

        private static void CloseNoSave(Excel.Workbook wb)
        {
            try { wb.Saved = true; wb.Close(false); } catch { }
        }

        // ================================================================ question 8

        private static void Q8(Excel.Application app, Md md)
        {
            var wb = app.Workbooks.Add();
            try
            {
                var ws = (Excel.Worksheet)wb.Worksheets[1];
                ws.Name = "Q8";
                md.H("## Question 8: what a `Value2` read returns");
                md.Head("Case", "Cells", "What came back");
                ws.Range["A1:D2"].Value2 = new object[,] { { 1.5, "abc", true, 46362.0 }, { -2.0, "", false, 0.25 } };
                md.Row("several cells", "A1:D2", U.Describe(ws.Range["A1:D2"].Value2, 8));
                md.Row("one cell", "A1", U.Describe(ws.Range["A1"].Value2));
                md.Row("one row", "A1:D1", U.Describe(ws.Range["A1:D1"].Value2));
                md.Row("one column", "A1:A2", U.Describe(ws.Range["A1:A2"].Value2));
                md.Row("two areas", "A1:A2,C1:C2", U.Describe(ws.Range["A1:A2,C1:C2"].Value2));
                md.Row("an empty cell", "Z99", U.Describe(ws.Range["Z99"].Value2));
                md.Row("\"\" written through Value2", "B2", U.Describe(ws.Range["B2"].Value2) + "; IsEmpty-like: Formula=\"" + ws.Range["B2"].Formula + "\"");
                ws.Range["F1"].Formula = "=\"\"";
                md.Row("a formula returning \"\"", "F1", U.Describe(ws.Range["F1"].Value2));
                ws.Range["F2"].Value2 = " ";
                md.Row("a single space", "F2", U.Describe(ws.Range["F2"].Value2));

                md.H("### Error cells");
                md.Head("Error", "Formula", "Text shown", "Value2", "Value");
                var errs = new[]
                {
                    new { L = "#DIV/0!", F = "=1/0", D = false },
                    new { L = "#N/A", F = "=NA()", D = false },
                    new { L = "#NAME?", F = "=NOSUCHFUNCTIONX()", D = false },
                    new { L = "#NULL!", F = "=A1:A2 C1:C2", D = false },
                    new { L = "#NUM!", F = "=SQRT(-1)", D = false },
                    new { L = "#REF!", F = "=INDIRECT(\"ZZZ0\")", D = false },
                    new { L = "#VALUE!", F = "=1+\"a\"", D = false },
                    new { L = "#SPILL!", F = "=SEQUENCE(3)", D = true },
                    new { L = "#CALC! (FILTER with no match)", F = "=FILTER({1;2;3},{1;2;3}>5)", D = true },
                    new { L = "#CALC! (LAMBDA not called)", F = "=LAMBDA(x,x)", D = true },
                    new { L = "(attempt) #FIELD!", F = "=Z1.Price", D = true },
                };
                int row = 10;
                foreach (var e in errs)
                {
                    var cell = ws.Range["H" + row];
                    if (e.L == "#SPILL!") ws.Range["H" + (row + 1)].Value2 = "blocker";
                    try
                    {
                        if (e.D) ((dynamic)cell).Formula2 = e.F; else cell.Formula = e.F;
                        md.Row(e.L, e.F, cell.Text, U.Describe(cell.Value2), U.Describe(cell.Value));
                    }
                    catch (Exception ex) { md.Row(e.L, e.F, "", "could not write: " + U.Err(ex), ""); }
                    row += 3;
                }
                md.Row("errors inside a block read", "H10:H16", "", U.Describe(ws.Range["H10:H16"].Value2, 7), "");

                md.H("### Tables: `DataBodyRange`");
                md.Head("Case", "What came back");
                ws.Range["K1:M1"].Value2 = new object[,] { { "A", "B", "C" } };
                var loA = U.Table(ws, ws.Range["K1:M1"], "tblHeaderOnly");
                md.Row("table created from a header row alone", Body(loA));
                ws.Range["K5:M7"].Value2 = new object[,] { { "A", "B", "C" }, { 1.0, 2.0, 3.0 }, { 4.0, 5.0, 6.0 } };
                var loB = U.Table(ws, ws.Range["K5:M7"], "tblEmptied");
                loB.DataBodyRange.Delete(Type.Missing);
                md.Row("table whose rows were all deleted (DataBodyRange.Delete)", Body(loB));
                ws.Range["Q5:S7"].Value2 = new object[,] { { "A", "B", "C" }, { 1.0, 2.0, 3.0 }, { 4.0, 5.0, 6.0 } };
                var loB2 = U.Table(ws, ws.Range["Q5:S7"], "tblEmptied2");
                while (loB2.ListRows.Count > 0) loB2.ListRows[1].Delete();
                md.Row("table whose rows were all deleted (ListRows.Delete)", Body(loB2));
                ws.Range["K10:M10"].Value2 = new object[,] { { "A", "B", "C" } };
                var loC = U.Table(ws, ws.Range["K10:M11"], "tblOneEmptyRow");
                md.Row("table with one empty data row", Body(loC));
                ws.Range["K14:K15"].Value2 = new object[,] { { "Only" }, { 5.0 } };
                var loD = U.Table(ws, ws.Range["K14:K15"], "tblOneCell");
                md.Row("table of one column and one data row", Body(loD));
                ws.Range["K18:M19"].Value2 = new object[,] { { "A", "B", "C" }, { 1.0, 2.0, 3.0 } };
                var loE = U.Table(ws, ws.Range["K18:M19"], "tblOneRow");
                md.Row("table of three columns and one data row", Body(loE));
                ws.Range["O1:P7"].Value2 = new object[,] { { "N", "T" }, { 1.0, "a" }, { 2.0, "b" }, { 3.0, "c" }, { 4.0, "d" }, { 5.0, "e" }, { 6.0, "f" } };
                var loF = U.Table(ws, ws.Range["O1:P7"], "tblFiltered");
                loF.Range.AutoFilter(1, ">3", Excel.XlAutoFilterOperator.xlAnd, Type.Missing, true);
                string vis = U.Try(() => loF.DataBodyRange.SpecialCells(Excel.XlCellType.xlCellTypeVisible, Type.Missing).Count);
                md.Row("filter on N > 3 (3 of 6 rows visible; visible cells " + vis + ")", U.Describe(loF.DataBodyRange.Value2, 12));
                loF.AutoFilter.ShowAllData();
                ((Excel.Range)ws.Rows[3]).Hidden = true;
                md.Row("one row hidden by hand (row 3)", U.Describe(loF.DataBodyRange.Value2, 12));
                ((Excel.Range)ws.Rows[3]).Hidden = false;

                md.H("### Text, booleans, dates; and what a `Value2` write turns text into");
                md.Head("Written", "Value2 back", "Value back", "Text shown", "Prefix / NumberFormat");
                int r = 1;
                void W(string label, Action<Excel.Range> write)
                {
                    var c = ws.Range["U" + r++];
                    try
                    {
                        write(c);
                        ((Excel.Range)c.EntireColumn).ColumnWidth = 30;   // wide enough that Text shows the value, not ####
                        string shown = Convert.ToString(c.Text, CultureInfo.InvariantCulture) ?? "";
                        if (shown.Length > 40) shown = shown.Substring(0, 40) + "...(len " + shown.Length + ")";
                        md.Row(label, U.Describe(c.Value2), U.Describe(c.Value), shown, "'" + c.PrefixCharacter + "' / " + c.NumberFormat);
                    }
                    catch (Exception ex) { md.Row(label, "error: " + U.Err(ex), "", "", ""); }
                }
                W("\"'123\" (leading apostrophe)", c => c.Value2 = "'123");
                W("\"'abc\"", c => c.Value2 = "'abc");
                W("\"'=1+1\"", c => c.Value2 = "'=1+1");
                W("true (Boolean)", c => c.Value2 = true);
                W("formula =1=1", c => c.Formula = "=1=1");
                W("DateTime 2026-12-06 14:05:12 through Value", c => c.Value = new DateTime(2026, 12, 6, 14, 5, 12));
                W("46362.5 (double) with format yyyy-mm-dd hh:mm", c => { c.NumberFormat = "yyyy-mm-dd hh:mm"; c.Value2 = 46362.5; });
                W("0.5 with format hh:mm", c => { c.NumberFormat = "hh:mm"; c.Value2 = 0.5; });
                W("\"2026-12-06\" (text)", c => c.Value2 = "2026-12-06");
                W("\"06/12/2026\" (text)", c => c.Value2 = "06/12/2026");
                W("\"1-2\" (text)", c => c.Value2 = "1-2");
                W("\"123\" (text)", c => c.Value2 = "123");
                W("\"00123\" (text)", c => c.Value2 = "00123");
                W("\"1E3\" (text)", c => c.Value2 = "1E3");
                W("\"TRUE\" (text)", c => c.Value2 = "TRUE");
                W("\"=1+1\" (text)", c => c.Value2 = "=1+1");
                W("\"12,5\" (text)", c => c.Value2 = "12,5");
                W("\" 12 \" (text)", c => c.Value2 = " 12 ");
                W("\"3.50\" (text)", c => c.Value2 = "3.50");
                W("\"P-001\" (text)", c => c.Value2 = "P-001");
                W("\"123\" into a cell formatted as Text (@)", c => { c.NumberFormat = "@"; c.Value2 = "123"; });
                W("123.0 (double) into a cell formatted as Text (@)", c => { c.NumberFormat = "@"; c.Value2 = 123.0; });
                W("12.5 with a currency format", c => { c.NumberFormat = "\"£\"#,##0.00"; c.Value2 = 12.5; });
                W("0.125 with a percent format", c => { c.NumberFormat = "0.00%"; c.Value2 = 0.125; });
                W("Arabic text", c => c.Value2 = "محور");
                W("32,767 characters", c => c.Value2 = new string('x', 32767));
                W("32,768 characters", c => c.Value2 = new string('y', 32768));
            }
            finally { CloseNoSave(wb); }
        }

        private static string Body(Excel.ListObject lo)
        {
            var b = lo.DataBodyRange;
            string ins = U.Try(() => lo.InsertRowRange == null ? "null" : U.Addr(lo.InsertRowRange));
            return "ListRows.Count=" + lo.ListRows.Count + "; Range=" + U.Addr(lo.Range) + "; InsertRowRange=" + ins + "; DataBodyRange=" +
                   (b == null ? "null" : U.Addr(b) + ", Value2: " + U.Describe(b.Value2));
        }

        // ================================================================ SP-X5

        private static void X5(Excel.Application app, Md md, string outDir)
        {
            md.H("## SP-X5: 10,000 random doubles written through `Value2`");
            const int n = 10000;
            var rnd = new Random(20261206);
            var vals = new double[n];
            var kinds = new string[n];
            var bytes = new byte[8];
            for (int i = 0; i < n; i++)
            {
                switch (i % 4)
                {
                    case 0: vals[i] = rnd.NextDouble(); kinds[i] = "uniform in [0,1)"; break;
                    case 1: vals[i] = 3000000.0 + rnd.NextDouble() * 100000.0; kinds[i] = "coordinate-like, about 3e6"; break;
                    case 2: vals[i] = Math.Round(rnd.NextDouble() * 20000.0, 6); kinds[i] = "station-like, rounded to 6 decimals"; break;
                    default:
                        double d;
                        do
                        {
                            rnd.NextBytes(bytes);
                            d = BitConverter.ToDouble(bytes, 0);
                        } while (double.IsNaN(d) || double.IsInfinity(d) || Math.Abs(d) > 9.99999999999999E+307 || (d != 0 && Math.Abs(d) < 2.2250738585072014E-308));
                        vals[i] = d; kinds[i] = "random 64-bit pattern, normal range";
                        break;
                }
            }
            md.P("Generator: `System.Random(20261206)`; a quarter each of: uniform in [0,1); coordinate-like (3,000,000 + up to 100,000); " +
                 "station-like rounded to 6 decimals; random 64-bit patterns kept to normal doubles inside Excel's range (|x| <= 9.99999999999999E+307, " +
                 "no subnormals, NaN or infinities). Written as one `object[10000,1]` assignment to A1:A10000, read back with one `Value2` read, " +
                 "compared by `BitConverter.DoubleToInt64Bits`.");
            md.Head("Round trip", "Identical", "Different", "Not a double", "Write ms", "Read ms");

            var grid = new object[n, 1];
            for (int i = 0; i < n; i++) grid[i, 0] = vals[i];

            // In the same session.
            var wb = app.Workbooks.Add();
            var ws = (Excel.Worksheet)wb.Worksheets[1];
            var rng = ws.Range["A1:A" + n];
            var sw = Stopwatch.StartNew();
            rng.Value2 = grid;
            long tw = sw.ElapsedMilliseconds;
            sw.Restart();
            var back = (object[,])rng.Value2;
            long tr = sw.ElapsedMilliseconds;
            var diffs = new List<string>();
            Compare(vals, kinds, back, md, "written and read in the same session", tw, tr, diffs);
            CloseNoSave(wb);

            foreach (var f in new[] { new { Ext = ".xlsx", Fmt = Excel.XlFileFormat.xlOpenXMLWorkbook }, new { Ext = ".xlsb", Fmt = Excel.XlFileFormat.xlExcel12 } })
            {
                string path = Path.Combine(outDir, "work", "x5" + f.Ext);
                if (File.Exists(path)) File.Delete(path);
                var w1 = app.Workbooks.Add();
                ((Excel.Worksheet)w1.Worksheets[1]).Range["A1:A" + n].Value2 = grid;
                w1.SaveAs(path, f.Fmt);
                w1.Close(false);
                var w2 = app.Workbooks.Open(path);
                sw.Restart();
                var back2 = (object[,])((Excel.Worksheet)w2.Worksheets[1]).Range["A1:A" + n].Value2;
                long tr2 = sw.ElapsedMilliseconds;
                Compare(vals, kinds, back2, md, "saved as " + f.Ext + ", closed, reopened", -1, tr2, diffs);
                CloseNoSave(w2);
            }
            if (diffs.Count > 0)
            {
                md.P("");
                md.P("First differences (index, kind, written, read back):");
                foreach (var d in diffs.Take(20)) md.P("- " + d);
            }

            md.H("### Edge values, one cell each");
            md.Head("Written", "Bits written", "Value2 back", "Bits back", "Same bits");
            var edges = new[]
            {
                0.0, -0.0, double.Epsilon, 2.2250738585072009E-308, 2.2250738585072014E-308, 1e-307, 1e-300, 0.1, 0.30000000000000004, 1.0 / 3.0,
                123456789012345678.0, 9007199254740993.0, 3000000.123456789, 12345.678901, 9.99999999999999E+307, 1E+308,
                double.MaxValue, -double.MaxValue, double.NaN, double.PositiveInfinity, double.NegativeInfinity
            };
            var wbE = app.Workbooks.Add();
            var wsE = (Excel.Worksheet)wbE.Worksheets[1];
            int er = 1;
            foreach (var d in edges)
            {
                var c = wsE.Range["A" + er++];
                try
                {
                    c.Value2 = d;
                    object b = c.Value2;
                    string same = b is double bd ? (BitConverter.DoubleToInt64Bits(bd) == BitConverter.DoubleToInt64Bits(d) ? "yes" : "no") : "no";
                    md.Row(U.G17(d), U.Hex(d), U.Describe(b) + " (Text " + c.Text + ")", b is double bd2 ? U.Hex(bd2) : "", same);
                }
                catch (Exception ex) { md.Row(U.G17(d), U.Hex(d), "write refused: " + U.Err(ex), "", ""); }
            }
            CloseNoSave(wbE);
        }

        private static void Compare(double[] vals, string[] kinds, object[,] back, Md md, string label, long tw, long tr, List<string> diffs)
        {
            int same = 0, diff = 0, notDouble = 0;
            for (int i = 0; i < vals.Length; i++)
            {
                object b = back[i + 1, 1];
                if (b is double d)
                {
                    if (BitConverter.DoubleToInt64Bits(d) == BitConverter.DoubleToInt64Bits(vals[i])) same++;
                    else { diff++; diffs.Add(string.Format(CultureInfo.InvariantCulture, "{0} [{1}] {2}: {3} {4} -> {5} {6}", label, i, kinds[i], U.G17(vals[i]), U.Hex(vals[i]), U.G17(d), U.Hex(d))); }
                }
                else { notDouble++; diffs.Add(string.Format(CultureInfo.InvariantCulture, "{0} [{1}] {2}: {3} -> {4}", label, i, kinds[i], U.G17(vals[i]), U.Describe(b))); }
            }
            md.Row(label, same, diff, notDouble, tw < 0 ? "" : tw.ToString(CultureInfo.InvariantCulture), tr);
        }

        // ================================================================ result-sheet helpers (question 14, question 11, SP-X2)

        internal static readonly string[] PointsHeaders =
        {
            "Placement", "Station", "Section", "Loop", "Role", "No.", "Name", "Side", "dX", "dY", "E", "N", "Z", "Point station", "Point offset", "Not calculated"
        };

        internal const string PointsSheet = "StationX Points";
        internal const string PointsTable = "StationX_Points";
        internal const int PointsHeaderRow = 11;

        internal static object[,] PointsData(int n, int seed)
        {
            var r = new Random(seed);
            return U.Grid(n, 16, (i, c) =>
            {
                switch (c)
                {
                    case 0: return "PL" + (1 + i / 20).ToString("00", CultureInfo.InvariantCulture);
                    case 1: return 1200.0 + i * 2.5;
                    case 2: return "SEC06";
                    case 3: return (double)(1 + i % 2);
                    case 4: return i % 2 == 0 ? "Outer" : "Void";
                    case 5: return (double)(i + 1);
                    case 6: return "P" + (i + 1).ToString("0000", CultureInfo.InvariantCulture);
                    case 7: return i % 2 == 0 ? "L" : "R";
                    case 8: return (r.NextDouble() - 0.5) * 12.0;
                    case 9: return r.NextDouble() * 3.0;
                    case 10: return 3000000.0 + r.NextDouble() * 1000.0;
                    case 11: return 800000.0 + r.NextDouble() * 1000.0;
                    case 12: return 20.0 + r.NextDouble() * 5.0 + seed * 100.0;
                    case 13: return 1200.0 + i * 2.5 + r.NextDouble();
                    case 14: return (r.NextDouble() - 0.5) * 12.0;
                    default: return null;
                }
            });
        }

        internal static object[,] Stamp(string calculated) => new object[,]
        {
            { "StationX results", "" }, { "Project", "Spike project" }, { "Calculated", calculated }, { "Input fingerprint", new string('a', 64) },
            { "Output fingerprint", new string('b', 64) }, { "Versions", "spike" }, { "Matching tolerance", 0.01 }, { "Workbook", "spike" },
            { "(note)", "Written by the SP-E1 spike." }
        };

        /// <summary>Stamp in rows 1-9, header in row 11, n rows from row 12; creates the table when asked.</summary>
        internal static Excel.ListObject WritePoints(Excel.Worksheet ws, int n, int seed, bool createTable)
        {
            ws.Range["A1:B9"].Value2 = Stamp("2026-12-06T14:05:12+03:00 seed " + seed);
            var hdr = new object[1, 16];
            for (int c = 0; c < 16; c++) hdr[0, c] = PointsHeaders[c];
            U.Cells(ws, PointsHeaderRow, 1, PointsHeaderRow, 16).Value2 = hdr;
            U.Cells(ws, PointsHeaderRow + 1, 1, PointsHeaderRow + n, 16).Value2 = PointsData(n, seed);
            if (!createTable) return null;
            return U.Table(ws, U.Cells(ws, PointsHeaderRow, 1, PointsHeaderRow + n, 16), PointsTable);
        }

        /// <summary>The renderer's ClearSheet, line for line (mbiXaddin/Infrastructure/Engines/WorksheetRenderer.cs:209-235).</summary>
        internal static void RendererClearSheet(Excel.Worksheet sheet)
        {
            var listObjects = sheet.ListObjects;
            while (listObjects.Count > 0) { var lo = listObjects[1]; lo.Delete(); }
            if (sheet.AutoFilterMode) sheet.AutoFilterMode = false;
            try { sheet.Unprotect(Type.Missing); } catch { }
            sheet.Cells.Clear();
        }

        /// <summary>The renderer's BeginFastWrite (WorksheetRenderer.cs:63-98): off, then the previous values back.</summary>
        internal sealed class FastWrite : IDisposable
        {
            private readonly Excel.Application _app;
            private readonly bool _su, _ee, _da;
            public FastWrite(Excel.Application app)
            {
                _app = app; _su = app.ScreenUpdating; _ee = app.EnableEvents; _da = app.DisplayAlerts;
                app.ScreenUpdating = false; app.EnableEvents = false; app.DisplayAlerts = false;
            }
            public void Dispose()
            {
                try { _app.ScreenUpdating = _su; } catch { }
                try { _app.EnableEvents = _ee; } catch { }
                try { _app.DisplayAlerts = _da; } catch { }
            }
        }

        private static void PageSetupFor(Excel.Worksheet ws, string titleRows, string stamp)
        {
            var ps = ws.PageSetup;
            ps.Orientation = Excel.XlPageOrientation.xlLandscape;
            ps.Zoom = false;
            ps.FitToPagesWide = 1;
            ps.FitToPagesTall = false;
            if (titleRows != null) ps.PrintTitleRows = titleRows;
            ps.CenterHeader = "Spike project  &A";
            ps.LeftFooter = stamp;
            ps.RightFooter = "Page &P of &N";
        }

        private static Dictionary<string, string> Snapshot(Excel.Application app, Excel.Worksheet ws)
        {
            var s = new Dictionary<string, string>();
            var ps = ws.PageSetup;
            s["PageSetup.Orientation"] = U.Try(() => ps.Orientation);
            s["PageSetup.Zoom"] = U.Try(() => ps.Zoom);
            s["PageSetup.FitToPagesWide"] = U.Try(() => ps.FitToPagesWide);
            s["PageSetup.FitToPagesTall"] = U.Try(() => ps.FitToPagesTall);
            s["PageSetup.PrintArea"] = U.Try(() => ps.PrintArea);
            s["PageSetup.PrintTitleRows"] = U.Try(() => ps.PrintTitleRows);
            s["PageSetup.CenterHeader"] = U.Try(() => ps.CenterHeader);
            s["PageSetup.LeftFooter"] = U.Try(() => ps.LeftFooter);
            s["PageSetup.RightFooter"] = U.Try(() => ps.RightFooter);
            s["PageSetup.LeftMargin"] = U.Try(() => ps.LeftMargin);
            s["PageSetup.CenterHorizontally"] = U.Try(() => ps.CenterHorizontally);
            s["PageSetup.PaperSize"] = U.Try(() => ps.PaperSize);
            s["Manual page breaks (HPageBreaks.Count, first row)"] = U.Try(() => ws.HPageBreaks.Count + (ws.HPageBreaks.Count > 0 ? ", row " + ws.HPageBreaks[1].Location.Row : ""));
            s["Tab.Color"] = U.Try(() => ws.Tab.Color);
            s["Column K width"] = U.Try(() => ((Excel.Range)ws.Columns["K"]).ColumnWidth);
            s["Row 12 height"] = U.Try(() => ((Excel.Range)ws.Rows[12]).RowHeight);
            s["ListObjects.Count"] = U.Try(() => ws.ListObjects.Count);
            s["UsedRange"] = U.Try(() => U.Addr(ws.UsedRange));
            s["K12 NumberFormat"] = U.Try(() => ws.Range["K12"].NumberFormat);
            s["DisplayRightToLeft"] = U.Try(() => ws.DisplayRightToLeft);
            return s;
        }

        // ================================================================ question 14

        private static void Q14(Excel.Application app, Md md, string outDir)
        {
            md.H("## Question 14: result sheets");

            // (a) ClearSheet and page setup.
            var wb = app.Workbooks.Add();
            try
            {
                var user = (Excel.Worksheet)wb.Worksheets[1];
                user.Name = "UserSheet";
                var pts = U.AddSheet(wb, PointsSheet);
                WritePoints(pts, 20, 1, true);
                ((Excel.Range)pts.Columns["K:M"]).ColumnWidth = 14;
                pts.Range["K12:M31"].NumberFormat = "0.000";
                ((Excel.Range)pts.Rows[12]).RowHeight = 22;
                app.PrintCommunication = false;
                PageSetupFor(pts, "$11:$11", "Calculated 2026-12-06T14:05:12+03:00  input aaaaaaaa");
                pts.PageSetup.PrintArea = "$A$1:$P$31";
                pts.PageSetup.LeftMargin = app.InchesToPoints(0.5);
                pts.PageSetup.CenterHorizontally = true;
                app.PrintCommunication = true;
                pts.HPageBreaks.Add(pts.Range["A22"]);
                pts.Tab.Color = 0x50B000;
                var before = Snapshot(app, pts);
                RendererClearSheet(pts);
                var after = Snapshot(app, pts);
                md.H("### (a) Does the renderer's `ClearSheet` keep page setup?");
                md.P("The sheet's settings were read before and after `RendererClearSheet`, a line-for-line copy of `WorksheetRenderer.ClearSheet` " +
                     "(`mbiXaddin/Infrastructure/Engines/WorksheetRenderer.cs:209-235`: delete every table, AutoFilter off, `Unprotect()`, `Cells.Clear()`).");
                md.Head("Setting", "Before", "After ClearSheet", "Kept");
                foreach (var k in before.Keys) md.Row(k, before[k], after[k], before[k] == after[k] ? "yes" : "NO");
            }
            finally { CloseNoSave(wb); }

            // (b) Freeze panes without activating the sheet.
            md.H("### (b) Can freeze panes be set without activating the sheet?");
            wb = app.Workbooks.Add();
            try
            {
                var user = (Excel.Worksheet)wb.Worksheets[1];
                user.Name = "UserSheet";
                var pts = U.AddSheet(wb, PointsSheet);
                WritePoints(pts, 20, 1, true);
                ((Excel._Worksheet)user).Activate();
                user.Range["C5"].Select();
                var win = wb.Windows[1];
                md.Head("Way", "What happened");

                // M1: the window's own properties while another sheet is active.
                string m1;
                try
                {
                    win.FreezePanes = false; win.SplitColumn = 0; win.SplitRow = PointsHeaderRow; win.FreezePanes = true;
                    m1 = "Window.SplitRow/FreezePanes took effect on the ACTIVE sheet, " + ((Excel.Worksheet)app.ActiveSheet).Name + "; there is no sheet argument";
                    win.FreezePanes = false; win.SplitRow = 0;
                }
                catch (Exception ex) { m1 = "error " + U.Err(ex); }
                md.Row("`Window.SplitRow` + `FreezePanes` with UserSheet active", m1);

                // M2: Window.SheetViews(sheet) gives a per-sheet view object.
                string m2;
                try
                {
                    object sv = win.SheetViews.Item[PointsSheet];
                    var names = TypeDescriptor.GetProperties(sv).Cast<PropertyDescriptor>().Select(p => p.Name).ToArray();
                    string split = U.Try(() => ((dynamic)sv).SplitRow);
                    m2 = "WorksheetView properties: " + string.Join(", ", names) + "; reading SplitRow: " + split;
                }
                catch (Exception ex) { m2 = "error " + U.Err(ex); }
                md.Row("`Window.SheetViews(\"StationX Points\")`", m2);

                // M3: activate briefly with screen updating and events off, then put the user back.
                string m3;
                var sw = Stopwatch.StartNew();
                bool su = app.ScreenUpdating, ee = app.EnableEvents;
                try
                {
                    app.ScreenUpdating = false; app.EnableEvents = false;
                    var prev = (Excel.Worksheet)app.ActiveSheet;
                    string prevSel = U.Addr((Excel.Range)app.Selection);
                    int sr = win.ScrollRow, sc = win.ScrollColumn;
                    ((Excel._Worksheet)pts).Activate();
                    win.FreezePanes = false; win.SplitColumn = 0; win.SplitRow = 0;
                    win.ScrollRow = 1; win.ScrollColumn = 1;
                    win.SplitColumn = 0; win.SplitRow = PointsHeaderRow; win.FreezePanes = true;
                    ((Excel._Worksheet)prev).Activate();
                    prev.Range[prevSel].Select();
                    win.ScrollRow = sr; win.ScrollColumn = sc;
                    m3 = "took " + sw.ElapsedMilliseconds + " ms; afterwards the active sheet is " + ((Excel.Worksheet)app.ActiveSheet).Name +
                         " and the selection " + U.Addr((Excel.Range)app.Selection);
                }
                catch (Exception ex) { m3 = "error " + U.Err(ex); }
                finally { app.EnableEvents = ee; app.ScreenUpdating = su; }
                string path = Path.Combine(outDir, "work", "q14-freeze.xlsx");
                if (File.Exists(path)) File.Delete(path);
                wb.SaveCopyAs(path);
                m3 += "; in the saved file: " + PanesInFile(path);
                md.Row("Activate the sheet with ScreenUpdating and EnableEvents off, freeze, re-activate the user's sheet, restore selection and scroll", m3);
            }
            finally { CloseNoSave(wb); }

            // (c) Formulas on another sheet under each rewrite method.
            md.H("### (c) Another sheet's formulas pointing at the Points sheet, under each rewrite method");
            md.P("Each method rewrites the Points sheet with new data (same 20 rows, other values). UserSheet holds the formulas below; " +
                 "the name `PointsZ` refers to `'StationX Points'!$M$12:$M$31`.");
            var formulas = new[]
            {
                "='StationX Points'!M12", "=SUM('StationX Points'!M:M)", "=SUM(StationX_Points[Z])", "=INDEX(StationX_Points[Z],3)",
                "=ROWS(StationX_Points)", "=VLOOKUP(\"P0003\",StationX_Points[[Name]:[Z]],7,FALSE)", "='StationX Points'!B3",
                "=SUM(PointsZ)", "=COUNTA('StationX Points'!G:G)"
            };
            foreach (var method in new[] { "delete and re-add the sheet", "ClearSheet, then write and create the table again", "in place: keep the table, overwrite its body" })
            {
                wb = app.Workbooks.Add();
                try
                {
                    var user = (Excel.Worksheet)wb.Worksheets[1];
                    user.Name = "UserSheet";
                    var pts = U.AddSheet(wb, PointsSheet);
                    var lo = WritePoints(pts, 20, 1, true);
                    wb.Names.Add("PointsZ", "='StationX Points'!$M$12:$M$31");
                    for (int i = 0; i < formulas.Length; i++) user.Range["B" + (i + 1)].Formula = formulas[i];
                    var beforeVals = new string[formulas.Length];
                    for (int i = 0; i < formulas.Length; i++) beforeVals[i] = U.Describe(user.Range["B" + (i + 1)].Value2);

                    string note = "";
                    switch (method)
                    {
                        case "delete and re-add the sheet":
                            pts.Delete();
                            pts = U.AddSheet(wb, PointsSheet);
                            WritePoints(pts, 20, 2, true);
                            break;
                        case "ClearSheet, then write and create the table again":
                            RendererClearSheet(pts);
                            WritePoints(pts, 20, 2, true);
                            break;
                        default:
                            WritePoints(pts, 20, 2, false);
                            note = "table kept: " + U.Addr(lo.Range);
                            break;
                    }
                    md.H("Method: " + method + (note.Length > 0 ? " (" + note + ")" : ""));
                    md.Head("Formula as written", "Value before", "Formula after", "Value after");
                    for (int i = 0; i < formulas.Length; i++)
                    {
                        var c = user.Range["B" + (i + 1)];
                        md.Row(formulas[i], beforeVals[i], c.Formula, U.Describe(c.Value2));
                    }
                    md.P("Name `PointsZ` after: `" + U.Try(() => wb.Names.Item("PointsZ").RefersTo) + "`");
                }
                finally { CloseNoSave(wb); }
            }
        }

        /// <summary>Reads each sheet's pane element from a saved .xlsx without opening it in Excel.</summary>
        private static string PanesInFile(string path)
        {
            try
            {
                using (var zip = ZipFile.OpenRead(path))
                {
                    XNamespace m = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
                    XNamespace r = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
                    XNamespace pr = "http://schemas.openxmlformats.org/package/2006/relationships";
                    var wbx = XDocument.Load(zip.GetEntry("xl/workbook.xml").Open());
                    var rels = XDocument.Load(zip.GetEntry("xl/_rels/workbook.xml.rels").Open());
                    var parts = new List<string>();
                    foreach (var sh in wbx.Descendants(m + "sheet"))
                    {
                        string id = (string)sh.Attribute(r + "id");
                        string target = (string)rels.Descendants(pr + "Relationship").First(x => (string)x.Attribute("Id") == id).Attribute("Target");
                        var sx = XDocument.Load(zip.GetEntry("xl/" + target.TrimStart('/').Replace("xl/", "")).Open());
                        var pane = sx.Descendants(m + "pane").FirstOrDefault();
                        var view = sx.Descendants(m + "sheetView").FirstOrDefault();
                        parts.Add((string)sh.Attribute("name") + ": " + (pane == null ? "no pane" : "pane ySplit=" + (string)pane.Attribute("ySplit") + " state=" + (string)pane.Attribute("state")) +
                                  (view != null && (string)view.Attribute("tabSelected") == "1" ? " (selected tab)" : ""));
                    }
                    return string.Join("; ", parts);
                }
            }
            catch (Exception ex) { return "could not read: " + U.Err(ex); }
        }

        // ================================================================ question 11 (the rewrite's cost)

        private static readonly int[][] ReportBlocks = // rows, columns per block: summary, levels, heights, placements, road axis, profile, findings
        {
            new[] { 12, 4 }, new[] { 40, 10 }, new[] { 40, 9 }, new[] { 40, 10 }, new[] { 25, 12 }, new[] { 20, 8 }, new[] { 60, 5 }
        };

        private sealed class Phase { public List<double> Values = new List<double>(), Formats = new List<double>(), Page = new List<double>(), Total = new List<double>(); }

        private static void Q11(Excel.Application app, Md md, int repeats, int[] sizes, string[] activeSheets)
        {
            md.H("## Question 11, the rewrite's cost: Report and Points rewritten in place (values, formats, page setup)");
            md.P("Each run rewrites both result sheets the way design 4.6 rule 3 says: the sheets and tables are kept, each table is resized " +
                 "if needed and its body overwritten in blocks of 5,000 rows, formats are applied per column, then page setup on both sheets " +
                 "(landscape, one page wide, print title row, header, footer with a literal stamp, and a manual page break before each Report block). " +
                 "Variants: with or without the renderer's fast-write scope (ScreenUpdating, EnableEvents, DisplayAlerts off), and with or without " +
                 "`PrintCommunication = False` around the page setup. " + repeats + " runs per variant, interleaved; median, then min-max, in ms.");
            md.P("Report blocks (rows x columns): " + string.Join(", ", ReportBlocks.Select(b => b[0] + "x" + b[1])) + "; Points: 16 columns.");
            md.P("Default printer driver: " + DefaultPrinterDriver());
            foreach (int nPoints in sizes)
            foreach (string activeName in activeSheets)
            {
                var wb = app.Workbooks.Add();
                try
                {
                    var rep = (Excel.Worksheet)wb.Worksheets[1];
                    rep.Name = "StationX Report";
                    var pts = U.AddSheet(wb, PointsSheet);
                    var user = U.AddSheet(wb, "UserSheet");
                    var blockTitleRows = BuildReport(rep);
                    // The design never activates a result sheet, so the user's own sheet is in front; the Points case is the worst one.
                    ((Excel._Worksheet)(activeName == "UserSheet" ? user : pts)).Activate();
                    WritePoints(pts, nPoints, 1, true);
                    var variants = new[] { "plain", "fast-write", "print-communication off", "both" };
                    var res = variants.ToDictionary(v => v, v => new Phase());
                    int seed = 2;
                    for (int rep_i = 0; rep_i < repeats; rep_i++)
                        foreach (var v in variants)
                        {
                            var t = Rewrite(app, wb, rep, pts, blockTitleRows, nPoints, seed++, v == "fast-write" || v == "both", v == "print-communication off" || v == "both");
                            res[v].Values.Add(t[0]); res[v].Formats.Add(t[1]); res[v].Page.Add(t[2]); res[v].Total.Add(t[3]);
                        }
                    md.H("### " + nPoints.ToString("N0", CultureInfo.InvariantCulture) + " Points rows, sheet in front: " + activeName + ", Excel " + (app.Visible ? "visible" : "hidden"));
                    md.Head("Variant", "Values", "Formats", "Page setup", "Total");
                    foreach (var v in variants)
                        md.Row(v, Stat(res[v].Values), Stat(res[v].Formats), Stat(res[v].Page), Stat(res[v].Total));
                }
                finally { CloseNoSave(wb); }
            }
        }

        private static string Stat(List<double> xs) => xs.Count == 0 ? "" :
            string.Format(CultureInfo.InvariantCulture, "{0:0} ({1:0}-{2:0})", U.Median(xs), xs.Min(), xs.Max());

        private static string DefaultPrinterDriver()
        {
            try
            {
                using (var s = new System.Management.ManagementObjectSearcher("SELECT DriverName, Default FROM Win32_Printer WHERE Default = TRUE"))
                    foreach (System.Management.ManagementObject o in s.Get()) return Convert.ToString(o["DriverName"], CultureInfo.InvariantCulture);
            }
            catch (Exception ex) { return "unknown (" + ex.GetType().Name + ")"; }
            return "none";
        }

        /// <summary>Lays out the Report's seven blocks: a title row, then a table, then two empty rows. Returns each block's title row.</summary>
        private static int[] BuildReport(Excel.Worksheet rep)
        {
            rep.Range["A1:B9"].Value2 = Stamp("first write");
            int row = 11;
            var titles = new int[ReportBlocks.Length];
            for (int b = 0; b < ReportBlocks.Length; b++)
            {
                int rows = ReportBlocks[b][0], cols = ReportBlocks[b][1];
                titles[b] = row;
                rep.Range["A" + row].Value2 = "Block " + (b + 1);
                var hdr = U.Grid(1, cols, (i, c) => "Col" + (c + 1));
                U.Cells(rep, row + 1, 1, row + 1, cols).Value2 = hdr;
                U.Cells(rep, row + 2, 1, row + 1 + rows, cols).Value2 = U.Grid(rows, cols, (i, c) => c == 0 ? (object)("R" + i) : i * 1.5 + c);
                U.Table(rep, U.Cells(rep, row + 1, 1, row + 1 + rows, cols), "StationX_Report" + (b + 1));
                row += rows + 2 + 2;
            }
            return titles;
        }

        /// <summary>One in-place rewrite. Returns values, formats, page setup and total, in ms.</summary>
        private static double[] Rewrite(Excel.Application app, Excel.Workbook wb, Excel.Worksheet rep, Excel.Worksheet pts, int[] titles, int nPoints, int seed, bool fast, bool printCommOff)
        {
            var total = Stopwatch.StartNew();
            double tv, tf, tp;
            using (fast ? new FastWrite(app) : null)
            {
                var sw = Stopwatch.StartNew();
                // values: Points
                var lo = pts.ListObjects[PointsTable];
                pts.Range["A1:B9"].Value2 = Stamp("rewrite " + seed);
                int have = lo.ListRows.Count;
                if (have != nPoints) lo.Resize(U.Cells(pts, PointsHeaderRow, 1, PointsHeaderRow + nPoints, 16));
                var data = PointsData(nPoints, seed);
                for (int start = 0; start < nPoints; start += 5000)
                {
                    int len = Math.Min(5000, nPoints - start);
                    var block = new object[len, 16];
                    for (int i = 0; i < len; i++) for (int c = 0; c < 16; c++) block[i, c] = data[start + i, c];
                    U.Cells(pts, PointsHeaderRow + 1 + start, 1, PointsHeaderRow + start + len, 16).Value2 = block;
                }
                // values: Report
                rep.Range["A1:B9"].Value2 = Stamp("rewrite " + seed);
                for (int b = 0; b < ReportBlocks.Length; b++)
                {
                    int rows = ReportBlocks[b][0], cols = ReportBlocks[b][1];
                    U.Cells(rep, titles[b] + 2, 1, titles[b] + 1 + rows, cols).Value2 = U.Grid(rows, cols, (i, c) => c == 0 ? (object)("R" + i) : i * 1.5 + c + seed);
                }
                tv = sw.Elapsed.TotalMilliseconds; sw.Restart();

                // formats
                string[] pf = { "@", "0.000", "@", "0", "@", "0", "@", "@", "0.000", "0.000", "0.000", "0.000", "0.000", "0.000", "0.000", "@" };
                for (int c = 1; c <= 16; c++)
                {
                    var col = lo.ListColumns[c].DataBodyRange;
                    col.NumberFormat = pf[c - 1];
                    ((Excel.Range)pts.Columns[c]).ColumnWidth = c >= 9 ? 14 : 10;
                }
                lo.ListColumns[8].DataBodyRange.HorizontalAlignment = Excel.XlHAlign.xlHAlignCenter;
                lo.HeaderRowRange.Font.Bold = true;
                for (int b = 0; b < ReportBlocks.Length; b++)
                {
                    var t = rep.ListObjects["StationX_Report" + (b + 1)];
                    for (int c = 2; c <= ReportBlocks[b][1]; c++) t.ListColumns[c].DataBodyRange.NumberFormat = "0.000";
                    var title = rep.Range["A" + titles[b]];
                    title.Font.Bold = true;
                    title.Font.Size = 12;
                }
                for (int c = 1; c <= 12; c++) ((Excel.Range)rep.Columns[c]).ColumnWidth = 12;
                tf = sw.Elapsed.TotalMilliseconds; sw.Restart();

                // page setup
                if (printCommOff) app.PrintCommunication = false;
                try
                {
                    PageSetupFor(pts, "$" + PointsHeaderRow + ":$" + PointsHeaderRow, "Calculated rewrite " + seed + "  input aaaaaaaa");
                    PageSetupFor(rep, null, "Calculated rewrite " + seed + "  input aaaaaaaa");
                }
                finally { if (printCommOff) app.PrintCommunication = true; }
                rep.ResetAllPageBreaks();
                for (int b = 1; b < titles.Length; b++) rep.HPageBreaks.Add(rep.Range["A" + titles[b]]);
                tp = sw.Elapsed.TotalMilliseconds;
            }
            return new[] { tv, tf, tp, total.Elapsed.TotalMilliseconds };
        }

        // ================================================================ SP-X2

        private sealed class X2Book
        {
            public Excel.Workbook Wb;
            public Excel.Worksheet Rep, User;
            public Excel.ListObject A, B, C;
        }

        private static readonly string[] X2Formulas =
        {
            "='StationX Report'!B14", "='StationX Report'!B12", "=SUM(tblA[Val])", "=ROWS(tblA)", "=SUM(tblA[UserX2])", "=INDEX(tblA[Val],ROWS(tblA))",
            "='StationX Report'!B19", "=SUM(tblB[Val])", "=INDEX(tblB[Val],1)", "=SUM(BlockBVals)", "='StationX Report'!B28", "=SUM(tblC[Val])"
        };

        private static readonly string[] X2Labels =
        {
            "A1 reference to block A's last row (B14)", "A1 reference to block A's middle row (B12)", "SUM over tblA[Val]", "ROWS(tblA)",
            "SUM over the user's own column tblA[UserX2]", "INDEX of tblA's last row", "A1 reference to block B's first row (B19)", "SUM over tblB[Val]",
            "INDEX(tblB[Val],1)", "a defined name over block B's values (BlockBVals)", "A1 reference to block C's first row (B28)", "SUM over tblC[Val]"
        };

        /// <summary>Report with three stacked blocks; tblA carries a user's calculated column; UserSheet holds formulas into all three.</summary>
        private static X2Book BuildX2(Excel.Application app)
        {
            var x = new X2Book { Wb = app.Workbooks.Add() };
            x.Rep = (Excel.Worksheet)x.Wb.Worksheets[1];
            x.Rep.Name = "StationX Report";
            x.User = U.AddSheet(x.Wb, "UserSheet");
            x.Rep.Range["A1"].Value2 = "StationX results";
            x.Rep.Range["A3"].Value2 = "Block A";
            x.Rep.Range["A4:C4"].Value2 = new object[,] { { "Key", "Val", "Txt" } };
            x.Rep.Range["A5:C14"].Value2 = U.Grid(10, 3, (i, c) => c == 0 ? (object)("A" + (i + 1)) : c == 1 ? (object)(i + 1.0) : "a" + (i + 1));
            x.A = U.Table(x.Rep, x.Rep.Range["A4:C14"], "tblA");
            var uc = x.A.ListColumns.Add(Type.Missing);
            uc.Name = "UserX2";
            uc.DataBodyRange.Formula = "=[@Val]*2";
            x.Rep.Range["A17"].Value2 = "Block B";
            x.Rep.Range["A18:C18"].Value2 = new object[,] { { "Key", "Val", "Txt" } };
            x.Rep.Range["A19:C23"].Value2 = U.Grid(5, 3, (i, c) => c == 0 ? (object)("B" + (i + 1)) : c == 1 ? (object)(100.0 + i) : "b" + (i + 1));
            x.B = U.Table(x.Rep, x.Rep.Range["A18:C23"], "tblB");
            x.Rep.Range["A26"].Value2 = "Block C";
            x.Rep.Range["A27:C27"].Value2 = new object[,] { { "Key", "Val", "Txt" } };
            x.Rep.Range["A28:C32"].Value2 = U.Grid(5, 3, (i, c) => c == 0 ? (object)("C" + (i + 1)) : c == 1 ? (object)(1000.0 + i) : "c" + (i + 1));
            x.C = U.Table(x.Rep, x.Rep.Range["A27:C32"], "tblC");
            x.Rep.HPageBreaks.Add(x.Rep.Range["A17"]);
            x.Rep.HPageBreaks.Add(x.Rep.Range["A26"]);
            x.Rep.PageSetup.PrintArea = "$A$1:$D$32";
            x.Wb.Names.Add("BlockBVals", "='StationX Report'!$B$19:$B$23");
            for (int i = 0; i < X2Formulas.Length; i++) { x.User.Range["A" + (i + 1)].Value2 = X2Labels[i]; x.User.Range["B" + (i + 1)].Formula = X2Formulas[i]; }
            return x;
        }

        private static void X2State(Md md, X2Book x, string title)
        {
            md.H(title);
            md.P("Tables: tblA " + U.Addr(x.A.Range) + ", tblB " + U.Addr(x.B.Range) + ", tblC " + U.Addr(x.C.Range) +
                 ". Manual page breaks at rows: " + U.Try(() => string.Join(", ", Enumerable.Range(1, x.Rep.HPageBreaks.Count).Select(i => x.Rep.HPageBreaks[i].Location.Row))) +
                 ". Print area: " + U.Try(() => x.Rep.PageSetup.PrintArea) + ". BlockBVals: " + U.Try(() => x.Wb.Names.Item("BlockBVals").RefersTo) + ".");
            var ucol = x.A.ListColumns["UserX2"].DataBodyRange;
            int filled = 0, total = ucol.Rows.Count;
            foreach (Excel.Range c in ucol.Cells) if (c.HasFormula is bool hf && hf) filled++;
            md.P("tblA's user column UserX2: " + filled + " of " + total + " rows hold its formula; cells right below tblA: " + U.Describe(x.Rep.Range["A" + (x.A.Range.Row + x.A.Range.Rows.Count) + ":D" + (x.A.Range.Row + x.A.Range.Rows.Count)].Value2, 4));
            md.Head("UserSheet formula", "Formula now", "Value now");
            for (int i = 0; i < X2Formulas.Length; i++)
            {
                var c = x.User.Range["B" + (i + 1)];
                md.Row(X2Labels[i], c.Formula, U.Describe(c.Value2));
            }
        }

        private static void X2(Excel.Application app, Md md)
        {
            md.H("## SP-X2: a formula into a result table after a resize and overwrite; whole sheet rows between stacked tables");
            md.P("The Report holds three stacked blocks (title row, table, two empty rows): tblA (10 rows, with a user's own calculated column " +
                 "UserX2 = [@Val]*2), tblB (5 rows), tblC (5 rows); manual page breaks before blocks B and C; a print area; a defined name over " +
                 "block B. UserSheet holds formulas into all three. StationX writes only its own columns (Key, Val, Txt).");

            // Grow, then shrink by deleting the freed whole rows.
            var x = BuildX2(app);
            try
            {
                X2State(md, x, "### Start");
                // Grow tblA from 10 to 15 rows: insert 5 whole sheet rows right below it, resize, overwrite.
                int bottom = x.A.Range.Row + x.A.Range.Rows.Count - 1;   // 14
                ((Excel.Range)x.Rep.Rows[(bottom + 1) + ":" + (bottom + 5)]).EntireRow.Insert(Excel.XlInsertShiftDirection.xlShiftDown, Type.Missing);
                string afterInsert = U.Addr(x.A.Range);
                x.A.Resize(x.Rep.Range["A4:D19"]);
                x.Rep.Range["A5:C19"].Value2 = U.Grid(15, 3, (i, c) => c == 0 ? (object)("A" + (i + 1)) : c == 1 ? (object)((i + 1) * 2.0) : "g" + (i + 1));
                md.P("");
                md.P("_Grow: 5 whole sheet rows inserted at rows 15-19 (tblA right after the insert: " + afterInsert + "), tblA resized to A4:D19, " +
                     "body A5:C19 overwritten with Val = 2, 4, ..., 30._");
                X2State(md, x, "### After growing tblA to 15 rows");

                // Shrink tblA from 15 to 6 rows: resize, then delete the 9 freed whole rows.
                x.A.Resize(x.Rep.Range["A4:D10"]);
                string leftBelow = U.Describe(x.Rep.Range["A11:D11"].Value2, 4);
                ((Excel.Range)x.Rep.Rows["11:19"]).EntireRow.Delete(Excel.XlDeleteShiftDirection.xlShiftUp);
                x.Rep.Range["A5:C10"].Value2 = U.Grid(6, 3, (i, c) => c == 0 ? (object)("A" + (i + 1)) : c == 1 ? (object)((i + 1) * 3.0) : "s" + (i + 1));
                md.P("");
                md.P("_Shrink: tblA resized to A4:D10 (row 11 then still held " + leftBelow + "), whole rows 11-19 deleted, body A5:C10 overwritten with Val = 3, 6, ..., 18._");
                X2State(md, x, "### After shrinking tblA to 6 rows by deleting the freed whole rows");
            }
            finally { CloseNoSave(x.Wb); }

            // Shrink by clearing instead of deleting.
            x = BuildX2(app);
            try
            {
                x.A.Resize(x.Rep.Range["A4:D10"]);
                x.Rep.Range["A11:D14"].Clear();
                x.Rep.Range["A5:C10"].Value2 = U.Grid(6, 3, (i, c) => c == 0 ? (object)("A" + (i + 1)) : c == 1 ? (object)((i + 1) * 3.0) : "s" + (i + 1));
                md.P("");
                md.P("_Other workbook, same start: tblA resized to A4:D10, the freed cells A11:D14 cleared (no rows deleted), body overwritten._");
                X2State(md, x, "### After shrinking tblA to 6 rows by clearing the freed rows");
            }
            finally { CloseNoSave(x.Wb); }

            // Grow without making room first.
            x = BuildX2(app);
            try
            {
                md.H("### Growing tblA without inserting rows first");
                md.Head("Resize to", "Result");
                md.Row("A4:D16 (into the two empty rows)", U.Try(() => { x.A.Resize(x.Rep.Range["A4:D16"]); return "ok, tblA " + U.Addr(x.A.Range) + "; the gap above Block B's title is gone"; }));
                md.Row("A4:D19 (over Block B's title and header)", U.Try(() => { x.A.Resize(x.Rep.Range["A4:D19"]); return "ok, tblA " + U.Addr(x.A.Range); }));
            }
            finally { CloseNoSave(x.Wb); }
        }
    }
}
