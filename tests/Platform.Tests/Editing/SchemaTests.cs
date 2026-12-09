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
        public void A_value_finds_its_choice_in_the_columns_spelling()
        {
            var support = new ColumnSpec("Support", ColumnType.Choice, false, choices: new[] { " Abutment ", "Pier" });
            Assert.Equal("Abutment", support.FindChoice(CellValue.FromText("  abutment")));
            Assert.Equal("Pier", support.FindChoice(CellValue.FromText("PIER")));
            Assert.Null(support.FindChoice(CellValue.FromText("Piers")));
            Assert.Null(support.FindChoice(CellValue.Empty));

            // A typed 8 is a number to Excel; it still stands for the choice "8", and nothing is parsed.
            var size = new ColumnSpec("Size", ColumnType.Choice, false, choices: new[] { "8", "10", "TRUE" });
            Assert.Equal("8", size.FindChoice(CellValue.FromNumber(8)));
            Assert.Null(size.FindChoice(CellValue.FromNumber(8.5)));
            Assert.Equal("TRUE", size.FindChoice(CellValue.FromBoolean(true)));
            Assert.Null(size.FindChoice(CellValue.FromError(2042)));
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
            Assert.Throws<ArgumentException>(() => new TableSchema("piles", "RebarX_Piles", new[] { "Mark" }, new ColumnSpec[0], Layout));
            Assert.Throws<ArgumentNullException>(() => new TableSchema("piles", "RebarX_Piles", new[] { "Mark" }, columns, null));
        }

        [Fact]
        public void A_schema_without_key_columns_is_a_table_of_one_row()
        {
            // Plan #303: no key header means exactly one row, such as a table of settings (accepted 2026-12-09).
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
    }
}
