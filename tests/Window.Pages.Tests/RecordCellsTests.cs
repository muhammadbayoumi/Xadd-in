using System;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.samples;
using mbi.window.pages;
using Xunit;
using static mbi.platform.editing.CellValue;

namespace Window.Pages.Tests
{
    public class RecordCellsTests
    {
        private static readonly string[] Icon = { "circle 12 12 1" };
        private static readonly TablePart Part = new TablePart(new TableSchema("settings", "DuctX_Settings", Array.Empty<string>(), new[]
        {
            new ColumnSpec("Air density", ColumnType.Number, false, "kg/m³"),
            new ColumnSpec("Length", ColumnType.Number, false, "mm"),
            new ColumnSpec("Unit", ColumnType.Choice, false, choices: new[] { "mm", "m" }),
            new ColumnSpec("Kind", ColumnType.Choice, false, choices: new[] { "Bend" }),
            new ColumnSpec("Size", ColumnType.Text, false),
            new ColumnSpec("Drawing", ColumnType.Boolean, false),
            new ColumnSpec("Issues", ColumnType.Text, false, longText: true, lines: true),
            new ColumnSpec("Project name", ColumnType.Text, false),
        }, new TableSheetLayout("Settings"))).WithLists(new PickList("Size", new[] { "A" }));
        private readonly RecordCells _cells = new RecordCells(Part, NumberFormatInfo.InvariantInfo);

        private static RecordTopic Rows(params RecordSetting[] rows) => new RecordTopic("ducts", "Project", "Ducts", Icon, rows);
        private static RecordSetting Setting(string header, CellValue value = default, string words = null) =>
            new RecordSetting(RecordRow.Column(header, null), _ => new RecordBlank(value, words));

        [Theory]
        [InlineData(".", "1.2 kg/m³", "1.20 kg/m³")]
        [InlineData(",", "1,2 kg/m³", "1,20 kg/m³")]
        public void Density_uses_the_column_format_and_user_separator(string separator, string general, string formatted)
        {
            var numbers = new NumberFormatInfo { NumberDecimalSeparator = separator };
            var topic = Rows(Setting("Air density", FromNumber(1.2)));
            Assert.Equal(general, new RecordCells(Part, numbers).Lines(topic, _ => Empty).Single().Blank);
            Assert.Equal(formatted, new RecordCells(new TablePart(DuctX.Settings), numbers).Lines(topic, _ => Empty).Single().Blank);
        }

        [Theory]
        [InlineData(true, "On")]
        [InlineData(false, "Off")]
        public void Boolean_blanks_read_as_switches(bool value, string expected)
        {
            var topic = Rows(Setting("Drawing", FromBoolean(value)));
            Assert.Equal(expected, _cells.Lines(topic, _ => Empty).Single().Blank);
            Assert.Equal(0, _cells.Own(topic, _ => FromBoolean(value)));
            Assert.Equal(1, _cells.Own(topic, _ => FromBoolean(!value)));
        }

        [Theory]
        [InlineData(null, "mm", "400 mm", false)]
        [InlineData("mm", "mm", "400 mm", false)]
        [InlineData("m", "m", "400 m", true)]
        public void Unit_alone_can_make_a_blank_length_own(string typed, string unit, string blank, bool own)
        {
            var topic = Rows(new RecordSetting(RecordRow.Column("Length", null, unitHeader: "Unit"), _ => new RecordBlank(FromNumber(400))));
            var line = Assert.Single(_cells.Lines(topic, h => h == "Unit" && typed != null ? FromText(typed) : Empty));
            Assert.Equal("Unit", line.UnitHeader);
            Assert.Equal(unit, line.Unit);
            Assert.Equal(blank, line.Blank);
            Assert.Equal(own, line.IsOwn);
        }

        [Fact]
        public void Own_compares_values_even_when_words_replace_the_number()
        {
            var topic = Rows(Setting("Air density", FromNumber(1.2), "The usual density."), Setting("Project name", Empty, "Project"));
            Assert.Equal("The usual density.", _cells.Lines(topic, _ => Empty)[0].Blank);
            Assert.Equal(0, _cells.Own(topic, _ => Empty));
            Assert.Equal(0, _cells.Own(topic, h => h == "Air density" ? FromNumber(1.2) : Empty));
            Assert.Equal(2, _cells.Own(topic, h => h == "Air density" ? FromNumber(1.3) : FromText("Project")));
        }

        [Fact]
        public void Text_ignores_spaces_and_case_but_keeps_its_kind()
        {
            Assert.Equal(0, _cells.Own(Rows(Setting("Project name", FromText("steel"))), _ => FromText(" Steel ")));
            Assert.Equal(1, _cells.Own(Rows(Setting("Project name", FromText("400"))), _ => FromNumber(400)));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("Tee")]
        public void Single_choice_is_plain_even_if_typed(string typed)
        {
            var line = Assert.Single(_cells.Lines(Rows(Setting("Kind")), _ => typed == null ? Empty : FromText(typed)));
            Assert.True(line.IsPlain);
            Assert.Equal(RecordControl.Words, line.Control);
            Assert.Equal("Bend", line.Value);
            Assert.False(line.IsOwn);
        }

        [Fact]
        public void Rows_keep_order_and_distinguish_a_pick_list_from_a_single_choice()
        {
            var topic = Rows(Setting("Drawing"), Setting("Unit"), Setting("Size"), Setting("Issues"), Setting("Project name"),
                new RecordSetting(RecordRow.Fixed("Width", "400", "mm", null)));
            Assert.Empty(_cells.Choices(topic, _ => throw new InvalidOperationException()));
            var lines = _cells.Lines(topic, _ => Empty);
            Assert.Equal(new[] { RecordControl.Box, RecordControl.List, RecordControl.List, RecordControl.Lines,
                RecordControl.Text, RecordControl.Words }, lines.Select(l => l.Control));
            Assert.All(lines.Take(5), l =>
            {
                Assert.Equal(l.Header, l.Id);
                Assert.Equal(l.Id, l.Name);
                Assert.False(l.IsPlain);
                Assert.Null(l.Value);
                Assert.Null(l.Unit);
                Assert.Null(l.UnitHeader);
                Assert.Equal("Blank", l.Blank);
            });
            var width = lines.Last();
            Assert.Equal("Width", width.Id);
            Assert.Equal(width.Id, width.Name);
            Assert.Null(width.Header);
            Assert.True(width.IsPlain);
            Assert.False(width.IsOwn);
            Assert.Equal("400", width.Value);
            Assert.Equal("mm", width.Unit);
            Assert.Equal("—", width.Blank);
        }

        [Fact]
        public void Blank_words_follow_the_current_size()
        {
            var topic = Rows(Setting("Size"), new RecordSetting(RecordRow.Column("Length", null),
                read => new RecordBlank(Empty, "Size " + read("Size").Text)));
            foreach (var size in new[] { "A", "B" })
                Assert.Equal("Size " + size, _cells.Lines(topic, h => h == "Size" ? FromText(size) : Empty)[1].Blank);
        }

        [Fact]
        public void Choices_read_one_issues_cell_and_count_only_changes()
        {
            var options = new[] { "A", "B" };
            var items = new[] {
                new RecordChoice("Bend", "Fittings", "Bend", "Size", options, 0),
                new RecordChoice("Tee", "Fittings", "Tee", "Size", options, 0),
                RecordChoice.Always("Damper", "Fittings", "Damper", "Size", "A") };
            var words = new RecordChoiceWords("Kind", "Size", "A", "Duct", "Ducts", "Fittings");
            var choices = new RecordChoices("Issues", words, items, (cell, id) => cell.Text == id ? 1 : 0,
                (_, _, _) => throw new InvalidOperationException(), _ => throw new InvalidOperationException());
            var topic = new RecordTopic("issues", "Project", "Issues", Icon, choices);
            CellValue Read(string header) => header == "Issues" ? FromText("Tee") : throw new InvalidOperationException();
            Assert.Empty(_cells.Lines(topic, Read));
            var lines = _cells.Choices(topic, Read);
            Assert.Equal(items, lines.Select(l => l.Choice));
            Assert.Equal(new[] { 0, 1, -1 }, lines.Select(l => l.Chosen));
            Assert.Equal(new[] { false, true, false }, lines.Select(l => l.IsOwn));
            Assert.Equal(1, _cells.Own(topic, Read));
        }
    }
}
