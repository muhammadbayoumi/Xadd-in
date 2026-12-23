using System;
using mbi.platform.editing;
using Xunit;

namespace Platform.Tests.Editing
{
    public class SchemaTests
    {
        private static readonly TableSheetLayout Layout = new TableSheetLayout("Piles");

        [Fact]
        public void A_header_is_trimmed_and_found_ignoring_case()
        {
            var schema = new TableSchema("piles", "RebarX_Piles", new[] { " mark " },
                new[] { new ColumnSpec("  Mark ", ColumnType.Text, true) }, Layout);
            Assert.Equal("Mark", schema.Columns[0].Header);
            Assert.Equal("Mark", schema.KeyHeaders[0]);
            Assert.Same(schema.Columns[0], schema.FindColumn(" MARK"));
            Assert.Null(schema.FindColumn("Marks"));
            Assert.Null(schema.FindColumn(null));

            // Only the ends are trimmed: a space inside a header is part of it. Every place that matches a header keeps
            // this one rule, so none can name a column that another misses (#307, code-quality M1).
            var cages = new TableSchema("cages", "RebarX_Cages", new string[0],
                new[] { new ColumnSpec("Cage Length", ColumnType.Number, false) }, Layout);
            Assert.Same(cages.Columns[0], cages.FindColumn(" cage LENGTH "));
            Assert.Null(cages.FindColumn("Cage  Length"));
        }

        [Fact]
        public void Only_a_choice_column_has_choices_and_they_are_distinct()
        {
            Assert.Throws<ArgumentException>(() => new ColumnSpec("Support", ColumnType.Choice, false));
            Assert.Throws<ArgumentException>(() => new ColumnSpec("Support", ColumnType.Choice, false, choices: new[] { "Pier", " pier " }));
            Assert.Throws<ArgumentException>(() => new ColumnSpec("Support", ColumnType.Choice, false, choices: new[] { "Pier", " " }));
            Assert.Throws<ArgumentException>(() => new ColumnSpec("Length", ColumnType.Number, false, choices: new[] { "1" }));
            Assert.Throws<ArgumentException>(() => new ColumnSpec(" ", ColumnType.Text, false));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ColumnSpec("Length", (ColumnType)99, false));
            Assert.Empty(new ColumnSpec("Length", ColumnType.Number, false).Choices);
        }

        [Fact]
        public void A_column_keeps_the_side_its_table_sets_and_only_a_side_there_is()
        {
            Assert.Equal(ColumnSide.Left, new ColumnSpec("Length", ColumnType.Number, false, side: ColumnSide.Left).Side);
            Assert.Equal(ColumnSide.Right, new ColumnSpec("Type", ColumnType.Text, false, side: ColumnSide.Right).Side);
            Assert.Throws<ArgumentOutOfRangeException>(() => new ColumnSpec("Length", ColumnType.Number, false, side: (ColumnSide)7));
        }

        [Fact]
        public void A_value_finds_its_choice_in_the_columns_spelling()
        {
            var support = new ColumnSpec("Support", ColumnType.Choice, false, choices: new[] { " Abutment ", "Pier" });
            Assert.Equal("Abutment", support.FindChoice(CellValue.FromText("  abutment")));
            Assert.Equal("Pier", support.FindChoice(CellValue.FromText("PIER")));
            Assert.Null(support.FindChoice(CellValue.FromText("Piers")));
            Assert.Null(support.FindChoice(CellValue.Empty));

            // A typed 8 is a number to Excel; it still stands for the choice "8".
            var size = new ColumnSpec("Size", ColumnType.Choice, false, choices: new[] { "8", "10", "TRUE" });
            Assert.Equal("8", size.FindChoice(CellValue.FromNumber(8)));
            Assert.Null(size.FindChoice(CellValue.FromNumber(8.5)));
            Assert.Equal("TRUE", size.FindChoice(CellValue.FromBoolean(true)));
            Assert.Null(size.FindChoice(CellValue.FromError(2042)));

            // An error is never a choice, even one spelled like its name, which text still reaches (#307, tests SF-5).
            var flag = new ColumnSpec("Flag", ColumnType.Choice, false, choices: new[] { "#N/A", "OK" });
            Assert.Null(flag.FindChoice(CellValue.FromError(2042)));
            Assert.Equal("#N/A", flag.FindChoice(CellValue.FromText("#n/a")));
        }

        [Fact]
        public void A_typed_decimal_finds_its_choice()
        {
            // Excel keeps a typed 0.1 as the double nearest to it, whose G17 text is "0.10000000000000001", so a number is
            // matched by value with the choices that read as numbers, in the invariant culture (#307, code-quality S1).
            var factor = Under.Culture("de-DE", () =>
                new ColumnSpec("Factor", ColumnType.Choice, false, choices: new[] { "0.1", "2.4", "8", "Auto" }));
            Assert.Equal("0.1", factor.FindChoice(CellValue.FromNumber(0.1)));
            Assert.Equal("2.4", Under.Culture("de-DE", () => factor.FindChoice(CellValue.FromNumber(2.4))));
            Assert.Equal("8", factor.FindChoice(CellValue.FromNumber(8)));
            Assert.Null(factor.FindChoice(CellValue.FromNumber(2.5)));
            Assert.Equal("0.1", factor.FindChoice(CellValue.FromText(" 0.1 ")));   // text is still matched as text,
            Assert.Null(factor.FindChoice(CellValue.FromText("0.10")));            // and what the user typed is never parsed
            Assert.Equal("Auto", factor.FindChoice(CellValue.FromText("AUTO")));
        }

        [Fact]
        public void Choices_that_are_the_same_number_repeat_a_value()
        {
            // A typed 8 would stand for both, so the column refuses them, as it refuses "Pier" and " pier ".
            Assert.Throws<ArgumentException>(() => new ColumnSpec("Size", ColumnType.Choice, false, choices: new[] { "8", "8.0" }));
            Assert.Throws<ArgumentException>(() => new ColumnSpec("Factor", ColumnType.Choice, false, choices: new[] { "0.5", "5E-1" }));
            Assert.Equal(2, new ColumnSpec("Size", ColumnType.Choice, false, choices: new[] { "8", "80" }).Choices.Count);
        }

        [Fact]
        public void A_schema_refuses_keys_that_are_not_its_columns_and_repeated_names()
        {
            ColumnSpec[] columns = { new ColumnSpec("Mark", ColumnType.Text, true), new ColumnSpec("Length", ColumnType.Number, true) };
            Assert.Throws<ArgumentException>(() => new TableSchema("piles", "RebarX_Piles", new[] { "Name" }, columns, Layout));
            Assert.Throws<ArgumentException>(() => new TableSchema("piles", "RebarX_Piles", new[] { "Mark", "mark" }, columns, Layout));
            Assert.Throws<ArgumentException>(() => new TableSchema("piles", "RebarX_Piles", new string[] { null }, columns, Layout));
            Assert.Throws<ArgumentException>(() => new TableSchema("piles", "RebarX_Piles", new[] { "Mark" },
                new[] { new ColumnSpec("Mark", ColumnType.Text, true), new ColumnSpec(" MARK", ColumnType.Text, false) }, Layout));
            Assert.Throws<ArgumentException>(() => new TableSchema("piles", "RebarX Piles", new[] { "Mark" }, columns, Layout));
            Assert.Throws<ArgumentException>(() => new TableSchema(" ", "RebarX_Piles", new[] { "Mark" }, columns, Layout));
            // A '/' would end a row's reference early (TableEntities, #842).
            Assert.Throws<ArgumentException>(() => new TableSchema("pile/s", "RebarX_Piles", new[] { "Mark" }, columns, Layout));
            Assert.Throws<ArgumentException>(() => new TableSchema("piles", "RebarX_Piles", new[] { "Mark" }, new ColumnSpec[0], Layout));
            // With no key to look up, only the column check can refuse a table without columns (#307, tests SF-4).
            Assert.Throws<ArgumentException>(() => new TableSchema("settings", "RebarX_Settings", new string[0], new ColumnSpec[0], Layout));
            Assert.Throws<ArgumentNullException>(() => new TableSchema("piles", "RebarX_Piles", new[] { "Mark" }, columns, null));
        }

        [Fact]
        public void A_modules_problem_needs_its_rule_id_and_its_message()
        {
            // A finding carries both to the user, so neither may be blank (#307, tests SF-4).
            Assert.Throws<ArgumentException>(() => new ValueProblem(" ", "Too short."));
            Assert.Throws<ArgumentException>(() => new ValueProblem("RX-L1", " "));
            var problem = new ValueProblem("RX-L1", "Too short.");
            Assert.Equal("RX-L1", problem.RuleId);
            Assert.Equal("Too short.", problem.Message);
        }

        [Fact]
        public void A_schema_without_key_columns_is_a_table_of_one_row()
        {
            // Plan #303: no key header means exactly one row, such as the Settings table (accepted 2026-12-09).
            var settings = new TableSchema("settings", "RebarX_Settings", new string[0],
                new[] { new ColumnSpec("Cover", ColumnType.Number, true) }, new TableSheetLayout("Settings"));
            Assert.Empty(settings.KeyHeaders);
        }

        [Theory]
        [InlineData("")]
        [InlineData("A name longer than thirty-one c")]   // 31 characters is the limit; this is 31, the next is 32
        [InlineData("Piles:2")]
        [InlineData("Piles/2")]
        [InlineData("Piles\\2")]
        [InlineData("Piles?")]
        [InlineData("Piles*")]
        [InlineData("[Piles]")]
        [InlineData("'Piles")]
        [InlineData("Piles'")]
        [InlineData("history")]
        public void A_sheet_name_keeps_Excels_rules(string name)
        {
            if (name.Length == 31)
            {
                Assert.Equal(name, new TableSheetLayout(name).SheetName);
                Assert.Throws<ArgumentException>(() => new TableSheetLayout(name + "x"));
                return;
            }
            Assert.Throws<ArgumentException>(() => new TableSheetLayout(name));
        }

        [Fact]
        public void A_column_keeps_its_width()
        {
            Assert.Equal(12.5, new ColumnSpec("Mark", ColumnType.Text, required: true, width: 12.5).Width);
            Assert.Null(new ColumnSpec("Mark", ColumnType.Text, required: true).Width);
        }

        [Theory]
        [InlineData(1.0)]
        [InlineData(8.43)]
        [InlineData(255.0)]
        public void A_width_from_1_to_255_is_accepted(double value)
        {
            Assert.Equal(value, new ColumnSpec("Mark", ColumnType.Text, required: true, width: value).Width);
        }

        [Theory]
        [InlineData(0.0)]
        [InlineData(0.99)]
        [InlineData(-1.0)]
        [InlineData(255.01)]
        [InlineData(double.NaN)]   // it is neither below 1 nor above 255, so only a check for what is accepted refuses it
        [InlineData(double.PositiveInfinity)]
        [InlineData(double.NegativeInfinity)]
        public void A_width_outside_1_to_255_is_refused(double value)
        {
            ArgumentOutOfRangeException thrown = Assert.Throws<ArgumentOutOfRangeException>(
                () => new ColumnSpec("Mark", ColumnType.Text, required: true, width: value));
            Assert.Equal("width", thrown.ParamName);
            Assert.StartsWith("A column's width is from 1 to 255.", thrown.Message);
        }

        [Fact]
        public void The_input_sheets_rows_are_design_4_2_2s()
        {
            Assert.Equal(1, TableSheetLayout.TitleRow);
            Assert.Equal(2, TableSheetLayout.DescriptionRow);
            Assert.Equal(4, TableSheetLayout.HeaderRow);
        }
    }
}
