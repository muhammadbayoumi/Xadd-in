using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.pages;
using mbi.rebarx.project;
using mbi.rebarx.ui;
using mbi.window.core;
using mbi.window.pages;
using Xunit;

namespace RebarX.Pages.Tests
{
    public sealed partial class RebarXProductPagesTests
    {
        [Theory]
        [InlineData(null)]
        [InlineData("01-simple-pile")]
        [InlineData("13-wrong-input")]
        public void Settings_opens_on_cover_with_the_whole_index(string project)
        {
            Open(project);
            var page = _pages.Content.Groups.Single().Elements.Single().Pages.Last();
            Assert.Equal("settings", page.Id);
            Assert.Null(page.Section);
            Assert.Null(page.Count);
            _pages.Opened(page.Id);
            var record = Assert.IsType<RecordBody>(_pages.Body(page.Id));
            Assert.Equal("cover", record.Opening);
            Assert.Equal(RebarXTabs.IssuesId, record.FaultsTab);
            Assert.Same(RebarXTables.Settings, record.Table.Schema);
            Assert.True(record.Table.FaultsInFindings);
            Assert.Equal(RebarXSettingsTopics.Of().Select(t => t.Id), record.Topics.Select(t => t.Id));
            var headers = record.Topics.SelectMany(t => t.Settings).Select(s => s.Row.Header);
            Assert.Contains("Legal owner", headers);
            Assert.Contains(record.Topics, t => t.Choices?.Header == "Warning choices");
            Assert.Equal("About · Cover", Help.Title);
            var table = RebarXTables.Settings.TableId;
            var row = _project.Edits.Current.Tables[table].Rows.FirstOrDefault();
            page.Selection.Select(new PageSelection(table, row?.Key, row?.SheetRow, "Spiral at a cage joint"), SelectionSource.Page);
            Assert.Equal("About · Spiral at a cage joint", Help.Title);
            Assert.Contains(Help.Sections.SelectMany(s => s.Facts), f => f.Name == "Scope");
        }

        [Theory]
        [InlineData(RebarXSettings.DensityLabel)]
        [InlineData(RebarXSettings.MassLabel)]
        [InlineData(RebarXSettings.MinimumLapLabel)]
        public void Help_shows_the_selected_fixed_value_and_its_source(string label)
        {
            Open();
            _pages.Opened("settings");
            var row = RebarXSettingsTopics.Of().SelectMany(t => t.Settings).Single(s => s.Id == label).Row;
            var table = RebarXTables.Settings.TableId;
            var saved = _project.Edits.Current.Tables[table].Rows.Single();
            _pages.Content.Page("settings").Selection.Select(new PageSelection(table, saved.Key, saved.SheetRow, label), SelectionSource.Page);
            Assert.Equal("About · " + label, Help.Title);
            var facts = Help.Sections.SelectMany(s => s.Facts).ToList();
            Assert.Contains(facts, f => f.Name == "Fixed value" && f.Value == row.FixedValue + " " + row.FixedUnit);
            Assert.Contains(facts, f => f.Name == "Source" && f.Value == row.Source);
        }

        [Fact]
        public void Settings_edits_and_undo_refresh_the_project_and_its_schedule()
        {
            Open(null);
            _pages.Opened("settings");
            var record = Assert.IsType<RecordBody>(_pages.Body("settings"));
            var work = (RebarXProject)_project.Work;
            var before = work.Read;
            using var session = new TableSession(_project.Edits, record.Table, new EditNumbers(), NumberFormatInfo.InvariantInfo, _project.Findings);
            var row = Assert.Single(session.Rows);
            session.Type(1, row, "Cover", "60");
            Assert.NotSame(before, work.Read);
            Assert.Contains("settings", _events);
            Assert.Equal("60", Cell(session, "Cover").Text);
            session.Type(2, row, "Cover", "");
            Assert.True(_project.Edits.Current.Tables[record.Table.Schema.TableId].Rows.Single()["Cover"].IsBlank);
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Assert.Equal("60", Cell(session, "Cover").Text);
        }
    }
}
