using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using Xunit;
using static Platform.Tests.Editing.Bbs;

namespace Platform.Tests.Editing
{
    public class PrintedSheetTests
    {
        private static string Refused(Func<object> make) => Assert.Throws<ArgumentException>(() => make()).Message;

        private static string Of(PrintedSheet sheet) => sheet.Fingerprint(Sha256Hasher.Instance);

        // What whole pixels measure in mm, at 96 to an inch.
        private static double Mm(int pixels) => pixels * 25.4 / 96;

        private static object[] Case(string byName, Func<object> make) => new object[] { byName, make };

        // A cell of the first column, merged over two rows unless asked otherwise: the number 1.5 in 10 points.
        private static PrintedCell Cell(CellValue? value = null, string numberFormat = null, double points = 10, int lastRow = 2,
                                        PrintedAlignment alignment = PrintedAlignment.Centre, bool wraps = true,
                                        PrintedBorder left = PrintedBorder.None, PrintedBorder top = PrintedBorder.None,
                                        PrintedBorder right = PrintedBorder.None, PrintedBorder bottom = PrintedBorder.None) =>
            new PrintedCell(new SheetRange(1, lastRow, 1, 1), value ?? N(1.5), points, numberFormat, alignment, wraps, left, top, right, bottom);

        // A cell of 10 points at one place, empty unless given a value, and a text of 10 over the second column's two rows.
        private static PrintedCell At(int row, int column, CellValue value = default(CellValue)) =>
            new PrintedCell(new SheetRange(row, row, column, column), value, 10);

        private static PrintedCell Second(string text) => new PrintedCell(new SheetRange(1, 2, 2, 2), T(text), 10);

        // Two 6 mm rows by two columns on one page, in Arial with margins: Cell() and Second("00"), unless asked otherwise.
        private static PrintedSheet Form(string name = "Schedule", PrintedCell first = null, PrintedCell second = null,
                                         string font = "Arial", double[] columns = null, double[] rows = null, int[] pages = null,
                                         double leftMm = 10.5, double topMm = 12.25) =>
            new PrintedSheet(name, font, columns ?? new[] { 30.0, 20.0 }, rows ?? new[] { 6.0, 6.0 },
                             new[] { first ?? Cell(), second ?? Second("00") }, pages ?? new[] { 2 }, leftMm, topMm);

        // A set with one result sheet, "RebarX BBS", and the printed sheets given; none given is an empty list.
        private static ResultSheetSet Set(params PrintedSheet[] printed) => new ResultSheetSet(Stamp(), new[] { BbsSheet() }, printed);

        [Theory]
        [InlineData("pixels", 10, 38)]
        [InlineData("pixels", 0.1, 1)]
        [InlineData("pixels", 25, 94)]
        [InlineData("width", 25, 89.0 / 7)]
        [InlineData("width", 0.1, 0)]
        [InlineData("points", 10, 28.5)]
        public void Pixels_round_to_whole_pixels_never_under_one_a_width_is_in_characters_and_a_height_in_points(string of, double mm, double expected)
        {
            Assert.Equal(expected, of == "pixels" ? PrintedSheet.Pixels(mm) : of == "width" ? PrintedSheet.ColumnWidth(mm) : PrintedSheet.RowPoints(mm));
        }

        public static IEnumerable<object[]> Refusals()
        {
            yield return Case("range", () => new PrintedCell(null, E, 10));
            yield return Case("value", () => Cell(CellValue.FromBoolean(true)));
            yield return Case("value", () => Cell(CellValue.FromError(2042)));
            yield return Case("value", () => Cell(T(new string('x', 32768))));
            yield return Case("numberFormat", () => Cell(T("1.5"), "0.0"));
            yield return Case("numberFormat", () => Cell(numberFormat: "@"));
            yield return Case("numberFormat", () => Cell(numberFormat: " "));
            yield return Case("points", () => Cell(points: 0));
            yield return Case("points", () => Cell(points: double.NaN));
            yield return Case("alignment", () => Cell(alignment: (PrintedAlignment)3));
            yield return Case("bottom", () => Cell(bottom: (PrintedBorder)9));
            yield return Case("hasher", () => Form().Fingerprint(null));
            yield return Case("name", () => Form(name: "BBS:1"));
            yield return Case("font", () => Form(font: " "));
            yield return Case("columnsMm", () => new PrintedSheet("S", "Arial", null, new[] { 6.0 }, new PrintedCell[] { Cell() }, new[] { 1 }));
            yield return Case("columnsMm", () => Form(columns: Enumerable.Repeat(30.0, RawTable.SheetColumns + 1).ToArray()));
            yield return Case("rowsMm", () => Form(rows: Enumerable.Repeat(6.0, RawTable.LastSheetRow + 1).ToArray()));
            yield return Case("columnsMm", () => Form(columns: new[] { 0.0, 20.0 }));
            yield return Case("columnsMm", () => Form(columns: new[] { double.NaN, 20.0 }));
            yield return Case("rowsMm", () => Form(rows: new[] { 6.0, -6.0 }));
            yield return Case("cells", () => new PrintedSheet("S", "Arial", new[] { 30.0 }, new[] { 6.0 }, new PrintedCell[] { null }, new[] { 1 }));
            yield return Case("cells", () => Form(second: At(3, 1)));
            yield return Case("cells", () => Form(second: At(1, 3)));
            yield return Case("cells", () => Form(second: At(2, 1)));
            yield return Case("columnsMm", () => Form(columns: new[] { 200.0, 20.0 }));
            yield return Case("pageRows", () => Form(rows: new[] { 6.0, 297.0 }));

            // Past what a whole number of pixels holds, on one and on many.
            yield return Case("columnsMm", () => Form(columns: new[] { 1e300, 20.0 }));
            yield return Case("pageRows", () => Form(rows: new[] { 6.0, double.MaxValue }));
            yield return Case("columnsMm", () => Form(columns: Enumerable.Repeat(1e300, RawTable.SheetColumns).ToArray()));
            yield return Case("pageRows", () => Form(pages: new[] { 1 }));
            yield return Case("pageRows", () => Form(pages: new[] { 2, 0 }));
            yield return Case("leftMm", () => Form(leftMm: -1));
            yield return Case("topMm", () => Form(topMm: double.NaN));
            yield return Case("printed", () => Set(Form(name: "rebarx bbs")));
            yield return Case("printed", () => Set(Form(), Form(name: "SCHEDULE")));
            yield return Case("printed", () => Set(new PrintedSheet[1]));
        }

        [Theory]
        [MemberData(nameof(Refusals))]
        public void Each_refusal_names_the_parameter_it_refuses(string parameter, Func<object> make)
        {
            Assert.Equal(parameter, Assert.ThrowsAny<ArgumentException>(make).ParamName);
        }

        // Two pages of ten rows, the last of the given pixels and the others 100, and a top margin that leaves a page of 1000
        // pixels exactly A4's 297 mm.
        private static PrintedSheet TwoPages(int lastPixels) =>
            Form(rows: Enumerable.Repeat(Mm(100), 19).Concat(new[] { Mm(lastPixels) }).ToArray(), pages: new[] { 10, 10 }, topMm: 297 - Mm(1000));

        // Seven columns, the last of the given pixels and the others 100, and a left margin that leaves 700 pixels exactly A4's 210 mm.
        private static PrintedSheet SevenColumns(int lastPixels) =>
            Form(columns: Enumerable.Repeat(Mm(100), 6).Concat(new[] { Mm(lastPixels) }).ToArray(), leftMm: 210 - Mm(700));

        public static IEnumerable<object[]> Said()
        {
            yield return Case("The cell at rows 3-3, columns 1-1 lies outside the sheet's 2 rows and 2 columns.", () => Form(second: At(3, 1)));
            yield return Case("The cell at rows 2-2, columns 1-1 shares a place with the cell at rows 1-2, columns 1-1.",
                              () => Form(second: At(2, 1)));
            yield return Case("Page 2 is 297.26 mm tall with the top margin, over A4's 297 mm.", () => TwoPages(101));
            yield return Case("The columns are 210.26 mm wide with the left margin, over A4's 210 mm.", () => SevenColumns(101));
        }

        [Theory]
        [MemberData(nameof(Said))]
        public void A_sheet_refusal_says_which_cell_or_page_it_refuses(string said, Func<object> make)
        {
            Assert.StartsWith(said, Refused(make));
        }

        public static IEnumerable<object[]> Limits()
        {
            yield return Case("an empty cell, as small a size as a double is over 0, aligned right, thick on every side", () => Cell(E,
                points: double.Epsilon, alignment: PrintedAlignment.Right, wraps: false, left: PrintedBorder.Thick, top: PrintedBorder.Thick,
                right: PrintedBorder.Thick, bottom: PrintedBorder.Thick));
            yield return Case("a number with a format", () => Cell(N(1.5), "0"));
            yield return Case("a name of 31 characters", () => Form(name: new string('n', 31)));
            yield return Case("the last row and the last column", () => Form(first: At(1, 1), second: At(2, 2)));
            yield return Case("a width as small as a double is over 0", () => Form(columns: new[] { double.Epsilon, 20.0 }));
            yield return Case("a height as small as a double is over 0", () => Form(rows: new[] { 6.0, double.Epsilon }));
            yield return Case("a page of one row", () => Form(pages: new[] { 1, 1 }));
            yield return Case("margins of 0", () => Form(leftMm: 0, topMm: 0));
            yield return Case("cells that touch but share no place", () => Form(first: At(1, 1), second: At(2, 1)));
            yield return Case("two printed sheets under different names", () => Set(Form(), Form(name: "Schedule 2")));
        }

        [Theory]
        [MemberData(nameof(Limits))]
        public void What_sits_right_at_each_limit_is_taken(string limit, Func<object> make)
        {
            Assert.NotNull(make());
        }

        [Fact]
        public void A_page_of_exactly_297_mm_by_its_pixels_is_taken_and_one_pixel_more_is_refused()
        {
            TwoPages(100);
            Assert.Throws<ArgumentException>(() => TwoPages(101));
        }

        [Fact]
        public void Columns_of_exactly_210_mm_by_their_pixels_are_taken_and_one_pixel_more_is_refused()
        {
            SevenColumns(100);
            Assert.Throws<ArgumentException>(() => SevenColumns(101));
        }

        /// <summary>The columns of the A4 bar schedule (#2936): 199 mm of them, beside a margin of 5.</summary>
        private static readonly double[] Schedule = { 25, 9, 9, 9, 9, 9, 13, 13, 12, 12, 12, 12, 12, 12, 12, 13, 6 };

        [Fact]
        public void A_sheet_is_printed_smaller_only_where_a_printer_would_make_its_columns_too_wide_for_A4()
        {
            Assert.Equal(90, Form(columns: Schedule, leftMm: 5).PrintPercent);
            Assert.Equal(100, Form(columns: Schedule.Take(14).ToArray(), leftMm: 5).PrintPercent);
            Assert.Equal(88, Form(columns: Schedule, leftMm: 10).PrintPercent);
        }

        /// <summary>
        /// The room that the size leaves, on a made-up printer: one that rounds a digit of Calibri 11 (1038 of 2048 of its size) and each column up to its own dots, and
        /// that cannot reach the last 3 mm of the paper. What Excel and a real printer do is measured in Excel, not here.
        /// </summary>
        [Theory]
        [InlineData(300)]
        [InlineData(360)]
        [InlineData(600)]
        [InlineData(720)]
        [InlineData(1200)]
        public void The_size_leaves_room_for_a_printer_that_rounds_up_to_these_dots_and_at_100_there_is_none(int dots)
        {
            PrintedSheet form = Form(columns: Schedule, leftMm: 5);
            double digit = Math.Ceiling(11 / 72.0 * dots * 1038 / 2048);
            double printed = form.ColumnsMm.Sum(mm => Math.Ceiling(PrintedSheet.Pixels(mm) / 7.0 * digit)) / dots * 25.4;
            Assert.InRange(form.LeftMm + printed * form.PrintPercent / 100, 190, 210 - 3);
            Assert.True(form.LeftMm + printed > 210, "at 100% it stands on A4 too, so this printer proves nothing");
        }

        [Fact]
        public void The_fingerprint_is_the_same_for_two_sheets_made_alike_and_under_another_name()
        {
            string fingerprint = Of(Form());
            Assert.Equal(64, fingerprint.Length);
            Assert.Equal(fingerprint, Of(Form()));
            Assert.Equal(fingerprint, Of(Form(name: "Other")));
        }

        [Fact]
        public void The_fingerprint_is_the_same_in_the_culture_de_DE()
        {
            Assert.Equal(Of(Form()), Under.Culture("de-DE", () => Of(Form())));
        }

        public static IEnumerable<object[]> Changes()
        {
            yield return Case("a value", () => Form(first: Cell(N(2.5))));
            yield return Case("a number that becomes a text", () => Form(first: Cell(T("1.5"))));
            yield return Case("a format", () => Form(first: Cell(numberFormat: "0.0")));
            yield return Case("an alignment", () => Form(first: Cell(alignment: PrintedAlignment.Left)));
            yield return Case("a size", () => Form(first: Cell(points: 11)));
            yield return Case("Wraps", () => Form(first: Cell(wraps: false)));
            yield return Case("the left border", () => Form(first: Cell(left: PrintedBorder.Thin)));
            yield return Case("the top border", () => Form(first: Cell(top: PrintedBorder.Thin)));
            yield return Case("the right border", () => Form(first: Cell(right: PrintedBorder.Thin)));
            yield return Case("the bottom border", () => Form(first: Cell(bottom: PrintedBorder.Thin)));
            yield return Case("a range", () => Form(first: Cell(lastRow: 1)));
            yield return Case("the font", () => Form(font: "Calibri"));
            yield return Case("a width", () => Form(columns: new[] { 31.0, 20.0 }));
            yield return Case("a height", () => Form(rows: new[] { 6.0, 7.0 }));
            yield return Case("a page's rows", () => Form(pages: new[] { 1, 1 }));
            yield return Case("the left margin", () => Form(leftMm: 11));
            yield return Case("the top margin", () => Form(topMm: 13));
        }

        [Theory]
        [MemberData(nameof(Changes))]
        public void The_fingerprint_changes_with_each_part_of_the_sheet(string part, Func<object> changed)
        {
            Assert.NotEqual(Of(Form()), Of((PrintedSheet)changed()));
        }

        [Fact]
        public void The_hashed_text_names_its_format_and_writes_each_number_and_text_as_the_design_says()
        {
// As in the tables' fingerprints, a number goes by its bits: 32-bit and 64-bit Excel can spell one in two ways (#314).
            string B(double number) => BitConverter.DoubleToInt64Bits(number).ToString("x16");
            Assert.Equal("403e000000000000", B(30));
            Assert.Equal("mbi.printed-sheet/1\nfont\t5:Arial\ncolumns\t" + B(30) + "\t" + B(20) + "\nrows\t" + B(6) + "\t" + B(6) + "\npages\t2\nmargins\t" + B(10.5) + "\t" + B(12.25)
                         + "\ncell\t1\t2\t1\t1\tn" + B(1.5) + "\t-\tCentre\t" + B(10) + "\tTrue\tNone\tNone\tNone\tNone\n"
                         + "cell\t1\t2\t2\t2\tt2:00\t-\tLeft\t" + B(10) + "\tFalse\tNone\tNone\tNone\tNone\n", Form().Fingerprint(TextHasher.Instance));
        }

        [Fact]
        public void Values_holds_each_cell_s_value_at_its_range_s_upper_left_place_and_null_elsewhere()
        {
            // Three rows by two columns: a merged number, the text "00" beside its top, an empty cell under that, and a free row.
            object[,] values = new PrintedSheet("Schedule", "Arial", new[] { 30.0, 20.0 }, new[] { 6.0, 6.0, 6.0 },
                                                new PrintedCell[] { Cell(), At(1, 2, T("00")), At(2, 2) }, new[] { 3 }).Values();
            Assert.Equal(3, values.GetLength(0));
            Assert.Equal(2, values.GetLength(1));
            Assert.Equal(1.5, values[0, 0]);
            Assert.Null(values[1, 0]);
            Assert.Equal("00", values[0, 1]);
            Assert.Null(values[1, 1]);
            Assert.Null(values[2, 1]);
        }

        [Fact]
        public void A_set_says_nothing_about_printed_sheets_with_null_and_holds_the_list_it_is_given()
        {
            Assert.Null(new ResultSheetSet(Stamp(), new[] { BbsSheet() }).Printed);
            Assert.Empty(Set().Printed);
            PrintedSheet sheet = Form(), other = Form(name: "Other");
            Assert.Equal(new[] { sheet, other }, Set(sheet, other).Printed);
        }
    }
}
