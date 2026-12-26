using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.IO.Compression; using System.Linq; using System.Xml.Linq;
public sealed class XTable { public string Name, Sheet; public int HeaderRow; public List<string> Headers = new List<string>(); public List<object[]> Rows = new List<object[]>(); public int Formulas, FormulasWithoutValue; }
public sealed class XBook { public List<XTable> Tables = new List<XTable>(); public List<string> Sheets = new List<string>(); public List<string> SheetsWithNoTable = new List<string>(); public Dictionary<string, string> Marks = new Dictionary<string, string>(); public bool Date1904; }
// Reads every table of a workbook, matching elements by their local name, so Strict files read as Transitional ones do.
public static class XlsxRead
{
    static IEnumerable<XElement> El(XContainer x, string n) => x == null ? Enumerable.Empty<XElement>() : x.Elements().Where(e => e.Name.LocalName == n);
    static string At(XElement x, string n) => x.Attributes().FirstOrDefault(a => a.Name.LocalName == n)?.Value;
    static XElement Load(ZipArchive z, string part)
    {
        ZipArchiveEntry e = z.Entries.FirstOrDefault(i => string.Equals(i.FullName, part, StringComparison.OrdinalIgnoreCase));
        if (e == null) return null;
        using (Stream s = e.Open()) return XDocument.Load(s, LoadOptions.PreserveWhitespace).Root;
    }
    static string RelsOf(string part) { int i = part.LastIndexOf('/'); return part.Substring(0, i + 1) + "_rels/" + part.Substring(i + 1) + ".rels"; }
    static string Resolve(string from, string target)
    {
        if (target.StartsWith("/")) return target.Substring(1);
        var parts = from.Split('/').Reverse().Skip(1).Reverse().ToList();
        foreach (string p in target.Split('/')) { if (p == "..") parts.RemoveAt(parts.Count - 1); else if (p != ".") parts.Add(p); }
        return string.Join("/", parts);
    }
    static List<(string Id, string Type, string Target)> Rels(ZipArchive z, string part) =>
        El(Load(z, part == "" ? "_rels/.rels" : RelsOf(part)), "Relationship").Where(r => At(r, "TargetMode") != "External")
            .Select(r => (At(r, "Id"), At(r, "Type").Split('/').Last(), Resolve(part, At(r, "Target")))).ToList();
    // The text of a shared or inline string: its own t and its runs', never the phonetic guide's (rPh).
    static string Text(XElement si) => string.Concat(El(si, "t").Concat(El(si, "r").SelectMany(r => El(r, "t"))).Select(t => t.Value));
    static void Cell(string a, out int row, out int col) { col = 0; int i = 0; for (; i < a.Length && a[i] >= 'A'; i++) col = col * 26 + a[i] - 'A' + 1; row = int.Parse(a.Substring(i), CultureInfo.InvariantCulture); }
    public static XBook Read(Stream stream)
    {
        var book = new XBook();
        using (var z = new ZipArchive(stream, ZipArchiveMode.Read, true))
        {
            var top = Rels(z, "");
            string wb = top.First(r => r.Type == "officeDocument").Target;
            string custom = top.FirstOrDefault(r => r.Type == "custom-properties").Target;
            foreach (XElement p in El(custom == null ? null : Load(z, custom), "property")) book.Marks[At(p, "name")] = p.Elements().First().Value;
            XElement w = Load(z, wb);
            XElement pr = El(w, "workbookPr").FirstOrDefault();
            book.Date1904 = pr != null && (At(pr, "date1904") == "1" || At(pr, "date1904") == "true");
            var rels = Rels(z, wb);
            string sst = rels.FirstOrDefault(r => r.Type == "sharedStrings").Target;
            string[] shared = sst == null ? new string[0] : El(Load(z, sst), "si").Select(Text).ToArray();
            foreach (XElement s in El(El(w, "sheets").First(), "sheet"))
            {
                string name = At(s, "name"), rid = s.Attributes().First(a => a.Name.LocalName == "id").Value;
                var rel = rels.First(r => r.Id == rid);
                book.Sheets.Add(name);
                var tables = rel.Type != "worksheet" ? new List<string>() : Rels(z, rel.Target).Where(r => r.Type == "table").Select(r => r.Target).ToList();
                if (tables.Count == 0) { book.SheetsWithNoTable.Add(name); continue; }
                var cells = new Dictionary<(int, int), (object Value, bool Formula)>();
                int row = 0;
                foreach (XElement r in El(El(Load(z, rel.Target), "sheetData").First(), "row"))
                {
                    row = At(r, "r") != null ? int.Parse(At(r, "r"), CultureInfo.InvariantCulture) : row + 1;
                    int col = 0;
                    foreach (XElement c in El(r, "c"))
                    {
                        int cr = row; if (At(c, "r") != null) Cell(At(c, "r"), out cr, out col); else col++;
                        string t = At(c, "t") ?? "n", v = El(c, "v").FirstOrDefault()?.Value; object value = null;
                        if (t == "inlineStr") value = Text(El(c, "is").First());
                        else if (v == null) value = null;
                        else if (t == "s") value = shared[int.Parse(v, CultureInfo.InvariantCulture)];
                        else if (t == "b") value = v == "1" || v == "true";
                        else if (t == "e") value = "#ERR " + v;
                        else if (t == "d") value = DateTime.Parse(v, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind).ToOADate();
                        else if (t == "n") value = double.Parse(v, NumberStyles.Float, CultureInfo.InvariantCulture);
                        else value = v;
                        bool formula = El(c, "f").Any();
                        if (value != null || formula) cells[(cr, col)] = (value, formula);
                    }
                }
                foreach (string part in tables)
                {
                    XElement x = Load(z, part); string[] span = At(x, "ref").Split(':');
                    Cell(span[0], out int r1, out int c1); Cell(span.Last(), out int r2, out int c2);
                    var table = new XTable { Name = At(x, "displayName") ?? At(x, "name"), Sheet = name, HeaderRow = r1 };
                    int last = r2 - int.Parse(At(x, "totalsRowCount") ?? "0", CultureInfo.InvariantCulture);
                    foreach (XElement tc in El(El(x, "tableColumns").First(), "tableColumn")) table.Headers.Add(At(tc, "name").Replace("_x000a_", "\n"));
                    for (int r = r1 + 1; r <= last; r++)
                    {
                        var values = new object[c2 - c1 + 1];
                        for (int c = c1; c <= c2; c++) if (cells.TryGetValue((r, c), out var got)) { values[c - c1] = got.Value; if (got.Formula) { table.Formulas++; if (got.Value == null) table.FormulasWithoutValue++; } }
                        table.Rows.Add(values);
                    }
                    // An empty table keeps one blank row on the sheet: it is Excel's insert row, not data.
                    if (table.Rows.Count == 1 && table.Rows[0].All(v => v == null)) table.Rows.Clear();
                    book.Tables.Add(table);
                }
            }
        }
        return book;
    }
}
