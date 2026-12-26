// Writes case 01 with an open question in a property, and reads it back. property.py builds and runs it, with Excel's own save between the two.
using System; using System.Collections.Generic; using System.IO; using System.Linq;
static class Property
{
    const string Name = "RebarX.OpenQuestions";
    static readonly string Text = string.Concat(Enumerable.Repeat("P1 > P9 & \"P 10\" <Diameter> 900;\n خازوق; ", 200));
    static XBook Load(string p) { using (var f = File.OpenRead(p)) return XlsxRead.Read(f); }
    static int Main(string[] a)
    {
        if (a[0] == "write")
        {
            XBook b = Load(a[1]);
            var sheets = b.Tables.Select(t => new XSheet { Name = t.Sheet, Title = t.Sheet, Description = "", Table = t.Name, Rows = t.Rows, Columns = t.Headers.Select((h, i) => new XColumn { Header = h, Format = "General", Width = 12 }).ToList() }).ToList();
            using (var m = new MemoryStream()) { XlsxWrite.Write(m, sheets, new Dictionary<string, string> { ["RebarX.FileFormat"] = "1", [Name] = Text }); File.WriteAllBytes(a[2], m.ToArray()); }
        }
        XBook again = Load(a[2]);
        again.Marks.TryGetValue(Name, out string kept); again.Marks.TryGetValue("RebarX.FileFormat", out string format);
        Console.WriteLine($"{a[0]}: tables {again.Tables.Count}, format {format}, question {(kept == Text ? "whole" : "CHANGED")}, {kept?.Length} of {Text.Length} characters");
        return kept == Text && format == "1" ? 0 : 1;
    }
}
