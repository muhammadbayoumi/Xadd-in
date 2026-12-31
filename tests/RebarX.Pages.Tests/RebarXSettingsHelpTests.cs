using System;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.pages;
using mbi.rebarx.ui;
using mbi.window.pages;
using RebarX.UI.Tests;
using Xunit;
using Xunit.Abstractions;

namespace RebarX.Pages.Tests
{
    public class RebarXSettingsHelpTests
    {
        private readonly ITestOutputHelper _output;
        public RebarXSettingsHelpTests(ITestOutputHelper output) => _output = output;

        private static FactsBody Help(string header, PileInput input = null) =>
            RebarXSettingsHelp.Of(header, Typed(), input);

        // The page has no value for a header that is not its own, so neither does the test.
        private static Func<string, CellValue> Typed(params (string Header, string Text)[] cells) => header =>
        {
            Assert.True(RebarXTables.Settings.FindColumn(header) != null, "Settings has no " + header);
            var cell = cells.FirstOrDefault(c => c.Header == header);
            return cell.Text == null ? CellValue.Empty : CellValue.FromText(cell.Text);
        };

        private static string Header(string column) => RebarXTables.HeaderOf(PileTables.Settings, column);

        private static string Value(FactsBody body, string name) =>
            body.Sections.SelectMany(s => s.Facts).Single(f => f.Name == name).Value;

        [Theory]
        [InlineData(".")]
        [InlineData(" ")]
        public void Settings_use_the_fields_group(string group)
        {
            var before = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                var culture = new System.Globalization.CultureInfo("de-DE");
                culture.NumberFormat.NumberGroupSeparator = group;
                System.Globalization.CultureInfo.CurrentCulture = culture;
                string stock = Header(PileTables.StockLength);
                string length = "12" + group + "000 mm";
                Assert.Equal(length, Value(Help(stock), "If blank"));
                var lift = RebarXSettingsBlanks.Of(Header(PileTables.MaxLiftedCageLength));
                Assert.Equal(stock + " · " + length, lift(h => h == stock ? CellValue.FromNumber(12000) : CellValue.Empty).Words);
                Assert.Equal("7" + group + "850", RebarXSettings.DensityValue);
            }
            finally { System.Globalization.CultureInfo.CurrentCulture = before; }
        }

        [Fact]
        public void Every_column_with_unread_inputs() => _output.WriteLine(Columns(true));

#if NETFRAMEWORK
        [Fact]
        public void Every_release_column()
        {
            var domain = AppDomain.CreateDomain("Release settings", null, AppDomain.CurrentDomain.SetupInformation);
            try
            {
                domain.DoCallBack(Release);
                _output.WriteLine((string)domain.GetData("report"));
            }
            finally { AppDomain.Unload(domain); }
        }

        private static void Release()
        {
            AppContext.SetSwitch(RebarXTables.UnreadInputsSwitch, false);
            AppDomain.CurrentDomain.SetData("report", Columns(false));
        }
#endif

        private static string Columns(bool shows)
        {
            Assert.Equal(shows, RebarXTables.ShowsUnreadInputs);
            Assert.Equal(Help(RebarXTables.Settings.Columns.First().Header).Title, Help("Unknown").Title);
            return string.Join(Environment.NewLine, RebarXTables.Settings.Columns.Select(column =>
            {
                var body = Help(column.Header);
                string label = column.Header == "Cover" ? "Side cover" :
                    column.Header == "Stagger of the laps in a bundle" ? "Bundle lap stagger" : column.Header;
                Assert.Equal("About · " + label, body.Title);
                Assert.Equal(FactsLook.Words, body.Look);
                Assert.True(body.Sections[0].Card);
                Assert.Single(body.Sections[0].Facts);
                var facts = body.Sections.SelectMany(s => s.Facts);
                Assert.All(facts, f => Assert.False(string.IsNullOrWhiteSpace(f.Name) || string.IsNullOrWhiteSpace(f.Value)));
                return body.Title + " | " + string.Join(" | ", facts.Select(f => f.Name + " = " + f.Value));
            }));
        }

        [Theory]
        [InlineData(0, null)]
        [InlineData(1, "1 pile type uses its own side cover.")]
        [InlineData(2, "2 pile types use their own side cover.")]
        public void Type_values_are_counted_separately(int count, string expected)
        {
            var types = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, count > 0 ? 75 : null, 18000, 1, 80),
                Sheet.Row("P2", 1200, count > 1 ? 80 : null, 18000, 1));
            var input = PileInput.Read(Example.Workbook(types));
            var body = Help("Cover", input);
            Assert.Equal("Clear distance from the pile face to the outermost reinforcement.", Value(body, "Side cover (mm)"));
            Assert.Equal("Set the side cover for each pile type.", Value(body, "If blank"));
            Assert.Equal(("A pile type’s value overrides the project value. " + expected).TrimEnd(), Value(body, "Pile types"));
            Assert.EndsWith("1 pile type uses its own bottom cover.", Value(Help("Bottom cover", input), "Pile types"));
        }

        [Theory]
        [InlineData("Longitudinal lap")]
        [InlineData("Spiral lap")]
        [InlineData("Ring lap")]
        public void Lap_uses_the_project_grades(string header)
        {
            var typed = RebarXSettingsHelp.Of(header,
                Typed((Header(PileTables.SteelGrade), "B500B"), (Header(PileTables.ConcreteGrade), "C40/50")), null);
            Assert.Equal("Concrete 40 MPa · Steel 500 MPa", Value(typed, "Project grades"));
            Assert.Equal("Concrete 30 MPa · Steel 420 MPa", Value(Help(header), "Project grades"));
            Assert.Contains(Value(typed, "If blank"), Value(typed, header + " (d)"));
        }

        // The owner approved these words on 29 December 2026 (#2765, #2767), so the test holds its own copy of them.
        [Theory]
        [InlineData("Cover", "Side cover (mm)", "Clear distance from the pile face to the outermost reinforcement.")]
        [InlineData("Bottom cover", "Bottom cover (mm)", "Minimum clearance from the bottom of the cage to the pile toe.")]
        [InlineData("Legal owner", "Legal owner", "Whose name to print on the drawing. Leave blank for the contractor.")]
        [InlineData("Project", "Project", "Project name in the title block.")]
        [InlineData("Zone lengths", "Zone lengths", "Where to show zone lengths on the drawing.")]
        [InlineData("Levels where cut-offs differ", "Levels where cut-offs differ",
            "How to label levels when piles of the same type have different cut-offs.")]
        [InlineData("Project notes", "Project notes", "Each line adds one note below the drawing’s own notes.")]
        [InlineData("Spiral at a cage joint", "Spiral at a cage joint", "How to join the spiral between cages.")]
        [InlineData("Bar sizes", "Bar sizes (mm)", "Bar sizes in millimetres, separated by commas.")]
        [InlineData("Maximum lifted cage length", "Maximum lifted cage length (mm)", "Longest cage the crane can lift.")]
        [InlineData("Length past zone change", "Length past zone change (mm)", "Used when Bars past zone change is set to Typed length.")]
        [InlineData("Spiral height in the pile cap", "Spiral height in the pile cap (mm)", "Used when Spiral into the pile cap is on.")]
        [InlineData("Coordinate grid", "Coordinate grid", "Grid for setting-out coordinates.")]
        public void A_card_says_the_approved_words(string header, string name, string words)
        {
            var body = Help(header);
            Assert.Equal("About · " + (header == "Cover" ? "Side cover" : header), body.Title);
            Assert.Equal((name, words), (body.Sections[0].Facts[0].Name, body.Sections[0].Facts[0].Value));
            string source = RebarXSettings.Sections.SelectMany(s => s.Rows).FirstOrDefault(r => r.Header == header)?.Source;
            Assert.Equal(source, body.Sections.Skip(1).SelectMany(s => s.Facts).FirstOrDefault(f => f.Name == "Source")?.Value);
        }

        [Theory]
        [InlineData("Zone lengths", "Beside the line")]
        [InlineData("Levels where cut-offs differ", "From highest to lowest")]
        public void Drawing_label_settings_show_their_choices_and_blank(string header, string blank)
        {
            var body = Help(header);
            Assert.Equal(string.Join(" · ", RebarXTables.Settings.FindColumn(header).Choices), Value(body, "Choices"));
            Assert.Equal(blank, Value(body, "If blank"));
        }

        [Fact]
        public void The_facts_stand_in_the_approved_order()
        {
            string Order(string header) => string.Join(", ", Help(header).Sections.SelectMany(s => s.Facts).Skip(1).Select(f => f.Name));
            Assert.Equal("Source, If blank, Pile types", Order("Cover"));
            Assert.Equal("Source, Scope, If blank", Order("Maximum lifted cage length"));
            Assert.Equal("Scope, If blank, Project choices, Conditional details", Order("Spiral at a cage joint"));
            Assert.Equal("If blank, Choices", Order("Legal owner"));
            Assert.Equal("If blank", Order("Coordinate grid")); // one choice is no choice
        }

        [Fact]
        public void Required_spacing_cannot_be_reset_by_clearing_the_editor()
        {
            var body = Help(Header(PileTables.MinClearSpacing));
            Assert.Equal("A value is required. Clearing the field keeps the last accepted value.", Value(body, "If blank"));
            Assert.Contains("aggregate", Value(body, "Source"));
        }

        [Fact]
        public void A_blank_is_said_with_its_unit()
        {
            Assert.Equal("12,000 mm", Value(Help(Header(PileTables.StockLength)), "If blank"));
            Assert.Equal("1:75", Value(Help(Header(PileTables.VerticalityTolerance)), "If blank"));
            Assert.Equal("On", Value(Help(Header(PileTables.RoundAsCode)), "If blank"));
            Assert.Equal("Off", Value(Help(Header(PileTables.SpiralIntoCap)), "If blank"));
        }

        [Fact]
        public void The_projection_is_named_with_the_unit_typed()
        {
            string projection = Header(PileTables.Projection), unit = Header(PileTables.ProjectionUnit);
            Assert.Equal(projection + " (d)", Help(projection).Sections[0].Facts[0].Name);
            Assert.Equal(projection + " (mm)", RebarXSettingsHelp.Of(projection, Typed((unit, "mm")), null).Sections[0].Facts[0].Name);
        }

        [Fact]
        public void Owner_has_six_choices_and_no_source()
        {
            var body = Help("Legal owner");
            Assert.Equal(6, Value(body, "Choices").Split('·').Length);
            Assert.DoesNotContain(body.Sections.SelectMany(s => s.Facts), f => f.Name == "Source");
        }

        [Fact]
        public void Warnings_explain_the_fixed_rules()
        {
            var body = Help("Warning choices");
            Assert.Equal("Which warnings to show for this project. Checks still run. Errors always show.", Value(body, "Warnings"));
            Assert.Equal("Can flag missing inputs or values replaced by defaults. You can’t turn this rule off.", Value(body, "Always on"));
            Assert.Equal("Appears in Issues without adding to the warning count.", Value(body, "Info"));
        }

        [Fact]
        public void Joint_details_are_separate_from_choices()
        {
            var body = Help("Spiral at a cage joint");
            Assert.Equal(new[] { null, "Summary", "Joint details" }, body.Sections.Select(s => s.Title));
            Assert.Equal("Conditional details", Assert.Single(body.Sections[2].Facts).Name);
            Assert.Equal("Spiral at the cage joint only", Value(body, "Scope"));
            Assert.Equal("Lap is the calculation default. It does not confirm the project detail.", Value(body, "If blank"));
            Assert.Equal(string.Join(" · ", RebarXTables.Settings.FindColumn("Spiral at a cage joint").Choices), Value(body, "Project choices"));
            Assert.Equal(string.Join(" · ", ApprovedField.Load().Single(f => f.Id == "joint").Options
                .Where(o => o.Conditional).Select(o => o.Label)), Value(body, "Conditional details"));
            Assert.Equal("Maximum length of one lifted cage", Value(Help("Maximum lifted cage length"), "Scope"));
        }
    }
}
