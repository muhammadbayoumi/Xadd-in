using System;
using System.Collections.Generic;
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
            Assert.Equal(new[] { null, "0.000", "[<1000]General;#,##0", null }, TableSheetDraft.For(S).Columns.Select(c => c.NumberFormat));

        // #1768: Excel's Text, which keeps a name such as 1-01 as typed; the window's own format of the column stays none.
        [Fact]
        public void A_column_that_keeps_what_is_typed_is_formatted_as_text()
        {
            var name = new ColumnSpec("Pile", ColumnType.Text, required: true, keepsTyped: true);
            var schema = new TableSchema("piles", "Mod_Piles", new[] { "Pile" }, new[] { name }, new TableSheetLayout("Mod Piles"));

            Assert.Equal("@", Assert.Single(TableSheetDraft.For(schema).Columns).NumberFormat);
            Assert.Null(name.NumberFormat);
        }

        [Fact]
        public void Only_a_text_column_with_no_number_format_keeps_what_is_typed()
        {
            Assert.Throws<ArgumentException>(() => new ColumnSpec("Length", ColumnType.Number, required: true, keepsTyped: true));
            Assert.Throws<ArgumentException>(() => new ColumnSpec("Pile", ColumnType.Text, required: true, numberFormat: "0", keepsTyped: true));
        }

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

        private static IReadOnlyDictionary<string, CellValue> Cells(params (string Header, CellValue Value)[] cells) =>
            cells.ToDictionary(c => c.Header, c => c.Value);

        [Fact]
        public void A_draft_without_rows_has_none_and_spans_the_header_row_alone()
        {
            foreach (TableSheetDraft draft in new[]
            {
                TableSheetDraft.For(S),
                TableSheetDraft.For(S, null),
                TableSheetDraft.For(S, new IReadOnlyDictionary<string, CellValue>[0]),
            })
            {
                Assert.Equal(0, draft.StartingRowCount);
                Assert.Null(draft.StartingValues);
                Assert.Equal(draft.HeaderRow, draft.TableLastRow);
            }
        }

        // An empty table's ListColumn.DataBodyRange is null in Excel, its blank row being the insert row, not a body
        // row (probed 2026-12-21 on Excel 16, invisible instance); every column is formatted on that row instead.
        [Fact]
        public void A_draft_without_rows_formats_the_blank_row_under_the_header()
        {
            TableSheetDraft draft = TableSheetDraft.For(S);

            Assert.Equal(draft.FirstBodyRow, draft.FormatLastRow);
            Assert.True(draft.FormatLastRow > draft.HeaderRow);
        }

        [Fact]
        public void A_draft_with_rows_formats_its_body_rows()
        {
            TableSheetDraft draft = TableSheetDraft.For(S, new[] { Cells(("Type", CellValue.FromText("Z1"))), Cells(("Type", CellValue.FromText("Z2"))) });

            Assert.Equal(draft.TableLastRow, draft.FormatLastRow);
        }

        [Fact]
        public void Each_starting_value_is_put_under_its_column()
        {
            // The row names the columns out of the schema's order.
            TableSheetDraft draft = TableSheetDraft.For(S, new[]
            {
                Cells(("Turn", CellValue.FromText("Left")), ("Count", CellValue.FromNumber(3)), ("From", CellValue.FromNumber(1.5)),
                      ("Type", CellValue.FromText("Z1"))),
            });

            Assert.Equal(1, draft.StartingRowCount);
            Assert.Equal(1, draft.StartingValues.GetLength(0));
            Assert.Equal(4, draft.StartingValues.GetLength(1));
            Assert.Equal("Z1", draft.StartingValues[0, 0]);
            Assert.Equal(1.5, draft.StartingValues[0, 1]);
            Assert.Equal(3.0, draft.StartingValues[0, 2]);
            Assert.Equal("Left", draft.StartingValues[0, 3]);
            Assert.Equal(draft.HeaderRow + 1, draft.TableLastRow);
        }

        [Fact]
        public void A_column_the_row_does_not_name_is_written_blank()
        {
            TableSheetDraft draft = TableSheetDraft.For(S, new[] { Cells(("Type", CellValue.FromText("Z1")), ("Turn", CellValue.FromText("Right"))) });

            Assert.Equal("Z1", draft.StartingValues[0, 0]);
            Assert.Null(draft.StartingValues[0, 1]);
            Assert.Null(draft.StartingValues[0, 2]);
            Assert.Equal("Right", draft.StartingValues[0, 3]);
        }

        [Fact]
        public void Each_cell_kind_is_written_as_ExcelValues_gives_it()
        {
            CellValue[] cells = { CellValue.FromNumber(2.25), CellValue.FromText("A"), CellValue.FromBoolean(true), CellValue.Empty };
            TableSheetDraft draft = TableSheetDraft.For(S, new[]
            {
                Cells(("Type", cells[0]), ("From", cells[1]), ("Count", cells[2]), ("Turn", cells[3])),
            });

            for (int c = 0; c < cells.Length; c++) Assert.Equal(ExcelValues.ToValue2(cells[c]), draft.StartingValues[0, c]);
            Assert.IsType<double>(draft.StartingValues[0, 0]);
            Assert.IsType<bool>(draft.StartingValues[0, 2]);
            Assert.Null(draft.StartingValues[0, 3]);
        }

        [Fact]
        public void Two_rows_span_two_body_rows()
        {
            TableSheetDraft draft = TableSheetDraft.For(S, new[] { Cells(("Type", CellValue.FromText("Z1"))), Cells(("Type", CellValue.FromText("Z2"))) });

            Assert.Equal(2, draft.StartingRowCount);
            Assert.Equal(draft.HeaderRow + 2, draft.TableLastRow);
            Assert.Equal(draft.FirstBodyRow + 1, draft.TableLastRow);
            Assert.Equal("Z1", draft.StartingValues[0, 0]);
            Assert.Equal("Z2", draft.StartingValues[1, 0]);
        }

        [Fact]
        public void A_null_row_and_an_unknown_header_are_refused()
        {
            ArgumentException row = Assert.Throws<ArgumentException>("startingRows", () =>
                TableSheetDraft.For(S, new[] { Cells(("Type", CellValue.FromText("Z1"))), null }));
            Assert.StartsWith("A starting row is missing.", row.Message);

            // A header is compared as written.
            ArgumentException header = Assert.Throws<ArgumentException>("startingRows", () =>
                TableSheetDraft.For(S, new[] { Cells(("type", CellValue.FromText("Z1"))) }));
            Assert.StartsWith("A starting row names 'type', which is not one of the columns of 'Mod_Zones'.", header.Message);

            Assert.Equal("schema", Assert.Throws<ArgumentNullException>(() => TableSheetDraft.For(null, null)).ParamName);
        }
    }
}
