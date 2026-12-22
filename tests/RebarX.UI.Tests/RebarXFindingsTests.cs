using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// RebarX's stage 2 (#870 part 2): the core's issues as findings, each on the cells it names as stage 1 names them, worded
    /// as the BBS sheet words them, and blocking what the issue blocks. Pure: no control is made.
    /// </summary>
    public class RebarXFindingsTests
    {
        [Fact]
        public void Example_HasNoErrors()
        {
            FindingSet set = RebarXFindings.Of(Example.Workbook(), CancellationToken.None);

            Assert.Equal(0, set.Count(Severity.Error));
            Assert.Equal(0, set.PassedCount);
        }

        [Fact]
        public void NoSpiralZone_GivesZ02_OnCage()
        {
            WorkbookSnapshot workbook = Example.Workbook(Sheet.Read(RebarXTables.SpiralZones));
            PileInput input = PileInput.Read(workbook);
            Issue issue = PileSchedule.Build(input.Project).Issues.Single(i => i.RuleId == "Z-02");

            Finding finding = Assert.Single(RebarXFindings.Of(workbook, CancellationToken.None).Findings, f => f.RuleId == "Z-02");

            Assert.Equal(Severity.Error, finding.Severity);
            // P1's Type cell of Pile types, which the core cites for a type with no spiral zone.
            Assert.Equal(new[] { TableEntities.Cell(PileTables.Types, "P1", "Type") }, finding.Subjects);
            Assert.Contains("SpiralBars/P1", finding.Blocks);
            Assert.Equal(issue.Blocks.Select(k => k.Kind + "/" + (k.Subject ?? "*")).Distinct(), finding.Blocks);
            Assert.Equal(BbsSummary.Item(issue), finding.Title);
            Assert.Null(finding.Detail);
            Assert.Null(finding.SectionId);
            Assert.Empty(finding.Fixes);
        }

        [Fact]
        public void OutOfRangeValue_GivesV01_OnItsCell()
        {
            // A minimum clear spacing typed below 0.
            WorkbookSnapshot workbook = Example.Workbook(Example.Settings(Sheet.Row(12000, 60, 60, 60, -5)));
            PileInput input = PileInput.Read(workbook);
            Issue issue = PileSchedule.Build(input.Project).Issues
                .Single(i => i.RuleId == PileRules.ValueImpossible && i.Cells.Any(c => c.Column == PileTables.MinClearSpacing));

            Finding finding = RebarXFindings.Of(workbook, CancellationToken.None).Findings
                .Single(f => f.RuleId == PileRules.ValueImpossible);

            Assert.Equal(Severity.Error, finding.Severity);
            Assert.Equal(new[] { TableEntities.Cell(PileTables.Settings, "", "Minimum clear spacing") }, finding.Subjects);
            Assert.Equal(BbsSummary.Item(issue), finding.Title);
            Assert.Equal(issue.Blocks.Select(k => k.Kind + "/" + (k.Subject ?? "*")).Distinct(), finding.Blocks);
        }

        [Fact]
        public void SubjectMatchesStageOne()
        {
            // A stock length typed as text: the platform's wrong type and the core's V-01 on one cell.
            TableSnapshot settings = Example.Settings(Sheet.Row("long", 60, 60, 60, 100));
            WorkbookSnapshot workbook = Example.Workbook(settings);

            Finding platform = Assert.Single(TableFindings.Of(settings, null));
            Finding core = RebarXFindings.Of(workbook, CancellationToken.None).Findings
                .Single(f => f.RuleId == PileRules.ValueImpossible && f.Subjects.Contains(TableEntities.Cell(PileTables.Settings, "", "Stock length")));

            Assert.Equal(platform.Subjects[0], Assert.Single(core.Subjects));
        }

        [Fact]
        public void Severities_Map()
        {
            // A pile with no mark: the core's Warning, which blocks nothing.
            TableSnapshot piles = Sheet.Read(RebarXTables.Piles, Sheet.Row(null, "P1", 1000, 2000, -2.5, -20.5, null, "PC1"));
            WorkbookSnapshot workbook = Example.Workbook(piles);
            Issue issue = PileSchedule.Build(PileInput.Read(workbook).Project).Issues.Single(i => i.RuleId == PileRules.PileWithoutMark);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);

            Finding finding = Assert.Single(RebarXFindings.Of(workbook, CancellationToken.None).Findings, f => f.RuleId == issue.RuleId);

            Assert.Equal(Severity.Warning, finding.Severity);
            Assert.Empty(finding.Blocks);
            Assert.Equal(new[] { TableEntities.Cell(PileTables.Piles, "", "Pile") }, finding.Subjects);
        }

        [Fact]
        public void Findings_FollowTheCoresOrder()
        {
            WorkbookSnapshot workbook = Example.Workbook(Sheet.Read(RebarXTables.SpiralZones), Example.Settings(Sheet.Row("long", 60, 60, 60, -5)));
            IReadOnlyList<Issue> issues = PileSchedule.Build(PileInput.Read(workbook).Project).Issues;

            FindingSet set = RebarXFindings.Of(workbook, CancellationToken.None);

            Assert.True(issues.Count > 1);
            Assert.Equal(issues.Select(i => i.RuleId + " " + BbsSummary.Item(i)), set.Findings.Select(f => f.RuleId + " " + f.Title));
        }

        [Fact]
        public void Cancelled_Throws()
        {
            Assert.ThrowsAny<OperationCanceledException>(() => RebarXFindings.Of(Example.Workbook(), new CancellationToken(true)));
        }

        [Fact]
        public void NullSnapshot_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => RebarXFindings.Of(null, CancellationToken.None));
        }

        [Fact]
        public async System.Threading.Tasks.Task ValidateAsync_ReturnsTheSameSet()
        {
            WorkbookSnapshot workbook = Example.Workbook(Sheet.Read(RebarXTables.SpiralZones));
            using (var content = new RebarXContent(null, new Reader()))
            {
                FindingSet set = await content.ValidateAsync(workbook, CancellationToken.None);

                Assert.NotEmpty(set.Findings);
                Assert.Equal(RebarXFindings.Of(workbook, CancellationToken.None).Findings.Select(f => f.Key), set.Findings.Select(f => f.Key));
            }
        }

        // The content reads nothing here: ValidateAsync is handed its snapshot.
        private sealed class Reader : ITableReader
        {
            public ReadResult Read(TableSchema schema) => ReadResult.Fail(WriteOutcome.Missing, null);
        }
    }
}
