using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.window.pages;
using Xunit;

namespace Window.Pages.Tests
{
    /// <summary>The numbers of a window's edits, and what a table tells of a cell and of an edit (#2101).</summary>
    public class TableAnswerTests
    {
        private const string Pile = "Pile", Length = "Length", Cover = "Cover", Double = "Double", Set = "Set";

        private static readonly TableSchema Schema = new TableSchema("piles", "Piles", new[] { Pile }, new[]
        {
            new ColumnSpec(Pile, ColumnType.Text, true),
            new ColumnSpec(Length, ColumnType.Number, false, numberFormat: "0.0"),
            new ColumnSpec(Cover, ColumnType.Number, false),
            new ColumnSpec(Set, ColumnType.Number, false, numberFormat: "0"),
        }, new TableSheetLayout("Piles"));

        private static readonly TablePart Part = new TablePart(Schema)
            .WithDerived(new[] { new DerivedColumn(Double, Length, rows => null, "0.0", description: "Twice the length.", numeric: true) })
            .WithFallbacks(new[] { new BlankFallback(Cover, row => N(75), "The usual cover.") })
            .WithNewRow(read => null, Set);

        private static TableCells Cells(string point = ".") => new TableCells(Part, new NumberFormatInfo { NumberDecimalSeparator = point, NumberGroupSeparator = " " });

        private static CellValue N(double number) => CellValue.FromNumber(number);

        private static TableEditorRow Row(params (string Header, CellValue Value)[] values)
        {
            var row = new TableEditorRow("P1", 2, new Dictionary<string, CellValue>(StringComparer.OrdinalIgnoreCase));
            foreach ((string header, CellValue value) in values) row.Set(header, value);
            return row;
        }

        private static string Said(ShownCell cell) =>
            string.Join("|", cell.Row, cell.Header, cell.Text, cell.Opens, cell.Side, cell.State, cell.Kind, cell.Says ?? "-", cell.Reason ?? "-", cell.Held ?? "-");

        [Fact]
        public void An_edit_number_goes_up_in_the_whole_window()
        {
            var numbers = new EditNumbers();
            Assert.Equal(0, numbers.Highest);

            foreach (int number in new[] { 1, 2, 7 }) numbers.Receive(number);

            Assert.Equal(7, numbers.Highest);
            foreach (int number in new[] { 7, 6, 0, -1 })
                Assert.Equal("number", Assert.Throws<ArgumentOutOfRangeException>(() => numbers.Receive(number)).ParamName);
            Assert.Equal(7, numbers.Highest);
        }

        [Fact]
        public void A_written_cell_shows_its_format_and_opens_in_full()
        {
            TableEditorRow row = Row((Length, N(20.26)));
            Assert.Equal("1|Length|20.3|20.26|Right|Written|Typed|-|-|-", Said(ShownCell.Of(Cells(), 1, Length, row, N(20.26), CellState.Written)));
            Assert.Equal("1|Length|20,3|20,26|Right|Waiting|Typed|-|-|-", Said(ShownCell.Of(Cells(","), 1, Length, row, N(20.26), CellState.Waiting)));
            Assert.Equal("4|Pile|P1|P1|Left|Written|Typed|-|-|-", Said(ShownCell.Of(Cells(), 4, Pile, row, CellValue.FromText("P1"), CellState.Written)));
            // A text in a number column stands where a text stands.
            Assert.Equal("1|Length|3,1|3,1|Left|Written|Typed|-|-|-", Said(ShownCell.Of(Cells(), 1, Length, row, CellValue.FromText("3,1"), CellState.Written)));
        }

        [Fact]
        public void A_blank_cell_with_a_fallback_shows_it_and_opens_empty()
        {
            Assert.Equal("1|Cover|75||Right|Written|Inherited|The usual cover.|-|-", Said(ShownCell.Of(Cells(), 1, Cover, Row(), CellValue.Empty, CellState.Written)));
            Assert.Equal("1|Cover|60|60|Right|Written|Typed|-|-|-", Said(ShownCell.Of(Cells(), 1, Cover, Row(), N(60), CellState.Written)));
            Assert.Equal("1|Length|||Left|Written|Typed|-|-|-", Said(ShownCell.Of(Cells(), 1, Length, Row(), CellValue.Empty, CellState.Written)));
        }

        [Fact]
        public void What_is_worked_out_opens_as_it_is_shown()
        {
            // Nothing is typed there, so its exact value is nobody's to open.
            Assert.Equal("1|Double|40.5|40.5|Right|Written|Derived|Twice the length.|-|-", Said(ShownCell.Of(Cells(), 1, Double, Row(), N(40.52), CellState.Written)));
            Assert.Equal("1|Set|3|3|Right|Written|Derived|-|-|-", Said(ShownCell.Of(Cells(), 1, Set, Row(), N(3.2), CellState.Written)));
        }

        /// <summary>The separator between the thousands is for reading: an edit and a copy take the plain number (#1395).</summary>
        [Fact]
        public void The_thousands_separator_is_shown_and_never_opened()
        {
            var columns = new TablePart(new TableSchema("t", "T", new[] { "Mark" }, new[]
            {
                new ColumnSpec("Mark", ColumnType.Text, true),
                new ColumnSpec("Length", ColumnType.Number, false),
                new ColumnSpec("East", ColumnType.Number, false, numberFormat: "0.000"),
            }, new TableSheetLayout("T"))).WithDerived(new[] { new DerivedColumn("Mass", "Length", rows => null, "#,##0.0", numeric: true) });
            string Both(string header, double number, string culture)
            {
                ShownCell cell = ShownCell.Of(new TableCells(columns, CultureInfo.GetCultureInfo(culture).NumberFormat), 1, header, Row(), N(number), CellState.Written);
                return cell.Text + "|" + cell.Opens;
            }

            Assert.Equal("9,000|9000", Both("Length", 9000, "en-US"));
            Assert.Equal("-12,000.5|-12000.5", Both("Length", -12000.5, "en-US"));
            Assert.Equal("9.000,5|9000,5", Both("Length", 9000.5, "de-DE"));
            Assert.Equal("1,234.6|1234.6", Both("Mass", 1234.56, "en-US"));
            Assert.Equal("1.234,6|1234,6", Both("Mass", 1234.56, "de-DE"));
            // A blank that shows a worked-out value opens empty and copies the plain number.
            ShownCell blank = ShownCell.Of(new TableCells(new TablePart(Schema).WithFallbacks(new[] { new BlankFallback(Cover, row => N(1200), "All.") }),
                CultureInfo.GetCultureInfo("en-US").NumberFormat), 1, Cover, Row(), CellValue.Empty, CellState.Written);
            Assert.Equal(("1,200", "", "1200"), (blank.Text, blank.Opens, blank.Copies));
            // A coordinate keeps its format, and a number held in a column of names is a name.
            Assert.Equal("512340.123|512340.1234", Both("East", 512340.1234, "en-US"));
            Assert.Equal("12000|12000", Both("Mark", 12000, "en-US"));
        }

        [Fact]
        public void A_refused_cell_keeps_the_typed_text_beside_the_project_s_value()
        {
            const string words = "'Length' needs a number, not the text '12,5'.";
            // The project's value is written as the cell would open with it: 11, and not 11.0.
            Assert.Equal("1|Length|12,5|12,5|Left|Refused|Typed|-|" + words + "|11", Said(ShownCell.Refused(Cells(), 1, Length, "12,5", words, N(11))));
            // A number that was refused stands where a number stands, and in the format of nothing: it is what was typed.
            Assert.Equal("1|Length|99.00|99.00|Right|Refused|Typed|-|Too long.|20.26", Said(ShownCell.Refused(Cells(), 1, Length, "99.00", "Too long.", N(20.26))));
            Assert.Equal("1|Pile|||Left|Refused|Typed|-|No key.|P1", Said(ShownCell.Refused(Cells(), 1, Pile, "", "No key.", CellValue.FromText("P1"))));
            // A blank cell that shows a fallback is blank in the project.
            Assert.Equal("1|Cover|x|x|Left|Refused|Typed|-|No.|", Said(ShownCell.Refused(Cells(), 1, Cover, "x", "No.", CellValue.Empty)));
            // The text stands where it stood when the project's value changes beside it, also to one that reads the same.
            foreach (CellValue held in new[] { N(11), CellValue.FromError(2042) })
                Assert.Equal((TextSide.Left, "#N/A"), (ShownCell.Refused(Cells(), 1, Length, "#N/A", "No.", held).Side, ShownCell.Refused(Cells(), 1, Length, "#N/A", "No.", held).Text));
            Assert.Throws<ArgumentException>(() => ShownCell.Refused(Cells(), 1, Pile, "P2", " ", CellValue.Empty));
            Assert.Throws<ArgumentOutOfRangeException>(() => ShownCell.Of(Cells(), 1, Pile, Row(), CellValue.Empty, CellState.Refused));
        }

        [Fact]
        public void Two_cells_are_one_only_when_all_they_say_is_the_same()
        {
            TableCells cells = Cells();
            ShownCell Written(int row = 1, string header = Length, double value = 11, CellState state = CellState.Written) => ShownCell.Of(cells, row, header, Row(), N(value), state);
            ShownCell Refused(string reason = "No.", double held = 11) => ShownCell.Refused(cells, 1, Length, "x", reason, N(held));

            Assert.Equal(Written(), Written());
            Assert.Equal(Written().GetHashCode(), Written().GetHashCode());
            Assert.Equal(Refused(), Refused());
            // 11.04 is shown as 11.0 too, and opens with another text.
            Assert.All(new[] { Written(row: 2), Written(header: Cover), Written(value: 11.04), Written(state: CellState.Waiting), Refused(), null }, other => Assert.NotEqual(Written(), other));
            Assert.NotEqual(Refused(), Refused(reason: "Never."));
            Assert.NotEqual(Refused(), Refused(held: 12));
            // The text TRUE and the value TRUE read the same, and stand on two sides.
            Assert.NotEqual(ShownCell.Of(cells, 1, Length, Row(), CellValue.FromText("TRUE"), CellState.Written), ShownCell.Of(cells, 1, Length, Row(), CellValue.FromBoolean(true), CellState.Written));
            // What a value says of itself counts too: another product's words, or none.
            var silent = new TableCells(new TablePart(Schema).WithFallbacks(new[] { new BlankFallback(Cover, row => N(75), "Another one.") }), cells.Numbers);
            Assert.NotEqual(ShownCell.Of(cells, 1, Cover, Row(), CellValue.Empty, CellState.Written), ShownCell.Of(silent, 1, Cover, Row(), CellValue.Empty, CellState.Written));
        }

        private static News Told(IEnumerable<ShownCell> cells, IEnumerable<int> order) => new News { Cells = cells.ToList(), Order = order?.ToArray() };

        [Fact]
        public void An_answer_says_what_became_of_an_edit_or_that_none_was_made()
        {
            var cells = new[] { ShownCell.Of(Cells(), 1, Length, Row(), N(11), CellState.Written), ShownCell.Of(Cells(), 1, Double, Row(), N(22), CellState.Written) };

            TableAnswer written = TableAnswer.ToEdit(4, CellState.Written, null, Told(cells, null));
            Assert.Equal((4, CellState.Written, null, null), (written.Number, written.Became, written.Reason, written.Order));
            Assert.Equal(cells, written.Cells);

            TableAnswer refused = TableAnswer.ToEdit(5, CellState.Refused, "This row was deleted, so the value was not saved.", Told(new ShownCell[0], new[] { 2 }));
            Assert.Equal((5, CellState.Refused, "This row was deleted, so the value was not saved."), (refused.Number, refused.Became, refused.Reason));
            Assert.Equal(new[] { 2 }, refused.Order);

            TableAnswer read = TableAnswer.ToChange(Told(cells, new[] { 4, 1, 3 }));
            Assert.Equal((null, null, null), (read.Number, read.Became, read.Reason));
            Assert.Equal(new[] { 4, 1, 3 }, read.Order);
            Assert.Equal(cells, read.Cells);

            // The rows are the same ones: only their cells changed.
            TableAnswer worked = TableAnswer.ToChange(Told(cells.Skip(1), null));
            Assert.Equal((null, null), (worked.Number, worked.Order));
            Assert.Equal(Double, Assert.Single(worked.Cells).Header);
        }

        [Fact]
        public void An_answer_that_says_nothing_or_two_things_is_refused()
        {
            var none = new ShownCell[0];
            Assert.Throws<ArgumentException>(() => TableAnswer.ToEdit(1, CellState.Refused, null, Told(none, null)));
            Assert.Throws<ArgumentException>(() => TableAnswer.ToEdit(1, CellState.Refused, " ", Told(none, null)));
            Assert.Throws<ArgumentException>(() => TableAnswer.ToEdit(1, CellState.Written, "Why?", Told(none, null)));
            Assert.Throws<ArgumentException>(() => TableAnswer.ToChange(Told(none, null)));
            // A table whose last row went: the list of rows changed, to none.
            Assert.Empty(TableAnswer.ToChange(Told(none, new int[0])).Order);
        }

        [Fact]
        public void An_answer_does_not_change_with_the_lists_it_was_made_from()
        {
            var cells = new List<ShownCell> { ShownCell.Of(Cells(), 1, Length, Row(), N(11), CellState.Written) };
            var order = new List<int> { 1, 2 };
            TableAnswer answer = TableAnswer.ToChange(Told(cells, order));

            cells.Clear();
            order.Add(3);

            Assert.Single(answer.Cells);
            Assert.Equal(new[] { 1, 2 }, answer.Order);
        }
    }
}
