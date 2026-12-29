using System;
using System.Linq;
using mbi.platform.editing;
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
            RebarXSettingsHelp.Of(header, _ => CellValue.Empty, input);

        private static string Value(FactsBody body, string name) =>
            body.Sections.SelectMany(s => s.Facts).Single(f => f.Name == name).Value;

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
                Assert.Equal("About · " + column.Header, body.Title);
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
        [InlineData(1, "1 pile type uses its own Cover.")]
        [InlineData(2, "2 pile types use their own Cover.")]
        public void Type_values_are_counted_separately(int count, string expected)
        {
            var types = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, count > 0 ? 75 : null, 18000, 1, 80),
                Sheet.Row("P2", 1200, count > 1 ? 80 : null, 18000, 1));
            var input = PileInput.Read(Example.Workbook(types));
            var body = Help("Cover", input);
            Assert.Equal("Clear distance from the pile face to the outside of the cage.", Value(body, "Cover (mm)"));
            Assert.Equal("Each pile type must provide its own cover.", Value(body, "If blank"));
            Assert.Equal(("A pile type’s value overrides the project value. " + expected).TrimEnd(), Value(body, "Pile types"));
            Assert.EndsWith("1 pile type uses its own Bottom cover.", Value(Help("Bottom cover", input), "Pile types"));
        }

        [Theory]
        [InlineData("Longitudinal lap")]
        [InlineData("Spiral lap")]
        [InlineData("Ring lap")]
        public void Lap_uses_the_project_grades(string header)
        {
            var typed = RebarXSettingsHelp.Of(header, h => h == "Steel grade" ? CellValue.FromText("B500B")
                : h == "Concrete grade" ? CellValue.FromText("C40/50") : CellValue.Empty, null);
            Assert.Equal("Concrete 40 MPa · Steel 500 MPa", Value(typed, "Project grades"));
            Assert.Equal("Concrete 30 MPa · Steel 420 MPa", Value(Help(header), "Project grades"));
            Assert.Contains(Value(typed, "If blank"), Value(typed, header + " (d)"));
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
            Assert.Equal("Spiral at the cage joint only", Value(body, "Scope"));
            Assert.Equal("Lap is the calculation default. It does not confirm the project detail.", Value(body, "If blank"));
            Assert.Equal(string.Join(" · ", RebarXTables.Settings.FindColumn("Spiral at a cage joint").Choices), Value(body, "Project choices"));
            Assert.Equal(string.Join(" · ", ApprovedField.Load().Single(f => f.Id == "joint").Options
                .Where(o => o.Conditional).Select(o => o.Label)), Value(body, "Conditional details"));
            Assert.Equal("Maximum length of one lifted cage", Value(Help("Maximum lifted cage length"), "Scope"));
        }
    }
}
