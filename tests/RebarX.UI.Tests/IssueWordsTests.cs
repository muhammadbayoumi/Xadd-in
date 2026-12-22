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
    /// The cutting notices' words (#1447, the owner's «Build as proposed (Rec.)», issuecomment-7950120655): the window shows
    /// each as its title and the line under it. Each test reads the example workbook with the one table its input changes.
    /// </summary>
    public class IssueWordsTests
    {
        [Fact]
        public void A_run_over_one_stock_bar_says_where_it_laps()
        {
            // The example's ten bar lines that go on run 18,000 mm: a 12,000 mm stock bar, then one lapped 60 diameters,
            // 1,500 mm, under it.
            Finding finding = Single(Example.Workbook(), PileRules.RunOverStock);

            Assert.Equal("Bars P1-01 and P1-02 lap from 10,500 to 12,000 mm.", finding.Title);
            Assert.Equal("The H25 bars run 18,000 mm with 12,000 mm stock bars.", finding.Detail);
            Assert.Equal(Severity.Info, finding.Severity);
            Assert.Empty(finding.Blocks);
            Assert.Equal(new[]
            {
                TableEntities.Cell(PileTables.Longitudinal, "P1" + '\x1f' + "2", "Length"),
                TableEntities.Cell(PileTables.Settings, "", "Stock length"),
            }, finding.Subjects);
        }

        [Fact]
        public void A_run_of_three_stock_bars_says_where_each_lap_runs()
        {
            // 8,000 mm stock bars: the 18,000 mm run takes three, lapped from 6,500 and from 13,000.
            Finding finding = Single(Example.Workbook(Example.SettingsWithStock(8000)), PileRules.RunOverStock, "Bars P1-01 ");

            // The two P1-01 bars lap each other first; only the last lap joins P1-01 to the run's last bar, P1-02 (#1492).
            Assert.Equal("Bars P1-01 lap each other from 6,500 to 8,000 mm, and bars P1-01 and P1-02 from 13,000 to 14,500 mm.",
                         finding.Title);
            Assert.Equal("The H25 bars run 18,000 mm with 8,000 mm stock bars.", finding.Detail);
        }

        [Fact]
        public void A_run_of_four_stock_bars_lists_the_laps_of_its_first_mark_together()
        {
            // 6,000 mm stock bars: the 18,000 mm run takes three whole P1-01 bars and a 4,500 mm last one.
            Finding finding = Single(Example.Workbook(Example.SettingsWithStock(6000)), PileRules.RunOverStock, "Bars P1-01 ");

            Assert.Equal("Bars P1-01 lap each other from 4,500 to 6,000 and from 9,000 to 10,500 mm, and bars P1-01 and P1-02"
                         + " from 13,500 to 15,000 mm.", finding.Title);
            Assert.Equal("The H25 bars run 18,000 mm with 6,000 mm stock bars.", finding.Detail);
        }

        [Fact]
        public void A_run_of_two_whole_stock_bars_still_names_two_marks()
        {
            // 9,750 mm stock bars: the 18,000 mm run takes two whole bars, lapped from 8,250; the last is its own mark.
            Finding finding = Single(Example.Workbook(Example.SettingsWithStock(9750)), PileRules.RunOverStock, "Bars P1-01 ");

            Assert.Equal("Bars P1-01 and P1-02 lap from 8,250 to 9,750 mm.", finding.Title);
            Assert.Equal("The H25 bars run 18,000 mm with 9,750 mm stock bars.", finding.Detail);
        }

        [Fact]
        public void A_last_bar_mostly_lap_says_how_little_it_adds()
        {
            // 17,000 mm stock bars: the 18,000 mm run's last bar is 2,500 mm long, 1,500 of it lap; its run gets no K-06.
            WorkbookSnapshot workbook = Example.Workbook(Example.SettingsWithStock(17000));
            Finding finding = Single(workbook, PileRules.LastBarHalfLap);

            Assert.Equal("Bar P1-02 adds only 1,000 mm: 1,500 of its 2,500 mm is lap.", finding.Title);
            Assert.Equal("The H25 bars run 18,000 mm with 17,000 mm stock bars.", finding.Detail);
            Assert.DoesNotContain(RebarXFindings.Of(workbook, CancellationToken.None).Findings, f => f.RuleId == PileRules.RunOverStock);
        }

        [Fact]
        public void A_last_bar_that_laps_two_bars_at_once_names_both()
        {
            // The H25 bars change to H20 at 11,000 and run down a lap, to 12,500: their last bar, P1-02, laps P1-01 from
            // 10,500, and the H20 bar P1-03, which starts at 11,000, stands beside that lap (#1447's own case, shorter).
            WorkbookSnapshot workbook = Example.Workbook(Sheet.Read(RebarXTables.LongitudinalZones,
                                                                    Sheet.Row("P1", 1, 11000, 20, 25), Sheet.Row("P1", 2, 7000, 20, 20)));

            Finding onLap = Single(workbook, PileRules.LapOnLap);
            Assert.Equal("Bar P1-02 laps P1-01 and P1-03 at once, from 11,000 to 12,000 mm.", onLap.Title);
            Assert.Equal("Its lap with P1-01 overlaps its lap with P1-03.", onLap.Detail);

            Finding halfLap = Single(workbook, PileRules.LastBarHalfLap);
            Assert.Equal("Bar P1-02 adds only 500 mm: 1,500 of its 2,000 mm is lap.", halfLap.Title);
            Assert.Equal("The H25 bars run 12,500 mm with 12,000 mm stock bars.", halfLap.Detail);
        }

        [Fact]
        public void Two_runs_that_end_in_one_zone_each_keep_their_words()
        {
            // Lower bars run up: of the 20 H20 lines, the 10 that stop run one lap past zone 2 (Bars past zone change, One lap)
            // and the 10 that go on end where the H16 starts. Each run takes two stock bars, so the core gives each its K-06 on
            // zone 2's Length (#1447's change f). A set holds one finding per rule and cells, so the second run's words follow
            // the first's line. At their zone's end, the default since #1500, the 10 that stop would end where the others do,
            // and the 20 lines would be one run.
            List<string> columns = RebarXTables.CoreColumns(PileTables.Settings).ToList();
            var settings = new object[columns.Count];
            Array.Copy(Example.SettingsRow(), settings, Example.SettingsRow().Length);
            settings[7] = "Lower bars run up";
            settings[columns.IndexOf(PileTables.BottomCover)] = 0;     // the example's, as Example.Settings gives a short row
            settings[columns.IndexOf(PileTables.BarsPastZoneChange)] = "One lap";
            WorkbookSnapshot workbook = Example.Workbook(Example.Settings(settings),
                                                         Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 3000, 20, 25),
                                                                    Sheet.Row("P1", 2, 12500, 20, 20), Sheet.Row("P1", 3, 2500, 10, 16)));
            List<Issue> runs = PileSchedule.Build(PileInput.Read(workbook).Project).Issues
                                           .Where(i => i.RuleId == PileRules.RunOverStock).ToList();
            Assert.Equal(2, runs.Count);
            Assert.Equal(runs[0].Cells, runs[1].Cells);

            Finding finding = Single(workbook, PileRules.RunOverStock);
            Assert.Equal("Bars P1-02 and P1-03 lap from 12,300 to 13,500 mm.", finding.Title);
            Assert.Equal("The H20 bars run 15,200 mm with 12,000 mm stock bars."
                         + " Bars P1-04 and P1-05 lap from 12,300 to 13,500 mm. The H20 bars run 14,000 mm with 12,000 mm stock bars.",
                         finding.Detail);
        }

        [Fact]
        public void Every_other_issue_keeps_its_rule_id_and_data()
        {
            // A type with no pile: the core's P-03, an Info, which has no words yet (#296).
            WorkbookSnapshot workbook = Example.Workbook(Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 18000, 0)),
                                                         Sheet.Read(RebarXTables.Piles));
            Issue issue = PileSchedule.Build(PileInput.Read(workbook).Project).Issues.Single(i => i.RuleId == PileRules.TypeWithoutPiles);

            Assert.False(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2005, out string title, out string detail));
            Assert.Null(title);
            Assert.Null(detail);
            Assert.False(IssueWords.TryWord(null, BarShapeReference.Bs8666Of2005, out title, out detail));
            Assert.Equal("P-03 Info (type P1)", Single(workbook, PileRules.TypeWithoutPiles).Title);
        }

        private static Finding Single(WorkbookSnapshot workbook, string rule, string titleStart = "")
        {
            return Assert.Single(RebarXFindings.Of(workbook, CancellationToken.None).Findings,
                                 f => f.RuleId == rule && f.Title.StartsWith(titleStart, StringComparison.Ordinal));
        }
    }
}
