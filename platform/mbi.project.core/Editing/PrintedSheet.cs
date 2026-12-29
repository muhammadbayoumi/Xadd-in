using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.hosting;

namespace mbi.platform.editing
{
    /// <summary>A line round a printed cell.</summary>
    public enum PrintedBorder
    {
        /// <summary>No line.</summary>
        None,

        /// <summary>Excel's thin line: gray 0.55, which is 8C8C8C.</summary>
        Thin,

        /// <summary>Excel's medium line: black.</summary>
        Thick
    }

    /// <summary>Where a printed cell's text sits across its range.</summary>
    public enum PrintedAlignment
    {
        /// <summary>At the left edge.</summary>
        Left,

        /// <summary>In the middle.</summary>
        Centre,

        /// <summary>At the right edge.</summary>
        Right
    }

    /// <summary>
    /// One cell of a printed sheet (#1649), merged when its range holds more than one cell; each border runs round the
    /// whole range. A text that does not wrap is shrunk to fit by Excel, which the writers ask for, so no property says it.
    /// </summary>
    public sealed class PrintedCell
    {
        /// <summary>
        /// Creates a cell. Its text holds at most 32,767 characters, and "@" is never its number format.
        /// </summary>
        /// <param name="range">The cell's cells; more than one is merged.</param>
        /// <param name="value">Empty, text or a number.</param>
        /// <param name="points">The text's size in points, over 0.</param>
        /// <param name="numberFormat">A number's format, such as "0.0"; <c>null</c> for General, and always for a text.</param>
        /// <param name="alignment">Where the text sits.</param>
        /// <param name="wraps">Whether the text's line feeds break the line.</param>
        /// <param name="left">The border on the range's left.</param>
        /// <param name="top">The border on the range's top.</param>
        /// <param name="right">The border on the range's right.</param>
        /// <param name="bottom">The border on the range's bottom.</param>
        public PrintedCell(SheetRange range, CellValue value, double points, string numberFormat = null,
                           PrintedAlignment alignment = PrintedAlignment.Left, bool wraps = false,
                           PrintedBorder left = PrintedBorder.None, PrintedBorder top = PrintedBorder.None,
                           PrintedBorder right = PrintedBorder.None, PrintedBorder bottom = PrintedBorder.None)
        {
            if (range == null) throw new ArgumentNullException(nameof(range));
            if (value.Kind == CellKind.Boolean || value.Kind == CellKind.Error)
                throw new ArgumentException("A printed cell is empty, a text or a number, not a " + value.Kind + ".", nameof(value));
            if (value.Kind == CellKind.Text) CellText.Checked(value.Text, nameof(value));
            string format = numberFormat?.Trim();
            if (numberFormat != null && (value.Kind == CellKind.Text || format.Length == 0 || format == ResultColumn.TextFormat))
                throw new ArgumentException("A number's format, such as \"0.0\": none for a text, and never \"@\".", nameof(numberFormat));
            if (!(points > 0) || double.IsInfinity(points)) throw new ArgumentException("A text's size is over 0 points.", nameof(points));
            if (!Enum.IsDefined(typeof(PrintedAlignment), alignment)) throw new ArgumentOutOfRangeException(nameof(alignment));
            if (!Enum.IsDefined(typeof(PrintedBorder), left)) throw new ArgumentOutOfRangeException(nameof(left));
            if (!Enum.IsDefined(typeof(PrintedBorder), top)) throw new ArgumentOutOfRangeException(nameof(top));
            if (!Enum.IsDefined(typeof(PrintedBorder), right)) throw new ArgumentOutOfRangeException(nameof(right));
            if (!Enum.IsDefined(typeof(PrintedBorder), bottom)) throw new ArgumentOutOfRangeException(nameof(bottom));

            Range = range;
            Value = value;
            NumberFormat = numberFormat;
            Alignment = alignment;
            Points = points;
            Wraps = wraps;
            Left = left;
            Top = top;
            Right = right;
            Bottom = bottom;
        }

        /// <summary>The cell's cells, counted from 1; more than one is merged, and each border runs round them all.</summary>
        public SheetRange Range { get; }

        /// <summary>Empty, text or a number.</summary>
        public CellValue Value { get; }

        /// <summary>A number's format in Excel's English codes, such as "0.0"; <c>null</c> for General, and always for a text.</summary>
        public string NumberFormat { get; }

        /// <summary>Where the text sits across the range.</summary>
        public PrintedAlignment Alignment { get; }

        /// <summary>The text's size in points, over 0.</summary>
        public double Points { get; }

        /// <summary>Whether the text's line feeds break the line.</summary>
        public bool Wraps { get; }

        /// <summary>The border on the range's left.</summary>
        public PrintedBorder Left { get; }

        /// <summary>The border on the range's top.</summary>
        public PrintedBorder Top { get; }

        /// <summary>The border on the range's right.</summary>
        public PrintedBorder Right { get; }

        /// <summary>The border on the range's bottom.</summary>
        public PrintedBorder Bottom { get; }
    }

    /// <summary>
    /// A printed form as data (#1649), such as an A4 bar schedule: fixed widths and heights, merged cells, borders and page
    /// breaks, on A4 upright always.
    /// </summary>
    public sealed class PrintedSheet
    {
        /// <summary>
        /// Creates a sheet. It refuses, saying which, a cell outside the rows and columns, two cells that share a place, and
        /// columns or a page that do not fit A4 with their margin: Excel keeps widths and heights in whole pixels
        /// (<see cref="Pixels"/>).
        /// </summary>
        /// <param name="name">The sheet's name, under Excel's rules for a sheet's.</param>
        /// <param name="font">The font's name.</param>
        /// <param name="columnsMm">Each column's width in mm, over 0.</param>
        /// <param name="rowsMm">Each row's height in mm, over 0.</param>
        /// <param name="cells">The cells, each within the rows and columns, no two sharing a place.</param>
        /// <param name="pageRows">How many rows each printed page has, in order; they add up to all the rows.</param>
        /// <param name="leftMm">The left margin in mm, 0 or more.</param>
        /// <param name="topMm">The top margin in mm, 0 or more.</param>
        public PrintedSheet(string name, string font, IReadOnlyList<double> columnsMm, IReadOnlyList<double> rowsMm,
                            IReadOnlyList<PrintedCell> cells, IReadOnlyList<int> pageRows, double leftMm = 0, double topMm = 0)
        {
            ExcelNames.CheckSheetName(name, nameof(name));
            if (string.IsNullOrWhiteSpace(font)) throw new ArgumentException("A font's name is required.", nameof(font));
            if (columnsMm == null || columnsMm.Count == 0 || columnsMm.Count > RawTable.SheetColumns
                || columnsMm.Any(mm => !Takes(mm, double.Epsilon)))
                throw new ArgumentException("A sheet needs a width over 0 mm for each of its columns.", nameof(columnsMm));
            if (rowsMm == null || rowsMm.Count == 0 || rowsMm.Count > RawTable.LastSheetRow || rowsMm.Any(mm => !Takes(mm, double.Epsilon)))
                throw new ArgumentException("A sheet needs a height over 0 mm for each of its rows.", nameof(rowsMm));
            if (!Takes(leftMm, 0)) throw new ArgumentException("A margin is 0 mm or more.", nameof(leftMm));
            if (!Takes(topMm, 0)) throw new ArgumentException("A margin is 0 mm or more.", nameof(topMm));
            if (cells == null || cells.Count == 0 || cells.Any(c => c == null))
                throw new ArgumentException("A printed sheet needs its cells, none of them missing.", nameof(cells));
            if (pageRows == null || pageRows.Count == 0 || pageRows.Any(n => n < 1))
                throw new ArgumentException("Each page has at least one row.", nameof(pageRows));
            if (pageRows.Sum(n => (long)n) != rowsMm.Count)
                throw new ArgumentException("The pages' rows do not add up to all the sheet's rows.", nameof(pageRows));

            // No two cells share a place: in order of first row, each meets only the cells still open where it starts.
            var open = new List<SheetRange>();
            foreach (SheetRange range in cells.Select(c => c.Range).OrderBy(r => r.FirstRow))
            {
                if (range.LastRow > rowsMm.Count || range.LastColumn > columnsMm.Count)
                    throw new ArgumentException("The cell at " + range + " lies outside the sheet's " + rowsMm.Count + " rows and "
                                                + columnsMm.Count + " columns.", nameof(cells));
                open.RemoveAll(a => a.LastRow < range.FirstRow);
                SheetRange met = open.Find(a => a.FirstColumn <= range.LastColumn && range.FirstColumn <= a.LastColumn);
                if (met != null)
                    throw new ArgumentException("The cell at " + range + " shares a place with the cell at " + met + ".", nameof(cells));
                open.Add(range);
            }

            double columns = Millimetres(columnsMm.Sum(mm => (long)Pixels(mm))), wide = leftMm + columns;
            if (wide > PaperWidth)
                throw new ArgumentException("The columns are " + wide.ToString("0.00", CultureInfo.InvariantCulture)
                                            + " mm wide with the left margin, over A4's 210 mm.", nameof(columnsMm));
            int first = 0;
            for (int page = 0; page < pageRows.Count; page++)
            {
                double tall = topMm + Millimetres(rowsMm.Skip(first).Take(pageRows[page]).Sum(mm => (long)Pixels(mm)));
                if (tall > PaperHeight)
                    throw new ArgumentException("Page " + (page + 1) + " is " + tall.ToString("0.00", CultureInfo.InvariantCulture)
                                                + " mm tall with the top margin, over A4's 297 mm.", nameof(pageRows));
                first += pageRows[page];
            }

            Name = name;
            Font = font;
            ColumnsMm = columnsMm.ToList().AsReadOnly();
            RowsMm = rowsMm.ToList().AsReadOnly();
            Cells = cells.ToList().AsReadOnly();
            PageRows = pageRows.ToList().AsReadOnly();
            LeftMm = leftMm;
            TopMm = topMm;
            PrintPercent = Math.Max(LeastPercent, (int)Math.Min(100, Math.Floor(100 * (PaperWidth - leftMm) / (columns * PrinterWider))));
        }

        /// <summary>The sheet's name, under Excel's rules for a sheet's.</summary>
        public string Name { get; }

        /// <summary>The font's name.</summary>
        public string Font { get; }

        /// <summary>Each column's width in mm, over 0.</summary>
        public IReadOnlyList<double> ColumnsMm { get; }

        /// <summary>Each row's height in mm, over 0.</summary>
        public IReadOnlyList<double> RowsMm { get; }

        /// <summary>The cells, each within the rows and columns, no two sharing a place.</summary>
        public IReadOnlyList<PrintedCell> Cells { get; }

        /// <summary>How many rows each printed page has, in order; they add up to all the rows.</summary>
        public IReadOnlyList<int> PageRows { get; }

        /// <summary>The left margin in mm.</summary>
        public double LeftMm { get; }

        /// <summary>The top margin in mm.</summary>
        public double TopMm { get; }

        /// <summary>
        /// How large the page is printed, in whole percent: under 100 where the columns, as wide as a printer can make them, would not all stand on A4 beside
        /// the left margin (#2936). Excel puts the last ones onto a page of their own then. On the screen the sheet is as it was.
        /// </summary>
        public int PrintPercent { get; }

        // How much wider than on the screen a printer can make a column. Excel keeps a width in digits of Calibri 11. A digit is 7.43 pixels wide, and a screen at
        // 100% rounds it to 7. A printer rounds it to its own dots: 47 of 600 an inch are 7.52 pixels, 24 of 300 are 7.68. That is 1.10 at most, and each column
        // can come out a dot wider still. Measured in Excel's PDF at 600 dots, on 2026-12-29: 1.08.
        private const double PrinterWider = 1.11;

        // The least that Excel's page set-up takes.
        private const int LeastPercent = 10;

        /// <summary>
        /// What a length in mm is in Excel's whole pixels, 96 to an inch, rounded half away from zero and at least 1. Both
        /// writers go through it, so that the two sheets are one. No sheet holds a length past a million, so a longer
        /// one is that: a whole number has an end, and past it a huge length would come out as the smallest.
        /// </summary>
        internal static int Pixels(double mm) => (int)Math.Min(MostPixels, Math.Max(1, Math.Round(mm * 96 / 25.4, MidpointRounding.AwayFromZero)));

        // Far over A4, and all of a sheet's columns or rows of it still add up in a long.
        private const int MostPixels = 1000000;

        /// <summary>A width in mm as Excel counts a column's: in characters of Calibri 11, never under 0.</summary>
        public static double ColumnWidth(double mm) => Math.Max(0, (Pixels(mm) - 5) / 7.0);

        /// <summary>A height in mm as Excel counts a row's: in points, four pixels to three.</summary>
        public static double RowPoints(double mm) => Pixels(mm) * 0.75;

        /// <summary>
        /// The SHA-256 of one text that holds everything but the name, after a first line "mbi.printed-sheet/2": the font,
        /// each width, height and page's rows, the margins, how large it is printed, then each cell. A sheet from before that size (#2936) has another
        /// fingerprint, so it is written anew. Every length and value is written by its
        /// bits, since a 32-bit and a 64-bit Excel can spell one number in two ways (#314), and every text after its length, so
        /// no two sheets give one text.
        /// </summary>
        /// <param name="hasher">The host's hasher.</param>
        /// <returns>The SHA-256, as 64 lowercase hexadecimal digits.</returns>
        public string Fingerprint(IContentHasher hasher)
        {
            if (hasher == null) throw new ArgumentNullException(nameof(hasher));
            string head = "mbi.printed-sheet/2\n" + Row("font", new[] { Text(Font) }) + Row("columns", ColumnsMm.Select(Bits))
                          + Row("rows", RowsMm.Select(Bits)) + Row("pages", PageRows.Select(Whole))
                          + Row("margins", new[] { Bits(LeftMm), Bits(TopMm) }) + Row("percent", new[] { Whole(PrintPercent) });
            return hasher.Sha256Hex(head + string.Concat(Cells.Select(c => string.Format(CultureInfo.InvariantCulture, CellLine,
                c.Range.FirstRow, c.Range.LastRow, c.Range.FirstColumn, c.Range.LastColumn, Token(c.Value),
                c.NumberFormat == null ? "-" : Text(c.NumberFormat), c.Alignment, Bits(c.Points), c.Wraps, c.Left, c.Top, c.Right, c.Bottom))));
        }

        /// <summary>
        /// The <c>Value2</c> of the whole sheet, 0-based by row and column: each cell's value at its range's upper left
        /// place, and <c>null</c> elsewhere.
        /// </summary>
        public object[,] Values()
        {
            var values = new object[RowsMm.Count, ColumnsMm.Count];
            foreach (PrintedCell cell in Cells) values[cell.Range.FirstRow - 1, cell.Range.FirstColumn - 1] = ExcelValues.ToValue2(cell.Value);
            return values;
        }

        private const string CellLine = "cell\t{0}\t{1}\t{2}\t{3}\t{4}\t{5}\t{6}\t{7}\t{8}\t{9}\t{10}\t{11}\t{12}\n";

        // A4 upright.
        private const double PaperWidth = 210.0, PaperHeight = 297.0;

        // Whether a length in mm can be written: never NaN or infinite, and not under its least value, double.Epsilon for over 0.
        private static bool Takes(double value, double least) => value >= least && !double.IsInfinity(value);

        // What whole pixels measure in mm, at 96 to an inch.
        private static double Millimetres(long pixels) => pixels * 25.4 / 96;

        private static string Row(string key, IEnumerable<string> fields) => key + "\t" + string.Join("\t", fields) + "\n";

        // A number as the text writes it: a double by its bits, as in Fingerprints, and a whole number as it is.
        private static string Bits(double number) => BitConverter.DoubleToInt64Bits(number).ToString("x16", CultureInfo.InvariantCulture);

        private static string Whole(int number) => number.ToString(CultureInfo.InvariantCulture);

        // A text after its length, so that one holding a tab or a line feed cannot read as two fields.
        private static string Text(string text) => Whole(text.Length) + ":" + text;

        // A cell's value: a number by its bits, a text after its length, or nothing.
        private static string Token(CellValue value) =>
            value.Kind == CellKind.Number ? "n" + Bits(value.Number) : value.Kind == CellKind.Text ? "t" + Text(value.Text) : "e";
    }
}
