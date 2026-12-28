using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.project.file;
using mbi.stationx.core;
using mbi.stationx.ui;
using mbi.window.core;
using mbi.window.pages;
using Xunit;

namespace StationX.Pages.Tests
{
    public sealed partial class AlignmentPageTests
    {
        [Fact]
        public void A_new_alignment_guides_entry_but_the_report_still_records_every_missing_input()
        {
            _project.Check();
            Drain();
            var prompts = _project.Findings.Current.Findings;
            Assert.Equal(5, prompts.Count);
            Assert.Equal(StatusTone.Success, Assert.Single(_pages.Content.StatusItems).Tone);
            Assert.Equal(BannerKind.Info, Assert.Single(_pages.Content.Page("alignment").Banners).Kind);
            Assert.All(prompts, f =>
            {
                Assert.Equal(Severity.Info, f.Severity);
                Assert.Empty(f.Blocks);
                Assert.True(Issues.Options.CanGoTo(f));
            });
            var east = prompts.Single(f => f.Title == "Enter Alignment start E.");
            Assert.Equal(TableEntities.Cell(T1, "Alignment start E", "Value"), Issues.GoTo(east).Entity);
            Assert.Equal(T2, Issues.GoTo(prompts.Single(f => f.RuleId == "H-06")).NewRowOf);
            Assert.Null(Work.Read.Alignment);
            Assert.All(Work.Read.Issues, i => Assert.Equal(IssueSeverity.Error, i.Severity));
            Assert.Null(Work.Calculate());
            var report = _project.Results.Sheets.Sheets.Single();
            Assert.DoesNotContain(report.Tables, t => t.Name == "StationX_ReportCoordinates");
            var issues = report.Tables.Single(t => t.Name == "StationX_ReportIssues");
            Assert.Equal(5, issues.Rows.Count);
            Assert.All(Enumerable.Range(0, issues.Rows.Count), i => Assert.Equal("Error", Cell(issues, i, "Severity").Text));
        }

        [Fact]
        public void A_numbered_row_and_the_status_line_follow_the_edit_through_row_exit()
        {
            Start();
            ((StationPages)_pages).AddNumbered();
            var row = _project.Edits.Current.Tables[T2].Rows.Single();
            _pages.Typing(new TypedRow(T2, row.SheetRow));
            Drain();
            var active = _project.Findings.Current;
            Assert.Equal(2, active.Count(Severity.Info));
            Assert.Contains(active.Findings, f => f.Title == "Choose Straight, Arc or Clothoid.");
            Assert.Contains(active.Findings, f => f.Title == "Enter the element length in metres.");
            Assert.Equal(StatusTone.Success, Assert.Single(_pages.Content.StatusItems).Tone);
            Assert.Equal(BannerKind.Info, Assert.Single(_pages.Content.Page("alignment").Banners).Kind);

            _pages.Typing(null);
            Drain();
            Assert.Equal(2, _project.Findings.Current.Count(Severity.Error));
            Assert.Equal(StatusTone.Error, Assert.Single(_pages.Content.StatusItems).Tone);
            Assert.Equal(BannerKind.Warning, Assert.Single(_pages.Content.Page("alignment").Banners).Kind);
        }

        [Fact]
        public async Task An_empty_alignment_from_a_file_is_checked_as_saved()
        {
            var path = Path.Combine(_folder, "Incomplete.xlsx");
            Assert.Equal(FileProblem.None, (await _projects.SaveAsAsync(_project, path, false)).Problem);
            using (var again = new Projects(new[] { _product }, new ProjectFiles(), this, this, this,
                () => DateTimeOffset.UtcNow, TimeSpan.Zero))
            {
                var reopened = (await again.OpenAsync(path)).Project;
                reopened.Check();
                Drain();
                Assert.Equal(5, reopened.Findings.Current.Count(Severity.Error));
                Assert.Equal(0, reopened.Findings.Current.Count(Severity.Info));
            }
        }

        [Fact]
        public void An_invalid_start_value_is_an_error_even_before_the_first_element()
        {
            var east = Setting("Alignment start E");
            var batch = new EditBatch("Invalid easting").Set(T1, new RowRef(east.Key, east.SheetRow),
                "Value", CellValue.FromText("unknown"));
            Assert.Equal(EditStatus.Written, _project.Edits.Submit(batch).Status);
            _pages.Typing(new TypedRow(T1, east.SheetRow));
            Drain();
            var findings = _project.Findings.Current;
            Assert.Equal(4, findings.Count(Severity.Info));
            Assert.Equal("C-01", Assert.Single(findings.Findings, f => f.Severity == Severity.Error).RuleId);
        }

        [Theory]
        [InlineData("Arc", null, "start radius")]
        [InlineData("Arc", 200d, "Left or Right")]
        [InlineData("Clothoid", null, "start or end radius")]
        public void Missing_curve_values_guide_only_the_active_row(string type, double? radius, string words)
        {
            Start();
            Add(1, type, 50);
            var row = _project.Edits.Current.Tables[T2].Rows.Single();
            if (radius.HasValue)
            {
                var edit = new EditBatch("Set radius").Set(T2, new RowRef(row.Key, row.SheetRow),
                    "Start radius", CellValue.FromNumber(radius.Value));
                Assert.Equal(EditStatus.Written, _project.Edits.Submit(edit).Status);
            }
            _pages.Typing(new TypedRow(T2, row.SheetRow));
            Drain();
            var prompt = Assert.Single(_project.Findings.Current.Findings);
            Assert.Equal(Severity.Info, prompt.Severity);
            Assert.Contains(words, prompt.Title);
            Assert.Null(Work.Read.Alignment);
            Assert.Equal(IssueSeverity.Error, Assert.Single(Work.Read.Issues).Severity);

            _pages.Typing(null);
            Drain();
            var error = Assert.Single(_project.Findings.Current.Findings);
            Assert.Equal(prompt.Key, error.Key);
            Assert.Equal(Severity.Error, error.Severity);
            Assert.Contains("RoadAxis", error.Blocks);
        }

        [Fact]
        public void Typing_does_not_hide_a_nonblank_length_error()
        {
            Start();
            Add(1, "Straight", 0);
            var row = _project.Edits.Current.Tables[T2].Rows.Single();
            _pages.Typing(new TypedRow(T2, row.SheetRow));
            Drain();
            var finding = Assert.Single(_project.Findings.Current.Findings);
            Assert.Equal(Severity.Error, finding.Severity);
            Assert.Equal("H-03", finding.RuleId);
        }
    }
}
