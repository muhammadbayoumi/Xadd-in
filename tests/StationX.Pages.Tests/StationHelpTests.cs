using System.Linq;
using mbi.stationx.ui;
using mbi.window.core;
using mbi.window.pages;
using Xunit;

namespace StationX.Pages.Tests
{
    public sealed partial class AlignmentPageTests
    {
        [Theory]
        [InlineData(AlignmentTable.Inputs)]
        [InlineData(AlignmentTable.Results)]
        [InlineData(AlignmentTable.Curves)]
        public void Help_covers_every_visible_column_and_marks_only_the_current_one(string view)
        {
            Alignment.Choice.Choose(view);
            using (var session = Session(Alignment.Tables.Last()))
            {
                foreach (string header in session.Headers)
                {
                    var help = StationHelp.Body(T2, header, null, view);
                    Assert.Equal(FactsLook.Words, help.Look);
                    var card = Assert.Single(help.Sections, section => section.Card);
                    Assert.Equal(header, Assert.Single(card.Facts).Name);
                    var fields = help.Sections[1].Facts;
                    Assert.Equal(session.Headers.Where(name => name != header), fields.Select(field => field.Name));
                    Assert.Equal(header, Assert.Single(help.Sections.SelectMany(s => s.Facts), field => field.Current).Name);
                    if (view != AlignmentTable.Inputs) Assert.Contains("read only", help.Sections[1].Note);
                }
            }
        }

        [Fact]
        public void Help_for_a_setting_follows_the_row_even_in_the_shared_value_column()
        {
            foreach (var setting in StationProduct.Settings.Settings.Where(s => !s.WrittenByStationX))
            {
                var help = StationHelp.Body(T1, "Value", "  " + setting.Name.ToUpperInvariant() + "  ", AlignmentTable.Inputs);
                Assert.Equal(setting.Name, Assert.Single(help.Sections[0].Facts).Name);
                Assert.True(help.Sections[0].Card);
                Assert.True(help.Sections[0].Facts[0].Current);
                Assert.DoesNotContain(help.Sections[1].Facts, item => item.Name == setting.Name);
                Assert.DoesNotContain(help.Sections[1].Facts, item => item.Name == "Table layout version");
            }
            var azimuth = StationHelp.Body(T1, "Unit", "Alignment start azimuth", AlignmentTable.Inputs);
            Assert.Contains("clockwise from north", azimuth.Sections[0].Facts[0].Value);
        }

        [Fact]
        public void Input_help_explains_each_supported_type_and_a_tangent_radius()
        {
            var body = StationHelp.Body(T2, "Turn", null, AlignmentTable.Inputs);
            var examples = body.Sections.Last();
            var kinds = StationProduct.Elements.Columns.Single(c => c.Header == "Type").Choices;
            Assert.Equal(kinds, examples.Facts.Select(f => f.Name));
            Assert.Contains("blank", examples.Facts.Single(f => f.Name == "Clothoid").Value);
            Assert.Contains("infinite radius", examples.Note);
        }

        [Fact]
        public void Switching_pages_and_views_drops_help_for_a_hidden_start_setting()
        {
            var row = Setting("Alignment start E");
            _pages.Content.Page("alignment").Selection.Select(
                new PageSelection(T1, row.Key, row.SheetRow, "Value"), SelectionSource.Page);
            string Title() => Assert.IsType<FactsBody>(_pages.Body("help")).Title;
            Assert.Equal("Alignment start", Title());
            Alignment.Choice.Choose(AlignmentTable.Results);
            Assert.Equal("Results", Title());
            _pages.Opened("project");
            Assert.Equal("Project", Title());
            _pages.Body("report");
            Assert.Equal("Project", Title());
            _pages.Opened("report");
            Assert.Equal("Report", Title());
        }

        [Fact]
        public void An_unselected_page_or_a_column_from_a_previous_view_does_not_keep_a_stale_card()
        {
            var previous = StationHelp.Body(T2, "Start radius", null, AlignmentTable.Curves);
            Assert.DoesNotContain(previous.Sections, s => s.Card);
            Assert.Contains(previous.Sections.Single().Facts, f => f.Name == "Deflection");
            Assert.DoesNotContain(previous.Sections.Single().Facts, f => f.Current);
            Assert.Equal("Alignment", StationHelp.Body(null, null, null, AlignmentTable.Inputs).Title);
            Assert.Equal("Project", StationHelp.Body(null, null, null, StationPages.Project).Title);
            Assert.Equal("Report", StationHelp.Body(null, null, null, "report").Title);
        }
    }
}
