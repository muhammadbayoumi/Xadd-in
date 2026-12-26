// What Excel itself makes of the files ProjectFileWriter writes (#1956 task 4). CI has no Excel, so this is run by hand. It starts a hidden
// Excel of its own, names its process, and closes that one only. Build with excel-check.csproj.txt; REPO is the repository's folder.
//   excel-check write <folder of .xlsx cases> <out>   reads each case, calculates its bar schedule, writes it, reads it back and compares
//   excel-check odd <out>                             writes made-up content that is hard to hold, and one broken file that must not open
//   excel-check excel <out>                           opens each in Excel, compares every cell and the stamp, types a row under each table, saves it and reads that too
using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Runtime.InteropServices; using System.Security.Cryptography; using System.Text;
using mbi.platform.editing; using mbi.platform.hosting; using mbi.project.file; using mbi.rebarx.ui; using mbi.rebarx.ui.results;
static class Program
{
    sealed class Hasher : IContentHasher { public string Sha256Hex(string t) { using (var h = SHA256.Create()) return string.Concat(h.ComputeHash(Encoding.UTF8.GetBytes(t)).Select(b => b.ToString("x2"))); } }
    static readonly Hasher H = new Hasher();
    internal static readonly ProjectFileFormat Format = new ProjectFileFormat("RebarX", 1, RebarXTables.All, new Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, CellValue>>> { [RebarXTables.Settings.TableId] = new[] { RebarXTables.StartingSettingsRow() } });
    static string Text(CellValue v) => v.Kind + ":" + (v.Kind == CellKind.Number ? BitConverter.DoubleToInt64Bits(v.Number).ToString("x16") : v.ToString());
    static string Text(TableContent t) => t.TableId + "|" + t.HeaderRow + "|" + string.Join("|", t.Headers) + "\n" + string.Join("\n", t.Rows.Select(r => string.Join("|", r.Select(Text))));
    static ProjectFileRead Read(byte[] b) => ProjectFileReader.Read(new MemoryStream(b), Format);

    [STAThread] static int Main(string[] a) => a[0] == "write" ? Write(a[1], a[2]) : a[0] == "odd" ? Odd(a[1]) : Excel(a[1]);

    static int Write(string cases, string outDir)
    {
        int bad = 0; Directory.CreateDirectory(outDir);
        foreach (string path in Directory.GetFiles(cases, "*.xlsx").OrderBy(p => p, StringComparer.Ordinal))
        {
            ProjectFileRead read = Read(File.ReadAllBytes(path));
            var tables = new ProjectTables(H); tables.Put(read.Tables.ToArray());
            var service = new EditService(RebarXTables.All, tables, H); service.Reload();
            ProjectFileResults results = null; string bbs;
            try { results = new ProjectFileResults(RebarXBbs.Of(BbsSchedule.Of(PileInput.Read(service.Current)), new DateTimeOffset(2026, 12, 26, 17, 0, 0, TimeSpan.FromHours(3)), Path.GetFileName(path)), service.Current.Fingerprint, H); bbs = results.Sheets.Sheets[0].Tables.Sum(t => t.Rows.Count) + " result rows"; }
            catch (Exception e) { bbs = "no results: " + e.GetType().Name; }
            var w = Stopwatch.StartNew(); byte[] bytes = ProjectFileWriter.Write(Format, new ProjectFileContent(read.Tables, results, "question → سؤال\nline 2")); double ms = w.Elapsed.TotalMilliseconds;
            ProjectFileRead again = Read(bytes);
            bool same = again.Outcome == FileOutcome.Read && again.ReadOnlyReason == null && again.OpenQuestions == "question → سؤال\nline 2" && read.Tables.Select(Text).SequenceEqual(again.Tables.Select(Text)) && ProjectFileWriter.Write(Format, new ProjectFileContent(again.Tables, results, again.OpenQuestions)).SequenceEqual(bytes);
            if (!same) bad++;
            File.WriteAllBytes(Path.Combine(outDir, Path.GetFileName(path)), bytes);
            Console.WriteLine($"{Path.GetFileName(path),-30} {(same ? "same" : "DIFFERENT " + again.Reason)} {bytes.Length,6} bytes {ms,6:0.0} ms, {bbs}");
        }
        Console.WriteLine(bad == 0 ? "ALL SAME" : bad + " DIFFER"); return bad;
    }

    static int Odd(string dir)
    {
        Directory.CreateDirectory(dir); foreach (string f in Directory.GetFiles(dir, "*.xlsx")) File.Delete(f);
        TableContent Empty(TableSchema s) => new TableContent(s.TableId, s.DefaultName, 4, s.Columns.Select(c => c.Header).ToList(), new CellValue[0][]);
        void Save(string name, TableContent odd, bool y1904 = false) { byte[] b = ProjectFileWriter.Write(Format, new ProjectFileContent(RebarXTables.All.Select(s => odd != null && s.TableId == odd.TableId ? odd : Empty(s)).ToList(), null, null, y1904)); File.WriteAllBytes(Path.Combine(dir, name + ".xlsx"), b); }
        TableSchema t0 = RebarXTables.References; CellValue T(string x) => CellValue.FromText(x); CellValue N(double x) => CellValue.FromNumber(x);
        TableContent One(string[] headers, params CellValue[][] rows) => new TableContent(t0.TableId, t0.DefaultName, 4, headers, rows);
        Save("empty", null);
        Save("texts", One(new[] { "Own" }, new[] { "=1+1", "007", "1-01", "'quoted", "  spaces  ", "a\nb", "a\r\nb", "tab\there", "_x0041_", "_x005F_", "bell\u0007", "عمود خرسانة", "\U0001F600", "<&>\"", "TRUE", "#N/A", "" }.Select(x => new[] { T(x) }).ToArray()));
        Save("texts-lone-surrogate", One(new[] { "Own" }, new[] { T("a\uD83Db") }));
        Save("text-32767", One(new[] { "Own" }, new[] { T(new string('x', 32767)) }));
        Save("text-40000-escapes", One(new[] { "Own" }, new[] { T(new string('\u0007', 6000)) }));
        Save("numbers", One(new[] { "Own" }, new[] { 0.1, 1025.2, 1.0 / 3, 1e300, 1e-300, -2.5, 123456789012345680, 9.99e307, 0 }.Select(x => new[] { N(x) }).ToArray()));
        Save("booleans", One(new[] { "Own" }, new[] { CellValue.FromBoolean(true) }, new[] { CellValue.FromBoolean(false) }));
        foreach (int code in new[] { 2000, 2007, 2015, 2023, 2029, 2036, 2042, 2043, 2045, 2050, 2099 }) Save("error-" + code, One(new[] { "Own" }, new[] { CellValue.FromError(code) }));
        Save("headers", One(new[] { "Length", "length ", "Two\nlines", " lead", "a_x000a_b", "=x", "Column2", "tab\t" }, Enumerable.Range(1, 8).Select(i => N(i)).ToArray()));
        Save("headers-repeated", One(new[] { "A", "a", "", "", "A2", "Column1" }, Enumerable.Range(1, 6).Select(i => N(i)).ToArray()));
        Save("header-255", One(new[] { new string('h', 255) }, new[] { N(1) }));
        Save("row-lower", new TableContent(t0.TableId, t0.DefaultName, 12, new[] { "Own" }, new[] { new[] { N(1) } }));
        Save("dates-1904", One(new[] { "Own" }, new[] { N(44920.5) }), true);
        byte[] bad = File.ReadAllBytes(Path.Combine(dir, "headers.xlsx")); using (var m = new MemoryStream()) { m.Write(bad, 0, bad.Length); using (var z = new System.IO.Compression.ZipArchive(m, System.IO.Compression.ZipArchiveMode.Update, true)) { var e = z.GetEntry("xl/tables/table10.xml"); string x; using (var r = new StreamReader(e.Open())) x = r.ReadToEnd(); e.Delete(); using (var w = new StreamWriter(z.CreateEntry("xl/tables/table10.xml").Open())) w.Write(x.Replace("name=\"length \"", "name=\"Length\"")); } File.WriteAllBytes(Path.Combine(dir, "zz-control-must-fail.xlsx"), m.ToArray()); }
        foreach (string f in Directory.GetFiles(dir, "*.xlsx")) { ProjectFileRead r = Read(File.ReadAllBytes(f)); Console.WriteLine(Path.GetFileNameWithoutExtension(f) + ": " + r.Outcome); }
        return 0;
    }

    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);

    static int Excel(string dir)
    {
        dynamic x = Activator.CreateInstance(Type.GetTypeFromProgID("Excel.Application")); GetWindowThreadProcessId(new IntPtr((int)x.Hwnd), out uint pid); Console.WriteLine("my Excel is process " + pid + ", build " + x.Build);
        int bad = 0, opened = 0; x.Visible = false; x.DisplayAlerts = false; x.EnableEvents = false;
        try
        {
            foreach (string path in Directory.GetFiles(dir, "*.xlsx").OrderBy(p => p, StringComparer.Ordinal))
            {
                var wrong = new List<string>(); dynamic b = null;
                try { b = x.Workbooks.Open(path, 0, true, Type.Missing, Type.Missing, Type.Missing, true, Type.Missing, Type.Missing, false, false, Type.Missing, false, Type.Missing, 0); }
                catch (Exception e) { bad++; Console.WriteLine(Path.GetFileName(path) + " DOES NOT OPEN: " + e.Message); continue; }
                opened++; ProjectFileRead read = Read(File.ReadAllBytes(path)); int tables = 0, cells = 0;
                foreach (dynamic sheet in b.Worksheets)
                    foreach (dynamic t in sheet.ListObjects)
                    {
                        tables++; string name = t.Name; TableContent c = read.Tables.FirstOrDefault(i => string.Equals(i.ExcelName, name, StringComparison.OrdinalIgnoreCase)); if (c == null) continue;
                        dynamic body = t.DataBodyRange; object[,] head = ExcelValues.ToGrid(t.HeaderRowRange.Value2, 1, c.Headers.Count);
                        for (int i = 0; i < c.Headers.Count; i++) if ((string)head[0, i] != c.Headers[i]) wrong.Add(name + " header " + i + " " + head[0, i]);
                        int rows = body == null ? 0 : (int)body.Rows.Count; if (Math.Max(1, c.Rows.Count) != Math.Max(1, rows)) wrong.Add(name + " has " + rows + " rows");
                        if (rows == 0 || c.Rows.Count == 0) continue; object[,] grid = ExcelValues.ToGrid(body.Value2, rows, c.Headers.Count);
                        for (int r = 0; r < c.Rows.Count; r++) for (int i = 0; i < c.Headers.Count; i++) { cells++; ExcelValues.TryRead(grid[r, i], out CellValue v); if (Text(v) != Text(c.Rows[r][i])) wrong.Add($"{name} row {r} {c.Headers[i]}: Excel {Text(v)} ours {Text(c.Rows[r][i])}"); }
                    }
                // What a user does next: a row typed under each table, its second cell first. A mark such as 1-01 stays one where the column is text.
                int typed = 0;
                foreach (dynamic sheet in b.Worksheets)
                    foreach (dynamic t in sheet.ListObjects)
                    {
                        string name = t.Name; TableSchema schema = Format.Tables.FirstOrDefault(i => i.DefaultName == name); if (schema == null || (bool)t.ShowTotals || t.DataBodyRange == null || (int)t.Range.Columns.Count < 2) continue;
                        ColumnSpec first = schema.FindColumn((string)t.HeaderRowRange.Cells[1, 1].Value2); if (first == null || !first.KeepsTyped) continue;
                        int under = (int)t.Range.Row + (int)t.Range.Rows.Count, left = (int)t.Range.Column; sheet.Cells[under, left + 1].Formula = "1"; sheet.Cells[under, left].Formula = "1-01"; object got = sheet.Cells[under, left].Value2; typed++;
                        if (!Equals(got, "1-01")) wrong.Add(name + ": 1-01 typed under it became " + got); sheet.Range[sheet.Cells[under, left], sheet.Cells[under, left + 1]].Delete(-4162);
                    }
                string stampSays = "no result sheet";
                foreach (dynamic sheet in b.Worksheets)
                {
                    if ((string)sheet.Name != "RebarX BBS") continue;
                    ResultStampRead stamp = ResultStampRead.TryRead(sheet.Range["A1:C7"].Value2, RebarXBbs.Title, out bool owned); var found = new List<ResultTableCells>(); var existing = new List<ExistingTable>();
                    foreach (dynamic t in sheet.ListObjects) { dynamic r = t.Range; found.Add(new ResultTableCells((string)t.Name, (int)r.Rows.Count, (int)r.Columns.Count, (object)r.Value2)); object[,] h = ExcelValues.ToGrid(t.HeaderRowRange.Value2, 1, (int)r.Columns.Count); existing.Add(new ExistingTable((string)t.Name, (int)r.Row, (int)r.Column, Enumerable.Range(0, (int)r.Columns.Count).Select(i => (string)h[0, i]).ToList(), (int)r.Row + (int)r.Rows.Count - 1, (bool)t.ShowTotals)); }
                    bool same = stamp != null && stamp.OutputFingerprint == ResultFingerprints.Of(found, H); stampSays = stamp == null ? "NO STAMP" : same ? "stamp agrees" : "STAMP DIFFERS"; if (!same) wrong.Add(stampSays);
                }
                string marks = ""; foreach (dynamic p in b.CustomDocumentProperties) marks += p.Name + "=" + Convert.ToString(p.Value).Length + " ";
                Console.WriteLine($"{Path.GetFileName(path),-30} {(wrong.Count == 0 ? "ok" : "WRONG " + string.Join("; ", wrong.Take(4)))} {tables} tables, {cells} cells, {typed} new rows, {stampSays}, {marks}"); if (wrong.Count > 0) bad++;
                string saved = Path.Combine(Path.GetDirectoryName(path) + "-saved", Path.GetFileName(path)); Directory.CreateDirectory(Path.GetDirectoryName(saved)); if (File.Exists(saved)) File.Delete(saved); b.SaveAs(saved, 51); b.Close(false);
                ProjectFileRead back = Read(File.ReadAllBytes(saved)); if (back.Outcome != FileOutcome.Read || back.OpenQuestions != read.OpenQuestions || back.ReadOnlyReason != null || !back.Tables.Select(Text).SequenceEqual(read.Tables.Select(Text))) { bad++; Console.WriteLine("   SAVED BY EXCEL IT DIFFERS: " + back.Reason + " " + string.Join(" / ", back.Tables.Zip(read.Tables, (u, v) => Text(u) == Text(v) ? null : v.TableId).Where(i => i != null))); }
            }
        }
        finally { x.Quit(); Marshal.FinalReleaseComObject(x); GC.Collect(); GC.WaitForPendingFinalizers(); }
        Console.WriteLine(opened + " opened, " + bad + " wrong"); return bad;
    }
}
