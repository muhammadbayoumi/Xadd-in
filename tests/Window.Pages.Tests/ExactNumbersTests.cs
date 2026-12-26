using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.window.pages;
using Xunit;

namespace Window.Pages.Tests
{
    /// <summary>The numbers Excel's clipboard holds in full, where its plain text holds only what each cell shows (#1975).</summary>
    public class ExactNumbersTests
    {
        private const string Space = "urn:schemas-microsoft-com:office:spreadsheet";
        private const string S = "<Cell><Data ss:Type=\"String\">12.5</Data></Cell>";

        private static string N(string number, string at = "") => "<Cell " + at + "><Data ss:Type=\"Number\">" + number + "</Data></Cell>";
        private static string Row(string cells, string at = "") => "<Row " + at + ">" + cells + "</Row>";
        private static string Sheet(string rows) => "<Worksheet ss:Name=\"Sheet1\"><Table>" + rows + "</Table></Worksheet>";
        private static string Book(string sheets, string before = "") =>
            "<?xml version=\"1.0\"?>" + before + "<Workbook xmlns=\"" + Space + "\" xmlns:ss=\"" + Space + "\">" + sheets + "</Workbook>";
        private static string OfType(string type, string text) => "<Cell><Data ss:Type=\"" + type + "\">" + text + "</Data></Cell>";

        private static void Reads(string xml, params (int Row, int Column, double Value)[] expected) =>
            Assert.Equal(expected.Select(e => (e.Row, e.Column, CellValue.FromNumber(e.Value))), ExactNumbers.Read(xml).Select(n => (n.Row, n.Column, n.Value)));

        public static IEnumerable<object[]> Tables()
        {
            object[] Case(string rows, params (int, int, double)[] read) => new object[] { rows, read };
            yield return Case(Row(N("12.123456") + S + N("7")), (0, 0, 12.123456), (0, 2, 7));
            yield return Case(Row(N("1") + N("2", "ss:Index=\"4\"") + N("3")), (0, 0, 1), (0, 3, 2), (0, 4, 3));
            yield return Case(Row(N("1", "ss:MergeAcross=\"2\"") + N("2")), (0, 0, 1), (0, 3, 2));
            yield return Case(Row(N("1")) + Row(N("2"), "ss:Index=\"5\"") + Row(N("3")), (0, 0, 1), (4, 0, 2), (5, 0, 3));
            yield return Case(Row("", "ss:Span=\"2\"") + Row(N("4")), (3, 0, 4));
            yield return Case(Row("<Cell/>" + N("1.2E3")), (0, 1, 1200));
            yield return Case(Row(N("-0") + N("1e-310") + N("0.30000000000000004")), (0, 0, 0), (0, 1, 0), (0, 2, 0.30000000000000004));
            yield return Case(Row(N("1", "ss:Index=\"16384\"")) + Row(N("2"), "ss:Index=\"1048576\""), (0, 16383, 1), (1048575, 0, 2));
            yield return Case(Row(OfType("DateTime", "2026-12-26T00:00:00.000") + OfType("Boolean", "1") + OfType("Error", "#N/A") + S));
            yield return Case(Row(N("x") + N("") + N("1,5") + N("NaN") + N("1e400")));
            foreach (string index in new[] { "1", "0", "-1", "x", "1.5", "2147483648", "1048577" })
                yield return Case(Row(N("1")) + Row(N("2"), "ss:Index=\"" + index + "\""));
            yield return Case(Row(N("1") + N("2", "ss:Index=\"1\"")));
            yield return Case(Row(N("1", "ss:Index=\"16385\"")));
            yield return Case(Row(N("1"), "ss:Span=\"2147483647\"") + Row(N("2")));
            yield return Case(Row(N("1", "ss:MergeAcross=\"2147483647\"") + N("2")));
            // A place it cannot trust after good ones, in a cell with no number, and a span that is no whole number.
            yield return Case(Row(N("1") + "<Cell ss:Index=\"0\"/>"));
            yield return Case(Row(N("1"), "ss:Span=\"two\""));
        }

        [Theory]
        [MemberData(nameof(Tables))]
        public void A_table_gives_its_numbers_where_they_stand_or_none_at_all(string rows, (int, int, double)[] read) => Reads(Book(Sheet(rows)), read);

        [Fact]
        public void The_clipboards_zeros_at_the_end_are_cut() => Reads(Book(Sheet(Row(N("1")))) + "\0\0", (0, 0, 1));

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("\0")]
        [InlineData("<a")]
        [InlineData("<a/>")]
        [InlineData("12.12\t7")]
        [InlineData("<!DOCTYPE a [<!ENTITY b \"1\">]><a/>")]
        public void A_text_that_is_no_such_table_gives_none_and_no_exception(string text) => Reads(text);

        [Fact]
        public void A_good_workbook_with_a_document_type_gives_none()
        {
            Reads(Book(Sheet(Row(N("1"))), "<!DOCTYPE Workbook [<!ENTITY b \"1\">]>"));
            Reads(Book(Sheet(Row(N("1")))), (0, 0, 1));
        }

        [Fact]
        public void The_first_sheets_table_is_the_copied_one() => Reads(Book(Sheet(Row(N("1"))) + Sheet(Row(N("2")))), (0, 0, 1));

        [Fact]
        public void A_table_of_another_format_gives_none() => Reads(Book(Sheet(Row(N("1")))).Replace(Space, "urn:another"));

        [Theory]
        [InlineData("de-DE")]
        [InlineData("ar-SA")]
        public void The_computers_own_separators_change_nothing(string culture)
        {
            CultureInfo before = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
                Reads(Book(Sheet(Row(N("12.123456") + S + N("7")))), (0, 0, 12.123456), (0, 2, 7));
            }
            finally
            {
                CultureInfo.CurrentCulture = before;
            }
        }
    }
}
