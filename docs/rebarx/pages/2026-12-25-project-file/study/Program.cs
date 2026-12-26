using System; using System.Collections.Generic; using System.Diagnostics; using System.Globalization; using System.IO; using System.Linq; using System.Text;
static class Program
{
    static string S(object v) => v == null ? "" : v is double d ? "n:" + d.ToString("G17", CultureInfo.InvariantCulture) : v is bool b ? "b:" + b : "s:" + v;
    static string Dump(XBook b) { var s = new StringBuilder(); foreach (XTable t in b.Tables.OrderBy(t => t.Name, StringComparer.Ordinal)) { s.Append(t.Name + "|" + t.HeaderRow + "|" + string.Join("\u001f", t.Headers) + "\n"); foreach (object[] r in t.Rows) s.Append(string.Join("\u001f", r.Select(S)) + "\n"); } return s.ToString(); }
    static XBook Load(string p) { using (var f = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) return XlsxRead.Read(f); }
    static int Main(string[] a)
    {
        int bad = 0; string outDir = a[1]; Directory.CreateDirectory(outDir);
        foreach (string p in Directory.GetFiles(a[0], "*.xlsx", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal))
        {
            var w = Stopwatch.StartNew(); XBook b = Load(p); double read = w.Elapsed.TotalMilliseconds;
            var sheets = b.Tables.Select(t => new XSheet { Name = t.Sheet, Title = t.Sheet, Description = "", Table = t.Name, Rows = t.Rows, Columns = t.Headers.Select((h, i) => new XColumn { Header = h, Width = 14, Format = i == 1 ? "#,##0" : null, Choices = i == 2 ? "Yes,No" : null }).ToList() }).ToList();
            string o = Path.Combine(outDir, Path.GetFileName(p)); w.Restart();
            using (var m = new MemoryStream()) { XlsxWrite.Write(m, sheets, new Dictionary<string, string> { ["RebarX.FileFormat"] = "1" }); File.WriteAllBytes(o, m.ToArray()); }
            double write = w.Elapsed.TotalMilliseconds; XBook again = Load(o); bool same = Dump(b) == Dump(again) && again.Marks["RebarX.FileFormat"] == "1"; if (!same) bad++;
            File.WriteAllText(o + ".txt", Dump(b), new UTF8Encoding(false));
            Console.WriteLine($"{Path.GetFileName(p),-34} tables {b.Tables.Count,2} rows {b.Tables.Sum(t => t.Rows.Count),3} formulas {b.Tables.Sum(t => t.Formulas)} other sheets {b.SheetsWithNoTable.Count} read {read,6:0.0} ms write {write,6:0.0} ms {new FileInfo(p).Length / 1024} -> {new FileInfo(o).Length / 1024} KB {(same ? "same" : "DIFFERENT")}");
        }
        Console.WriteLine(bad == 0 ? "ALL SAME" : bad + " DIFFER"); return bad;
    }
}
