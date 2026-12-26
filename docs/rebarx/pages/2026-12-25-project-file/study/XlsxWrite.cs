using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.IO.Compression; using System.Linq; using System.Text; using System.Xml;
public sealed class XColumn { public string Header, Format, Choices; public double Width; }
public sealed class XSheet { public string Name, Title, Description, Table; public List<XColumn> Columns = new List<XColumn>(); public List<object[]> Rows = new List<object[]>(); }
// Writes a workbook of one table a sheet, whole: title in A1, description in A2, the table's header in row 4.
public static class XlsxWrite
{
    const string M = "http://schemas.openxmlformats.org/spreadsheetml/2006/main", R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships", P = "http://schemas.openxmlformats.org/package/2006/", O = "http://schemas.openxmlformats.org/officeDocument/2006/";
    const int Header = 4;
    static string N(double v) => v.ToString("R", CultureInfo.InvariantCulture);
    static string Col(int c) { string s = ""; for (; c > 0; c = (c - 1) / 26) s = (char)('A' + (c - 1) % 26) + s; return s; }
    static void Part(ZipArchive z, string name, Action<XmlWriter> write)
    {
        using (Stream s = z.CreateEntry(name, CompressionLevel.Optimal).Open())
        using (XmlWriter x = XmlWriter.Create(s, new XmlWriterSettings { Encoding = new UTF8Encoding(false) })) { x.WriteStartDocument(true); write(x); }
    }
    static void El(XmlWriter x, string name, params string[] at) { Start(x, name, at); x.WriteEndElement(); }
    static void Start(XmlWriter x, string name, params string[] at) { x.WriteStartElement(name, M); for (int i = 0; i < at.Length; i += 2) if (at[i + 1] != null) x.WriteAttributeString(at[i], at[i + 1]); }
    static void Rels(ZipArchive z, string name, params string[] idTypeTarget) => Part(z, name, x =>
    {
        x.WriteStartElement("Relationships", P + "relationships");
        for (int i = 0; i < idTypeTarget.Length; i += 2) { x.WriteStartElement("Relationship", P + "relationships"); x.WriteAttributeString("Id", "rId" + (i / 2 + 1)); x.WriteAttributeString("Type", idTypeTarget[i]); x.WriteAttributeString("Target", idTypeTarget[i + 1]); x.WriteEndElement(); }
        x.WriteEndElement();
    });
    static void Value(XmlWriter x, string at, object v, int style)
    {
        string s = style == 0 ? null : style.ToString();
        if (v == null) { if (s != null) El(x, "c", "r", at, "s", s); return; }
        if (v is double d) { Start(x, "c", "r", at, "s", s); x.WriteElementString("v", M, N(d)); x.WriteEndElement(); return; }
        if (v is bool b) { Start(x, "c", "r", at, "s", s, "t", "b"); x.WriteElementString("v", M, b ? "1" : "0"); x.WriteEndElement(); return; }
        Start(x, "c", "r", at, "s", s, "t", "inlineStr"); Start(x, "is"); x.WriteStartElement("t", M);
        x.WriteAttributeString("xml", "space", null, "preserve"); x.WriteString((string)v); x.WriteEndElement(); x.WriteEndElement(); x.WriteEndElement();
    }
    public static void Write(Stream stream, IReadOnlyList<XSheet> sheets, IReadOnlyDictionary<string, string> marks)
    {
        List<string> formats = sheets.SelectMany(s => s.Columns).Select(c => c.Format).Where(f => !string.IsNullOrEmpty(f)).Distinct().ToList();
        using (var z = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            Part(z, "[Content_Types].xml", x =>
            {
                x.WriteStartElement("Types", P + "content-types");
                void T(string el, string k, string kv, string type) { x.WriteStartElement(el, P + "content-types"); x.WriteAttributeString(k, kv); x.WriteAttributeString("ContentType", type); x.WriteEndElement(); }
                const string S = "application/vnd.openxmlformats-officedocument.spreadsheetml.";
                T("Default", "Extension", "rels", "application/vnd.openxmlformats-package.relationships+xml"); T("Default", "Extension", "xml", "application/xml");
                T("Override", "PartName", "/xl/workbook.xml", S + "sheet.main+xml"); T("Override", "PartName", "/xl/styles.xml", S + "styles+xml");
                T("Override", "PartName", "/docProps/custom.xml", "application/vnd.openxmlformats-officedocument.custom-properties+xml");
                for (int i = 1; i <= sheets.Count; i++) { T("Override", "PartName", "/xl/worksheets/sheet" + i + ".xml", S + "worksheet+xml"); T("Override", "PartName", "/xl/tables/table" + i + ".xml", S + "table+xml"); }
                x.WriteEndElement();
            });
            Rels(z, "_rels/.rels", O + "relationships/officeDocument", "xl/workbook.xml", O + "relationships/custom-properties", "docProps/custom.xml");
            Part(z, "docProps/custom.xml", x =>
            {
                const string C = "http://schemas.openxmlformats.org/officeDocument/2006/custom-properties", V = "http://schemas.openxmlformats.org/officeDocument/2006/docPropsVTypes";
                x.WriteStartElement("Properties", C); int pid = 2;
                foreach (var m in marks) { x.WriteStartElement("property", C); x.WriteAttributeString("fmtid", "{D5CDD505-2E9C-101B-9397-08002B2CF9AE}"); x.WriteAttributeString("pid", (pid++).ToString()); x.WriteAttributeString("name", m.Key); x.WriteElementString("lpwstr", V, m.Value); x.WriteEndElement(); }
                x.WriteEndElement();
            });
            Part(z, "xl/workbook.xml", x =>
            {
                Start(x, "workbook"); Start(x, "sheets");
                for (int i = 1; i <= sheets.Count; i++) { Start(x, "sheet", "name", sheets[i - 1].Name, "sheetId", i.ToString()); x.WriteAttributeString("r", "id", R, "rId" + i); x.WriteEndElement(); }
                x.WriteEndElement(); x.WriteEndElement();
            });
            Rels(z, "xl/_rels/workbook.xml.rels", sheets.SelectMany((s, i) => new[] { R + "/worksheet", "worksheets/sheet" + (i + 1) + ".xml" }).Concat(new[] { R + "/styles", "styles.xml" }).ToArray());
            Part(z, "xl/styles.xml", x =>
            {
                Start(x, "styleSheet");
                if (formats.Count > 0) { Start(x, "numFmts", "count", formats.Count.ToString()); for (int i = 0; i < formats.Count; i++) El(x, "numFmt", "numFmtId", (164 + i).ToString(), "formatCode", formats[i]); x.WriteEndElement(); }
                Start(x, "fonts", "count", "2");
                Start(x, "font"); El(x, "sz", "val", "11"); El(x, "name", "val", "Calibri"); x.WriteEndElement();
                Start(x, "font"); El(x, "b"); El(x, "sz", "val", "14"); El(x, "name", "val", "Calibri"); x.WriteEndElement(); x.WriteEndElement();
                Start(x, "fills", "count", "2"); foreach (string f in new[] { "none", "gray125" }) { Start(x, "fill"); El(x, "patternFill", "patternType", f); x.WriteEndElement(); } x.WriteEndElement();
                Start(x, "borders", "count", "1"); El(x, "border"); x.WriteEndElement();
                Start(x, "cellStyleXfs", "count", "1"); El(x, "xf"); x.WriteEndElement();
                Start(x, "cellXfs", "count", (3 + formats.Count).ToString()); El(x, "xf"); El(x, "xf", "fontId", "1", "applyFont", "1");
                Start(x, "xf", "applyAlignment", "1"); El(x, "alignment", "vertical", "top", "wrapText", "1"); x.WriteEndElement();
                for (int i = 0; i < formats.Count; i++) El(x, "xf", "numFmtId", (164 + i).ToString(), "applyNumberFormat", "1");
                x.WriteEndElement(); x.WriteEndElement();
            });
            for (int n = 1; n <= sheets.Count; n++)
            {
                XSheet s = sheets[n - 1]; int cols = s.Columns.Count, last = Header + Math.Max(1, s.Rows.Count); string span = "A" + Header + ":" + Col(cols) + last;
                Rels(z, "xl/worksheets/_rels/sheet" + n + ".xml.rels", R + "/table", "../tables/table" + n + ".xml");
                Part(z, "xl/worksheets/sheet" + n + ".xml", x =>
                {
                    Start(x, "worksheet"); Start(x, "sheetViews"); Start(x, "sheetView", "workbookViewId", "0");
                    El(x, "pane", "ySplit", Header.ToString(), "topLeftCell", "A" + (Header + 1), "activePane", "bottomLeft", "state", "frozen"); x.WriteEndElement(); x.WriteEndElement();
                    Start(x, "cols"); for (int c = 1; c <= cols; c++) El(x, "col", "min", c.ToString(), "max", c.ToString(), "width", N(s.Columns[c - 1].Width), "customWidth", "1"); x.WriteEndElement();
                    Start(x, "sheetData");
                    Start(x, "row", "r", "1"); Value(x, "A1", s.Title, 1); x.WriteEndElement(); Start(x, "row", "r", "2"); Value(x, "A2", s.Description, 0); x.WriteEndElement();
                    Start(x, "row", "r", Header.ToString()); for (int c = 1; c <= cols; c++) Value(x, Col(c) + Header, s.Columns[c - 1].Header, 2); x.WriteEndElement();
                    for (int r = 0; r < Math.Max(1, s.Rows.Count); r++)
                    {
                        Start(x, "row", "r", (Header + 1 + r).ToString());
                        for (int c = 1; c <= cols; c++) { string f = s.Columns[c - 1].Format; Value(x, Col(c) + (Header + 1 + r), r < s.Rows.Count ? s.Rows[r][c - 1] : null, string.IsNullOrEmpty(f) ? 0 : 3 + formats.IndexOf(f)); }
                        x.WriteEndElement();
                    }
                    x.WriteEndElement();
                    var lists = s.Columns.Select((c, i) => (c.Choices, i + 1)).Where(c => c.Item1 != null).ToList();
                    if (lists.Count > 0) { Start(x, "dataValidations", "count", lists.Count.ToString()); foreach (var l in lists) { Start(x, "dataValidation", "type", "list", "allowBlank", "1", "showErrorMessage", "1", "sqref", Col(l.Item2) + (Header + 1) + ":" + Col(l.Item2) + last); x.WriteElementString("formula1", M, "\"" + l.Item1 + "\""); x.WriteEndElement(); } x.WriteEndElement(); }
                    Start(x, "tableParts", "count", "1"); x.WriteStartElement("tablePart", M); x.WriteAttributeString("r", "id", R, "rId1"); x.WriteEndElement(); x.WriteEndElement(); x.WriteEndElement();
                });
                Part(z, "xl/tables/table" + n + ".xml", x =>
                {
                    Start(x, "table", "id", n.ToString(), "name", s.Table, "displayName", s.Table, "ref", span); El(x, "autoFilter", "ref", span);
                    Start(x, "tableColumns", "count", cols.ToString()); for (int c = 1; c <= cols; c++) El(x, "tableColumn", "id", c.ToString(), "name", s.Columns[c - 1].Header.Replace("\n", "_x000a_")); x.WriteEndElement();
                    El(x, "tableStyleInfo", "name", "TableStyleMedium2", "showRowStripes", "1"); x.WriteEndElement();
                });
            }
        }
    }
}
