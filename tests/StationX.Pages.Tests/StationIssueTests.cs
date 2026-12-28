using System.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.window.core;
using mbi.window.pages;
using Xunit;

namespace StationX.Pages.Tests
{
    public sealed partial class AlignmentPageTests
    {
        private FindingsBody Issues => Assert.IsType<FindingsBody>(_pages.Body("issues"));

        private PageAction ShowSpellingCorrection()
        {
            Start();
            Add(1, "Straigt", 100);
            _project.Check();
            Drain();
            var before = _project.Edits.Current;
            var finding = Assert.Single(_project.Findings.Current.Findings);
            Assert.Contains("Set Type to Straight", Assert.Single(Issues.Options.LastLines(finding)));
            Alignment.Choice.Choose("Curves");
            Assert.True(Issues.Options.CanGoTo(finding));
            Assert.Equal("Curves", Alignment.Choice.Chosen);
            Assert.Equal(TableEntities.Cell(T2, "1", "Type"), Issues.GoTo(finding).Entity);
            Assert.Equal("Inputs", Alignment.Choice.Chosen);
            Assert.Same(before, _project.Edits.Current);
            var banner = Assert.Single(_pages.Content.Page("alignment").Banners);
            Assert.Equal("correction", banner.Id);
            var button = Assert.Single(banner.Actions);
            Assert.Equal("Set Type to Straight", button.Label);
            return button;
        }

        private static bool Press(PageAction action) =>
            new ButtonSlot(ButtonScope.PerProduct, action.Id, action.Glyph, action.Action).Press();

        [Fact]
        public void Only_the_correction_button_changes_the_value_and_undo_restores_it()
        {
            Assert.True(Press(ShowSpellingCorrection()));
            Drain();
            Assert.Equal("Straight", _project.Edits.Current.Tables[T2].Rows[0]["Type"].ToString());
            Assert.Empty(_pages.Content.Page("alignment").Banners);
            Assert.NotNull(Work.Read.Alignment);
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Drain();
            Assert.Equal("Straigt", _project.Edits.Current.Tables[T2].Rows[0]["Type"].ToString());
            Assert.Null(Work.Read.Alignment);
            Assert.Empty(Assert.Single(_pages.Content.Page("alignment").Banners).Actions);
        }

        [Fact]
        public void A_button_from_an_older_snapshot_cannot_overwrite_later_edits()
        {
            var button = ShowSpellingCorrection();
            var row = _project.Edits.Current.Tables[T2].Rows[0];
            Assert.Equal(EditStatus.Written, _project.Edits.Submit(new EditBatch("Choose arc")
                .Set(T2, new RowRef(row.Key, row.SheetRow), "Type", CellValue.FromText("Arc"))).Status);
            Drain();
            var after = _project.Edits.Current;
            Press(button);
            Assert.Same(after, _project.Edits.Current);
            Assert.Equal("Arc", after.Tables[T2].Rows.Single()["Type"].ToString());
        }

        [Fact]
        public void Missing_first_element_opens_the_new_row_without_inserting_one()
        {
            Start();
            _project.Check();
            Drain();
            var finding = _project.Findings.Current.Findings.Single(f => f.RuleId == "H-06");
            Alignment.Choice.Choose("Results");
            Assert.True(Issues.Options.CanGoTo(finding));
            Assert.Equal("Results", Alignment.Choice.Chosen);
            Assert.Equal(T2, Issues.GoTo(finding).NewRowOf);
            Assert.Equal("Inputs", Alignment.Choice.Chosen);
            Assert.Empty(_project.Edits.Current.Tables[T2].Rows);
            Add(1, "Straight", 20);
            Assert.Null(Issues.GoTo(finding));
        }

        [Theory]
        [InlineData("Alignment start N", "alignment")]
        [InlineData("Alignment name", "project")]
        public void Settings_link_to_the_value_on_the_page_that_displays_it(string name, string page)
        {
            var where = new Finding("check", Severity.Warning, "Check value", null, page,
                new[] { TableEntities.Row(T1, Setting(name).Key) }, null, null);
            var place = Issues.GoTo(where);
            Assert.Equal(page, place.PageOrTabId);
            Assert.Equal(TableEntities.Cell(T1, name, "Value"), place.Entity);
        }

        [Fact]
        public void Hidden_and_missing_settings_are_not_offered_as_links()
        {
            foreach (var key in new[] { "Table layout version", "Absent field" })
            {
                var issue = new Finding("check", Severity.Warning, "Check value", null, "project",
                    new[] { TableEntities.Cell(T1, key, "Value") }, null, null);
                Assert.False(Issues.Options.CanGoTo(issue));
                Assert.Null(Issues.GoTo(issue));
            }
        }
    }
}
