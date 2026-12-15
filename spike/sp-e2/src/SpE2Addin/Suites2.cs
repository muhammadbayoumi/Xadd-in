using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Excel = Microsoft.Office.Interop.Excel;

namespace SpE2
{
    internal static partial class Suites
    {
        // ================================================================ question 9: separators

        private static void Q9(Suite s)
        {
            var h = s.H; var app = h.App;
            s.StepTable = false;
            s.Intro = "Question 9. Windows here is en-GB (decimal \".\"); a comma-decimal Windows locale is not set (that is a system setting). " +
                      "Excel's own separators are changed instead: `UseSystemSeparators = false`, `DecimalSeparator = \",\"`, " +
                      "`ThousandsSeparator = \".\"`, restored in `finally`. Each double is written with `Value2` and read back, compared bit for bit.";
            s.Add("run", () =>
            {
                var wb = NewBook(s); var ws = First(wb, "Q9");
                bool use0 = app.UseSystemSeparators; string dec0 = app.DecimalSeparator, th0 = app.ThousandsSeparator;
                var md = s.Md;
                md.P("Before: UseSystemSeparators " + use0 + ", DecimalSeparator \"" + dec0 + "\", ThousandsSeparator \"" + th0 + "\".");
                try
                {
                    foreach (bool custom in new[] { false, true })
                    {
                        if (custom) { app.UseSystemSeparators = false; app.DecimalSeparator = ","; app.ThousandsSeparator = "."; }
                        md.H("### " + (custom ? "Excel separators: decimal \",\", thousands \".\" (UseSystemSeparators false)" : "Default separators"));
                        md.P("Excel reports: UseSystemSeparators " + app.UseSystemSeparators + ", DecimalSeparator \"" + app.DecimalSeparator + "\", ThousandsSeparator \"" + app.ThousandsSeparator + "\".");
                        md.P("");
                        md.Head("Written (double)", "Bits written", "Read back", "Bits read", "Identical", ".Text with format 0.000000");
                        var vals = new[] { 0.1, 12.5, 1e-9, 123456789.123456, -0.0, double.MaxValue, 1.0 / 3.0, 3000000.123456789 };
                        int row = 1;
                        foreach (var d in vals)
                        {
                            var c = ws.Range["A" + row];
                            c.NumberFormat = "0.000000";
                            c.Value2 = d;
                            object back = c.Value2;
                            bool same = back is double b && BitConverter.DoubleToInt64Bits(b) == BitConverter.DoubleToInt64Bits(d);
                            md.Row(U.G17(d), U.Hex(d), U.Scalar(back), back is double bb ? U.Hex(bb) : "", same ? "yes" : "NO", U.Try(() => c.Text));
                            row++;
                        }
                        var block = new object[vals.Length, 1];
                        for (int i = 0; i < vals.Length; i++) block[i, 0] = vals[i];
                        ws.Range["C1:C" + vals.Length].Value2 = block;
                        var rb = (object[,])ws.Range["C1:C" + vals.Length].Value2;
                        int same2 = 0;
                        for (int i = 0; i < vals.Length; i++) if (rb[i + 1, 1] is double x && BitConverter.DoubleToInt64Bits(x) == BitConverter.DoubleToInt64Bits(vals[i])) same2++;
                        md.P("");
                        md.P("Block write and read of the same " + vals.Length + " values: " + same2 + " identical bit for bit.");
                        md.P("");
                        md.Head("String written with Value2", "Value2 read back", "Formula", ".Text");
                        int r2 = 20;
                        foreach (var str in new[] { "12.5", "12,5", "1.234,5", "1,234.5", "1.234", "1,234", "0,1" })
                        {
                            var c = ws.Range["E" + r2];
                            c.NumberFormat = "General";
                            c.Value2 = str;
                            md.Row("\"" + str + "\"", U.Scalar(c.Value2), U.Try(() => c.Formula), U.Try(() => c.Text));
                            r2++;
                        }
                        ws.Range["A1:E40"].Clear();
                    }
                }
                finally
                {
                    app.DecimalSeparator = dec0; app.ThousandsSeparator = th0; app.UseSystemSeparators = use0;
                }
                md.P("");
                md.P("Restored: UseSystemSeparators " + app.UseSystemSeparators + ", DecimalSeparator \"" + app.DecimalSeparator + "\", ThousandsSeparator \"" + app.ThousandsSeparator + "\".");
                return "done";
            });
        }

        // ================================================================ question 10: hashing cost

        private static byte[] Canonical(object[,] v, out int cells)
        {
            var ms = new MemoryStream(1 << 20);
            var bw = new BinaryWriter(ms, Encoding.UTF8);
            int r0 = v.GetLowerBound(0), r1 = v.GetUpperBound(0), c0 = v.GetLowerBound(1), c1 = v.GetUpperBound(1);
            cells = 0;
            bw.Write(r1 - r0 + 1); bw.Write(c1 - c0 + 1);
            for (int r = r0; r <= r1; r++)
                for (int c = c0; c <= c1; c++)
                {
                    cells++;
                    switch (v[r, c])
                    {
                        case null: bw.Write((byte)'N'); break;
                        case double d: bw.Write((byte)'D'); bw.Write(d == 0 ? 0L : BitConverter.DoubleToInt64Bits(d)); break;
                        case string str: var b = Encoding.UTF8.GetBytes(str); bw.Write((byte)'S'); bw.Write(b.Length); bw.Write(b); break;
                        case bool bo: bw.Write((byte)'B'); bw.Write(bo); break;
                        case int i: bw.Write((byte)'E'); bw.Write(i); break;
                        default: bw.Write((byte)'?'); break;
                    }
                }
            bw.Flush();
            return ms.ToArray();
        }

        private static ulong Fnv1a(byte[] data)
        {
            ulong hsh = 14695981039346656037UL;
            for (int i = 0; i < data.Length; i++) { hsh ^= data[i]; hsh *= 1099511628211UL; }
            return hsh;
        }

        private static void Q10(Suite s)
        {
            var h = s.H; var app = h.App;
            s.StepTable = false;
            s.Intro = "Question 10: the cost of hashing a 2,000 x 10 table (Key text, 6 numbers, 2 choice texts, 1 note text). One `Value2` read of " +
                      "`DataBodyRange` (header read separately), a canonical serialization (row and column count, then per cell a type tag and its " +
                      "value: double bits with -0 folded to 0, UTF-8 text with its length, Boolean, error code), then SHA-256 and a 64-bit FNV-1a " +
                      "of the same bytes. 20 runs (after one warm-up), in-process on the main thread.";
            s.Add("run", () =>
            {
                var wb = NewBook(s); var ws = First(wb, "Q10");
                var rnd = new Random(130);
                ws.Range["A1:J1"].Value2 = new object[,] { { "Key", "X", "Y", "Z", "Station", "Offset", "Level", "Kind", "Class", "Note" } };
                ws.Range["A2:J2001"].Value2 = U.Grid(2000, 10, (r, c) =>
                    c == 0 ? (object)("P-" + (r + 1).ToString("0000", Inv)) : c <= 6 ? (object)(rnd.NextDouble() * 1e6) : c == 7 ? new[] { "A", "B", "C" }[r % 3] : c == 8 ? "cls" + (r % 7) : "note " + rnd.Next(100000));
                var lo = U.Table(ws, ws.Range["A1:J2001"], "tblH");
                var tRead = new List<double>(); var tSer = new List<double>(); var tSha = new List<double>(); var tFnv = new List<double>(); var tAll = new List<double>();
                string sha = "", fnv = ""; int bytes = 0, cells = 0;
                using (var sha256 = SHA256.Create())
                    for (int run = 0; run <= 20; run++)
                    {
                        var all = Stopwatch.StartNew();
                        var sw = Stopwatch.StartNew();
                        var hdr = lo.HeaderRowRange.Value2;
                        var body = (object[,])lo.DataBodyRange.Value2;
                        double read = sw.Elapsed.TotalMilliseconds; sw.Restart();
                        var data = Canonical(body, out cells);
                        double ser = sw.Elapsed.TotalMilliseconds; sw.Restart();
                        var hash = sha256.ComputeHash(data);
                        double hs = sw.Elapsed.TotalMilliseconds; sw.Restart();
                        ulong f = Fnv1a(data);
                        double hf = sw.Elapsed.TotalMilliseconds;
                        double total = all.Elapsed.TotalMilliseconds;
                        if (run == 0) continue;
                        tRead.Add(read); tSer.Add(ser); tSha.Add(hs); tFnv.Add(hf); tAll.Add(total);
                        sha = BitConverter.ToString(hash, 0, 8).Replace("-", ""); fnv = f.ToString("X16", Inv); bytes = data.Length;
                    }
                var md = s.Md;
                md.P("Cells " + cells + ", canonical bytes " + bytes + ", SHA-256 starts " + sha + ", FNV-1a " + fnv + " (same every run).");
                md.P("");
                md.Head("Part", "Median ms", "Min ms", "Max ms");
                void Row(string n, List<double> x) { var c = new List<double>(x); c.Sort(); md.Row(n, U.Median(x).ToString("0.00", Inv), c[0].ToString("0.00", Inv), c[c.Count - 1].ToString("0.00", Inv)); }
                Row("Value2 read (header + body)", tRead); Row("canonical serialization", tSer); Row("SHA-256", tSha); Row("FNV-1a 64", tFnv); Row("all (read + serialize + SHA-256 + FNV)", tAll);
                return "done";
            });
        }

        // ================================================================ question 11: the handler's cost

        private static void Q11(Suite s, bool quick)
        {
            var h = s.H; var app = h.App;
            s.StepTable = false;
            s.Intro = "Question 11, the rest: the cost of a SheetChange handler per single-cell `Value2` write, with 0, 1, 8 and 20 keyed tables " +
                      "(200 rows x 10 columns, one per sheet, D-X1) in the workbook. Handlers: **none** (not subscribed), **count** (returns at " +
                      "once when the workbook holds no keyed table), **intersect-all** (`Application.Intersect(Target, lo.Range)` against every " +
                      "cached ListObject, as SP-E1 used), **same-sheet** (look up the tables of `Sh` by sheet name in a dictionary, then Intersect " +
                      "only those), **locate-by-name** (walk Worksheets and ListObjects by name on every event, then Intersect on the same sheet). " +
                      "\"Handler\" is the time inside the handler body; \"write\" is the whole `Value2` assignment as the caller sees it (handler " +
                      "included). Median of " + (quick ? 20 : 100) + " writes after 3 warm-ups, microseconds. The spike's own event log is off here.";
            s.Add("run", () =>
            {
                int writes = quick ? 20 : 100;
                var md = s.Md;
                md.Head("Keyed tables", "Handler", "Write into", "Handler median µs", "Write median µs", "Write max µs", "Exceptions in the handler");
                Excel.Workbook keep8 = null; List<Excel.ListObject> keep8Tables = null;
                foreach (int n in new[] { 0, 1, 8, 20 })
                {
                    var wb = NewBook(s);
                    var tables = new List<Excel.ListObject>();
                    var bySheet = new Dictionary<string, List<Excel.ListObject>>();
                    Excel.Worksheet first = First(wb, "T1");
                    for (int i = 1; i <= Math.Max(1, n); i++)
                    {
                        var ws = i == 1 ? first : U.AddSheet(wb, "T" + i);
                        ws.Range["A1:J1"].Value2 = new object[,] { { "Key", "C2", "C3", "C4", "C5", "C6", "C7", "C8", "C9", "C10" } };
                        ws.Range["A2:J201"].Value2 = U.Grid(200, 10, (r, c) => c == 0 ? (object)("K" + r) : (object)(r * 10.0 + c));
                        if (n == 0) continue;
                        var lo = U.Table(ws, ws.Range["A1:J201"], "tblT" + i);
                        tables.Add(lo);
                        bySheet[ws.Name] = new List<Excel.ListObject> { lo };
                    }
                    var names = new List<string>(); foreach (var t in tables) names.Add(t.Name);
                    int exceptions = 0;
                    var handlers = new List<KeyValuePair<string, Action<object, Excel.Range>>>
                    {
                        new KeyValuePair<string, Action<object, Excel.Range>>("none", null),
                        new KeyValuePair<string, Action<object, Excel.Range>>("count", (sh, t) => { if (tables.Count == 0) return; }),
                        new KeyValuePair<string, Action<object, Excel.Range>>("intersect-all", (sh, t) =>
                        {
                            foreach (var lo in tables)
                            {
                                try { var hit = app.Intersect(t, lo.Range); if (hit != null) { } }
                                catch { exceptions++; }
                            }
                        }),
                        new KeyValuePair<string, Action<object, Excel.Range>>("same-sheet", (sh, t) =>
                        {
                            if (tables.Count == 0) return;
                            if (!bySheet.TryGetValue(((Excel.Worksheet)sh).Name, out var list)) return;
                            foreach (var lo in list) { var hit = app.Intersect(t, lo.Range); if (hit != null) { } }
                        }),
                        new KeyValuePair<string, Action<object, Excel.Range>>("locate-by-name", (sh, t) =>
                        {
                            if (names.Count == 0) return;
                            var shName = ((Excel.Worksheet)sh).Name;
                            foreach (Excel.Worksheet w in wb.Worksheets)
                                foreach (Excel.ListObject lo in w.ListObjects)
                                    if (names.Contains(lo.Name) && w.Name == shName) { var hit = app.Intersect(t, lo.Range); if (hit != null) { } }
                        }),
                    };
                    var inside = first.Range["B5"]; var outside = first.Range["N5"];
                    h.Log.Enabled = false;
                    try
                    {
                        foreach (var hd in handlers)
                        {
                            foreach (var target in new[] { "inside", "outside" })
                            {
                                var cell = target == "inside" ? inside : outside;
                                var hTimes = new List<double>(); var wTimes = new List<double>();
                                exceptions = 0;
                                var hsw = new Stopwatch();
                                h.Log.SheetChangeHook = hd.Value == null ? (Action<object, Excel.Range>)null : (sh, t) => { hsw.Restart(); hd.Value(sh, t); hsw.Stop(); hTimes.Add(hsw.Elapsed.TotalMilliseconds * 1000); };
                                for (int k = 0; k < writes + 3; k++)
                                {
                                    var sw = Stopwatch.StartNew();
                                    cell.Value2 = (double)k;
                                    double us = sw.Elapsed.TotalMilliseconds * 1000;
                                    if (k >= 3) wTimes.Add(us);
                                }
                                if (hTimes.Count > 3) hTimes.RemoveRange(0, 3);
                                var wsorted = new List<double>(wTimes); wsorted.Sort();
                                md.Row(n, hd.Key, target + (target == "inside" ? " (T1!B5, in tblT1)" : " (T1!N5)"), hd.Value == null ? "-" : U.Median(hTimes).ToString("0", Inv),
                                    U.Median(wTimes).ToString("0", Inv), wsorted[wsorted.Count - 1].ToString("0", Inv), exceptions / Math.Max(1, writes + 3) + " per event");
                            }
                        }
                    }
                    finally { h.Log.SheetChangeHook = null; h.Log.Enabled = true; }
                    if (n == 8) { keep8 = wb; keep8Tables = tables; }
                }
                // the full re-read after a change, 8 tables of 200 rows
                md.P("");
                md.H("### Full re-read of 8 tables x 200 rows x 10 columns (header + body Value2 each), median of 20 after one warm-up");
                md.Head("Variant", "Median ms", "Min ms", "Max ms");
                foreach (var variant in new[] { "cached ListObjects", "located by name each time" })
                {
                    var times = new List<double>();
                    for (int k = 0; k <= 20; k++)
                    {
                        var sw = Stopwatch.StartNew();
                        int cellsRead = 0;
                        if (variant.StartsWith("cached"))
                            foreach (var lo in keep8Tables) { var hd = lo.HeaderRowRange.Value2; var b = (object[,])lo.DataBodyRange.Value2; cellsRead += b.Length; }
                        else
                            foreach (Excel.Worksheet w in keep8.Worksheets)
                                foreach (Excel.ListObject lo in w.ListObjects)
                                    if (lo.Name.StartsWith("tblT", StringComparison.Ordinal)) { var hd = lo.HeaderRowRange.Value2; var b = (object[,])lo.DataBodyRange.Value2; cellsRead += b.Length; }
                        if (k > 0) times.Add(sw.Elapsed.TotalMilliseconds);
                    }
                    var c = new List<double>(times); c.Sort();
                    md.Row(variant, U.Median(times).ToString("0.00", Inv), c[0].ToString("0.00", Inv), c[c.Count - 1].ToString("0.00", Inv));
                }
                return "done";
            });
        }

        // ================================================================ question 12 + SP-X1: copies and formats

        private static string Describe(Excel.Workbook wb)
        {
            var sb = new StringBuilder();
            sb.Append("**" + U.Try(() => wb.Name) + "**: names {");
            foreach (Excel.Name n in wb.Names) sb.Append(" " + U.Try(() => n.Name) + "=" + U.Try(() => n.RefersTo) + (U.Try(() => n.Visible) == "False" ? " (hidden)" : "") + ";");
            sb.Append(" }");
            foreach (Excel.Worksheet ws in wb.Worksheets)
            {
                sb.Append("<br>sheet " + ws.Name + ": props {");
                foreach (Excel.CustomProperty cp in ws.CustomProperties) sb.Append(" " + cp.Name + "=" + Convert.ToString(cp.Value, Inv) + ";");
                sb.Append(" } tables {");
                foreach (Excel.ListObject lo in ws.ListObjects) sb.Append(" " + lo.Name + "@" + U.Addr(lo.Range) + " comment '" + U.Try(() => lo.Comment) + "';");
                sb.Append(" }");
            }
            return sb.ToString();
        }

        private static Excel.Worksheet Keyed12(Excel.Workbook wb, Excel.Worksheet ws, string sheet, string table, string tag, bool marks)
        {
            ws.Name = sheet;
            var lo = Keyed(ws, table, 3);
            if (!marks) return ws;
            lo.Comment = "spe2:" + tag;
            ws.CustomProperties.Add("spe2Id", tag);
            ws.Names.Add("spe2Anchor", "=" + sheet + "!$A$1", true);
            return ws;
        }

        private static void Q12(Suite s)
        {
            var h = s.H; var app = h.App;
            Excel.Workbook w1 = null, w2 = null;
            string work = Path.Combine(s.OutDir, "work");
            var files = new List<string>();
            s.Intro = "Question 12 and SP-X1. W1 holds two keyed sheets: S_A with tblA, S_B with tblB; each table has `ListObject.Comment` " +
                      "(spe2:A, spe2:B), each sheet a `Worksheet.CustomProperties` entry spe2Id and a sheet-scoped name spe2Anchor; the workbook has " +
                      "a name spe2Keys = tblA[Key]. W2 already holds tblA and tblB (no marks). Copies use `Worksheet.Copy` and `Sheets(Array).Copy` " +
                      "with DisplayAlerts off (so any name-conflict question takes its default answer). Each result lists the workbook's names, " +
                      "then per sheet its custom properties and tables (name@range, comment).";
            s.Add("setup W1 and W2", () =>
            {
                w1 = NewBook(s);
                Keyed12(w1, (Excel.Worksheet)w1.Worksheets[1], "S_A", "tblA", "A", true);
                Keyed12(w1, U.AddSheet(w1, "tmp"), "S_B", "tblB", "B", true);
                w1.Names.Add("spe2Keys", "=tblA[Key]", true);
                w2 = NewBook(s);
                Keyed12(w2, (Excel.Worksheet)w2.Worksheets[1], "X_A", "tblA", "", false);
                Keyed12(w2, U.AddSheet(w2, "tmp"), "X_B", "tblB", "", false);
                return Describe(w1) + "<br>" + Describe(w2);
            });
            s.Add("copy S_A inside W1 (after S_B)", () =>
            {
                ((dynamic)w1.Worksheets["S_A"]).Copy(After: w1.Worksheets["S_B"]);
                return Describe(w1);
            });
            s.Add("copy S_A into W2, which already has tblA and tblB", () =>
            {
                ((dynamic)w1.Worksheets["S_A"]).Copy(After: w2.Worksheets[w2.Worksheets.Count]);
                return Describe(w2);
            });
            s.Add("copy S_A and S_B together into a new workbook", () =>
            {
                ((dynamic)w1.Worksheets[new object[] { "S_A", "S_B" }]).Copy();
                var nw = app.ActiveWorkbook; s.Books.Add(nw);
                return Describe(nw);
            });
            s.Add("copy S_A and S_B together into W2 (already has tblA, tblB and the copy above)", () =>
            {
                ((dynamic)w1.Worksheets[new object[] { "S_A", "S_B" }]).Copy(After: w2.Worksheets[w2.Worksheets.Count]);
                return Describe(w2);
            });
            s.Add("rename tblA to tblRenamed in W1 (comment, custom property and names after)", () =>
            {
                ((Excel.Worksheet)w1.Worksheets["S_A"]).ListObjects["tblA"].Name = "tblRenamed";
                return Describe(w1);
            });
            foreach (var f in new[] { new { Ext = ".xlsx", Fmt = 51 }, new { Ext = ".xlsm", Fmt = 52 }, new { Ext = ".xlsb", Fmt = 50 }, new { Ext = ".xls", Fmt = 56 } })
            {
                var ff = f;
                s.Add("W1 SaveAs " + ff.Ext, () =>
                {
                    string p = Path.Combine(work, "q12" + ff.Ext);
                    if (File.Exists(p)) File.Delete(p);
                    w1.SaveAs(p, ff.Fmt);
                    files.Add(p);
                    return "saved " + Path.GetFileName(p) + "; open copy now: " + Describe(w1);
                });
            }
            s.Add("close W1 (and W2)", () => { foreach (var b in new[] { w1, w2 }) { b.Saved = true; b.Close(false); s.Books.Remove(b); } return "closed"; });
            foreach (var ext in new[] { ".xlsx", ".xlsm", ".xlsb", ".xls" })
            {
                var e = ext;
                s.Add("reopen q12" + e, () =>
                {
                    string p = Path.Combine(work, "q12" + e);
                    var wb = app.Workbooks.Open(p, Type.Missing, Type.Missing, Type.Missing, Type.Missing, Type.Missing, Type.Missing, Type.Missing, Type.Missing, Type.Missing, Type.Missing, Type.Missing, false);
                    string d = Describe(wb);
                    wb.Saved = true; wb.Close(false);
                    return d;
                });
            }
            s.Add("delete the test files", () => { foreach (var p in files) if (File.Exists(p)) File.Delete(p); return files.Count + " deleted"; });
        }

        // ================================================================ question 15: workbook lifetime (hidden part)

        private static void Q15(Suite s)
        {
            var h = s.H; var app = h.App;
            Excel.Workbook a = null, b = null;
            Excel.WorkbookEvents_Event aev = null;
            int wbEvents = 0;
            Excel.WorkbookEvents_SheetChangeEventHandler onChange = (sh, t) => { wbEvents++; h.Log.Note("workbook-level SheetChange on the held reference: " + U.Addr(t)); };
            Func<string> check = () => "held reference: Name " + U.Try(() => a.Name) + ", Saved " + U.Try(() => a.Saved) + ", Workbooks.Count " + app.Workbooks.Count;
            s.Intro = "Question 15, hidden part. The add-in holds a `Workbook` reference and a workbook-level SheetChange subscription on it " +
                      "(the stand-in for `AfterRemoteChange`, which only a co-authoring session raises). The Application-level " +
                      "`WorkbookBeforeClose` handler sets `Cancel = true` when told to. In a hidden instance no save prompt can be seen: " +
                      "the prompt itself and the user's Cancel there are the visible run's. Whether Excel's process ends after Quit with every " +
                      "reference released is the driver's last line.";
            s.Add("setup: workbook A, dirty, held, workbook-level SheetChange subscribed", () =>
            {
                a = NewBook(s); First(a, "S1"); a.Worksheets[1].Range["A1"].Value2 = "dirty";
                aev = (Excel.WorkbookEvents_Event)a; aev.SheetChange += onChange;
                return check();
            });
            s.Add("DisplayAlerts false; BeforeClose handler cancels; a.Close() (no arguments)", () =>
            {
                app.DisplayAlerts = false; h.Log.CancelBeforeCloseOf = a.Name;
                string r; try { a.Close(); r = "Close returned"; } catch (Exception ex) { r = "Close " + U.Err(ex); }
                return r + "; " + check();
            });
            s.Add("write through the held reference after the cancelled close", () =>
            {
                ((Excel.Worksheet)a.Worksheets[1]).Range["A2"].Value2 = 1.0;
                return "workbook-level events so far " + wbEvents + "; " + check();
            });
            s.Add("DisplayAlerts true (hidden instance); BeforeClose handler cancels; a.Close() on the dirty workbook", () =>
            {
                app.DisplayAlerts = true; h.Log.CancelBeforeCloseOf = a.Name;
                string r; try { a.Close(); r = "Close returned"; } catch (Exception ex) { r = "Close " + U.Err(ex); }
                app.DisplayAlerts = false;
                return r + "; " + check();
            });
            s.Add("write through the held reference again", () =>
            {
                ((Excel.Worksheet)a.Worksheets[1]).Range["A3"].Value2 = 2.0;
                return "workbook-level events so far " + wbEvents + "; " + check();
            });
            s.Add("a.Close(false), not cancelled", () =>
            {
                string r; try { a.Close(false); r = "Close returned"; } catch (Exception ex) { r = "Close " + U.Err(ex); }
                s.Books.Remove(a);
                return r + "; " + check();
            });
            s.Add("unsubscribe from the closed workbook's events", () =>
            {
                try { aev.SheetChange -= onChange; return "unsubscribed"; } catch (Exception ex) { return "unsubscribe " + U.Err(ex); }
                finally { U.Release(a); a = null; aev = null; }
            });
            s.Add("workbook B, not dirty (Saved = true), DisplayAlerts true, b.Close() (no arguments)", () =>
            {
                b = app.Workbooks.Add(); b.Saved = true;
                app.DisplayAlerts = true;
                string r; try { b.Close(); r = "Close returned"; } catch (Exception ex) { r = "Close " + U.Err(ex); }
                app.DisplayAlerts = false;
                return r + "; Workbooks.Count " + app.Workbooks.Count;
            });
        }

        // ================================================================ question 16: manual calculation

        private static void Q16(Suite s)
        {
            var h = s.H; var app = h.App;
            Excel.Workbook wb = null; Excel.Worksheet ws = null; Excel.ListObject lo = null;
            object calc0 = null;
            Func<string> obs = () => "B3=" + U.Scalar(ws.Range["B3"].Value2) + " B4=" + U.Scalar(ws.Range["B4"].Value2) + " E4=" + U.Scalar(ws.Range["E4"].Value2) +
                                     " G1=" + U.Scalar(ws.Range["G1"].Value2) + " B7 bold " + U.Try(() => ws.Range["B7"].Font.Bold) + " italic " + U.Try(() => ws.Range["B7"].Font.Italic);
            s.Intro = "Question 16. tblA (Key, Qty, Kind, Note, Total) with a calculated column Total = [@Qty]*2, and G1 = SUM(tblA[Total]) outside " +
                      "the table. Calculation set to manual for the test, restored after (it is Excel-wide). The undo test follows SP-E1's method: " +
                      "a precedent change and two edits through the ribbon's own commands (FillDown on B3:B5, Bold and Italic on B7), then the " +
                      "operation, then `ExecuteMso(\"Undo\")` while Excel allows it.";
            s.Add("setup: tblA with the calculated column, G1 outside; Calculation = manual", () =>
            {
                wb = NewBook(s); ws = First(wb, "Q16"); lo = Keyed(ws, "tblA", 6);
                var col = lo.ListColumns.Add(); col.Name = "Total";
                col.DataBodyRange.Formula = "=[@Qty]*2";
                ws.Range["G1"].Formula = "=SUM(tblA[Total])";
                calc0 = app.Calculation;
                s.Cleanup.Add(() => app.Calculation = (Excel.XlCalculation)calc0);
                app.Calculation = Excel.XlCalculation.xlCalculationManual;
                ((Excel._Worksheet)ws).Activate();
                return "Calculation was " + calc0 + ", now " + app.Calculation + "; " + obs();
            });
            s.Add("Value2 write B4 (Qty) = 1000: is E4 (Total) stale?", () => { ws.Range["B4"].Value2 = 1000.0; return obs() + "; CalculationState " + U.Try(() => app.CalculationState); });
            s.Add("ListObject.Range.Calculate", () => { lo.Range.Calculate(); return obs() + "; CalculationState " + U.Try(() => app.CalculationState); });
            foreach (var op in new[] { "ListObject.Range.Calculate", "ListObject.DataBodyRange.Calculate", "Worksheet.Calculate", "Application.Calculate", "none (control)" })
            {
                var o = op;
                s.Add("undo test, operation: " + o, () =>
                {
                    ws.Range["B3"].Value2 = 7.0 + o.Length; ws.Range["B7"].Font.Bold = false; ws.Range["B7"].Font.Italic = false; app.Calculate(); app.Calculate();
                    ws.Range["B3:B5"].Select(); string e1 = Mso(app, "FillDown");
                    string staleAfterFill = obs();
                    ws.Range["B7"].Select(); Mso(app, "Bold"); Mso(app, "Italic");
                    string before = UndoOn(app);
                    switch (o)
                    {
                        case "ListObject.Range.Calculate": lo.Range.Calculate(); break;
                        case "ListObject.DataBodyRange.Calculate": lo.DataBodyRange.Calculate(); break;
                        case "Worksheet.Calculate": ws.Calculate(); break;
                        case "Application.Calculate": app.Calculate(); break;
                    }
                    string afterOp = obs();
                    return e1 + "; after FillDown: " + staleAfterFill + "; Undo enabled before the operation " + before + ", after " + UndoOn(app) + "; after the operation: " + afterOp + "; " + UndoAll(app, 5, obs);
                });
            }
        }

        // ================================================================ SP-X3: list validation on new rows

        private static void X3(Suite s)
        {
            var h = s.H; var app = h.App;
            Excel.Workbook wb = null; Excel.Worksheet ws = null; Excel.ListObject lo = null;
            Func<int, string> val = r => "C" + r + " validation " + U.Try(() => { var v = ws.Range["C" + r].Validation; return v.Type + " '" + v.Formula1 + "'"; });
            Func<string> last = () => { int r = lo.Range.Row + lo.Range.Rows.Count - 1; return State(lo) + "; last row " + val(r) + "; row below " + val(r + 1); };
            s.Intro = "SP-X3. tblA (Key, Qty, Kind, Note), 5 rows, with a list validation (A,B,C) on the Kind column's body. " +
                      "`Application.AutoCorrect.AutoExpandListRange` is " + U.Try(() => app.AutoCorrect.AutoExpandListRange) + ". " +
                      "Typing below the table is the visible run's.";
            s.Add("setup", () =>
            {
                wb = NewBook(s); ws = First(wb, "X3"); lo = Keyed(ws, "tblA", 5);
                lo.ListColumns["Kind"].DataBodyRange.Validation.Add(Excel.XlDVType.xlValidateList, Excel.XlDVAlertStyle.xlValidAlertStop, Excel.XlFormatConditionOperator.xlBetween, "A,B,C", Type.Missing);
                ws.Range["H2:K2"].Value2 = new object[,] { { "K50", 50.0, "B", "pasted" } };
                ((Excel._Worksheet)ws).Activate();
                return val(2) + "; " + last();
            });
            s.Add("ListRows.Add() at the end", () => { lo.ListRows.Add(); return last(); });
            s.Add("ListRows.Add(1) at the top", () => { lo.ListRows.Add(1); return "row 2 " + val(2) + "; " + last(); });
            s.Add("Value2 write of a whole row just below the table", () =>
            {
                int below = lo.Range.Row + lo.Range.Rows.Count;
                ws.Range["A" + below + ":D" + below].Value2 = new object[,] { { "K60", 60.0, "C", "written" } };
                return "wrote row " + below + "; " + last();
            });
            s.Add("Value2 write of one cell (Key) just below the table", () =>
            {
                int below = lo.Range.Row + lo.Range.Rows.Count;
                ws.Range["A" + below].Value2 = "K61";
                return "wrote A" + below + "; " + last();
            });
            s.Add("H2:K2 .Copy, PasteSpecial values just below the table", () =>
            {
                int below = lo.Range.Row + lo.Range.Rows.Count;
                ws.Range["H2:K2"].Copy(); ((dynamic)ws.Range["A" + below]).PasteSpecial(Paste: -4163); ((dynamic)app).CutCopyMode = false;
                return "pasted at row " + below + "; " + last();
            });
            s.Add("H2:K2 .Copy Destination just below the table", () =>
            {
                int below = lo.Range.Row + lo.Range.Rows.Count;
                ws.Range["H2:K2"].Copy(ws.Range["A" + below]);
                return "copied to row " + below + "; " + last();
            });
            s.Add("H2:K2 .Copy, select the cell below, ExecuteMso Paste (the ribbon's Paste)", () =>
            {
                int below = lo.Range.Row + lo.Range.Rows.Count;
                ws.Range["H2:K2"].Copy(); ws.Range["A" + below].Select();
                string r = Mso(app, "Paste"); ((dynamic)app).CutCopyMode = false;
                return r + " at row " + below + "; " + last();
            });
            s.Add("ListObject.Resize one row larger", () => { var r = lo.Range; lo.Resize(r.get_Resize(r.Rows.Count + 1, r.Columns.Count)); return last(); });
        }

        // ================================================================ SP-X6: creating eight tables

        private static void X6(Suite s)
        {
            var h = s.H; var app = h.App;
            s.StepTable = false;
            s.Intro = "SP-X6: the time to create eight tables, one per sheet (D-X1), in a new workbook: 10 columns each with a header and one empty " +
                      "row, a number format per column, one list validation, column widths, frozen panes under the header (the sheet is " +
                      "activated for that, SP-E1 question 14), `ScreenUpdating` off. Median of 5 runs, each in a fresh workbook (not timed: " +
                      "Workbooks.Add and the close).";
            s.Add("run", () =>
            {
                var md = s.Md;
                var tot = new List<double>(); var parts = new Dictionary<string, List<double>>();
                foreach (var k in new[] { "sheets", "headers+tables", "formats", "validation", "widths", "freeze" }) parts[k] = new List<double>();
                for (int run = 0; run < 5; run++)
                {
                    var wb = app.Workbooks.Add();
                    var t = new Dictionary<string, double>(); foreach (var k in parts.Keys) t[k] = 0;
                    var all = Stopwatch.StartNew();
                    app.ScreenUpdating = false;
                    try
                    {
                        for (int i = 1; i <= 8; i++)
                        {
                            var sw = Stopwatch.StartNew();
                            var ws = i == 1 ? (Excel.Worksheet)wb.Worksheets[1] : U.AddSheet(wb, "In" + i);
                            if (i == 1) ws.Name = "In1";
                            t["sheets"] += sw.Elapsed.TotalMilliseconds; sw.Restart();
                            ws.Range["A1:J1"].Value2 = new object[,] { { "Key", "Name", "Kind", "X", "Y", "Z", "Count", "Date", "Ratio", "Note" } };
                            var lo = U.Table(ws, ws.Range["A1:J2"], "tblIn" + i);
                            t["headers+tables"] += sw.Elapsed.TotalMilliseconds; sw.Restart();
                            var fmts = new[] { "@", "@", "@", "0.000", "0.000", "0.000", "0", "yyyy-mm-dd", "0.00%", "@" };
                            for (int c = 1; c <= 10; c++) lo.ListColumns[c].DataBodyRange.NumberFormat = fmts[c - 1];
                            t["formats"] += sw.Elapsed.TotalMilliseconds; sw.Restart();
                            lo.ListColumns[3].DataBodyRange.Validation.Add(Excel.XlDVType.xlValidateList, Excel.XlDVAlertStyle.xlValidAlertStop, Excel.XlFormatConditionOperator.xlBetween, "A,B,C", Type.Missing);
                            t["validation"] += sw.Elapsed.TotalMilliseconds; sw.Restart();
                            var widths = new[] { 12, 24, 8, 14, 14, 10, 8, 12, 10, 30 };
                            for (int c = 1; c <= 10; c++) ((Excel.Range)ws.Columns[c]).ColumnWidth = widths[c - 1];
                            t["widths"] += sw.Elapsed.TotalMilliseconds; sw.Restart();
                            ((Excel._Worksheet)ws).Activate();
                            var win = app.ActiveWindow; win.FreezePanes = false; win.SplitColumn = 0; win.SplitRow = 1; win.FreezePanes = true;
                            t["freeze"] += sw.Elapsed.TotalMilliseconds;
                        }
                        ((Excel._Worksheet)wb.Worksheets[1]).Activate();
                    }
                    finally { app.ScreenUpdating = true; }
                    tot.Add(all.Elapsed.TotalMilliseconds);
                    foreach (var k in t.Keys) parts[k].Add(t[k]);
                    wb.Saved = true; wb.Close(false);
                }
                md.Head("Part (all eight tables)", "Median ms", "Runs ms");
                md.Row("**total**", U.Median(tot).ToString("0", Inv), string.Join(", ", tot.ConvertAll(x => x.ToString("0", Inv))));
                foreach (var k in parts.Keys) md.Row(k, U.Median(parts[k]).ToString("0", Inv), string.Join(", ", parts[k].ConvertAll(x => x.ToString("0", Inv))));
                return "done";
            });
        }
    }
}
