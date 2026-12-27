using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using mbi.platform.editing;

namespace mbi.window.pages
{
    /// <summary>A number of a copied block, in full, and where it stands: its row and column from 0, from the first copied cell.</summary>
    internal readonly struct ExactNumber
    {
        internal ExactNumber(int row, int column, CellValue value)
        {
            Row = row;
            Column = column;
            Value = value;
        }

        internal int Row { get; }

        internal int Column { get; }

        internal CellValue Value { get; }
    }

    /// <summary>
    /// Reads the numbers in the format "XML Spreadsheet" that Excel puts on the clipboard (#1975). The plain text beside it holds
    /// only what each cell shows: 12.123456 shown with two decimals is 12.12 there, and 12.123456 here.
    /// </summary>
    internal sealed class ExactNumbers : System.Collections.ObjectModel.ReadOnlyCollection<ExactNumber>
    {
        private readonly HashSet<(int Row, int Column)> _filled = new HashSet<(int, int)>();
        private readonly HashSet<(int Row, int Column)> _unreadable = new HashSet<(int, int)>();

        internal bool UnreadableNumber(int row, int column) => _unreadable.Contains((row, column));

        // Each number once, in order.
        private double[] _sorted;

        /// <summary>
        /// Whether a shown number is known to be whole, though the places do not match: the numbers copied that round to it are
        /// that very number, so whichever of them it is, no decimal of it is hidden.
        /// </summary>
        internal bool KnownWhole(double shown, double tolerance)
        {
            if (_unreadable.Count > 0) return false;
            _sorted = _sorted ?? this.Select(n => n.Value.Number).Distinct().OrderBy(n => n).ToArray();
            int at = System.Array.BinarySearch(_sorted, shown);
            return at >= 0 && (at == 0 || _sorted[at - 1] < shown - tolerance) && (at == _sorted.Length - 1 || _sorted[at + 1] > shown + tolerance);
        }

        private ExactNumbers() : base(new List<ExactNumber>()) { }

        // A filtered copy can omit cells in one format only. Compare all occupied places before trusting any number.
        internal bool Matches(IReadOnlyList<string[]> block)
        {
            int count = 0;
            for (int r = 0; r < block.Count; r++)
                for (int c = 0; c < block[r].Length; c++)
                {
                    if (block[r][c].Length == 0) continue;
                    if (!_filled.Contains((r, c))) return false;
                    count++;
                }
            return count == _filled.Count;
        }

        private const int MostRows = 1048576, MostColumns = 16384;

        private static readonly XNamespace Ss = "urn:schemas-microsoft-com:office:spreadsheet";
        private static readonly XNamespace Signs = "urn:mbi:table:separators";

        // Keep Excel's numeric cells and the original separators together. The latter let the reader check
        // the displayed text against the number even after the host's separators have changed.
        internal static string Write(IReadOnlyList<string[]> block, NumberFormatInfo format, System.Func<int, int, CellValue> valueAt)
        {
            var table = new XElement(Ss + "Table", new XAttribute(Signs + "decimal", format.NumberDecimalSeparator),
                new XAttribute(Signs + "group", format.NumberGroupSeparator));
            bool any = false;
            for (int r = 0; r < block.Count; r++)
            {
                var row = new XElement(Ss + "Row");
                table.Add(row);
                for (int c = 0; c < block[r].Length; c++)
                {
                    string text = block[r][c];
                    var cell = new XElement(Ss + "Cell");
                    row.Add(cell);
                    if (text.Length == 0) continue;
                    CellValue value = valueAt(r, c);
                    bool number = value.Kind == CellKind.Number;
                    any |= number;
                    cell.Add(new XElement(Ss + "Data", new XAttribute(Ss + "Type", number ? "Number" : "String"),
                        number ? value.Number.ToString("R", CultureInfo.InvariantCulture) : text));
                }
            }
            if (!any) return null;
            var book = new XElement(Ss + "Workbook", new XAttribute(XNamespace.Xmlns + "ss", Ss),
                new XAttribute(XNamespace.Xmlns + "signs", Signs),
                new XElement(Ss + "Worksheet", new XAttribute(Ss + "Name", "Table"), table));
            return book.ToString(SaveOptions.DisableFormatting);
        }

        private string _point, _group;

        internal NumberFormatInfo SourceFormat(NumberFormatInfo current)
        {
            if (string.IsNullOrEmpty(_point) || _group == null || _point == _group) return null;
            var source = (NumberFormatInfo)current.Clone();
            source.NumberDecimalSeparator = _point;
            source.NumberGroupSeparator = _group;
            return source;
        }

        /// <summary>
        /// The numbers of the first table, by row and then by column. Dates, TRUE and FALSE, errors and texts are left out: the
        /// plain text carries them. None, and no exception, for a text that is no such table, or where one place cannot be
        /// trusted: a number in the wrong cell is worse than a rounded one.
        /// </summary>
        internal static ExactNumbers Read(string xml)
        {
            var numbers = new ExactNumbers();
            XElement table = TableOf(xml);
            if (table == null) return numbers;
            numbers._point = (string)table.Attribute(Signs + "decimal");
            numbers._group = (string)table.Attribute(Signs + "group");
            int nextRow = 0;
            foreach (XElement row in table.Elements(Ss + "Row"))
            {
                if (!Place(row, "Span", MostRows, ref nextRow, out int r)) return new ExactNumbers();
                int nextColumn = 0;
                foreach (XElement cell in row.Elements(Ss + "Cell"))
                {
                    if (!Place(cell, "MergeAcross", MostColumns, ref nextColumn, out int c)) return new ExactNumbers();
                    XElement data = cell.Element(Ss + "Data");
                    if (data == null || data.Value.Length == 0) continue;
                    numbers._filled.Add((r, c));
                    // .NET Framework refuses a number too large for a double; .NET reads it as infinity, which CellValue refuses.
                    if ((string)data.Attribute(Ss + "Type") != "Number") continue;
                    if (double.TryParse(data.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double number)
                        && !double.IsNaN(number) && !double.IsInfinity(number))
                        numbers.Items.Add(new ExactNumber(r, c, CellValue.FromNumber(number)));
                    else numbers._unreadable.Add((r, c));
                }
            }
            return numbers;
        }

        private static XElement TableOf(string xml)
        {
            // The clipboard ends its text with U+0000, which is no XML.
            xml = xml?.TrimEnd('\0');
            if (string.IsNullOrEmpty(xml)) return null;
            try
            {
                using (var reader = new XmlTextReader(xml, XmlNodeType.Document, null) { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null })
                    return XDocument.Load(reader).Descendants(Ss + "Table").FirstOrDefault();
            }
            catch (XmlException)
            {
                return null;
            }
        }

        // Where a row or a cell stands, from 0: at its Index, or next after the one before it. It passes over as many more places
        // as its span says. False where it goes back, leaves the sheet, or is not written as a whole number.
        private static bool Place(XElement of, string span, int most, ref int next, out int at)
        {
            at = next;
            if (!Whole(of.Attribute(Ss + "Index"), next + 1, out int index) || !Whole(of.Attribute(Ss + span), 0, out int more)) return false;
            if (index <= next || index > most || more > most - index) return false;
            at = index - 1;
            next = index + more;
            return true;
        }

        private static bool Whole(XAttribute written, int without, out int number)
        {
            number = without;
            return written == null || int.TryParse(written.Value, NumberStyles.None, CultureInfo.InvariantCulture, out number);
        }
    }
}
