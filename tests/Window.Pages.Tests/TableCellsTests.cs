using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.window.pages;
using Xunit;

namespace Window.Pages.Tests
{
    /// <summary>What a table's cells show and open with, their sides and their lists, for every window (#2097).</summary>
    public class TableCellsTests
    {
        private const string Fixed = "Fixed", Plain = "Plain", Share = "Share", Name = "Name", Pick = "Pick", Bar = "Bar", Set = "Set", Worked = "Worked";

        private static readonly TableSchema Schema = new TableSchema("t", "T", new[] { Name }, new[]
        {
            new ColumnSpec(Name, ColumnType.Text, true),
            new ColumnSpec(Fixed, ColumnType.Number, false, numberFormat: "0.000", unit: "mm"),
            new ColumnSpec(Plain, ColumnType.Number, false),
            new ColumnSpec(Share, ColumnType.Number, false, numberFormat: "0%"),
            new ColumnSpec(Pick, ColumnType.Choice, false, choices: new[] { "Yes", "No" }),
            new ColumnSpec(Bar, ColumnType.Number, false),
            new ColumnSpec(Set, ColumnType.Text, false, side: ColumnSide.Right),
        }, new TableSheetLayout("T"));

        private static readonly NumberFormatInfo English = new NumberFormatInfo { NumberDecimalSeparator = ".", NumberGroupSeparator = "," };
        private static readonly NumberFormatInfo Comma = new NumberFormatInfo { NumberDecimalSeparator = ",", NumberGroupSeparator = "." };

        private static readonly BlankFallback Usual = new BlankFallback(Plain, row => N(75), "The usual one.");
        private static readonly DerivedColumn Volume = new DerivedColumn(Worked, Fixed, rows => null, "0.0", description: "Worked out.", numeric: true, unit: "m³");

        private static CellValue N(double number) => CellValue.FromNumber(number);
        private static CellValue T(string text) => CellValue.FromText(text);

        // The same table twice: from a page's part, and by the setters today's window calls.
        private static TableCells[] Both(NumberFormatInfo numbers = null)
        {
            var lists = new[] { new PickList(Name, new[] { "P1", "p1", "P2" }, v => v + " is not a type."), new PickList(Bar, new[] { "20", "25" }, v => v + " is not a size.") };
            var set = new TableCells(Schema, numbers ?? English);
            set.Add(Volume);
            set.Set(Usual);
            Assert.Equal(Set, set.Fill(" set "));
            foreach (PickList list in lists) set.Set(list);
            return new[]
            {
                set,
                new TableCells(new TablePart(Schema).WithDerived(new[] { Volume }).WithFallbacks(new[] { Usual }).WithNewRow(read => null, Set).WithLists(lists), numbers ?? English),
            };
        }

        public static IEnumerable<object[]> Numbers() => new[]
        {
            new object[] { Fixed, 512340.12345, "512340.123", "512340.12345" },
            new object[] { Fixed, 1234567.0004, "1234567.000", "1234567.0004" },
            new object[] { Fixed, 0.00001, "0.000", "1E-05" },
            new object[] { Fixed, -0.0004, "0.000", "-0.0004" },
            new object[] { Fixed, -0.4, "-0.400", "-0.4" },
            new object[] { Plain, -1.0, "-1", "-1" },
            new object[] { Plain, -9.0, "-9", "-9" },
            // Fifteen digits, all that Excel keeps of a typed number.
            new object[] { Plain, 123456789.012345, "123,456,789.012345", "123456789.012345" },
            new object[] { Plain, 0.1 + 0.2, "0.3", "0.3" },
            new object[] { Plain, 1e-12, "0", "1E-12" },
            new object[] { Plain, 1e20, "100,000,000,000,000,000,000", "1E+20" },
            new object[] { Share, 0.5, "50%", "0.5" },
        };

        [Theory]
        [MemberData(nameof(Numbers))]
        public void A_number_shows_in_its_columns_format_and_opens_whole(string column, double number, string shows, string opens)
        {
            foreach (TableCells cells in Both())
            {
                Assert.Equal((shows, opens), (cells.Shown(column, N(number)), cells.OpeningText(column, N(number))));
                Assert.Equal(shows, cells.Shown(column, cells.Typed(opens, Schema.FindColumn(column))));
            }
        }

        [Fact]
        public void The_users_decimal_sign_is_in_both_texts()
        {
            foreach (TableCells cells in Both(Comma))
                Assert.Equal(("512340,123", "512340,12345"), (cells.Shown(Fixed, N(512340.12345)), cells.OpeningText(Fixed, N(512340.12345))));
        }

        [Fact]
        public void What_is_no_number_opens_as_it_shows()
        {
            foreach (TableCells cells in Both())
                foreach (CellValue value in new[] { T("sixteen"), CellValue.FromBoolean(true), CellValue.FromError(2042) })
                {
                    Assert.Equal(value.ToString(), cells.Shown(Fixed, value));
                    Assert.Equal(value.ToString(), cells.OpeningText(Fixed, value));
                }
        }

        [Fact]
        public void A_blank_shows_its_fallback_and_opens_empty_and_the_new_row_shows_none()
        {
            foreach (TableCells cells in Both())
            {
                CellValue value = CellValue.Empty;
                Assert.Equal(ValueKind.Inherited, cells.KindOf(Plain, null, false, ref value, out BlankFallback shown));
                Assert.Equal(("75", "The usual one.", string.Empty), (cells.Shown(Plain, value), cells.DescriptionOf(Plain, shown), cells.OpeningText(Plain, CellValue.Empty)));

                value = CellValue.Empty;
                Assert.Equal(ValueKind.Typed, cells.KindOf(Plain, null, true, ref value, out shown));
                Assert.True(value.IsBlank && shown == null);
                value = N(3);
                Assert.Equal(ValueKind.Typed, cells.KindOf(Plain, null, false, ref value, out _));
                Assert.Equal(ValueKind.Derived, cells.KindOf(Worked, null, false, ref value, out _));
                Assert.Equal(ValueKind.Derived, cells.KindOf(Set, null, false, ref value, out _));
                Assert.Equal("Worked out.", cells.DescriptionOf(Worked, null));
            }
        }

        [Fact]
        public void A_value_typed_back_is_the_very_value()
        {
            foreach (TableCells cells in Both())
            {
                Assert.Equal(N(0.1 + 0.2), cells.Typed("0.3", Plain, N(0.1 + 0.2)));
                Assert.NotEqual(N(0.3), cells.Typed("0.3", Plain, N(0.1 + 0.2)));
                Assert.Equal(CellValue.FromError(2042), cells.Typed("#N/A", Plain, CellValue.FromError(2042)));
                Assert.Equal(N(612340.12345), cells.Typed("612340.12345", Fixed, N(512340.12345)));
                // The text it shows is not the one it opened with: it is typed, and means what it says.
                Assert.Equal(N(512340.123), cells.Typed("512340.123", Fixed, N(512340.12345)));
                Assert.Equal(CellValue.Empty, cells.Typed("", Fixed, N(1)));
                Assert.Equal(CellValue.Empty, cells.Typed(null, Fixed, CellValue.Empty));
            }
        }

        [Fact]
        public void A_text_typed_back_is_read_anew_so_a_number_held_as_text_becomes_one()
        {
            foreach (TableCells cells in Both())
            {
                Assert.Equal(new[] { N(12), N(16), N(1200) }, new[] { "12", " 16 ", "1,200" }.Select(text => cells.Typed(text, Fixed, T(text))));
                Assert.Equal(T("sixteen"), cells.Typed("sixteen", Fixed, T("sixteen")));
                Assert.Equal(T("12"), cells.Typed("12", Name, T("12")));
            }
        }

        [Fact]
        public void A_name_of_digits_typed_in_a_text_column_stays_the_text()
        {
            foreach (TableCells cells in Both())
            {
                Assert.Equal(T("007"), cells.Typed("007", Name, CellValue.Empty));
                Assert.Equal(N(7), cells.Typed("007", Plain, CellValue.Empty));
            }
        }

        [Fact]
        public void A_worked_out_columns_number_takes_its_own_format()
        {
            foreach (TableCells cells in Both()) Assert.Equal("12.3", cells.Shown(Worked, N(12.345)));
        }

        [Fact]
        public void A_text_of_spaces_alone_opens_empty()
        {
            foreach (TableCells cells in Both()) Assert.Equal((string.Empty, string.Empty), (cells.OpeningText(Name, T(" ")), cells.OpeningText(Plain, T("  "))));
        }

        [Fact]
        public void A_list_offers_each_item_once_and_tells_of_a_value_off_it()
        {
            foreach (TableCells cells in Both())
            {
                Assert.Equal(new[] { "P1", "P2" }, cells.ItemsOf(Name));
                Assert.Equal(new[] { "Yes", "No" }, cells.ItemsOf(Pick));
                Assert.Empty(cells.ItemsOf(Plain));
                Assert.Equal(new[] { null, null, "P9 is not a type.", null }, new[] { T(" P2 "), T("p1"), T("P9"), CellValue.Empty }.Select(v => cells.OffListWords(Name, v)));
                Assert.Equal("16 is not a size.", cells.OffListWords(Bar, N(16)));
                Assert.Null(cells.OffListWords(Pick, T("Maybe")));

                cells.Set(new PickList(Name, new string[0], v => "never"));
                Assert.Null(cells.OffListWords(Name, T("P9")));
                cells.Set(new PickList(Name, new[] { "P1" }));
                Assert.Null(cells.OffListWords(Name, T("P9")));
            }
        }

        [Fact]
        public void Headers_carry_their_unit_and_stand_over_their_values()
        {
            foreach (TableCells cells in Both())
            {
                Assert.Equal(new[] { "Fixed (mm)", "Plain", "Worked (m³)" }, new[] { Fixed, Plain, Worked }.Select(cells.HeaderText));
                Assert.Equal(new[] { false, true, true, false, true, true }, new[] { Name, Fixed, Plain, Pick, Set, Worked }.Select(cells.HeaderOnTheRight));
                Assert.Equal((TextSide.Right, TextSide.Left, TextSide.Middle), (cells.SideOf(Plain, CellKind.Number), cells.SideOf(Plain, CellKind.Text), cells.SideOf(Plain, CellKind.Error)));
                Assert.Equal((TextSide.Right, TextSide.Right), (cells.SideOf(Set, CellKind.Text), cells.SideOf(Worked, CellKind.Text)));
            }
        }
    }
}
