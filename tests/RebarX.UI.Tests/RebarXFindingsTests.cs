using System;
using System.Collections.Generic;
using System.Globalization;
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
        /// <summary>Only a name that still overflows at the smallest size needs a warning.</summary>
        [Fact]
        public void ProjectName_WarnsOnceOnSettingsWithoutBlocking()
        {
            FindingSet Read(string name) => RebarXFindings.Of(FindingWordsTests.Workbook(
                FindingWordsTests.Put(PileTables.Settings, 0, RebarXTables.ProjectName, name)), CancellationToken.None);

            Assert.DoesNotContain(Read(Drawing.ProjectNameTests.Long).Findings, f => f.RuleId == "V-07");
            string overflow = string.Join(" ", Enumerable.Repeat("FOUNDATIONS", 30));
            Finding warning = Assert.Single(Read(overflow).Findings, f => f.RuleId == "V-07");
            Assert.Equal(Severity.Warning, warning.Severity);
            Assert.Empty(warning.Blocks);
            Assert.Equal(new[] { TableEntities.Cell(PileTables.Settings, "", "Project") }, warning.Subjects);
            Assert.Equal("The project's name is too long for its block on the sheets.", warning.Title);
            Assert.Equal("It prints past the block's edges. Shorten it in Settings.", warning.Detail);
        }

        [Theory]
        [InlineData("DrawnBy", "Drawn by")]
        [InlineData("CheckedBy", "Checked by")]
        [InlineData("ApprovedBy", "Approved by")]
        [InlineData("Scale", "Scale")]
        [InlineData("DrawingTitle", "Drawing title")]
        [InlineData("DocumentType", "Document type")]
        public void TooWideForTitleCell(string column, string header)
        {
            FindingSet Read(int count) => RebarXFindings.Of(FindingWordsTests.Workbook(
                FindingWordsTests.Put(PileTables.Settings, 0, column, new string('W', count))), CancellationToken.None);
            int columns = header == "Scale" ? 4 : header == "Document type" || header == "Drawing title" ? 1 : 3;
            int fits = Fits(170.0 / columns - 3,
                1.8, header == "Drawing title" ? " P1" : "");
            Assert.DoesNotContain(Read(fits).Findings, f => f.Title.Contains("too long for its box"));
            var warning = Assert.Single(Read(fits + 1).Findings, f => f.Title.Contains("too long for its box"));
            Assert.Equal(Severity.Warning, warning.Severity);
            Assert.Contains(header, warning.Title);
            Assert.Equal(new[] { TableEntities.Cell(PileTables.Settings, "", header) }, warning.Subjects);
        }

        /// <summary>The project's name is measured against the title column's own width.</summary>
        [Fact]
        public void ProjectName_WarnsByTheColumnsWidth()
        {
            string name = new string('W', Enumerable.Range(1, 400).TakeWhile(n => mbi.rebarx.ui.drawing.SheetFont.ProjectNameFits(new string('W', n), 170)).Last());
            bool Warns(string width)
            {
                var settings = FindingWordsTests.Put(PileTables.Settings, 0, RebarXTables.TitleColumnWidth, width);
                settings.Value[0][RebarXTables.CoreColumns(PileTables.Settings).ToList().IndexOf(RebarXTables.ProjectName)] = name;
                return RebarXFindings.Of(FindingWordsTests.Workbook(settings), CancellationToken.None).Findings.Any(f => f.RuleId == "V-07");
            }
            Assert.False(Warns("170"));
            Assert.True(Warns("160"));
        }

        [Fact]
        public void OwnerWarningPointsToThePartyName()
        {
            var settings = FindingWordsTests.Put(PileTables.Settings, 0, RebarXTables.LegalOwner, "Owner").Value;
            var book = Example.Workbook(Sheet.Read(RebarXTables.Settings, settings),
                Sheet.Read(RebarXTables.Parties, Sheet.Row("Owner", new string('W', 200))));
            var warning = Assert.Single(RebarXFindings.Of(book, CancellationToken.None).Findings, f => f.Title.Contains("too long for its box"));
            Assert.Contains("…", warning.Detail);
            Assert.Contains("party", warning.Detail);
            Assert.Equal(new[] { TableEntities.Cell(PileTables.Parties, "Owner", "Name") }, warning.Subjects);
        }

        [Fact]
        public void OnePartyWarningNamesBothCells()
        {
            string name = new string('W', 200);
            var book = Example.Workbook(Sheet.Read(RebarXTables.Parties, Sheet.Row("Owner", name), Sheet.Row("Contractor", name)));
            var warning = Assert.Single(RebarXFindings.Of(book, CancellationToken.None).Findings, f => f.Title.Contains("too long for its box"));
            foreach (string role in new[] { "Owner", "Contractor" })
                Assert.Contains(TableEntities.Cell(PileTables.Parties, role, "Name"), warning.Subjects);
        }

        private static Finding[] Missing(WorkbookSnapshot book) => RebarXFindings.Of(book, CancellationToken.None)
            .Findings.Where(f => f.RuleId == "V-08").ToArray();

        private static WorkbookSnapshot Project(string text) => FindingWordsTests.Workbook(
            FindingWordsTests.Put(PileTables.Settings, 0, RebarXTables.ProjectName, text));

        /// <summary>The same Project on several sheets has one warning with a cell to visit.</summary>
        [Theory]
        [InlineData("\U0001D11E", "\u201C\U0001D11E\u201D (U+1D11E)")]
        [InlineData("\U0001F600", "\u201C\U0001F600\u201D (U+1F600)")]
        [InlineData("\U0001D11E\U0001D11E", "\u201C\U0001D11E\u201D (U+1D11E)")]
        [InlineData("\u2066", "U+2066")]
        public void MissingLetterPointsToProject(string text, string name)
        {
            var finding = Assert.Single(Missing(Project("A" + text)));
            Assert.Equal(Severity.Warning, finding.Severity);
            Assert.Empty(finding.Blocks);
            Assert.Equal(new[] { TableEntities.Cell(PileTables.Settings, "", "Project") }, finding.Subjects);
            Assert.Equal("The sheet's font can't print " + name + " from Project in Settings.", finding.Title);
            Assert.Equal("It prints as an empty box. Type another character.", finding.Detail);
        }

        /// <summary>One cell names each character once in input order.</summary>
        [Fact]
        public void MissingLettersStayInOrder()
        {
            var finding = Assert.Single(Missing(Project("\U0001F600\U0001D11E\U0001F600")));
            Assert.Contains("\u201C\U0001F600\u201D (U+1F600), \u201C\U0001D11E\u201D (U+1D11E)", finding.Title);
            Assert.Equal(1, finding.Title.Split(new[] { "U+1F600" }, StringSplitOptions.None).Length - 1);
        }

        /// <summary>Supported scripts and sheet punctuation need no replacement.</summary>
        [Fact]
        public void SheetAlphabetAndSpacingAreQuiet() =>
            Assert.Empty(Missing(Project("A\u03B1\u00D8\u2265\u00B2\u2013\u2014\u2018\u2019\u201C\u201D\r\n\t\u00A0\u0627\u200D\u0628")));

        /// <summary>A party without a name has no box. An older revision is outside the five printed rows.</summary>
        [Fact]
        public void HiddenBoxesAreQuiet()
        {
            var revisions = Enumerable.Range(1, 6).Select(i => Sheet.Row(i.ToString(), "", i == 1 ? "\U0001D11E" : "Issued")).ToArray();
            Assert.Empty(Missing(Example.Workbook(Sheet.Read(RebarXTables.Parties, Sheet.Row("Owner", "", "\U0001D11E")),
                Sheet.Read(RebarXTables.Revisions, revisions))));
            Assert.Empty(Missing(WithMark("P\U0001D11E", false, "Title")));
            Assert.Empty(Missing(FindingWordsTests.Workbook(FindingWordsTests.Put(PileTables.Settings, 0,
                RebarXTables.DrawingTitle, new string('W', 100) + "\U0001D11E"))));
        }

        /// <summary>A repeated mark in the zones and title still belongs to its original type cell.</summary>
        [Fact]
        public void SameLettersInTwoCells()
        {
            const string mark = "P\U0001D11E";
            var warnings = Missing(WithMark(mark, true, mark));
            Assert.Equal(2, warnings.Length);
            Assert.Contains(warnings, f => f.Subjects.Single().Equals(TableEntities.Cell(PileTables.Types, mark, "Type")));
            Assert.Contains(warnings, f => f.Subjects.Single().Equals(TableEntities.Cell(PileTables.Settings, "", "Drawing title")));
        }

        /// <summary>Every printed table field links to the row it came from.</summary>
        [Fact]
        public void MissingCharactersInSheetRows()
        {
            const string x = "\U0001D11E";
            var book = Example.Workbook(
                Sheet.Read(RebarXTables.Parties, Sheet.Row("Contractor", x, x, x)),
                Sheet.Read(RebarXTables.Revisions, Sheet.Row(x, x, x, x, x, x)),
                Sheet.Read(RebarXTables.References, Sheet.Row(x, x)),
                Sheet.Read(RebarXTables.Piles, Sheet.Row(x, "P1", 10, 20, -2.5, -20.575)));
            var cells = Missing(book).Select(f => f.Subjects.Single()).ToList();
            Assert.Equal(12, cells.Distinct().Count());
            Assert.Contains(TableEntities.Cell(PileTables.Parties, "Contractor", "Name"), cells);
            Assert.Contains(TableEntities.Cell(PileTables.Piles, x, "Pile"), cells);
        }

        /// <summary>P4 has no zones and so no sheet. Its pile's mark is printed nowhere.</summary>
        [Fact]
        public void PilesOfATypeWithoutSheetsAreQuiet()
        {
            WorkbookSnapshot Book(string type) => Example.Workbook(
                Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P4", 1200, 75, null, 4), Example.Rows()[PileTables.Types][0]),
                Sheet.Read(RebarXTables.Piles, Sheet.Row("A\U0001D11E", type, 10, 20, -2.5, -20.575)));
            Assert.Empty(Missing(Book("P4")));
            Assert.Single(Missing(Book("P1")));
        }

        /// <summary>A joiner without a glyph can only be identified by its code.</summary>
        [Fact]
        public void InvisibleLetterUsesCode() =>
            Assert.Equal("U+200D", SheetFontWarnings.Name(0x200D));

        /// <summary>The notes cell may span lines, and each title value has its own subject.</summary>
        [Fact]
        public void MissingCharactersInNotesAndTitle()
        {
            var columns = new[] { RebarXTables.DrawnBy, RebarXTables.CheckedBy, RebarXTables.ApprovedBy, RebarXTables.Scale,
                RebarXTables.DrawingTitle, RebarXTables.DocumentType, RebarXTables.DrawingNumberPrefix, RebarXTables.Notes };
            var cells = RebarXTables.CoreColumns(PileTables.Settings).Select(c => !columns.Contains(c) ? null
                : c == RebarXTables.Notes ? "One\U0001D11E\nTwo\U0001D11E" : "\U0001D11E").Cast<object>().ToArray();
            var book = Example.Workbook(Sheet.Read(RebarXTables.Settings, cells));
            var warnings = Missing(book);
            Assert.Equal(columns.Length, warnings.Length);
            foreach (var column in columns)
                Assert.Contains(warnings, f => f.Subjects.Single().Equals(TableEntities.Cell(PileTables.Settings, "",
                    RebarXTables.HeaderOf(PileTables.Settings, column))));
        }

        private static WorkbookSnapshot WithMark(string mark, bool drawn, string title)
        {
            var settings = FindingWordsTests.Put(PileTables.Settings, 0, RebarXTables.DrawingTitle, title).Value;
            var tables = new List<TableSnapshot> { Sheet.Read(RebarXTables.Settings, settings),
                Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 900, 75, 18000), Sheet.Row(mark, 900, 75, 18000)) };
            if (drawn)
                foreach (var schema in new[] { RebarXTables.LongitudinalZones, RebarXTables.SpiralZones, RebarXTables.RingZones })
                {
                    var rows = Example.Rows()[schema.TableId];
                    tables.Add(Sheet.Read(schema, rows.Concat(rows.Select(r => new object[] { mark }.Concat(r.Skip(1)).ToArray())).ToArray()));
                }
            return Example.Workbook(tables.ToArray());
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void TitleWarningOnlyNamesMarksThatDoNotFit(bool drawn)
        {
            var book = WithMark("LONGMARK", drawn, new string('W', Fits(167, 1.8, " P1")));
            var warnings = RebarXFindings.Of(book, CancellationToken.None).Findings.Where(f => f.RuleId == "V-07");
            if (!drawn) { Assert.Empty(warnings); return; }
            var warning = Assert.Single(warnings);
            Assert.Contains("… LONGMARK", warning.Detail);
            Assert.DoesNotContain("P1", warning.Detail);
        }

        [Fact]
        public void MarkTooWidePointsToType()
        {
            var mark = new string('W', 100);
            var book = WithMark(mark, true, "PILES");
            var warning = Assert.Single(RebarXFindings.Of(book, CancellationToken.None).Findings, f => f.RuleId == "V-07");
            Assert.Equal(new[] { TableEntities.Cell(PileTables.Types, mark, "Type") }, warning.Subjects);
            Assert.Contains("pile type", warning.Title);
            Assert.DoesNotContain("Shorten Drawing title", warning.Detail);
        }

        [Fact]
        public void LargeTitleRead()
        {
            var types = Enumerable.Range(1, 100).Select(i => Sheet.Row("P" + i, 900, 75, 18000)).ToArray();
            var settings = FindingWordsTests.Put(PileTables.Settings, 0, RebarXTables.DrawingTitle, new string('W', 30000)).Value;
            var book = Example.Workbook(Sheet.Read(RebarXTables.Settings, settings), Sheet.Read(RebarXTables.PileTypes, types));
            PileInput.Read(book);
            var timer = System.Diagnostics.Stopwatch.StartNew();
            var input = PileInput.Read(book);
            timer.Stop();
            string folder = Environment.GetEnvironmentVariable("MBI_WRITE_PICTURES");
            if (folder != null)
            {
                System.IO.Directory.CreateDirectory(folder);
                System.IO.File.WriteAllText(System.IO.Path.Combine(folder, "read-ms.txt"), timer.Elapsed.TotalMilliseconds.ToString(CultureInfo.InvariantCulture));
            }
            Assert.Equal(100, input.Project.Types.Count);
        }

        [Theory]
        [InlineData("Contractor", "Name", 164, 1.8)]
        [InlineData("Owner", "Name", 164, 1.8)]
        [InlineData("Owner", "Arabic name", 164, 2.5)]
        public void PartyBoxEdges(string role, string column, double room, double height)
        {
            int fits = Fits(room, height);
            foreach (int count in new[] { fits, fits + 1 })
            {
                var text = new string('W', count);
                var row = column == "Name" ? Sheet.Row(role, text) : Sheet.Row(role, "Firm", text);
                var book = Example.Workbook(Sheet.Read(RebarXTables.Parties, row));
                Assert.Equal(count > fits, RebarXFindings.Of(book, CancellationToken.None).Findings.Any(f =>
                    f.RuleId == "V-07" && f.Subjects.Contains(TableEntities.Cell(PileTables.Parties, role, column))));
            }
        }

        private static int Fits(double room, double height, string suffix = "")
        {
            var width = mbi.rebarx.ui.drawing.SheetFont.Width(mbi.rebarx.ui.drawing.SheetFont.Read(out _));
            return (int)((room * mbi.platform.drawing.Label.CapHeightPerEm / height - width(suffix)) / width("W"));
        }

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

            Assert.Equal(Severity.Warning, finding.Severity);
            // P1's Type cell of Pile types, which the core cites for a type with no spiral zone.
            Assert.Equal(new[] { TableEntities.Cell(PileTables.Types, "P1", "Type") }, finding.Subjects);
            // What a Warning leaves out is in its words: only an Error blocks in the platform (ruling R4).
            Assert.NotEmpty(issue.Blocks);
            Assert.Empty(finding.Blocks);
            Assert.Equal(("P1 has no spiral zones.", "P1's spiral is left out. No row says which bars to use. Add a row for P1 to Spiral zones."), (finding.Title, finding.Detail));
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
        [InlineData(Severity.Error, "Drawing/p1", true)]
        [InlineData(Severity.Error, "Drawing/P10", false)]
        [InlineData(Severity.Warning, null, false)]
        public void StopsDrawingOf_AnErrorOnTheTypesBars_OrOnEveryTypes_OrItsDrawings(Severity severity, string block, bool stops)
        {
            var finding = new Finding("Z-02", severity, "Title", null, null, new[] { TableEntities.Table(PileTables.Types) }, null,
                                      block == null ? new string[0] : new[] { block });
            Assert.Equal(stops, RebarXFindings.StopsDrawingOf(finding, "P1"));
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

            Assert.Equal((IssueSeverity.Warning, Severity.Warning), (issue.Severity, finding.Severity));
            Assert.Equal(new[] { TableEntities.Cell(PileTables.Settings, "", "Minimum clear spacing") }, finding.Subjects);
            Assert.Equal(BbsSummary.Item(issue, BarShapeReference.Bs8666Of2005), finding.Title + " " + finding.Detail.TrimEnd('.'));
            Assert.Empty(finding.Blocks);
        }

        [Fact]
        public void SubjectMatchesStageOne()
        {
            // A stock length typed as text: the platform's wrong type and the core's V-01 on one cell.
            TableSnapshot settings = Example.Settings(Sheet.Row("long", 60, 60, 60, 100));
            WorkbookSnapshot workbook = Example.Workbook(settings);

            Finding platform = Assert.Single(TableFindings.Of(settings, null));
            Finding core = RebarXFindings.Of(workbook, CancellationToken.None).Findings
                .Single(f => f.Severity != Severity.Info && f.Subjects.Contains(TableEntities.Cell(PileTables.Settings, "", "Stock length")));

            // One finding of both (#334), so it takes the platform's place in the set.
            Assert.Equal(platform.Key, core.Key);
            Assert.Equal(platform.Subjects, core.Subjects);
            // A stock length the core cannot use is replaced, and stops nothing (#1839); the text in its cell is the table's Error.
            Assert.Equal(Severity.Error, core.Severity);
            Assert.Empty(core.Blocks);
        }

        [Fact]
        public void BarsThatCollide_StopTheTypesDrawings_AndNoBars()
        {
            // A spiral pitch of its bar's size: the core's V-01 Error blocks no output, and the finding stops P1's drawings (#1839).
            Finding finding = RebarXFindings.Of(Example.Workbook(Sheet.Read(RebarXTables.SpiralZones, Sheet.Row("P1", 1, 18000, 12, 12))),
                                                CancellationToken.None).Findings.Single(f => f.RuleId == PileRules.ValueImpossible);

            Assert.Equal(Severity.Error, finding.Severity);
            Assert.Equal(new[] { "Drawing/P1" }, finding.Blocks);
            Assert.True(RebarXFindings.StopsDrawingOf(finding, "p1"));
            Assert.False(RebarXFindings.StopsDrawingOf(finding, "P2"));
        }

        [Fact]
        public void TwoIssuesOnOneCell_AreOneFinding_SayingWhatEitherLeavesOut()
        {
            // A type with neither longitudinal nor spiral zones: the core's Z-02 twice on P1's Type cell, one leaving out the
            // longitudinal bars and the rings, the other the spiral.
            WorkbookSnapshot workbook = Example.Workbook(Sheet.Read(RebarXTables.LongitudinalZones), Sheet.Read(RebarXTables.SpiralZones));
            IReadOnlyList<Issue> issues = PileSchedule.Build(PileInput.Read(workbook).Project).Issues;
            List<Issue> z02 = issues.Where(i => i.RuleId == PileRules.NoZones).ToList();
            Assert.Equal(2, z02.Count);

            FindingSet set = RebarXFindings.Of(workbook, CancellationToken.None);

            Finding finding = Assert.Single(set.Findings, f => f.RuleId == PileRules.NoZones);
            Assert.Equal(new[] { TableEntities.Cell(PileTables.Types, "P1", "Type") }, finding.Subjects);
            Assert.Empty(finding.Blocks);
            Assert.Equal("P1 has no main bar zones.", finding.Title);
            Assert.Equal("P1's main bars and rings are left out. No row says which bars to use. Add a row for P1 to Longitudinal zones. P1 has no spiral zones. P1's spiral is left out. No row says which bars to use. Add a row for P1 to Spiral zones.", finding.Detail);
            Assert.Equal(issues.Count - 1, set.Findings.Count);
        }

        [Fact]
        public void TwoPilesWithoutAMark_AreOneFinding()
        {
            // Both cite the Pile cell of a row with no key, so both have one key, and the set would refuse the second.
            TableSnapshot piles = Sheet.Read(RebarXTables.Piles,
                Sheet.Row(null, "P1", 1000, 2000, -2.5, -20.575, null, null, "PC1"), Sheet.Row(null, "P1", 3000, 2000, -2.5, -20.575, null, null, "PC1"));
            WorkbookSnapshot workbook = Example.Workbook(piles);
            Assert.Equal(2, PileSchedule.Build(PileInput.Read(workbook).Project).Issues.Count(i => i.RuleId == PileRules.PileWithoutMark));

            Finding finding = Assert.Single(RebarXFindings.Of(workbook, CancellationToken.None).Findings, f => f.RuleId == TableRuleIds.MissingKey);

            Assert.Equal(TableEntities.Cell(PileTables.Piles, "", "Pile"), finding.Subjects[0]);
            Assert.Equal("Rows 5, 6 of Piles have no Pile name.", finding.Title);
            Assert.Empty(finding.Blocks);
        }

        [Fact]
        public void TwoCitesOfOneCell_AreOneSubject()
        {
            // Two caps named PC1: the core cites each row's Cap cell, and both are the cell keyed PC1.
            TableSnapshot caps = Sheet.Read(RebarXTables.PileCaps, Sheet.Row("PC1", 1500), Sheet.Row("PC1", 1500));
            WorkbookSnapshot workbook = Example.Workbook(caps);
            Assert.Equal(2, PileSchedule.Build(PileInput.Read(workbook).Project).Issues.Single(i => i.RuleId == PileRules.CapNameRepeated).Cells.Count);

            Finding finding = Assert.Single(RebarXFindings.Of(workbook, CancellationToken.None).Findings, f => f.RuleId == TableRuleIds.DuplicateKey);

            // It takes the place of the table's own finding, which is on the row (KeyFaults).
            Assert.Equal(new[] { TableEntities.Row(PileTables.Caps, "PC1") }, finding.Subjects);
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
            // A pile under a cap Pile caps does not hold: the core's Warning, which blocks nothing.
            TableSnapshot piles = Sheet.Read(RebarXTables.Piles, Sheet.Row("A1", "P1", 1000, 2000, -2.5, -20.575, null, null, "PC9"));
            WorkbookSnapshot workbook = Example.Workbook(piles);
            Issue issue = PileSchedule.Build(PileInput.Read(workbook).Project).Issues.Single(i => i.RuleId == PileRules.UnknownCap);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);

            Finding finding = Assert.Single(RebarXFindings.Of(workbook, CancellationToken.None).Findings, f => f.RuleId == issue.RuleId);

            Assert.Equal(Severity.Warning, finding.Severity);
            Assert.Empty(finding.Blocks);
            Assert.Equal(new[] { TableEntities.Cell(PileTables.Piles, "A1", "Cap") }, finding.Subjects);
        }

        [Fact]
        public void ZeroPiles_MapsToWarning_AndBlocksNothing()
        {
            // A pile type with no pile in Piles and 0 typed: the core's P-03, a Warning, on the type's Pile count cell.
            WorkbookSnapshot workbook = Example.Workbook(
                Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 18000, 0)), Sheet.Read(RebarXTables.Piles));
            Issue issue = PileSchedule.Build(PileInput.Read(workbook).Project).Issues.Single(i => i.RuleId == PileRules.TypeWithoutPiles);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);

            Finding finding = Assert.Single(RebarXFindings.Of(workbook, CancellationToken.None).Findings, f => f.RuleId == issue.RuleId);

            Assert.Equal(Severity.Warning, finding.Severity);
            Assert.Empty(finding.Blocks);
            Assert.Equal(new[] { TableEntities.Cell(PileTables.Types, "P1", "Pile count") }, finding.Subjects);
        }

        [Fact]
        public void Findings_FollowTheCoresOrder()
        {
            WorkbookSnapshot workbook = Example.Workbook(Sheet.Read(RebarXTables.SpiralZones), Example.Settings(Sheet.Row(500, 60, 60, 60, -5)));
            IReadOnlyList<Issue> issues = PileSchedule.Build(PileInput.Read(workbook).Project).Issues;

            FindingSet set = RebarXFindings.Of(workbook, CancellationToken.None);

            Assert.True(issues.Count > 1);
            Assert.Equal(issues.Select(i => i.RuleId + " " + BbsSummary.Item(i, BarShapeReference.Bs8666Of2005)),
                         set.Findings.Select(f => f.RuleId + " " + (f.Title + " " + f.Detail).Trim().TrimEnd('.')));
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
