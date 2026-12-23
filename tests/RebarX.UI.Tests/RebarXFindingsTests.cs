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
            Assert.Equal(new[] { "SpiralBars/P1", "RingBars/P1" }, finding.Blocks);
            Assert.Equal(BbsSummary.Item(issue, BarShapeReference.Bs8666Of2005), finding.Title);
            Assert.Null(finding.Detail);
            Assert.Null(finding.SectionId);
            Assert.Empty(finding.Fixes);
        }

        // #1439: the finding a type's "Not drawn" line opens.
        [Theory]
        [InlineData(Severity.Error, "SpiralBars/P1", true)]
        [InlineData(Severity.Error, "LongitudinalBars/p1", true)]
        [InlineData(Severity.Error, "RingBars/*", true)]
        [InlineData(Severity.Error, "SpiralBars/P10", false)]
        [InlineData(Severity.Error, "KeyPlan/P1", false)]
        [InlineData(Severity.Warning, null, false)]
        public void StopsBarsOf_AnErrorOnTheTypesBars_OrOnEveryTypes(Severity severity, string block, bool stops)
        {
            var finding = new Finding("Z-02", severity, "Title", null, null, new[] { TableEntities.Table(PileTables.Types) }, null,
                                      block == null ? new string[0] : new[] { block });
            Assert.Equal(stops, RebarXFindings.StopsBarsOf(finding, "P1"));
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
            Assert.Equal(BbsSummary.Item(issue, BarShapeReference.Bs8666Of2005), finding.Title);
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
            // A stock length the core cannot use stops every bar type of every pile type: "*" is every type.
            Assert.Equal(new[] { "LongitudinalBars/*", "SpiralBars/*", "RingBars/*" }, core.Blocks);
        }

        [Fact]
        public void TwoIssuesOnOneCell_AreOneFinding_BlockingWhatEitherBlocks()
        {
            // A type with neither longitudinal nor spiral zones: the core's Z-02 twice on P1's Type cell, one blocking the
            // longitudinal bars and the rings, the other the spiral and the rings.
            WorkbookSnapshot workbook = Example.Workbook(Sheet.Read(RebarXTables.LongitudinalZones), Sheet.Read(RebarXTables.SpiralZones));
            IReadOnlyList<Issue> issues = PileSchedule.Build(PileInput.Read(workbook).Project).Issues;
            List<Issue> z02 = issues.Where(i => i.RuleId == PileRules.NoZones).ToList();
            Assert.Equal(2, z02.Count);

            FindingSet set = RebarXFindings.Of(workbook, CancellationToken.None);

            Finding finding = Assert.Single(set.Findings, f => f.RuleId == PileRules.NoZones);
            Assert.Equal(new[] { TableEntities.Cell(PileTables.Types, "P1", "Type") }, finding.Subjects);
            Assert.Equal(new[] { "LongitudinalBars/P1", "RingBars/P1", "SpiralBars/P1" }, finding.Blocks);
            Assert.Equal(BbsSummary.Item(z02[0], BarShapeReference.Bs8666Of2005), finding.Title);
            Assert.Null(finding.Detail);
            Assert.NotEqual(BbsSummary.Item(z02[1], BarShapeReference.Bs8666Of2005), finding.Title);
            Assert.Equal(issues.Count - 1, set.Findings.Count);
        }

        [Fact]
        public void TwoPilesWithoutAMark_AreOneFinding()
        {
            // Both cite the Pile cell of a row with no key, so both have one key, and the set would refuse the second.
            TableSnapshot piles = Sheet.Read(RebarXTables.Piles,
                Sheet.Row(null, "P1", 1000, 2000, -2.5, -20.5, null, null, "PC1"), Sheet.Row(null, "P1", 3000, 2000, -2.5, -20.5, null, null, "PC1"));
            WorkbookSnapshot workbook = Example.Workbook(piles);
            Assert.Equal(2, PileSchedule.Build(PileInput.Read(workbook).Project).Issues.Count(i => i.RuleId == PileRules.PileWithoutMark));

            Finding finding = Assert.Single(RebarXFindings.Of(workbook, CancellationToken.None).Findings, f => f.RuleId == PileRules.PileWithoutMark);

            Assert.Equal(new[] { TableEntities.Cell(PileTables.Piles, "", "Pile") }, finding.Subjects);
            Assert.Empty(finding.Blocks);
        }

        [Fact]
        public void TwoCitesOfOneCell_AreOneSubject()
        {
            // Two caps named PC1: the core cites each row's Cap cell, and both are the cell keyed PC1.
            TableSnapshot caps = Sheet.Read(RebarXTables.PileCaps, Sheet.Row("PC1", 1500), Sheet.Row("PC1", 1500));
            WorkbookSnapshot workbook = Example.Workbook(caps);
            Assert.Equal(2, PileSchedule.Build(PileInput.Read(workbook).Project).Issues.Single(i => i.RuleId == PileRules.CapNameRepeated).Cells.Count);

            Finding finding = Assert.Single(RebarXFindings.Of(workbook, CancellationToken.None).Findings, f => f.RuleId == PileRules.CapNameRepeated);

            Assert.Equal(new[] { TableEntities.Cell(PileTables.Caps, "PC1", "Cap") }, finding.Subjects);
        }

        [Fact]
        public void ACiteOnATableWithoutItsRow_IsTheColumn()
        {
            // A Settings table with no row: the core's V-01 on Stock length cites a row the read does not hold.
            WorkbookSnapshot workbook = Example.Workbook(Sheet.Read(RebarXTables.Settings));

            Finding finding = RebarXFindings.Of(workbook, CancellationToken.None).Findings
                .Single(f => f.RuleId == PileRules.ValueImpossible && f.Subjects.Contains(TableEntities.Column(PileTables.Settings, "Stock length")));

            Assert.Equal(new[] { TableEntities.Column(PileTables.Settings, "Stock length") }, finding.Subjects);
        }

        [Fact]
        public void Severities_Map()
        {
            // A pile with no mark: the core's Warning, which blocks nothing.
            TableSnapshot piles = Sheet.Read(RebarXTables.Piles, Sheet.Row(null, "P1", 1000, 2000, -2.5, -20.5, null, null, "PC1"));
            WorkbookSnapshot workbook = Example.Workbook(piles);
            Issue issue = PileSchedule.Build(PileInput.Read(workbook).Project).Issues.Single(i => i.RuleId == PileRules.PileWithoutMark);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);

            Finding finding = Assert.Single(RebarXFindings.Of(workbook, CancellationToken.None).Findings, f => f.RuleId == issue.RuleId);

            Assert.Equal(Severity.Warning, finding.Severity);
            Assert.Empty(finding.Blocks);
            Assert.Equal(new[] { TableEntities.Cell(PileTables.Piles, "", "Pile") }, finding.Subjects);
        }

        [Fact]
        public void Info_MapsToInfo_AndBlocksNothing()
        {
            // A pile type with no pile in Piles and 0 typed: the core's P-03, an Info, on the type's Pile count cell.
            WorkbookSnapshot workbook = Example.Workbook(
                Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 18000, 0)), Sheet.Read(RebarXTables.Piles));
            Issue issue = PileSchedule.Build(PileInput.Read(workbook).Project).Issues.Single(i => i.RuleId == PileRules.TypeWithoutPiles);
            Assert.Equal(IssueSeverity.Info, issue.Severity);

            Finding finding = Assert.Single(RebarXFindings.Of(workbook, CancellationToken.None).Findings, f => f.RuleId == issue.RuleId);

            Assert.Equal(Severity.Info, finding.Severity);
            Assert.Empty(finding.Blocks);
            Assert.Equal(new[] { TableEntities.Cell(PileTables.Types, "P1", "Pile count") }, finding.Subjects);
        }

        [Fact]
        public void Findings_FollowTheCoresOrder()
        {
            WorkbookSnapshot workbook = Example.Workbook(Sheet.Read(RebarXTables.SpiralZones), Example.Settings(Sheet.Row("long", 60, 60, 60, -5)));
            IReadOnlyList<Issue> issues = PileSchedule.Build(PileInput.Read(workbook).Project).Issues;

            FindingSet set = RebarXFindings.Of(workbook, CancellationToken.None);

            Assert.True(issues.Count > 1);
            Assert.Equal(issues.Select(i => i.RuleId + " " + BbsSummary.Item(i, BarShapeReference.Bs8666Of2005)), set.Findings.Select(f => f.RuleId + " " + f.Title));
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
