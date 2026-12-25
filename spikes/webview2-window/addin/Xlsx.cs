using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml.Linq;

namespace MbiWebWindowTest
{
    /// <summary>Writes and reads the project's .xlsx without Excel. Only what this test needs: one table on one sheet.</summary>
    internal static class Xlsx
    {
        internal const string Table = "WebTest_Piles";
        internal static readonly string[] Columns = { "Pile", "Type", "X (m)", "Y (m)", "Cut-off (m)", "Toe (m)", "On key plan", "Cap", "Platform (m)" };
        internal static readonly bool[] Numbers = { false, false, true, true, true, true, false, false, true };
        private const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private const string Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private static readonly XNamespace M = Main, R = Rel, P = "http://schemas.openxmlformats.org/package/2006/relationships", C = "http://schemas.openxmlformats.org/package/2006/content-types";

        /// <summary>A number the way it is typed everywhere: a point for the decimals, whatever the computer's language.</summary>
        internal static bool Number(string text, out double value) =>
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && !double.IsNaN(value) && !double.IsInfinity(value);

        internal static string Text(object value)
        {
            switch (value)
            {
                case null: return "";
                case double d: return d.ToString("R", CultureInfo.InvariantCulture);
                case bool b: return b ? "TRUE" : "FALSE";
                default: return Convert.ToString(value, CultureInfo.InvariantCulture);
            }
        }

        internal static void Write(string path, IList<string[]> rows)
        {
            string last = "I" + (Math.Max(1, rows.Count) + 1);
            string temp = path + ".new";
            using (var zip = new ZipArchive(File.Create(temp), ZipArchiveMode.Create))
            {
                XElement Relation(string id, string type, string target) => new XElement(P + "Relationship", new XAttribute("Id", id), new XAttribute("Type", Rel + "/" + type), new XAttribute("Target", target));
                XElement Part(string name, string type) => new XElement(C + "Override", new XAttribute("PartName", name), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml." + type + "+xml"));
                Add(zip, "[Content_Types].xml", new XElement(C + "Types",
                    new XElement(C + "Default", new XAttribute("Extension", "rels"), new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
                    Part("/xl/workbook.xml", "sheet.main"), Part("/xl/worksheets/sheet1.xml", "worksheet"), Part("/xl/styles.xml", "styles"), Part("/xl/tables/table1.xml", "table")));
                Add(zip, "_rels/.rels", new XElement(P + "Relationships", Relation("rId1", "officeDocument", "xl/workbook.xml")));
                Add(zip, "xl/_rels/workbook.xml.rels", new XElement(P + "Relationships", Relation("rId1", "worksheet", "worksheets/sheet1.xml"), Relation("rId2", "styles", "styles.xml")));
                Add(zip, "xl/workbook.xml", new XElement(M + "workbook", new XAttribute(XNamespace.Xmlns + "r", Rel),
                    new XElement(M + "sheets", new XElement(M + "sheet", new XAttribute("name", "Piles"), new XAttribute("sheetId", 1), new XAttribute(R + "id", "rId1")))));
                // Style 1 is Excel's Text format, so a pile named 001 stays 001.
                Add(zip, "xl/styles.xml", new XElement(M + "styleSheet",
                    new XElement(M + "fonts", new XElement(M + "font", new XElement(M + "sz", new XAttribute("val", 11)), new XElement(M + "name", new XAttribute("val", "Calibri")))),
                    new XElement(M + "fills", new XElement(M + "fill", new XElement(M + "patternFill", new XAttribute("patternType", "none"))), new XElement(M + "fill", new XElement(M + "patternFill", new XAttribute("patternType", "gray125")))),
                    new XElement(M + "borders", new XElement(M + "border")),
                    new XElement(M + "cellStyleXfs", new XElement(M + "xf")),
                    new XElement(M + "cellXfs", new XElement(M + "xf"), new XElement(M + "xf", new XAttribute("numFmtId", 49), new XAttribute("applyNumberFormat", 1)))));
                var data = new XElement(M + "sheetData", Row(1, Columns, header: true));
                for (int r = 0; r < rows.Count; r++) data.Add(Row(r + 2, rows[r], header: false));
                Add(zip, "xl/worksheets/sheet1.xml", new XElement(M + "worksheet", new XAttribute(XNamespace.Xmlns + "r", Rel),
                    new XElement(M + "cols", Numbers.Select((n, i) => new XElement(M + "col", new XAttribute("min", i + 1), new XAttribute("max", i + 1), new XAttribute("width", 15), new XAttribute("style", n ? 0 : 1), new XAttribute("customWidth", 1)))),
                    data, new XElement(M + "tableParts", new XAttribute("count", 1), new XElement(M + "tablePart", new XAttribute(R + "id", "rId1")))));
                Add(zip, "xl/worksheets/_rels/sheet1.xml.rels", new XElement(P + "Relationships", Relation("rId1", "table", "../tables/table1.xml")));
                Add(zip, "xl/tables/table1.xml", new XElement(M + "table", new XAttribute("id", 1), new XAttribute("name", Table), new XAttribute("displayName", Table), new XAttribute("ref", "A1:" + last),
                    new XElement(M + "autoFilter", new XAttribute("ref", "A1:" + last)),
                    new XElement(M + "tableColumns", new XAttribute("count", Columns.Length), Columns.Select((c, i) => new XElement(M + "tableColumn", new XAttribute("id", i + 1), new XAttribute("name", c)))),
                    new XElement(M + "tableStyleInfo", new XAttribute("name", "TableStyleLight1"), new XAttribute("showRowStripes", 1))));
            }
            // The old file is replaced only by a whole new one.
            if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
        }

        private static XElement Row(int number, string[] values, bool header) => new XElement(M + "row", new XAttribute("r", number), values.Select((v, i) =>
        {
            if (string.IsNullOrEmpty(v)) return null;
            var cell = new XElement(M + "c", new XAttribute("r", (char)('A' + i) + number.ToString(CultureInfo.InvariantCulture)));
            if (!header && Numbers[i] && Number(v, out double d)) cell.Add(new XElement(M + "v", d.ToString("R", CultureInfo.InvariantCulture)));
            else cell.Add(new XAttribute("t", "inlineStr"), header || Numbers[i] ? null : new XAttribute("s", 1), new XElement(M + "is", new XElement(M + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), v)));
            return cell;
        }));

        private static void Add(ZipArchive zip, string name, XElement content)
        {
            using (var w = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false))) new XDocument(content).Save(w);
        }

        /// <summary>The table's rows, from a file this class or Excel wrote. Null when the file has no such table.</summary>
        internal static List<string[]> Read(string path)
        {
            using (var zip = new ZipArchive(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite), ZipArchiveMode.Read))
            {
                XElement Load(string name) { ZipArchiveEntry e = zip.GetEntry(name); if (e == null) return null; using (Stream s = e.Open()) return XElement.Load(s); }
                List<string> shared = Load("xl/sharedStrings.xml")?.Elements(M + "si").Select(si => string.Concat(si.Descendants(M + "t").Where(t => t.Parent.Name != M + "rPh").Select(t => t.Value))).ToList();
                foreach (ZipArchiveEntry part in zip.Entries.Where(e => e.FullName.StartsWith("xl/tables/")))
                {
                    XElement table = Load(part.FullName);
                    if ((string)table.Attribute("name") != Table) continue;
                    ZipArchiveEntry rels = zip.Entries.First(e => e.FullName.StartsWith("xl/worksheets/_rels/") && Load(e.FullName).Elements().Any(x => ((string)x.Attribute("Target")).EndsWith("/" + part.Name)));
                    XElement sheet = Load("xl/worksheets/" + rels.Name.Substring(0, rels.Name.Length - ".rels".Length));
                    string[] corner = ((string)table.Attribute("ref")).Split(':');
                    int top = RowOf(corner[0]), bottom = RowOf(corner[1]), left = ColumnOf(corner[0]);
                    var rows = Enumerable.Range(0, bottom - top).Select(_ => Columns.Select(c => "").ToArray()).ToList();
                    foreach (XElement cell in sheet.Descendants(M + "c"))
                    {
                        string at = (string)cell.Attribute("r"), type = (string)cell.Attribute("t"), v = (string)cell.Element(M + "v") ?? "";
                        int r = RowOf(at) - top - 1, c = ColumnOf(at) - left;
                        if (r < 0 || r >= rows.Count || c < 0 || c >= Columns.Length) continue;
                        rows[r][c] = type == "s" ? shared[int.Parse(v, CultureInfo.InvariantCulture)] : type == "inlineStr" ? string.Concat(cell.Descendants(M + "t").Select(t => t.Value))
                            : type == null && Number(v, out double d) ? d.ToString("R", CultureInfo.InvariantCulture) : v;
                    }
                    return Trim(rows);
                }
                return null;
            }
        }

        private static int RowOf(string at) => int.Parse(new string(at.Where(char.IsDigit).ToArray()), CultureInfo.InvariantCulture);
        private static int ColumnOf(string at) => at.Where(char.IsLetter).Aggregate(0, (n, ch) => n * 26 + ch - 'A' + 1);

        internal static List<string[]> Trim(List<string[]> rows)
        {
            while (rows.Count > 0 && rows[rows.Count - 1].All(string.IsNullOrEmpty)) rows.RemoveAt(rows.Count - 1);
            return rows;
        }
    }
}
