using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml;
using mbi.platform.editing;
using mbi.platform.projects;

namespace mbi.project.file
{
    /// <summary>A sheet to write: its cells, its tables and how it looks. It holds no name of a product.</summary>
    internal sealed class SheetToWrite
    {
        internal readonly string Name;
        internal readonly SortedDictionary<int, SortedDictionary<int, CellToWrite>> Rows = new SortedDictionary<int, SortedDictionary<int, CellToWrite>>();
        internal readonly List<TableToWrite> Tables = new List<TableToWrite>();
        internal readonly SortedDictionary<int, double> Widths = new SortedDictionary<int, double>();

        // Lists to choose from in a cell, with the range each stands on.
        internal readonly List<(SheetRange Range, string Choices)> Lists = new List<(SheetRange, string)>();

        // The rows that stay in view, from the top; 0 for none.
        internal int FrozenRows;

        // The page: null leaves it as Excel sets a new sheet's.
        internal ResultPageSetup Page;

        // The row every printed page repeats; 0 for none.
        internal int RepeatedRow;

        internal SheetToWrite(string name) => Name = name;

        internal readonly PrintedSheet Printed;
        internal readonly string Mark;

        internal SheetToWrite(PrintedSheetPlan plan) : this(plan.SheetName)
        {
            Printed = plan.Sheet;
            Mark = plan.Mark;
            for (int c = 0; c < Printed.ColumnsMm.Count; c++) Widths.Add(c + 1, PrintedSheet.ColumnWidth(Printed.ColumnsMm[c]));
            for (int r = 1; r <= Printed.RowsMm.Count; r++) Rows.Add(r, new SortedDictionary<int, CellToWrite>());
            foreach (PrintedCell source in Printed.Cells)
            {
                SheetRange range = source.Range;
                for (int r = range.FirstRow; r <= range.LastRow; r++)
                {
                    for (int c = range.FirstColumn; c <= range.LastColumn; c++)
                    {
                        CellToWrite cell = this[r, c];
                        if (r == range.FirstRow && c == range.FirstColumn) cell.Value = source.Value;
                        cell.Format = source.Value.Kind == CellKind.Text ? ResultColumn.TextFormat : source.NumberFormat;
                        cell.Wraps = source.Wraps;
                        cell.Style.Font = (Printed.Font, source.Points);
                        cell.Style.Alignment = source.Alignment;
                        cell.Style.Border = (c == range.FirstColumn ? source.Left : PrintedBorder.None, c == range.LastColumn ? source.Right : PrintedBorder.None,
                                             r == range.FirstRow ? source.Top : PrintedBorder.None, r == range.LastRow ? source.Bottom : PrintedBorder.None);
                    }
                }
            }
        }

        internal CellToWrite this[int row, int column]
        {
            get
            {
                SortedDictionary<int, CellToWrite> cells;
                if (!Rows.TryGetValue(row, out cells)) Rows.Add(row, cells = new SortedDictionary<int, CellToWrite>());
                CellToWrite cell;
                if (!cells.TryGetValue(column, out cell)) cells.Add(column, cell = new CellToWrite());
                return cell;
            }
        }

        internal void Format(SheetRange range, string format)
        {
            for (int row = range.FirstRow; row <= range.LastRow; row++)
                for (int column = range.FirstColumn; column <= range.LastColumn; column++) this[row, column].Format = format;
        }
    }

    internal sealed class CellToWrite
    {
        internal CellValue Value;
        internal CellStyle Style;
        internal int StyleId;

        // Excel's code of its number format, in English; null for General.
        internal string Format { get => Style.Format; set => Style.Format = value; }

        // Whether the text breaks into lines in the cell.
        internal bool Wraps { get => Style.Wraps; set => Style.Wraps = value; }

        // A number in a table's totals row: Excel keeps it as a formula there, and as text when it is a number alone. It has at most the digits a
        // formula holds (WorkbookWriter.InFormula).
        internal bool IsTotal;
    }

    internal struct CellStyle : IEquatable<CellStyle>
    {
        internal string Format;
        internal bool Wraps;
        internal (string Name, double Points) Font;
        internal PrintedAlignment Alignment;
        internal (PrintedBorder Left, PrintedBorder Right, PrintedBorder Top, PrintedBorder Bottom) Border;

        /// <summary>Cells share a workbook style when all their formatting agrees.</summary>
        public bool Equals(CellStyle other) => Format == other.Format && Wraps == other.Wraps && Font == other.Font
            && Alignment == other.Alignment && Border == other.Border;

        /// <summary>Whether the object describes the same formatting.</summary>
        public override bool Equals(object obj) => obj is CellStyle other && Equals(other);

        /// <summary>Hashes the formatting for the workbook's style lookup.</summary>
        public override int GetHashCode() => (Format, Wraps, Font, Alignment, Border).GetHashCode();
    }

    internal sealed class TableToWrite
    {
        internal string Name;

        // Its header and its body, at least one row of it, without the totals row, which stands under them.
        internal SheetRange Range;

        internal string[] Columns;

        // Each column's number format, null for none of its own. A row typed under the table in Excel takes them, so that a mark such as 1-01
        // typed there stays one and does not become a date (measured in Excel 16, 2026-12-26).
        internal string[] Formats;

        internal bool HasTotals;
    }

    /// <summary>
    /// Writes an .xlsx file with no Excel, in the forms Excel 16 itself writes (#1956, section 4.8 of its design). The same sheets give
    /// the same bytes on any day, in one version of .NET; another packs them to other sizes.
    /// </summary>
    internal static class WorkbookWriter
    {
        private const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main", Office = "http://schemas.openxmlformats.org/officeDocument/2006/",
            Package = "http://schemas.openxmlformats.org/package/2006/", Links = Office + "relationships";

        // The formats Excel numbers itself; a file's own start at 164.
        private const int TextFormat = 49, FirstOwnFormat = 164;

        // The number Excel gives the text format where a table's column has it, though not where a cell has.
        private const int TextFormatOfColumn = 30;

        // A width in characters, as Excel's column width is, takes five pixels more in the file: 5/7 of Calibri's digit.
        private const double Padding = 0.7109375;

        internal static byte[] Write(IReadOnlyList<SheetToWrite> sheets, IReadOnlyList<KeyValuePair<string, object>> properties, bool date1904, string data = null)
        {
            var styles = new List<CellStyle> { default };
            var ids = new Dictionary<CellStyle, int> { [default] = 0 };
            foreach (CellToWrite cell in sheets.SelectMany(s => s.Rows.Values).SelectMany(r => r.Values))
            {
                if (!ids.TryGetValue(cell.Style, out cell.StyleId))
                {
                    cell.StyleId = styles.Count;
                    ids.Add(cell.Style, cell.StyleId);
                    styles.Add(cell.Style);
                }
            }

            List<string> ofColumns = sheets.SelectMany(s => s.Tables).SelectMany(t => t.Formats).Where(f => f != null).Distinct(StringComparer.Ordinal).ToList();

            using (var file = new MemoryStream())
            {
                using (var zip = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
                {
                    int tables = sheets.Sum(s => s.Tables.Count);
                    Part(zip, "[Content_Types].xml", x => ContentTypes(x, sheets.Count, tables, data != null));
                    Relationships(zip, "_rels/.rels", (Links + "/officeDocument", "xl/workbook.xml"), (Links + "/custom-properties", "docProps/custom.xml"));
                    Part(zip, "docProps/custom.xml", x => Properties(x, properties));
                    Part(zip, "xl/workbook.xml", x => Workbook(x, sheets, date1904));
                    Relationships(zip, "xl/_rels/workbook.xml.rels", Enumerable.Range(1, sheets.Count).Select(n => (Links + "/worksheet", "worksheets/sheet" + Text(n) + ".xml"))
                                                                               .Concat(new[] { (Links + "/styles", "styles.xml") })
                                                                               .Concat(new[] { (Links + "/customXml", "../customXml/item1.xml") }.Take(data == null ? 0 : 1)).ToArray());
                    if (data != null) ProductData(zip, data);
                    Part(zip, "xl/styles.xml", x => Styles(x, styles, ofColumns));
                    int table = 0;
                    for (int n = 0; n < sheets.Count; n++)
                    {
                        SheetToWrite sheet = sheets[n];
                        string name = "sheet" + Text(n + 1) + ".xml";
                        Part(zip, "xl/worksheets/" + name, x => Sheet(x, sheet, n == 0));
                        if (sheet.Tables.Count == 0) continue;
                        int first = table;
                        Relationships(zip, "xl/worksheets/_rels/" + name + ".rels", sheet.Tables.Select((t, i) => (Links + "/table", "../tables/table" + Text(first + i + 1) + ".xml")).ToArray());
                        foreach (TableToWrite t in sheet.Tables)
                        {
                            int id = ++table;
                            Part(zip, "xl/tables/table" + Text(id) + ".xml", x => Table(x, t, sheet, id, ofColumns));
                        }
                    }
                }
                return file.ToArray();
            }
        }

        private static void ContentTypes(XmlWriter x, int sheets, int tables, bool hasData)
        {
            const string Types = Package + "content-types", Sheet = "application/vnd.openxmlformats-officedocument.spreadsheetml.";
            x.WriteStartElement("Types", Types);
            Action<string, string, string, string> type = (element, key, value, content) =>
            {
                x.WriteStartElement(element, Types);
                x.WriteAttributeString(key, value);
                x.WriteAttributeString("ContentType", content);
                x.WriteEndElement();
            };
            type("Default", "Extension", "rels", "application/vnd.openxmlformats-package.relationships+xml");
            type("Default", "Extension", "xml", "application/xml");
            if (hasData) type("Override", "PartName", "/customXml/itemProps1.xml", "application/vnd.openxmlformats-officedocument.customXmlProperties+xml");
            type("Override", "PartName", "/xl/workbook.xml", Sheet + "sheet.main+xml");
            type("Override", "PartName", "/xl/styles.xml", Sheet + "styles+xml");
            type("Override", "PartName", "/docProps/custom.xml", "application/vnd.openxmlformats-officedocument.custom-properties+xml");
            for (int n = 1; n <= sheets; n++) type("Override", "PartName", "/xl/worksheets/sheet" + Text(n) + ".xml", Sheet + "worksheet+xml");
            for (int n = 1; n <= tables; n++) type("Override", "PartName", "/xl/tables/table" + Text(n) + ".xml", Sheet + "table+xml");
            x.WriteEndElement();
        }

        private static void Properties(XmlWriter x, IReadOnlyList<KeyValuePair<string, object>> properties)
        {
            const string Custom = Office + "custom-properties", Types = Office + "docPropsVTypes";
            x.WriteStartElement("Properties", Custom);
            for (int i = 0; i < properties.Count; i++)
            {
                x.WriteStartElement("property", Custom);
                x.WriteAttributeString("fmtid", "{D5CDD505-2E9C-101B-9397-08002B2CF9AE}");
                x.WriteAttributeString("pid", Text(i + 2));
                x.WriteAttributeString("name", properties[i].Key);
                if (properties[i].Value is int number) x.WriteElementString("i4", Types, Text(number));
                else x.WriteElementString("lpwstr", Types, Encoded((string)properties[i].Value));
                x.WriteEndElement();
            }
            x.WriteEndElement();
        }

        private static void Workbook(XmlWriter x, IReadOnlyList<SheetToWrite> sheets, bool date1904)
        {
            Start(x, "workbook");
            if (date1904) Element(x, "workbookPr", "date1904", "1");
            Start(x, "bookViews");
            Element(x, "workbookView");
            x.WriteEndElement();
            Start(x, "sheets");
            for (int n = 1; n <= sheets.Count; n++)
            {
                Start(x, "sheet", "name", sheets[n - 1].Name, "sheetId", Text(n));
                x.WriteAttributeString("r", "id", Links, "rId" + Text(n));
                x.WriteEndElement();
            }
            x.WriteEndElement();
            if (sheets.Any(s => s.RepeatedRow > 0 || s.Printed != null))
            {
                Start(x, "definedNames");
                for (int n = 0; n < sheets.Count; n++)
                {
                    SheetToWrite sheet = sheets[n];
                    string prefix = "'" + sheet.Name.Replace("'", "''") + "'!";
                    if (sheet.Printed != null)
                    {
                        Start(x, "definedName", "name", PrintedSheetMark.Name, "localSheetId", Text(n), "hidden", "1");
                        x.WriteString("\"" + sheet.Mark.Replace("\"", "\"\"") + "\"");
                        x.WriteEndElement();
                        Start(x, "definedName", "name", "_xlnm.Print_Area", "localSheetId", Text(n));
                        x.WriteString(prefix + "$A$1:" + Place(sheet.Printed.RowsMm.Count, sheet.Printed.ColumnsMm.Count, true));
                        x.WriteEndElement();
                    }
                    if (sheet.RepeatedRow == 0) continue;
                    Start(x, "definedName", "name", "_xlnm.Print_Titles", "localSheetId", Text(n));
                    string row = "$" + Text(sheets[n].RepeatedRow);
                    x.WriteString(prefix + row + ":" + row);
                    x.WriteEndElement();
                }
                x.WriteEndElement();
            }
            x.WriteEndElement();
        }

        private static void Styles(XmlWriter x, List<CellStyle> styles, List<string> ofColumns)
        {
            List<string> own = styles.Select(s => s.Format).Concat(ofColumns).Where(f => f != null && f != ResultColumn.TextFormat).Distinct(StringComparer.Ordinal).ToList();
            Start(x, "styleSheet");
            if (own.Count > 0)
            {
                Start(x, "numFmts", "count", Text(own.Count));
                for (int i = 0; i < own.Count; i++) Element(x, "numFmt", "numFmtId", Text(FirstOwnFormat + i), "formatCode", own[i]);
                x.WriteEndElement();
            }
            var fonts = styles.Select(s => s.Font).Distinct().ToList();
            Start(x, "fonts", "count", Text(fonts.Count));
            Start(x, "font");
            Element(x, "sz", "val", "11");
            Element(x, "name", "val", "Calibri");
            Element(x, "family", "val", "2");
            x.WriteEndElement();
            foreach (var font in fonts.Skip(1))
            {
                Start(x, "font");
                Element(x, "sz", "val", Number(font.Points));
                Element(x, "name", "val", font.Name);
                x.WriteEndElement();
            }
            x.WriteEndElement();
            Start(x, "fills", "count", "2");
            foreach (string pattern in new[] { "none", "gray125" })
            {
                Start(x, "fill");
                Element(x, "patternFill", "patternType", pattern);
                x.WriteEndElement();
            }
            x.WriteEndElement();
            var borders = styles.Select(s => s.Border).Distinct().ToList();
            Start(x, "borders", "count", Text(borders.Count));
            Element(x, "border");
            foreach (var border in borders.Skip(1))
            {
                Start(x, "border");
                Side(x, "left", border.Left);
                Side(x, "right", border.Right);
                Side(x, "top", border.Top);
                Side(x, "bottom", border.Bottom);
                x.WriteEndElement();
            }
            x.WriteEndElement();
            Start(x, "cellStyleXfs", "count", "1");
            Element(x, "xf", "numFmtId", "0", "fontId", "0", "fillId", "0", "borderId", "0");
            x.WriteEndElement();
            Start(x, "cellXfs", "count", Text(styles.Count));
            foreach (CellStyle style in styles)
            {
                string format = style.Format;
                int id = format == null ? 0 : format == ResultColumn.TextFormat ? TextFormat : FirstOwnFormat + own.IndexOf(format);
                int font = fonts.IndexOf(style.Font), border = borders.IndexOf(style.Border);
                Start(x, "xf", "numFmtId", Text(id), "fontId", Text(font), "fillId", "0", "borderId", Text(border), "xfId", "0",
                      "applyNumberFormat", id == 0 ? null : "1", "applyFont", font == 0 ? null : "1", "applyBorder", border == 0 ? null : "1",
                      "applyAlignment", style.Wraps || font != 0 ? "1" : null);
                if (font != 0)
                {
                    string horizontal = style.Alignment == PrintedAlignment.Centre ? "center" : style.Alignment == PrintedAlignment.Right ? "right" : "left";
                    Element(x, "alignment", "horizontal", horizontal, "vertical", "center", style.Wraps ? "wrapText" : "shrinkToFit", "1");
                }
                else if (style.Wraps) Element(x, "alignment", "wrapText", "1");
                x.WriteEndElement();
            }
            x.WriteEndElement();
            Start(x, "cellStyles", "count", "1");
            Element(x, "cellStyle", "name", "Normal", "xfId", "0", "builtinId", "0");
            x.WriteEndElement();
            Start(x, "dxfs", "count", Text(ofColumns.Count));
            foreach (string format in ofColumns)
            {
                Start(x, "dxf");
                Element(x, "numFmt", "numFmtId", Text(format == ResultColumn.TextFormat ? TextFormatOfColumn : FirstOwnFormat + own.IndexOf(format)), "formatCode", format);
                x.WriteEndElement();
            }
            x.WriteEndElement();
            x.WriteEndElement();
        }

        private static void Side(XmlWriter x, string side, PrintedBorder line)
        {
            if (line == PrintedBorder.None) return;
            Start(x, side, "style", line == PrintedBorder.Thin ? "thin" : "medium");
            Element(x, "color", "rgb", line == PrintedBorder.Thin ? "FF8C8C8C" : "FF000000");
            x.WriteEndElement();
        }

        // The elements stand in the order the format asks for.
        private static void Sheet(XmlWriter x, SheetToWrite sheet, bool isFirst)
        {
            PrintedSheet printed = sheet.Printed;
            Start(x, "worksheet");
            if (sheet.Page != null && sheet.Page.FitToPageWidth)
            {
                Start(x, "sheetPr");
                Element(x, "pageSetUpPr", "fitToPage", "1");
                x.WriteEndElement();
            }
            Start(x, "sheetViews");
            Start(x, "sheetView", "tabSelected", isFirst ? "1" : null, "workbookViewId", "0", "rightToLeft", "0",
                  "showGridLines", printed == null ? null : "0");
            if (sheet.FrozenRows > 0)
            {
                string under = "A" + Text(sheet.FrozenRows + 1);
                Element(x, "pane", "ySplit", Text(sheet.FrozenRows), "topLeftCell", under, "activePane", "bottomLeft", "state", "frozen");
                Element(x, "selection", "pane", "bottomLeft", "activeCell", under, "sqref", under);
            }
            x.WriteEndElement();
            x.WriteEndElement();
            if (sheet.Widths.Count > 0)
            {
                Start(x, "cols");
                foreach (KeyValuePair<int, double> width in sheet.Widths)
                    Element(x, "col", "min", Text(width.Key), "max", Text(width.Key), "width", Number(width.Value + Padding), "customWidth", "1");
                x.WriteEndElement();
            }
            Start(x, "sheetData");
            foreach (KeyValuePair<int, SortedDictionary<int, CellToWrite>> row in sheet.Rows)
            {
                Start(x, "row", "r", Text(row.Key));
                if (printed != null)
                {
                    x.WriteAttributeString("ht", Number(Math.Min(409.5, PrintedSheet.RowPoints(printed.RowsMm[row.Key - 1]))));
                    x.WriteAttributeString("customHeight", "1");
                }
                foreach (KeyValuePair<int, CellToWrite> cell in row.Value) Cell(x, Place(row.Key, cell.Key), cell.Value);
                x.WriteEndElement();
            }
            x.WriteEndElement();
            if (printed != null)
            {
                var merged = printed.Cells.Select(c => c.Range).Where(r => r.FirstRow != r.LastRow || r.FirstColumn != r.LastColumn).ToList();
                if (merged.Count > 0)
                {
                    Start(x, "mergeCells", "count", Text(merged.Count));
                    foreach (SheetRange range in merged) Element(x, "mergeCell", "ref", Place(range));
                    x.WriteEndElement();
                }
            }
            if (sheet.Lists.Count > 0)
            {
                Start(x, "dataValidations", "count", Text(sheet.Lists.Count));
                foreach ((SheetRange range, string choices) in sheet.Lists)
                {
                    Start(x, "dataValidation", "type", "list", "errorStyle", "warning", "allowBlank", "1", "showInputMessage", "1", "showErrorMessage", "1", "sqref", Place(range));
                    x.WriteElementString("formula1", Main, "\"" + choices.Replace("\"", "\"\"") + "\"");
                    x.WriteEndElement();
                }
                x.WriteEndElement();
            }
            if (sheet.Page != null)
            {
                Element(x, "pageMargins", "left", "0.7", "right", "0.7", "top", "0.75", "bottom", "0.75", "header", "0.3", "footer", "0.3");
                Element(x, "pageSetup", "fitToHeight", sheet.Page.FitToPageWidth ? "0" : null, "orientation", sheet.Page.Orientation == ResultOrientation.Landscape ? "landscape" : "portrait");
            }
            if (printed != null)
            {
                Element(x, "pageMargins", "left", Number(printed.LeftMm / 25.4), "right", "0", "top", Number(printed.TopMm / 25.4), "bottom", "0", "header", "0", "footer", "0");
                Element(x, "pageSetup", "paperSize", "9", "orientation", "portrait", "scale", Text(printed.PrintPercent));
                int count = printed.PageRows.Count - 1;
                if (count > 0)
                {
                    Start(x, "rowBreaks", "count", Text(count), "manualBreakCount", Text(count));
                    int last = 0;
                    foreach (int rows in printed.PageRows.Take(count))
                    {
                        last += rows;
                        Element(x, "brk", "id", Text(last), "max", "16383", "man", "1");
                    }
                    x.WriteEndElement();
                }
            }
            if (sheet.Tables.Count > 0)
            {
                Start(x, "tableParts", "count", Text(sheet.Tables.Count));
                for (int i = 1; i <= sheet.Tables.Count; i++)
                {
                    Start(x, "tablePart");
                    x.WriteAttributeString("r", "id", Links, "rId" + Text(i));
                    x.WriteEndElement();
                }
                x.WriteEndElement();
            }
            x.WriteEndElement();
        }

        private static void Cell(XmlWriter x, string place, CellToWrite cell)
        {
            string s = cell.StyleId == 0 ? null : Text(cell.StyleId);
            CellValue value = cell.Value;
            switch (value.Kind)
            {
                case CellKind.Number:
                    Start(x, "c", "r", place, "s", s);
                    if (cell.IsTotal) x.WriteElementString("f", Main, FormulaText(value.Number));
                    x.WriteElementString("v", Main, Number(value.Number));
                    x.WriteEndElement();
                    break;
                case CellKind.Boolean:
                    Start(x, "c", "r", place, "s", s, "t", "b");
                    x.WriteElementString("v", Main, value.Boolean ? "1" : "0");
                    x.WriteEndElement();
                    break;
                case CellKind.Error:
                    Start(x, "c", "r", place, "s", s, "t", "e");
                    x.WriteElementString("v", Main, ErrorName(value.ErrorCode));
                    x.WriteEndElement();
                    break;
                case CellKind.Text:
                    // In the cell itself, where nothing reads it as a formula, a number or a date.
                    Start(x, "c", "r", place, "s", s, "t", "inlineStr");
                    Start(x, "is");
                    Start(x, "t");
                    x.WriteAttributeString("xml", "space", null, "preserve");
                    x.WriteString(Encoded(value.Text));
                    x.WriteEndElement();
                    x.WriteEndElement();
                    x.WriteEndElement();
                    break;
                default:
                    if (s != null) Element(x, "c", "r", place, "s", s);
                    break;
            }
        }

        private static void Table(XmlWriter x, TableToWrite table, SheetToWrite sheet, int id, List<string> ofColumns)
        {
            SheetRange body = table.Range;
            int totalsRow = body.LastRow + 1;
            Start(x, "table", "id", Text(id), "name", table.Name, "displayName", table.Name,
                  "ref", Place(table.HasTotals ? new SheetRange(body.FirstRow, totalsRow, body.FirstColumn, body.LastColumn) : body),
                  "totalsRowCount", table.HasTotals ? "1" : null, "totalsRowShown", table.HasTotals ? null : "0");
            Element(x, "autoFilter", "ref", Place(body));
            Start(x, "tableColumns", "count", Text(table.Columns.Length));
            for (int i = 0; i < table.Columns.Length; i++)
            {
                CellValue total = table.HasTotals ? sheet[totalsRow, body.FirstColumn + i].Value : CellValue.Empty;
                Start(x, "tableColumn", "id", Text(i + 1), "name", Encoded(table.Columns[i], true),
                      "totalsRowLabel", total.Kind == CellKind.Text ? Encoded(total.Text, true) : null, "totalsRowFunction", total.Kind == CellKind.Number ? "custom" : null,
                      "dataDxfId", table.Formats[i] == null ? null : Text(ofColumns.IndexOf(table.Formats[i])));
                if (total.Kind == CellKind.Number) x.WriteElementString("totalsRowFormula", Main, FormulaText(total.Number));
                x.WriteEndElement();
            }
            x.WriteEndElement();
            Element(x, "tableStyleInfo", "name", "TableStyleMedium2", "showFirstColumn", "0", "showLastColumn", "0", "showRowStripes", "1", "showColumnStripes", "0");
            x.WriteEndElement();
        }

        // ---- the parts and their words

        private static void ProductData(ZipArchive zip, string data)
        {
            var entry = zip.CreateEntry("customXml/item1.xml", CompressionLevel.Optimal);
            entry.LastWriteTime = new DateTimeOffset(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);
            using (var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false))) writer.Write(ProjectDocument.WithoutDeclaration(data));
            Relationships(zip, "customXml/_rels/item1.xml.rels", (Links + "/customXmlProps", "itemProps1.xml"));
            Part(zip, "customXml/itemProps1.xml", x =>
            {
                const string ns = "http://schemas.openxmlformats.org/officeDocument/2006/customXml";
                x.WriteStartElement("ds", "datastoreItem", ns);
                x.WriteAttributeString("ds", "itemID", ns, "{795C3A27-96B4-4430-B457-967A84765B2B}");
                x.WriteStartElement("ds", "schemaRefs", ns);
                x.WriteStartElement("ds", "schemaRef", ns);
                x.WriteAttributeString("ds", "uri", ns, ProjectDocument.Namespace);
                x.WriteEndElement();
                x.WriteEndElement();
                x.WriteEndElement();
            });
        }

        private static void Part(ZipArchive zip, string name, Action<XmlWriter> write)
        {
            ZipArchiveEntry entry = zip.CreateEntry(name, CompressionLevel.Optimal);
            entry.LastWriteTime = new DateTimeOffset(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);
            using (Stream stream = entry.Open())
            using (XmlWriter x = XmlWriter.Create(stream, new XmlWriterSettings { Encoding = new UTF8Encoding(false), NewLineHandling = NewLineHandling.None }))
            {
                x.WriteStartDocument(true);
                write(x);
            }
        }

        private static void Relationships(ZipArchive zip, string part, params (string Type, string Target)[] links) => Part(zip, part, x =>
        {
            const string Of = Package + "relationships";
            x.WriteStartElement("Relationships", Of);
            for (int i = 0; i < links.Length; i++)
            {
                x.WriteStartElement("Relationship", Of);
                x.WriteAttributeString("Id", "rId" + Text(i + 1));
                x.WriteAttributeString("Type", links[i].Type);
                x.WriteAttributeString("Target", links[i].Target);
                x.WriteEndElement();
            }
            x.WriteEndElement();
        });

        // An element with its attributes, each a name and a value; one whose value is null is left out.
        private static void Start(XmlWriter x, string name, params string[] attributes)
        {
            x.WriteStartElement(name, Main);
            for (int i = 0; i < attributes.Length; i += 2)
                if (attributes[i + 1] != null) x.WriteAttributeString(attributes[i], attributes[i + 1]);
        }

        private static void Element(XmlWriter x, string name, params string[] attributes)
        {
            Start(x, name, attributes);
            x.WriteEndElement();
        }

        private static string Text(int number) => number.ToString(CultureInfo.InvariantCulture);

        // Enough digits for every number to read back as itself. A shorter text can be proven only by reading it back, and .NET Framework
        // reads some numbers one bit off.
        internal static string Number(double value) => value.ToString("G17", CultureInfo.InvariantCulture);

        // In a formula Excel reads 15 digits of a number and cuts off the rest, without rounding: 1908.0999999999999, which is 1908.1 with every
        // digit it has, would be another number there (measured in Excel 16, 2026-12-26).
        private static string FormulaText(double value) => value.ToString("G15", CultureInfo.InvariantCulture);

        /// <summary>A number as Excel has it once it stood in a formula.</summary>
        internal static double InFormula(double value)
        {
            double held;
            return double.TryParse(FormulaText(value), NumberStyles.Float, CultureInfo.InvariantCulture, out held) && !double.IsInfinity(held) ? held : value;
        }

        // Excel itself writes the newer errors, such as #SPILL!, as #VALUE! in a file.
        private static string ErrorName(int code)
        {
            string name = ExcelErrors.NameOf(code);
            return new[] { "#NULL!", "#DIV/0!", "#VALUE!", "#REF!", "#NAME?", "#NUM!", "#N/A", "#GETTING_DATA" }.Contains(name) ? name : "#VALUE!";
        }

        // What XML cannot hold, and what would read as one of these escapes, as _xHHHH_. In an attribute a line break and a tab too, since
        // XML makes them spaces there.
        internal static string Encoded(string text, bool attribute = false)
        {
            StringBuilder encoded = null;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                bool pair = char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]);
                bool plain = c >= ' ' ? (!char.IsSurrogate(c) || pair) && c < '\uFFFE' && !(c == '_' && IsEscape(text, i)) : !attribute && (c == '\n' || c == '\t');
                if (!plain && encoded == null) encoded = new StringBuilder(text, 0, i, text.Length + 16);
                if (!plain) encoded.Append("_x").Append(((int)c).ToString("X4", CultureInfo.InvariantCulture)).Append('_');
                else encoded?.Append(c);
                if (!pair) continue;
                i++;
                encoded?.Append(text[i]);
            }
            return encoded == null ? text : encoded.ToString();
        }

        // The start of an escape is enough. What follows it may be written as an escape of its own, and the underscore that opens that one
        // would close this one.
        private static bool IsEscape(string text, int at) => at + 5 < text.Length && text[at + 1] == 'x' && text.Substring(at + 2, 4).All(c => Uri.IsHexDigit(c));

        private static string Place(int row, int column, bool absolute = false)
        {
            string letters = string.Empty;
            for (; column > 0; column = (column - 1) / 26) letters = (char)('A' + (column - 1) % 26) + letters;
            return absolute ? "$" + letters + "$" + Text(row) : letters + Text(row);
        }

        private static string Place(SheetRange range) => Place(range.FirstRow, range.FirstColumn) + ":" + Place(range.LastRow, range.LastColumn);
    }
}
