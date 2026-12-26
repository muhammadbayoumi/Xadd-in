using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using mbi.platform.editing;

namespace mbi.project.file
{
    /// <summary>A table of a workbook as its file holds it.</summary>
    internal sealed class WorkbookTable
    {
        internal string Name;
        internal string[] Headers;

        // The sheet row the table's headers stand in, or would where the user hid them.
        internal int HeaderRow;

        // Its range in the sheet: the first and the last row of its body, and its first column.
        internal int FirstRow, LastRow, FirstColumn;

        // The rows that hold something, by their sheet row.
        internal readonly Dictionary<int, CellValue[]> Filled = new Dictionary<int, CellValue[]>();

        internal readonly List<(int SheetRow, int Column, UnreadReason Reason)> Unread = new List<(int, int, UnreadReason)>();
    }

    /// <summary>What a workbook's file holds, as far as a project asks.</summary>
    internal sealed class WorkbookContent
    {
        internal readonly Dictionary<string, WorkbookTable> Tables = new Dictionary<string, WorkbookTable>(StringComparer.OrdinalIgnoreCase);
        internal readonly Dictionary<string, string> Properties = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        internal bool Date1904;
    }

    /// <summary>
    /// Reads tables out of an .xlsx file, whether Excel or another program wrote it (#1956, section 4.8 of its design). It knows the
    /// format and no product: which tables are wanted is asked.
    /// </summary>
    internal static class WorkbookReader
    {
        private const int LastRow = 1048576, LastColumn = 16384;

        // The error a cell holds in the table when its value could not be read: #N/A, "no value is available".
        private static readonly CellValue NotAvailable = CellValue.FromError(2042);

        // A date, with its time or without, or a time alone.
        private static readonly string[] DateForms = { "yyyy-MM-dd", "yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF", "HH:mm", "HH:mm:ss.FFFFFFF" };

        // A character the format writes as _xHHHH_: a line break in a header, a carriage return in a text, and the underscore of a text
        // that looks like one of these.
        private static readonly Regex Escape = new Regex("_x([0-9A-Fa-f]{4})_", RegexOptions.CultureInvariant);

        internal static WorkbookContent Read(WorkbookPackage package, Func<string, bool> wanted)
        {
            var content = new WorkbookContent();
            IReadOnlyList<(string Id, string Type, string Target)> top = package.Links(string.Empty);
            string workbookPart = top.FirstOrDefault(l => l.Type == "officeDocument").Target;
            if (workbookPart == null) throw new FileRefusedException(FileOutcome.NotAWorkbook, "This file is not an .xlsx workbook.");
            if (workbookPart.EndsWith(".bin", StringComparison.OrdinalIgnoreCase))
                throw new FileRefusedException(FileOutcome.NotAWorkbook, "This is an .xlsb workbook. In Excel, save it as .xlsx, then open that file.");

            XElement workbook = package.Load(workbookPart);
            if (workbook.Name.LocalName != "workbook") throw new FileRefusedException(FileOutcome.NotAWorkbook, "This file is not an .xlsx workbook.");
            string date1904 = WorkbookPackage.Children(workbook, "workbookPr").Select(p => WorkbookPackage.Attribute(p, "date1904")).FirstOrDefault();
            content.Date1904 = date1904 == "1" || date1904 == "true";

            // The Strict form names this link customProperties, and the Transitional one custom-properties.
            string properties = top.FirstOrDefault(l => l.Type == "custom-properties" || l.Type == "customProperties").Target;
            if (properties != null)
            {
                foreach (XElement property in WorkbookPackage.Children(package.Load(properties), "property"))
                {
                    string name = WorkbookPackage.Attribute(property, "name"), value = property.Elements().FirstOrDefault()?.Value;
                    if (name != null && value != null) content.Properties[name] = Decoded(value);
                }
            }

            IReadOnlyList<(string Id, string Type, string Target)> links = package.Links(workbookPart);
            string stringsPart = links.FirstOrDefault(l => l.Type == "sharedStrings").Target;
            List<string> strings = null;
            foreach (XElement sheet in WorkbookPackage.Children(WorkbookPackage.Child(workbook, "sheets"), "sheet"))
            {
                // The link's id has a prefix; sheetId and name have none.
                string id = sheet.Attributes().FirstOrDefault(a => a.Name.LocalName == "id" && a.Name.NamespaceName.Length > 0)?.Value;
                (string Id, string Type, string Target) link = links.FirstOrDefault(l => l.Id == id);
                if (link.Target == null) throw FileRefusedException.Damaged("its sheet '" + WorkbookPackage.Attribute(sheet, "name") + "' is missing");
                if (link.Type != "worksheet") continue;

                List<WorkbookTable> tables = package.Links(link.Target).Where(l => l.Type == "table").Select(l => Table(package.Load(l.Target), wanted)).Where(t => t != null).ToList();
                if (tables.Count == 0) continue;
                foreach (WorkbookTable table in tables)
                {
                    if (content.Tables.ContainsKey(table.Name)) throw FileRefusedException.Damaged("two of its tables are named " + table.Name);
                    content.Tables.Add(table.Name, table);
                }
                if (strings == null)
                    strings = stringsPart == null ? new List<string>() : package.Stream(stringsPart, "sst", "si").Select(TextOf).ToList();
                ReadCells(package.Stream(link.Target, "sheetData", "row"), tables, strings, content.Date1904);
            }
            return content;
        }

        // A table's own part: its name, its range and its columns. Null when it is not wanted.
        private static WorkbookTable Table(XElement part, Func<string, bool> wanted)
        {
            string name = WorkbookPackage.Attribute(part, "displayName") ?? WorkbookPackage.Attribute(part, "name");
            if (name == null || !wanted(name)) return null;

            string[] range = (WorkbookPackage.Attribute(part, "ref") ?? string.Empty).Split(':');
            int top, left, bottom, right, headerRows, totalsRows;
            if (range.Length > 2 || !TryPlace(range[0], out top, out left) || !TryPlace(range[range.Length - 1], out bottom, out right) || bottom < top || right < left ||
                !TryCount(WorkbookPackage.Attribute(part, "headerRowCount"), 1, out headerRows) || !TryCount(WorkbookPackage.Attribute(part, "totalsRowCount"), 0, out totalsRows))
                throw FileRefusedException.Damaged("its table " + name + " has no readable range");

            string[] headers = WorkbookPackage.Children(WorkbookPackage.Child(part, "tableColumns"), "tableColumn").Select(c => WorkbookPackage.Attribute(c, "name")).ToArray();
            if (headers.Length != right - left + 1 || headers.Contains(null)) throw FileRefusedException.Damaged("the columns of its table " + name + " do not fit its range");

            // Its headers come from the columns' names, so a table whose header row the user hid is read too.
            return new WorkbookTable
            {
                Name = name, Headers = headers.Select(Decoded).ToArray(), HeaderRow = Math.Max(1, top + headerRows - 1),
                FirstRow = top + headerRows, LastRow = bottom - totalsRows, FirstColumn = left,
            };
        }

        private static void ReadCells(IEnumerable<XElement> rows, List<WorkbookTable> tables, List<string> strings, bool date1904)
        {
            int sheetRow = 0;
            foreach (XElement row in rows)
            {
                // A row, or a cell, that does not say where it is comes after the one before it.
                string at = WorkbookPackage.Attribute(row, "r");
                sheetRow++;
                if (at != null && (!int.TryParse(at, NumberStyles.None, CultureInfo.InvariantCulture, out sheetRow) || sheetRow < 1 || sheetRow > LastRow))
                    throw FileRefusedException.Damaged("it has a row numbered '" + at + "'");

                int column = 0;
                foreach (XElement cell in WorkbookPackage.Children(row, "c"))
                {
                    int cellRow = sheetRow;
                    column++;
                    string place = WorkbookPackage.Attribute(cell, "r");
                    if (place != null && !TryPlace(place, out cellRow, out column)) throw FileRefusedException.Damaged("it has a cell at '" + place + "'");

                    foreach (WorkbookTable table in tables)
                    {
                        int index = column - table.FirstColumn;
                        if (cellRow < table.FirstRow || cellRow > table.LastRow || index < 0 || index >= table.Headers.Length) continue;
                        UnreadReason? unread;
                        CellValue value = ValueOf(cell, strings, date1904, out unread);
                        if (value.Kind == CellKind.Empty) continue;
                        CellValue[] values;
                        if (!table.Filled.TryGetValue(cellRow, out values)) table.Filled.Add(cellRow, values = new CellValue[table.Headers.Length]);
                        values[index] = value;
                        if (unread != null) table.Unread.Add((cellRow, index, unread.Value));
                    }
                }
            }
        }

        // A cell's value, as Excel gives it for the open file; a formula is read by the value saved with it.
        private static CellValue ValueOf(XElement cell, List<string> strings, bool date1904, out UnreadReason? unread)
        {
            unread = null;
            string kind = WorkbookPackage.Attribute(cell, "t") ?? "n";
            if (kind == "inlineStr") return CellValue.FromText(TextOf(WorkbookPackage.Child(cell, "is")));

            string saved = WorkbookPackage.Child(cell, "v")?.Value;
            if (kind == "str" && saved != null) return CellValue.FromText(Decoded(saved));
            if (string.IsNullOrEmpty(saved))
            {
                if (WorkbookPackage.Child(cell, "f") == null) return CellValue.Empty;
                unread = UnreadReason.NoSavedValue;
                return NotAvailable;
            }

            int whole;
            double number;
            DateTime date;
            switch (kind)
            {
                case "s":
                    if (int.TryParse(saved, NumberStyles.None, CultureInfo.InvariantCulture, out whole) && whole < strings.Count) return CellValue.FromText(strings[whole]);
                    break;
                case "b":
                    if (saved == "1" || saved == "true") return CellValue.FromBoolean(true);
                    if (saved == "0" || saved == "false") return CellValue.FromBoolean(false);
                    break;
                case "e":
                    if (ExcelErrors.TryCodeOf(saved, out whole)) return CellValue.FromError(whole);
                    break;
                case "d":
                    // The Strict form writes a date where the other writes its number: 1899-12-30 plus the number, 60 and below included
                    // (measured on a file of Excel's, 2026-12-26).
                    if (!DateTime.TryParseExact(saved.TrimEnd('Z'), DateForms, CultureInfo.InvariantCulture, DateTimeStyles.NoCurrentDateDefault, out date)) break;
                    if (date.Year == 1) return CellValue.FromNumber(date.TimeOfDay.TotalDays);
                    if (date.Year >= 1899) return CellValue.FromNumber(date.ToOADate() - (date1904 ? 1462 : 0));
                    break;
                case "n":
                    if (double.TryParse(saved, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && !double.IsNaN(number) && !double.IsInfinity(number))
                        return CellValue.FromNumber(number);
                    break;
            }
            unread = UnreadReason.NotAValue;
            return NotAvailable;
        }

        // The text of a shared or inline string: its own and its runs', never the reading aid some languages add (rPh).
        private static string TextOf(XElement item) => item == null ? string.Empty
            : string.Concat(item.Elements().SelectMany(e => e.Name.LocalName == "t" ? new[] { e } : e.Name.LocalName == "r" ? WorkbookPackage.Children(e, "t") : new XElement[0])
                                           .Select(t => Decoded(t.Value)));

        private static string Decoded(string text) =>
            text.IndexOf("_x", StringComparison.Ordinal) < 0 ? text
                : Escape.Replace(text, m => ((char)int.Parse(m.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToString());

        private static bool TryCount(string text, int missing, out int count)
        {
            count = missing;
            return text == null || (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out count) && count <= 1);
        }

        // A cell's place, such as AB12.
        private static bool TryPlace(string text, out int row, out int column)
        {
            int i = 0;
            row = column = 0;
            for (; i < text.Length && text[i] >= 'A' && text[i] <= 'Z' && column <= LastColumn; i++) column = column * 26 + text[i] - 'A' + 1;
            return int.TryParse(text.Substring(i), NumberStyles.None, CultureInfo.InvariantCulture, out row) && row >= 1 && row <= LastRow && column >= 1 && column <= LastColumn;
        }
    }
}
