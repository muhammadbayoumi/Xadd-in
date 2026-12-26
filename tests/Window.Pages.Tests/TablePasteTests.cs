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

        private static TablePaste Paste(string at, string text, int height = 1, int width = 1, int start = 1,
            int count = 2, double[] exact = null, string culture = "en-US")
        {
            var cells = new TableCells(Schema, CultureInfo.GetCultureInfo(culture).NumberFormat);
            cells.Add(new DerivedColumn("Double", "Length", rows => rows.Select(r => N(0)).ToList()));
            var rows = Enumerable.Range(start, count - start + 1).Select(i => new TableEditorRow("P" + i, i,
                new Dictionary<string, CellValue> { ["Pile"] = T("P" + i), ["Length"] = N(10 + i), ["Cover"] = N(0) })).ToList();
            var columns = new[] { "Pile", "Length", "Double", "Cover" }.SkipWhile(h => h != at).ToList();
            var numbers = exact?.Select((n, i) => new ExactNumber(i, 0, N(n))).ToList();
            return TablePaste.Plan(Schema, cells, columns, rows, height, width, TablePaste.ClipboardBlock(text), numbers, new TableEditorWords());
        }

        [Fact]
        public void A_single_value_fills_both_rows_without_changing_them_during_planning()
        {
            var plan = Paste("Length", "7", 2);
            Assert.Equal(new[] { N(7), N(7) }, plan.Edits.Select(e => e.After));
            Assert.Equal(new[] { N(11), N(12) }, plan.Edits.Select(e => e.Row["Length"]));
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
    }
}
