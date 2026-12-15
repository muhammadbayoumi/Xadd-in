using System;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using Xunit;

namespace Platform.Tests.Editing
{
    public class TableSheetDraftTests
    {
        private static readonly TableSchema S =
            new TableSchema("zones", "Mod_Zones", new[] { "Type" },
                            new[]
                            {
                                new ColumnSpec("Type", ColumnType.Text, required: true),
                                new ColumnSpec("From", ColumnType.Number, required: true, unit: "mm", numberFormat: "0.000"),
                                new ColumnSpec("Count", ColumnType.Integer, required: false, width: 12.5),
                                new ColumnSpec("Turn", ColumnType.Choice, required: false, choices: new[] { "Left", "Right" }),
                            },
                            new TableSheetLayout("Mod Zones", "Mod Zones", "Each zone. Units: mm."));

        // A table on the sheet "Mod T" with its one column, and no title or description.
        private static TableSchema OneColumn(ColumnSpec column, string[] keys) =>
            new TableSchema("t", "Mod_T", keys, new[] { column }, new TableSheetLayout("Mod T"));

        [Fact]
        public void Inline_joins_the_choices_with_a_comma_in_their_order()
        {
            Assert.Equal("Left,Right", ChoiceLists.Inline(new[] { "Left", "Right" }));
            Assert.Equal("Right,Left", ChoiceLists.Inline(new[] { "Right", "Left" }));
        }

        [Fact]
        public void Inline_keeps_each_choice_as_written() =>
            Assert.Equal("One way,Two WAY", ChoiceLists.Inline(new[] { "One way", "Two WAY" }));

        [Fact]
        public void Inline_gives_nothing_for_no_choices() => Assert.Null(ChoiceLists.Inline(new string[0]));

        [Fact]
        public void Inline_gives_nothing_when_a_choice_holds_a_comma() =>
            Assert.Null(ChoiceLists.Inline(new[] { "Left", "Up, then left" }));

        [Fact]
        public void Inline_gives_nothing_when_the_list_would_read_as_a_formula()
        {
            Assert.Null(ChoiceLists.Inline(new[] { "=Left", "Right" }));
            Assert.Equal("Left,=Right", ChoiceLists.Inline(new[] { "Left", "=Right" }));
        }

        [Fact]
        public void Inline_keeps_a_list_of_exactly_the_limit()
        {
            string list = ChoiceLists.Inline(new[] { new string('a', 127), new string('b', 127) });

            Assert.Equal(ChoiceLists.MaxInlineLength, list.Length);
            Assert.Equal(new string('a', 127) + "," + new string('b', 127), list);
        }

        [Fact]
        public void Inline_gives_nothing_past_the_limit() =>
            Assert.Null(ChoiceLists.Inline(new[] { new string('a', 128), new string('b', 127) }));

        [Fact]
        public void Inline_refuses_bad_arguments()
        {
            Assert.Equal("choices", Assert.Throws<ArgumentNullException>(() => ChoiceLists.Inline(null)).ParamName);
            Assert.Equal("choices",
                         Assert.Throws<ArgumentException>(() => ChoiceLists.Inline(new[] { "Left", null })).ParamName);
        }

        [Fact]
        public void The_draft_takes_the_names_and_lines_from_the_schema()
        {
            TableSheetDraft draft = TableSheetDraft.For(S);

            Assert.Equal("Mod Zones", draft.SheetName);
            Assert.Equal("Mod_Zones", draft.TableName);
            Assert.Equal("Mod Zones", draft.Title);
            Assert.Equal("Each zone. Units: mm.", draft.Description);
        }

        [Fact]
        public void The_draft_takes_its_rows_from_the_layout()
        {
            TableSheetDraft draft = TableSheetDraft.For(S);

            Assert.Equal(TableSheetLayout.TitleRow, draft.TitleRow);
            Assert.Equal(TableSheetLayout.DescriptionRow, draft.DescriptionRow);
            Assert.Equal(TableSheetLayout.HeaderRow, draft.HeaderRow);
            Assert.Equal(TableSheetLayout.HeaderRow + 1, draft.FirstBodyRow);
        }

        [Fact]
        public void The_panes_freeze_under_the_header_row() =>
            Assert.Equal("A" + (TableSheetLayout.HeaderRow + 1).ToString(CultureInfo.InvariantCulture),
                         TableSheetDraft.For(S).FreezeAnchor);

        [Fact]
        public void The_columns_follow_the_schemas_order_from_column_A()
        {
            TableSheetDraft draft = TableSheetDraft.For(S);

            Assert.Equal(new[] { 1, 2, 3, 4 }, draft.Columns.Select(c => c.Column));
            Assert.Equal(new[] { "Type", "From", "Count", "Turn" }, draft.Columns.Select(c => c.Header));
        }

        [Fact]
        public void A_column_keeps_its_number_format() =>
            Assert.Equal(new[] { null, "0.000", null, null }, TableSheetDraft.For(S).Columns.Select(c => c.NumberFormat));

        [Fact]
        public void A_column_keeps_its_width() =>
            Assert.Equal(new double?[] { null, null, 12.5, null }, TableSheetDraft.For(S).Columns.Select(c => c.Width));

        [Fact]
        public void Only_a_choice_column_gets_a_list()
        {
            TableSheetDraft draft = TableSheetDraft.For(S);

            Assert.Equal(new[] { null, null, null, "Left,Right" }, draft.Columns.Select(c => c.ChoiceList));
            Assert.All(draft.Columns, c => Assert.False(c.ChoiceListLeftOut));
        }

        [Fact]
        public void A_choice_list_that_cannot_be_typed_in_is_left_out_and_said_so()
        {
            TableSchema schema = OneColumn(
                new ColumnSpec("Turn", ColumnType.Choice, required: false, choices: new[] { "Left", "Up, then left" }),
                new string[0]);

            ColumnDraft column = Assert.Single(TableSheetDraft.For(schema).Columns);

            Assert.Null(column.ChoiceList);
            Assert.True(column.ChoiceListLeftOut);
        }

        [Fact]
        public void A_choice_list_that_would_read_as_a_formula_is_left_out_and_said_so()
        {
            TableSchema schema = OneColumn(
                new ColumnSpec("Turn", ColumnType.Choice, required: false, choices: new[] { "=Left", "Right" }),
                new string[0]);

            ColumnDraft column = Assert.Single(TableSheetDraft.For(schema).Columns);

            Assert.Null(column.ChoiceList);
            Assert.True(column.ChoiceListLeftOut);
        }

        [Fact]
        public void A_layout_without_lines_has_none()
        {
            TableSheetDraft draft =
                TableSheetDraft.For(OneColumn(new ColumnSpec("Mark", ColumnType.Text, required: true), new[] { "Mark" }));

            Assert.Null(draft.Title);
            Assert.Null(draft.Description);
        }

        [Fact]
        public void The_draft_s_columns_are_a_copy()
        {
            TableSheetDraft draft = TableSheetDraft.For(S);

            Assert.NotSame(S.Columns, draft.Columns);
            Assert.Equal(4, draft.Columns.Count);
        }

        [Fact]
        public void For_refuses_a_missing_schema() =>
            Assert.Equal("schema", Assert.Throws<ArgumentNullException>(() => TableSheetDraft.For(null)).ParamName);
    }
}
