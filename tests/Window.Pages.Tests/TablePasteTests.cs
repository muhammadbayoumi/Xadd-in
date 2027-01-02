using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.window.pages;
using Xunit;

namespace Window.Pages.Tests
{
    public class TablePasteTests
    {
        private static readonly TableSchema Schema = new TableSchema("p", "Piles", new[] { "Pile" }, new[]
        {
            new ColumnSpec("Pile", ColumnType.Text, true),
            new ColumnSpec("Length", ColumnType.Number, true, numberFormat: "0.0"),
            new ColumnSpec("Cover", ColumnType.Number, false)
        }, new TableSheetLayout("Piles"));

        private static CellValue N(double d) => CellValue.FromNumber(d);
        private static CellValue T(string s) => CellValue.FromText(s);

        [Fact]
        public void A_number_pasted_back_by_its_opening_text_keeps_every_digit()
        {
            var cells = new TableCells(Schema, CultureInfo.InvariantCulture.NumberFormat);
            var value = N(1.2345678901234567);
            var row = new TableEditorRow("A", 2, new Dictionary<string, CellValue> { ["Length"] = value });
            var plan = TablePaste.Plan(Schema, cells, new[] { "Length" }, new[] { row }, 1, 1,
                TablePaste.ClipboardBlock(cells.OpeningText("Length", value)), null, new TableEditorWords());
            Assert.Empty(plan.Edits);
        }

        [Fact]
        public void Clipboard_text_quotes_special_fields_and_reads_back_both_rows()
        {
            var rows = new[] { new[] { "a\tb", "a\"b" }, new[] { "a\r\nb", "" } };
            string text = TablePaste.ClipboardText(rows);
            Assert.Equal("\"a\tb\"\t\"a\"\"b\"\r\n\"a\r\nb\"\t\r\n", text);
            Assert.Equal(rows, TablePaste.ClipboardBlock(text).ToArray());
        }

        private static TablePaste Paste(string at, string text, int height = 1, int width = 1, int start = 1,
            int count = 2, double[] exact = null, string culture = "en-US", bool plain = false, string xml = null, bool blankCover = false)
        {
            var cells = new TableCells(Schema, CultureInfo.GetCultureInfo(culture).NumberFormat);
            cells.Add(new DerivedColumn("Double", "Length", rows => rows.Select(r => N(0)).ToList()));
            var rows = Enumerable.Range(start, count - start + 1).Select(i => new TableEditorRow("P" + i, i,
                new Dictionary<string, CellValue> { ["Pile"] = T("P" + i), ["Length"] = N(10 + i), ["Cover"] = blankCover ? CellValue.Empty : N(0) })).ToList();
            var columns = (plain ? new[] { "Pile", "Length", "Cover" } : new[] { "Pile", "Length", "Double", "Cover" }).SkipWhile(h => h != at).ToList();
            if (exact != null) xml = string.Concat(exact.Select(n => "<Row>" + Number(n) + "</Row>"));
            const string ns = "urn:schemas-microsoft-com:office:spreadsheet";
            var numbers = ExactNumbers.Read("<Table xmlns='" + ns + "' xmlns:s='" + ns + "'>" + xml + "</Table>");
            return TablePaste.Plan(Schema, cells, columns, rows, height, width, TablePaste.ClipboardBlock(text), numbers, new TableEditorWords());
        }

        [Fact]
        public void A_single_value_fills_both_rows_without_changing_them_during_planning()
        {
            var plan = Paste("Length", "7", 2);
            Assert.Equal(new[] { N(7), N(7) }, plan.Edits.Select(e => e.After));
            Assert.Equal(new[] { N(11), N(12) }, plan.Edits.Select(e => e.Row["Length"]));
        }

        /// <summary>A number is read with the separator it is shown with, and without it (#1395).</summary>
        [Theory]
        [InlineData("9,000", "en-US")]
        [InlineData("9000", "en-US")]
        [InlineData("9.000", "de-DE")]
        [InlineData("9000", "de-DE")]
        public void A_number_pastes_with_and_without_its_separator(string text, string culture)
        {
            Assert.Equal(N(9000), Assert.Single(Paste("Length", text, culture: culture).Edits).After);
        }

        [Fact]
        public void A_misplaced_separator_is_not_read_as_a_number()
        {
            var plan = Paste("Length", "1,5");
            Assert.NotNull(plan.Refusal);
        }

        [Fact]
        public void A_longer_block_adds_the_excess()
        {
            var plan = Paste("Cover", "1\n2\n3", 2);
            Assert.Equal(new[] { N(1), N(2) }, plan.Edits.Select(e => e.After));
            Assert.Equal(N(3), Assert.Single(plan.Inserted)["Cover"]);
        }

        [Fact]
        public void A_rectangle_repeats_only_in_whole_blocks()
        {
            var plan = Paste("Pile", "A\t1\nB\t2", 4, 2, count: 4);
            Assert.Equal(new[] { T("A"), N(1), T("B"), N(2), T("A"), N(1), T("B"), N(2) }, plan.Edits.Select(e => e.After));
            Assert.Equal(new[] { N(1), N(2) }, Paste("Length", "1\n2", 3, count: 4).Edits.Select(e => e.After));
        }

        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        public void A_worked_out_column_refuses_everything(int height)
        {
            var plan = Paste("Length", "5\t6", height);
            Assert.Equal("Double", plan.Refusal.Header);
            Assert.Equal("Double is worked out, so nothing can be pasted in it. Paste the columns on each side of it separately.", plan.Refusal.Message);
            Assert.Empty(plan.Edits);
        }

        [Fact]
        public void The_last_column_is_named()
        {
            var refusal = Paste("Cover", "5\t6").Refusal;
            Assert.Equal("Cover", refusal.Header);
            Assert.Equal("You copied more columns than there are from here to Cover, the last one. Copy fewer, or start further left.", refusal.Message);
        }

        [Fact]
        public void A_bad_new_row_discards_earlier_changes()
        {
            var plan = Paste("Pile", "P2\t20\nP3\t30\nP4\tx", start: 2);
            Assert.Equal(3, plan.Refusal.Line);
            Assert.Null(plan.Refusal.Row);
            Assert.Empty(plan.Edits);
            Assert.Empty(plan.Inserted);
        }

        [Fact]
        public void Only_an_exact_number_that_rounds_to_the_shown_number_is_taken()
        {
            var plan = Paste("Length", "12.12\n7", exact: new[] { 12.123456, 99 });
            Assert.Equal(new[] { N(12.123456), N(7) }, plan.Edits.Select(e => e.After));
        }

        [Theory]
        [InlineData("1.2E+05", "en-US", 123456, 123456)]
        [InlineData("12,12", "de-DE", 12.123456, 12.123456)]
        [InlineData("12.120", "en-US", 12.123456, 12.12)]
        [InlineData("1.2e-3", "en-US", 0.00123456, 0.00123456)]
        public void Precision_counts_the_decimal_sign_and_exponent(string text, string culture, double exact, double expected)
        {
            Assert.Equal(N(expected), Assert.Single(Paste("Length", text, exact: new[] { exact }, culture: culture).Edits).After);
        }

        [Fact]
        public void Text_stays_as_shown()
        {
            Assert.Equal(T("12.12"), Assert.Single(Paste("Pile", "12.12", exact: new[] { 12.123456 }).Edits).After);
        }

        [Theory]
        [InlineData("50%")]
        [InlineData("####")]
        public void An_exact_number_cannot_replace_invalid_text(string text)
        {
            Assert.NotNull(Paste("Length", text, exact: new[] { 0.5 }).Refusal);
        }

        [Theory]
        [InlineData("12.13", 12.125, "en-US", 12.125)]
        [InlineData("12.13", 12.1249, "en-US", 12.13)]
        [InlineData("1.234,5", 1234.5432, "de-DE", 1234.5432)]
        [InlineData("512,340", 512340.4, "en-US", 512340.4)]
        public void Rounding_uses_the_last_digit_shown(string text, double full, string culture, double expected)
        {
            Assert.Equal(N(expected), Assert.Single(Paste("Length", text, exact: new[] { full }, culture: culture).Edits).After);
        }

        [Fact]
        public void Hidden_rows_discard_all_exact_numbers()
        {
            var plan = Paste("Length", "12\n12\n15", count: 3, exact: new[] { 12.1, 12.4, 11.6, 15 });
            Assert.Equal(new[] { N(12), N(15) }, plan.Edits.Select(e => e.After)); // P2 already holds 12.
        }

        [Theory]
        [InlineData("String", "mark")]
        [InlineData("DateTime", "2026-01-01T00:00:00")]
        [InlineData("Boolean", "0")]
        [InlineData("Error", "#REF!")]
        public void Every_filled_place_must_match(string type, string data)
        {
            string xml = "<Row>" + Number(12.1) + "<Cell><Data s:Type='" + type + "'>" + data + "</Data></Cell></Row>";
            Assert.Equal(N(12), Assert.Single(Paste("Length", "12", xml: xml).Edits).After);
            Assert.Equal(N(12), Paste("Length", "12\t", plain: true, xml: xml).Edits[0].After);
            Assert.Equal(N(12.1), Paste("Length", "12\t5", plain: true, xml: xml).Edits[0].After);
        }

        [Fact]
        public void Empty_strings_are_blank_and_missing_content_discards_all_numbers()
        {
            string xml = "<Row>" + Number(12.1) + "<Cell><Data s:Type='String'/></Cell></Row>";
            Assert.Equal(N(12.1), Assert.Single(Paste("Length", "12\t", plain: true, xml: xml, blankCover: true).Edits).After);
            Assert.Equal(N(12), Paste("Length", "12\t5", plain: true, xml: xml).Edits[0].After);
        }

        [Fact]
        public void Exact_numbers_repeat_with_their_block_in_both_directions()
        {
            Assert.Equal(new[] { N(1.1), N(2.2), N(1.1), N(2.2) },
                Paste("Length", "1\n2", 4, count: 4, exact: new[] { 1.1, 2.2 }).Edits.Select(e => e.After));
            Assert.Equal(new[] { N(1.1), N(1.1) },
                Paste("Length", "1", width: 2, plain: true, exact: new[] { 1.1 }).Edits.Select(e => e.After));
            string xml = "<Row>" + Number(1.1) + Number(2.2) + "</Row><Row>" + Number(3.3) + Number(4.4) + "</Row>";
            Assert.Equal(new[] { N(1.1), N(2.2), N(3.3), N(4.4) },
                Paste("Length", "1\t2\n3\t4", plain: true, xml: xml).Edits.Select(e => e.After));
        }

        [Fact]
        public void Short_lines_and_partial_repeats_leave_the_rest_alone()
        {
            Assert.Equal(new[] { T("a"), N(5) }, Paste("Pile", "a\t5", width: 3, plain: true).Edits.Select(e => e.After));
            Assert.Equal(new[] { N(1.1), N(2.2), N(3.3) },
                Paste("Length", "1.1\t2.2\n3.3", plain: true).Edits.Select(e => e.After));
            Assert.Empty(Paste("Length", "11").Edits);
        }

        [Fact]
        public void A_derived_column_precedes_overflow_and_only_new_rows_allow_blank_length()
        {
            Assert.Equal("Double", Paste("Length", "1\t2\t3\t4").Refusal.Header);
            Assert.Equal("Length", Paste("Pile", "a\t\t5", plain: true).Refusal.Header);
            var added = Assert.Single(Paste("Pile", "a\t\t5", start: 3, plain: true).Inserted);
            Assert.True(added["Length"].IsBlank);
        }

        [Fact]
        public void A_heading_row_is_left_out_when_pasting_data_under_it()
        {
            var plan = Paste("Pile", "Pile\tLength\tCover\nA\t1\t5\nB\t2\t6", plain: true);
            Assert.Null(plan.Refusal);
            Assert.Empty(plan.Inserted);
            Assert.Equal(new[] { T("A"), N(1), N(5), T("B"), N(2), N(6) }, plan.Edits.Select(e => e.After));
            Assert.Equal(new[] { "P1", "P1", "P1", "P2", "P2", "P2" }, plan.Edits.Select(e => e.Row.Key));
        }

        [Fact]
        public void Headings_ignore_case_and_outer_spaces()
        {
            var plan = Paste("Pile", " pile \tLENGTH\nA\t1");
            Assert.Null(plan.Refusal);
            Assert.Empty(plan.Inserted);
            Assert.Equal(new[] { T("A"), N(1) }, plan.Edits.Select(e => e.After));
        }

        [Fact]
        public void A_single_value_under_a_heading_fills_both_rows()
        {
            var plan = Paste("Length", "Length\n7", height: 2);
            Assert.Null(plan.Refusal);
            Assert.Equal(new[] { N(7), N(7) }, plan.Edits.Select(e => e.After));
            Assert.Equal(new[] { "P1", "P2" }, plan.Edits.Select(e => e.Row.Key));
        }

        [Fact]
        public void Extra_rows_under_a_heading_are_inserted()
        {
            var plan = Paste("Length", "Length\n7\n8\n9");
            Assert.Null(plan.Refusal);
            Assert.Equal(new[] { N(7), N(8) }, plan.Edits.Select(e => e.After));
            Assert.Equal(N(9), Assert.Single(plan.Inserted)["Length"]);
        }

        [Fact]
        public void A_refusal_under_a_heading_still_counts_the_heading_line()
        {
            var plan = Paste("Pile", "Pile\tLength\nP1\t20\nP2\tx");
            Assert.NotNull(plan.Refusal);
            Assert.Equal(3, plan.Refusal.Line);
            Assert.Empty(plan.Edits);
        }

        [Fact]
        public void A_refusal_on_a_new_row_under_a_heading_counts_the_heading_line()
        {
            var plan = Paste("Pile", "Pile\tLength\nP1\t20\nP2\t30\nP4\tx");
            Assert.NotNull(plan.Refusal);
            Assert.Null(plan.Refusal.Row);
            Assert.Equal(4, plan.Refusal.Line);
            Assert.StartsWith("Line 4 of what you copied: ", plan.Refusal.Message);
            Assert.Empty(plan.Edits);
            Assert.Empty(plan.Inserted);
        }

        [Fact]
        public void Exact_numbers_under_a_heading_keep_their_places()
        {
            string xml = "<Row><Cell><Data s:Type='String'>Length</Data></Cell></Row><Row>" + Number(12.123456) + "</Row>";
            var plan = Paste("Length", "Length\n12.12", xml: xml);
            Assert.Null(plan.Refusal);
            Assert.Equal(N(12.123456), Assert.Single(plan.Edits).After);
            Assert.False(plan.UsedShownNumbers);
        }

        [Theory]
        [InlineData("Length", false)]
        [InlineData("Length\tPile\n1\t2", true)]
        [InlineData("Length\t\n1\t2", true)]
        public void Unmatched_or_lone_headings_are_still_read_as_data(string text, bool plain)
        {
            var plan = Paste("Length", text, plain: plain);
            Assert.NotNull(plan.Refusal);
            Assert.Equal(1, plan.Refusal.Line);
        }

        [Fact]
        public void A_text_column_alone_keeps_a_first_line_that_names_it()
        {
            var plan = Paste("Pile", "Pile\nB");
            Assert.Null(plan.Refusal);
            Assert.Equal(new[] { T("Pile"), T("B") }, plan.Edits.Select(e => e.After));
        }

        [Fact]
        public void A_worked_out_column_still_refuses_before_skipping_headings()
        {
            var plan = Paste("Length", "Length\tDouble\n1\t2");
            Assert.Equal("Double", plan.Refusal.Header);
            Assert.Equal("Double is worked out, so nothing can be pasted in it. Paste the columns on each side of it separately.", plan.Refusal.Message);
            Assert.Empty(plan.Edits);
        }

        [Fact]
        public void A_heading_row_skips_fields_that_are_left_out()
        {
            var cells = new TableCells(Schema, CultureInfo.GetCultureInfo("en-US").NumberFormat);
            var row = new TableEditorRow("P1", 1,
                new Dictionary<string, CellValue> { ["Pile"] = T("P1"), ["Length"] = N(11), ["Cover"] = N(0) });
            var plan = TablePaste.Plan(Schema, cells, new[] { "Pile", "Length" }, new[] { row }, 1, 1,
                TablePaste.ClipboardBlock("Pile\tMine\tLength\nA\tz\t1"), null, new TableEditorWords(), fields: new[] { 0, 2 });
            Assert.Null(plan.Refusal);
            Assert.Equal(new[] { T("A"), N(1) }, plan.Edits.Select(e => e.After));
        }

        [Fact]
        public void A_heading_row_does_not_count_against_can_add_false()
        {
            var cells = new TableCells(Schema, CultureInfo.GetCultureInfo("en-US").NumberFormat);
            var row = new TableEditorRow("P1", 1,
                new Dictionary<string, CellValue> { ["Pile"] = T("P1"), ["Length"] = N(11), ["Cover"] = N(0) });
            var plan = TablePaste.Plan(Schema, cells, new[] { "Length" }, new[] { row }, 1, 1,
                TablePaste.ClipboardBlock("Length\n7"), null, new TableEditorWords(), canAdd: false);
            Assert.Null(plan.Refusal);
            Assert.Equal(N(7), Assert.Single(plan.Edits).After);
        }

        [Fact]
        public void Warning_says_what_was_left_out_or_rounded()
        {
            var words = new TableEditorWords();
            const string heading = "<Row><Cell><Data s:Type='String'>Length</Data></Cell></Row>";
            Assert.Null(Paste("Length", "7", exact: new[] { 7.0 }).Warning(words));
            Assert.Equal(words.PasteWithoutHeadings, Paste("Length", "Length\n7", xml: heading + "<Row>" + Number(7) + "</Row>").Warning(words));
            Assert.Equal(words.PasteAsShown, Paste("Length", "12\n12\n15", count: 3, exact: new[] { 12.1, 12.4, 11.6, 15 }).Warning(words));
            string xml = heading + string.Concat(new[] { 12.1, 12.4, 11.6, 15 }.Select(n => "<Row>" + Number(n) + "</Row>"));
            Assert.Equal(words.PasteWithoutHeadings + "\n" + words.PasteAsShown,
                Paste("Length", "Length\n12\n12\n15", count: 3, xml: xml).Warning(words));
        }

        private static string Number(double n) =>
            "<Cell><Data s:Type='Number'>" + n.ToString("R", CultureInfo.InvariantCulture) + "</Data></Cell>";

    }
}
