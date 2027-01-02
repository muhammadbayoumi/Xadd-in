using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
        /// <summary>A shared last mark joins all its laps in one list.</summary>
        [Theory]
        [InlineData(false, "Bars P1-01 lap each other from 4,500 to 6,000, from 9,000 to 10,500 and from 13,500 to 15,000 mm.")]
        [InlineData(true, "Bars P1-01 and P1-02 lap from 4,500 to 6,000 mm, and bars P1-02 lap each other from 9,000 to 10,500 and from 13,500 to 15,000 mm.")]
        public void Shared_last_bar(bool stagger, string expected)
        {
            var project = PileInput.Read(Example.Workbook(Example.SettingsWithStock(6000))).Project;
            var issue = PileSchedule.Build(project).Issues.First(i => i.RuleId == PileRules.RunOverStock);
            issue = stagger ? With(issue, CuttingKeys.Full, "P1-02") : With(issue, CuttingKeys.Last, "P1-01");
            Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2005, out string title, out _));
            Assert.Equal(expected, title);
        }

        private static Issue Notice(string rule, Dictionary<string, string> data)
            => (Issue)typeof(Issue).GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic).Single()
                .Invoke(new object[] { rule, IssueSeverity.Info, null, null, data });

        /// <summary>The three pieces may carry one, two or three marks.</summary>
        [Theory]
        [InlineData("X", "X", "Bar M laps two X bars")]
        [InlineData("M", "Y", "One M bar laps M and Y")]
        [InlineData("X", "M", "One M bar laps X and M")]
        [InlineData("M", "M", "One M bar laps two other M bars")]
        [InlineData("X", "Y", "Bar M laps X and Y")]
        public void Shared_overlap(string x, string y, string words)
        {
            var issue = Notice(PileRules.LapOnLap, new Dictionary<string, string>
            {
                ["mark"] = "M", ["lapped"] = x, ["beside"] = y, ["from"] = "11000", ["to"] = "12000"
            });
            Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2005, out string title, out string detail));
            Assert.Equal(words + " at once, from 11,000 to 12,000 mm.", title);
            Assert.Equal(x == y ? "Its lap with one overlaps its lap with the other."
                : "Its lap with " + x + " overlaps its lap with " + y + ".", detail);
        }

        /// <summary>The stagger warning distinguishes pieces with the same mark.</summary>
        [Theory]
        [InlineData("X", "Check the X bars at ")]
        [InlineData("Y", "Check X and Y at ")]
        public void Shared_stagger(string lower, string words)
        {
            var issue = Notice(PileRules.BundleStaggerShort, new Dictionary<string, string>
            {
                ["type"] = "P1", ["upper"] = "X", ["lower"] = lower, ["from"] = "100", ["to"] = "200",
                ["actual"] = "100", ["required"] = "200"
            });
            Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2005, out _, out string detail));
            Assert.StartsWith(words + "100 and 200 mm", detail);
        }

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
            Finding finding = Single(Example.Workbook(Example.SettingsWithStock(8000)), PileRules.RunOverStock, "Bars P1-01 lap each other ");

            // The two P1-01 bars lap each other first; only the last lap joins P1-01 to the run's last bar, P1-02 (#1492).
            Assert.Equal("Bars P1-01 lap each other from 6,500 to 8,000 mm, and bars P1-01 and P1-02 from 13,000 to 14,500 mm.",
                         finding.Title);
            Assert.Equal("The H25 bars run 18,000 mm with 8,000 mm stock bars.", finding.Detail);
        }

        [Fact]
        public void A_run_of_four_stock_bars_lists_the_laps_of_its_first_mark_together()
        {
            // 6,000 mm stock bars: the 18,000 mm run takes three whole P1-01 bars and a 4,500 mm last one.
            Finding finding = Single(Example.Workbook(Example.SettingsWithStock(6000)), PileRules.RunOverStock, "Bars P1-01 lap each other ");

            Assert.Equal("Bars P1-01 lap each other from 4,500 to 6,000 and from 9,000 to 10,500 mm, and bars P1-01 and P1-02"
                         + " from 13,500 to 15,000 mm.", finding.Title);
            Assert.Equal("The H25 bars run 18,000 mm with 6,000 mm stock bars.", finding.Detail);
        }

        [Fact]
        public void A_run_of_two_whole_stock_bars_names_one_mark()
        {
            // 9,750 mm stock bars: the 18,000 mm run takes two whole bars, lapped from 8,250; both share a mark.
            Finding finding = Single(Example.Workbook(Example.SettingsWithStock(9750)), PileRules.RunOverStock, "Bars P1-01 ");

            Assert.Equal("Bars P1-01 lap each other from 8,250 to 9,750 mm.", finding.Title);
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

            // The lap with the H20 raised 500 mm cuts the H25 bars as one stock bar, and the H20 bars, which then run 7,500 mm
            // to the bottom, still take one (#1447 -7965792946; the model's numbers).
            Finding halfLap = Single(workbook, PileRules.LastBarHalfLap);
            Assert.Equal("Bar P1-02 adds only 500 mm: 1,500 of its 2,000 mm is lap.", halfLap.Title);
            Assert.Equal("The H25 bars run 12,500 mm with 12,000 mm stock bars. To cut them as one bar, raise their lap with the"
                         + " H20 bars by 500 mm, so that it runs from 10,500 to 12,000 mm (−129.4 kg a pile)."
                         + " With this change the cages are 12,000 and 7,500 mm long. Enter 500 in Raise lap by, in Longitudinal zones.", halfLap.Detail);
        }

        [Fact]
        public void Two_runs_that_end_in_one_zone_each_keep_their_words()
        {
            // Lower bars run up: of the 20 H20 lines, the 10 that stop run one lap past zone 2 (Bars past zone change, One lap)
            // and the 10 that go on end where the H16 starts. Each run takes two stock bars, so the core gives each its K-06 on
            // zone 2's Length (#1447's change f). A set holds one finding per rule and cells, so the second run's words follow
            // the first's line.
            WorkbookSnapshot workbook = LowerBarsRunUpTo16("One lap");
            List<Issue> runs = PileSchedule.Build(PileInput.Read(workbook).Project).Issues
                                           .Where(i => i.RuleId == PileRules.RunOverStock).ToList();
            var type = Assert.Single(PileSchedule.Build(PileInput.Read(workbook).Project).Types);
            var stock = Assert.Single(type.Bars, b => b.Bar == 20 && b.Length == 12000);
            Assert.Equal(20, stock.PerPile);
            Assert.Equal(2, runs.Count);
            Assert.Equal(runs[0].Cells, runs[1].Cells);

            Finding finding = Single(workbook, PileRules.RunOverStock);
            Assert.Equal("Bars P1-02 and P1-03 lap from 12,300 to 13,500 mm.", finding.Title);
            Assert.Equal("The H20 bars run 15,200 mm with 12,000 mm stock bars."
                         + " Bars P1-02 and P1-04 lap from 12,300 to 13,500 mm. The H20 bars run 14,000 mm with 12,000 mm stock bars.",
                         finding.Detail);
        }

        [Fact]
        public void At_the_zone_end_the_lines_that_stop_and_those_that_go_on_are_one_run()
        {
            // The same pile at zone 2's end, the default since #1500: the 10 H20 lines that stop end there, where the 10 that go
            // on meet the H16 that run up, so the 20 lines run 14,000 mm as one run, with one K-06 (the model's numbers).
            WorkbookSnapshot workbook = LowerBarsRunUpTo16(null);
            Assert.Single(PileSchedule.Build(PileInput.Read(workbook).Project).Issues, i => i.RuleId == PileRules.RunOverStock);

            Finding finding = Single(workbook, PileRules.RunOverStock);
            Assert.Equal("Bars P1-02 and P1-03 lap from 12,300 to 13,500 mm.", finding.Title);
            Assert.Equal("The H20 bars run 14,000 mm with 12,000 mm stock bars.", finding.Detail);
        }

        [Fact]
        public void At_the_zone_end_a_last_bar_mostly_lap_suggests_the_lap_rise_that_cuts_its_run_as_one_bar()
        {
            // #1447's pile: the H25 bars run 1,000 mm above the cut-off and a lap past zone 1's end, 12,500 mm, so their last
            // bar adds 500 mm. Their lap with the H20 raised 500 mm, the zones as typed, cuts them as one stock bar, and the 10
            // H20 lines that stop at zone 2's end then run 12,500 mm (the owner's lap rise, #1447 -7965792946, as a suggestion,
            // -7965930660; question 3, -7958877657). The words are the ones the owner confirmed (-7965998991); the numbers the
            // model's, case lap-rise.
            WorkbookSnapshot workbook = Pile1447(30000, "Larger", Sheet.Row(1, 10000, 20, 25), Sheet.Row(2, 12000, 20, 20),
                                                 Sheet.Row(3, 8000, 10, 18));

            Finding h25 = Single(workbook, PileRules.LastBarHalfLap, "Bar P1-02 ");
            Assert.Equal("Bar P1-02 adds only 500 mm: 1,500 of its 2,000 mm is lap.", h25.Title);
            Assert.Equal("The H25 bars run 12,500 mm with 12,000 mm stock bars. To cut them as one bar, raise their lap with the"
                         + " H20 bars by 500 mm, so that it runs from 9,500 to 11,000 mm (−101.3 kg a pile). Then the H20 bars on the"
                         + " 10 lines that stop at zone 2's end run 12,500 mm, longer than one stock bar."
                         + " With this change the cages are 12,000, 12,000 and 9,700 mm long. Enter 500 in Raise lap by, in Longitudinal zones.", h25.Detail);

            // The H20 bars that go on change size at 22,000 and run down a lap, to 13,200 mm; that lap raised 1,200 mm, all of
            // it, cuts them as one bar, and no run grows past a stock bar.
            Finding h20 = Single(workbook, PileRules.LastBarHalfLap, "Bar P1-04 ");
            Assert.Equal("Bar P1-04 adds only 1,200 mm: 1,200 of its 2,400 mm is lap.", h20.Title);
            Assert.Equal("The H20 bars run 13,200 mm with 12,000 mm stock bars. To cut them as one bar, raise their lap with the"
                         + " H18 bars by 1,200 mm, so that it runs from 20,800 to 22,000 mm (−35.1 kg a pile)."
                         + " With this change the cages are 12,000, 2,000, 12,000 and 9,200 mm long. Enter 1,200 in Raise lap by, in Longitudinal zones.", h20.Detail);
        }

        [Fact]
        public void A_run_the_suggestion_makes_longer_on_one_line_is_one_bar()
        {
            // #1447's pile with 19 H18 lines: one H20 line stops at zone 2's end (the model's numbers).
            Finding finding = Single(Pile1447(30000, "Larger", Sheet.Row(1, 10000, 20, 25), Sheet.Row(2, 12000, 20, 20),
                                              Sheet.Row(3, 8000, 19, 18)),
                                     PileRules.LastBarHalfLap, "Bar P1-02 ");

            Assert.Equal("The H25 bars run 12,500 mm with 12,000 mm stock bars. To cut them as one bar, raise their lap with the"
                         + " H20 bars by 500 mm, so that it runs from 9,500 to 11,000 mm (−127.9 kg a pile). Then the H20 bar on the"
                         + " one line that stops at zone 2's end runs 12,500 mm, longer than one stock bar."
                         + " With this change the cages are 12,000, 12,000 and 9,700 mm long. Enter 500 in Raise lap by, in Longitudinal zones.", finding.Detail);
        }

        [Fact]
        public void A_run_the_suggestion_makes_longer_that_changes_size_says_so()
        {
            // Zone 2 ending at 20,800 and all 20 lines on to the bottom: the H20 bars run from 10,000 to the end of their lap
            // with the H18, 22,000, one stock bar, until the H25 lap rises 500 mm (the model's case lap-rise-size).
            Finding finding = Single(Pile1447(30000, "Larger", Sheet.Row(1, 10000, 20, 25), Sheet.Row(2, 10800, 20, 20),
                                              Sheet.Row(3, 9200, 20, 18)),
                                     PileRules.LastBarHalfLap, "Bar P1-02 ");

            Assert.Equal("The H25 bars run 12,500 mm with 12,000 mm stock bars. To cut them as one bar, raise their lap with the"
                         + " H20 bars by 500 mm, so that it runs from 9,500 to 11,000 mm (−71.7 kg a pile). Then the H20 bars on the"
                         + " 20 lines that change size at zone 2's end run 12,500 mm, longer than one stock bar."
                         + " With this change the cages are 12,000, 12,000 and 9,700 mm long. Enter 500 in Raise lap by, in Longitudinal zones.", finding.Detail);
        }

        [Fact]
        public void A_run_the_suggestion_makes_longer_that_reaches_the_bottom_says_so()
        {
            // #1447's pile cut at 22,000: the H20 bars reach the cage's bottom (the model's case lap-rise-bottom).
            Finding finding = Single(Pile1447(22000, "Larger", Sheet.Row(1, 10000, 20, 25), Sheet.Row(2, 12000, 20, 20)),
                                     PileRules.LastBarHalfLap, "Bar P1-02 ");

            Assert.Equal("The H25 bars run 12,500 mm with 12,000 mm stock bars. To cut them as one bar, raise their lap with the"
                         + " H20 bars by 500 mm, so that it runs from 9,500 to 11,000 mm (−71.7 kg a pile). Then the H20 bars on the"
                         + " 20 lines that reach the bottom of the cage run 12,500 mm, longer than one stock bar."
                         + " With this change the cages are 12,000, 12,000 and 1,700 mm long. Enter 500 in Raise lap by, in Longitudinal zones.", finding.Detail);
        }

        [Fact]
        public void A_suggestion_that_adds_steel_shows_its_kg_with_a_plus()
        {
            // H16 to 10,000 over H32: the H16 run down an H32 lap, 1,920, to 12,560 mm. Raising it 575 mm saves their 1,525 mm
            // last bars but starts the H32 bars 575 mm higher, which weighs more (the model's case lap-rise-adds-steel).
            Finding finding = Single(Pile1447(30000, "Smaller", Sheet.Row(1, 10000, 20, 16), Sheet.Row(2, 20000, 20, 32)),
                                     PileRules.LastBarHalfLap, "Bar P1-02 ");

            Assert.Equal("The H16 bars run 12,560 mm with 12,000 mm stock bars. To cut them as one bar, raise their lap with the"
                         + " H32 bars by 575 mm, so that it runs from 9,425 to 11,345 mm (+21.1 kg a pile)."
                         + " With this change the cages are 11,985, 12,000 and 10,495 mm long. Enter 575 in Raise lap by, in Longitudinal zones.", finding.Detail);
        }

        [Fact]
        public void Smaller_bars_that_run_up_leave_K04_without_a_suggestion()
        {
            // The H20 bars run their lap up into zone 1, all of it, so none is left to raise: K-04 keeps its own line (the
            // model's case lap-rise-lower-bars-run-up).
            Finding finding = Single(Pile1447(30000, "Smaller", Sheet.Row(1, 11500, 20, 25), Sheet.Row(2, 10500, 20, 20),
                                              Sheet.Row(3, 8000, 20, 18)),
                                     PileRules.LastBarHalfLap, "Bar P1-02 ");

            Assert.Equal("The H25 bars run 12,500 mm with 12,000 mm stock bars.", finding.Detail);
        }

        // Where to type the number (#1628).
        private const string Enter500 = " Enter 500 in Raise lap by, in Longitudinal zones.";

        [Fact]
        public void A_suggestion_over_a_raise_already_typed_names_both()
            => Assert.Contains(" bars by 500 mm instead of 200.04 mm, so that it runs from 9,500 to 11,000 mm (", Detail(HalfLap(CuttingKeys.Raised, "200.04")));

        [Theory]
        [InlineData("-99.78275044577413", "−99.8")]
        [InlineData("24.078874338117203", "+24.1")]
        [InlineData("-1234.56", "−1,234.6")]
        [InlineData("-0.04", "0.0")]
        [InlineData("0.04", "0.0")]
        public void A_suggestions_kg_reads_to_a_tenth_with_its_sign(string kg, string words)
        {
            Assert.EndsWith(" (" + words + " kg a pile)." + Enter500, Detail(HalfLap(CuttingKeys.Kg, kg)));
        }

        [Theory]
        [InlineData("stop", "10", "Then the H20 bars on the 10 lines that stop at zone 2's end run 12,500 mm, longer than one stock bar.")]
        [InlineData("stop", "1", "Then the H20 bar on the one line that stops at zone 2's end runs 12,500 mm, longer than one stock bar.")]
        [InlineData("size", "10", "Then the H20 bars on the 10 lines that change size at zone 2's end run 12,500 mm, longer than one stock bar.")]
        [InlineData("size", "1", "Then the H20 bar on the one line that changes size at zone 2's end runs 12,500 mm, longer than one stock bar.")]
        [InlineData("bottom", "10", "Then the H20 bars on the 10 lines that reach the bottom of the cage run 12,500 mm, longer than one stock bar.")]
        [InlineData("bottom", "1", "Then the H20 bar on the one line that reaches the bottom of the cage runs 12,500 mm, longer than one stock bar.")]
        public void Each_run_the_suggestion_makes_longer_says_how_its_lines_end(string end, string lines, string words)
        {
            Assert.EndsWith("(−99.8 kg a pile). " + words + Enter500,
                            Detail(HalfLap(CuttingKeys.Longer, "1", CuttingKeys.LongerBar(1), "20", CuttingKeys.LongerLines(1), lines,
                                           CuttingKeys.LongerRun(1), "12500", CuttingKeys.LongerZone(1), "2", CuttingKeys.LongerEnd(1), end,
                                           CuttingKeys.LongerHeld(1), "1", CuttingKeys.LongerBars(1), "2")));
        }

        [Fact]
        public void Two_runs_the_suggestion_makes_longer_follow_each_other()
        {
            string detail = Detail(HalfLap(CuttingKeys.Longer, "2",
                                           CuttingKeys.LongerBar(1), "20", CuttingKeys.LongerLines(1), "10", CuttingKeys.LongerRun(1), "12500",
                                           CuttingKeys.LongerZone(1), "2", CuttingKeys.LongerEnd(1), "stop", CuttingKeys.LongerHeld(1), "1",
                                           CuttingKeys.LongerBars(1), "2",
                                           CuttingKeys.LongerBar(2), "18", CuttingKeys.LongerLines(2), "1", CuttingKeys.LongerRun(2), "12600",
                                           CuttingKeys.LongerZone(2), "3", CuttingKeys.LongerEnd(2), "size", CuttingKeys.LongerHeld(2), "1",
                                           CuttingKeys.LongerBars(2), "2"));

            Assert.Equal("The H25 bars run 12,500 mm with 12,000 mm stock bars. To cut them as one bar, raise their lap with the"
                         + " H20 bars by 500 mm, so that it runs from 9,500 to 11,000 mm (−99.8 kg a pile). Then the H20 bars on the"
                         + " 10 lines that stop at zone 2's end run 12,500 mm, longer than one stock bar. Then the H18 bar on the one"
                         + " line that changes size at zone 3's end runs 12,600 mm, longer than one stock bar." + Enter500, detail);
        }

        [Theory]
        [InlineData("1", "one bar")]
        [InlineData("2", "two bars")]
        [InlineData("9", "nine bars")]
        [InlineData("10", "10 bars")]
        public void A_suggestion_says_how_many_bars_the_raised_run_is_cut_from(string bars, string words)
        {
            // #1595's review: a run of three stock bars or more rises to one bar fewer. The owner confirmed the words for one
            // bar (#1447 -7965998991), then those for two, "To cut them as two bars" (-7979059092).
            Assert.StartsWith("The H25 bars run 12,500 mm with 12,000 mm stock bars. To cut them as " + words + ", raise their lap",
                              Detail(HalfLap(CuttingKeys.RaisedBars, bars)));
        }

        [Theory]
        [InlineData("1", "2", "12500", "12,500 mm, longer than one stock bar")]
        [InlineData("1", "3", "12500", "12,500 mm, longer than one stock bar")]
        [InlineData("2", "3", "23100", "23,100 mm, cut from three stock bars instead of two")]
        [InlineData("3", "4", "34000", "34,000 mm, cut from four stock bars instead of three")]
        [InlineData("9", "10", "99000", "99,000 mm, cut from 10 stock bars instead of nine")]
        public void Each_run_the_suggestion_names_says_how_many_stock_bars_held_it_and_then_do(string held, string bars, string run,
                                                                                              string words)
        {
            // A run one stock bar held is longer than one now. One that more held is told by the stock bars it takes, H20 cut
            // from 12,000 mm bars lapped 1,200: a bundle's staggered bar can take one more and be no longer (#1595's review;
            // the owner's words, #1447 -7979059092).
            Assert.EndsWith(" on the 10 lines that change size at zone 2's end run " + words + "." + Enter500,
                            Detail(HalfLap(CuttingKeys.Longer, "1", CuttingKeys.LongerBar(1), "20", CuttingKeys.LongerLines(1), "10",
                                           CuttingKeys.LongerRun(1), run, CuttingKeys.LongerZone(1), "2", CuttingKeys.LongerEnd(1), "size",
                                           CuttingKeys.LongerHeld(1), held, CuttingKeys.LongerBars(1), bars)));
        }

        [Fact]
        public void A_run_two_stock_bars_held_that_the_suggestion_cuts_from_three_says_so()
        {
            // #1447's pile with zone 2 to 31,400 in a 36,000 cage: the H20 lines that change size there run 22,600 mm, two
            // stock bars, and 23,100, three, once the H25 lap rises 500 mm (the model's case lap-rise-two-to-three; the
            // owner's words, #1447 -7979059092).
            Finding finding = Single(Pile1447(36000, "Larger", Sheet.Row(1, 10000, 20, 25), Sheet.Row(2, 21400, 20, 20),
                                              Sheet.Row(3, 4600, 10, 18)),
                                     PileRules.LastBarHalfLap, "Bar P1-02 ");

            Assert.Equal("The H25 bars run 12,500 mm with 12,000 mm stock bars. To cut them as one bar, raise their lap with the"
                         + " H20 bars by 500 mm, so that it runs from 9,500 to 11,000 mm (−99.8 kg a pile). Then the H20 bars on the"
                         + " 10 lines that change size at zone 2's end run 23,100 mm, cut from three stock bars instead of two."
                         + " With this change the cages are 12,000, 12,000, 12,000 and 4,900 mm long. Enter 500 in Raise lap by, in Longitudinal zones.",
                         finding.Detail);
        }

        [Fact]
        public void A_bundles_second_bars_cut_from_a_stock_bar_more_are_not_said_to_be_longer_than_two_stock_bars()
        {
            // #1595's code-quality review: lap-rise-bundle-stagger's K-04 (vectors/pile_schedule.json), one run named, the
            // bundles' second H20 bars, 20,200 mm before the rise and after it. Their staggered first bar goes from 9,625 to
            // 9,125 mm, so they take three stock bars where two held them, though two lapped 12,000 mm H20 bars hold 22,800 mm.
            string detail = Detail(HalfLap(CuttingKeys.Kg, "-35.0463068277395", CuttingKeys.Longer, "1",
                                           CuttingKeys.LongerBar(1), "20", CuttingKeys.LongerLines(1), "10",
                                           CuttingKeys.LongerRun(1), "20200", CuttingKeys.LongerZone(1), "3",
                                           CuttingKeys.LongerEnd(1), "bottom", CuttingKeys.LongerHeld(1), "2",
                                           CuttingKeys.LongerBars(1), "3"));
            Assert.DoesNotContain("longer than two lapped stock bars", detail);
            Assert.EndsWith("(−35.0 kg a pile). Then the H20 bars on the 10 lines that reach the bottom of the cage run 20,200 mm,"
                            + " cut from three stock bars instead of two." + Enter500, detail);
        }

        [Theory]
        [InlineData(CuttingKeys.Longer, "1")]          // the run made longer, with none of its values
        [InlineData(CuttingKeys.Kg, "about 100")]
        [InlineData(CuttingKeys.Rise, "half a metre")]
        [InlineData(CuttingKeys.RaisedFrom, "")]
        [InlineData(CuttingKeys.NextBar, "H20")]       // a bar is its size, the words add the letter
        [InlineData(CuttingKeys.RaisedBars, "0")]      // the raised run is cut from one bar or more
        [InlineData(CuttingKeys.RaisedBars, "")]
        public void A_suggestion_whose_data_do_not_read_leaves_K04_its_rule_id_and_data(string key, string value)
        {
            Assert.False(IssueWords.TryWord(HalfLap(key, value), BarShapeReference.Bs8666Of2005, out string title, out string detail));
            Assert.Null(title);
            Assert.Null(detail);
        }

        [Theory]
        [InlineData(null)]          // no longerHeld1
        [InlineData("0")]
        [InlineData("1.5")]
        public void A_run_made_longer_without_the_stock_bars_that_held_it_leaves_K04_its_rule_id_and_data(string held)
        {
            var pairs = new List<string> { CuttingKeys.Longer, "1", CuttingKeys.LongerBar(1), "20", CuttingKeys.LongerLines(1), "10",
                                           CuttingKeys.LongerRun(1), "12500", CuttingKeys.LongerZone(1), "2", CuttingKeys.LongerEnd(1), "stop",
                                           CuttingKeys.LongerBars(1), "2" };
            if (held != null) pairs.AddRange(new[] { CuttingKeys.LongerHeld(1), held });
            Assert.False(IssueWords.TryWord(HalfLap(pairs.ToArray()), BarShapeReference.Bs8666Of2005, out string title, out string detail));
            Assert.Null(title);
            Assert.Null(detail);
        }

        [Theory]
        [InlineData("2", null)]         // no longerBars1
        [InlineData("2", "2")]          // the core names a run only where it takes more than held it
        [InlineData("2", "1")]
        [InlineData("1", "1")]
        [InlineData("2", "2.5")]
        public void A_run_made_longer_without_more_stock_bars_than_held_it_leaves_K04_its_rule_id_and_data(string held, string bars)
        {
            var pairs = new List<string> { CuttingKeys.Longer, "1", CuttingKeys.LongerBar(1), "20", CuttingKeys.LongerLines(1), "10",
                                           CuttingKeys.LongerRun(1), "23100", CuttingKeys.LongerZone(1), "2", CuttingKeys.LongerEnd(1), "size",
                                           CuttingKeys.LongerHeld(1), held };
            if (bars != null) pairs.AddRange(new[] { CuttingKeys.LongerBars(1), bars });
            Assert.False(IssueWords.TryWord(HalfLap(pairs.ToArray()), BarShapeReference.Bs8666Of2005, out string title, out string detail));
            Assert.Null(title);
            Assert.Null(detail);
        }

        [Fact]
        public void A_run_made_longer_that_ends_in_a_way_the_words_do_not_know_leaves_K04_its_rule_id_and_data()
        {
            Assert.False(IssueWords.TryWord(HalfLap(CuttingKeys.Longer, "1", CuttingKeys.LongerBar(1), "20", CuttingKeys.LongerLines(1), "10",
                                                    CuttingKeys.LongerRun(1), "12500", CuttingKeys.LongerZone(1), "2",
                                                    CuttingKeys.LongerEnd(1), "sideways", CuttingKeys.LongerHeld(1), "1",
                                                    CuttingKeys.LongerBars(1), "2"),
                                            BarShapeReference.Bs8666Of2005, out string title, out string detail));
            Assert.Null(title);
            Assert.Null(detail);
        }

        private static string Detail(Issue issue)
        {
            Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2005, out _, out string detail));
            return detail;
        }

        /// <summary>
        /// The example with the smaller bars running on, up, H25 to 3,000, 20 H20 lines to 15,500 and 10 H16 on to the bottom, and the
        /// Bars past zone change given; null leaves it blank, the zone end.
        /// </summary>
        private static WorkbookSnapshot LowerBarsRunUpTo16(string barsPastZoneChange)
        {
            object[] settings = SettingsWith(PileTables.BarPastSizeChange, "Smaller",
                                             PileTables.BarsPastZoneChange, barsPastZoneChange);
            return Example.Workbook(Example.Settings(settings),
                                    Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 3000, 20, 25),
                                               Sheet.Row("P1", 2, 12500, 20, 20), Sheet.Row("P1", 3, 2500, 10, 16)));
        }

        /// <summary>
        /// #1447's pile as the model types it (tools/rebarx/pile_model.py, pile_1447): one pile, A1, of a type P1 of Ø1200
        /// with the cage given, the T16 spiral at 125 and T25 rings at 1,600 down all of it, the bars 40 diameters above the
        /// cut-off and embedded 75, under the example's settings with the bar past a size change given. Each zone is its number,
        /// length, count and bar.
        /// </summary>
        private static WorkbookSnapshot Pile1447(double cage, string barPastSizeChange, params object[][] zones)
        {
            object[] settings = SettingsWith(PileTables.BarPastSizeChange, barPastSizeChange, PileTables.Projection, 40,
                                             PileTables.Embedment, 75);
            return Example.Workbook(Example.Settings(settings),
                                    Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, null, cage, null, 75)),
                                    Sheet.Read(RebarXTables.LongitudinalZones, zones.Select(z => new object[] { "P1" }.Concat(z).ToArray()).ToArray()),
                                    Sheet.Read(RebarXTables.SpiralZones, Sheet.Row("P1", 1, cage, 16, 125)),
                                    Sheet.Read(RebarXTables.RingZones, Sheet.Row("P1", 1, cage, 25, 1600)),
                                    Sheet.Read(RebarXTables.Piles, Sheet.Row("A1", "P1")));
        }

        /// <summary>The example's Settings row in full, with the example's bottom cover, and each column given its value.</summary>
        private static object[] SettingsWith(params object[] columnsAndValues)
        {
            List<string> columns = RebarXTables.CoreColumns(PileTables.Settings).ToList();
            var settings = new object[columns.Count];
            Array.Copy(Example.SettingsRow(), settings, Example.SettingsRow().Length);
            settings[columns.IndexOf(PileTables.BottomCover)] = 0;     // the example's, as Example.Settings gives a short row
            for (int i = 0; i < columnsAndValues.Length; i += 2)
                settings[columns.IndexOf((string)columnsAndValues[i])] = columnsAndValues[i + 1];
            return settings;
        }

        /// <summary>
        /// #1447's p-02 K-04 with its suggestion and no run made longer, each key and value given set over it. The core gives
        /// an issue only from a schedule, so a test of data it never gives builds one through its constructor, which is
        /// internal.
        /// </summary>
        private static Issue HalfLap(params string[] keysAndValues)
        {
            var data = new Dictionary<string, string>
            {
                [CuttingKeys.Mark] = "P1-02", [CuttingKeys.Length] = "2000", [CuttingKeys.Lap] = "1500", [CuttingKeys.Excess] = "500",
                [CuttingKeys.Bar] = "25", [CuttingKeys.Run] = "12500", [CuttingKeys.Stock] = "12000", [CuttingKeys.NextBar] = "20",
                [CuttingKeys.Rise] = "500", [CuttingKeys.RaisedFrom] = "9500", [CuttingKeys.RaisedTo] = "11000",
                [CuttingKeys.RaisedBars] = "1", [CuttingKeys.Kg] = "-99.78275044577413", [CuttingKeys.Longer] = "0",
            };
            for (int i = 0; i < keysAndValues.Length; i += 2)
                data[keysAndValues[i]] = keysAndValues[i + 1];
            ConstructorInfo make = typeof(Issue).GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic).Single();
            return (Issue)make.Invoke(new object[] { PileRules.LastBarHalfLap, IssueSeverity.Info, null, null, data });
        }

        /// <summary>K-04 gives the cage lengths after the suggested rise, even if the joint stays in place (#1222).</summary>
        [Fact]
        public void A_raised_lap_gives_the_cages_it_would_make()
        {
            Assert.True(IssueWords.TryWord(HalfLap(CuttingKeys.Cages, "2", CuttingKeys.Cage(1), "12000", CuttingKeys.Cage(2), "8500"),
                                           BarShapeReference.Bs8666Of2005, out _, out string detail));
            Assert.EndsWith("(−99.8 kg a pile). With this change the cages are 12,000 and 8,500 mm long." + Enter500, detail);
        }

        /// <summary>
        /// Z-01 in the owner's words (#1769 -7989192499, concept v26's sentence): what the type's zones of that kind cover, of
        /// its cage, in metres to the millimetre. The first case is the owner's own.
        /// </summary>
        [Theory]
        [InlineData(PileTables.Longitudinal, 32000, 21700, "Longitudinal zones cover 21.7 m of the 32 m cage.")]
        [InlineData(PileTables.Longitudinal, 21705, 21700, "Longitudinal zones cover 21.7 m of the 21.705 m cage.")]
        [InlineData(PileTables.Longitudinal, 18000, 20000, "P1's longitudinal zones add up to 20,000 mm, but its cage is 18,000 mm long.")]
        [InlineData(PileTables.Spiral, 18000, 3000, "Spiral zones cover 3 m of the 18 m cage.")]
        [InlineData(PileTables.Rings, 18000, 17500, "Ring zones cover 17.5 m of the 18 m cage.")]
        public void Zones_that_do_not_cover_the_cage_say_what_they_cover(string table, double cage, double length, string title)
        {
            Finding finding = Single(Covering(cage, table, length), PileRules.ZonesDoNotCover, title.Substring(0, 5));

            Assert.Equal(title, finding.Title);
            string difference = Math.Abs(length - cage).ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);
            Assert.Contains(difference + (length > cage ? " mm past" : " mm short of") + " the cage bottom.", finding.Detail);
            Assert.Contains("Either length could be wrong. Check Cage length in Pile types and Length in ", finding.Detail);
            Assert.Equal(Severity.Warning, finding.Severity);
            // The words do not name the rule, so the Issues list's place line does.
            Assert.Equal("Z-01", RebarXIssues.RuleShown(finding));
        }

        [Fact]
        public void ZoneWarning_keeps_different_toe_overruns_separate_for_equal_zone_lengths()
        {
            var book = Example.Workbook(Example.Settings(SettingsWith(PileTables.RingDistribution, "From top")),
                Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 19000, 12, 25)),
                Sheet.Read(RebarXTables.RingZones, Sheet.Row("P1", 1, 19000, 20, 2000)),
                Sheet.Read(RebarXTables.Piles, Sheet.Row("P-01", "P1", 1000, 2000, -2.5, -20.5)));     // the cage on its toe
            var warnings = RebarXFindings.Of(book, CancellationToken.None).Findings.Where(f => f.RuleId == PileRules.ZonesDoNotCover).ToList();
            Assert.Equal(2, warnings.Count);
            Assert.Contains(warnings, f => f.Title.Contains("longitudinal") && f.Detail.Contains("extend 1,000 mm past the toe"));
            Assert.Contains(warnings, f => f.Title.Contains("ring zones") && f.Detail.Contains("extend 75 mm past the toe"));
        }

        [Fact]
        public void ZoneWarning_submillimetre_shortfall_keeps_the_correction()
        {
            var finding = Single(Covering(9000, PileTables.Longitudinal, 8999.75), PileRules.ZonesDoNotCover, "P1's longitudinal");
            Assert.Contains("8,999.75 mm", finding.Title);
            Assert.Contains("0.25 mm short", finding.Detail);
            Assert.Contains("Length in Longitudinal zones", finding.Detail);
        }

        [Fact]
        public void The_zones_past_the_cage_are_one_finding_on_each_of_their_cells()
        {
            TableSnapshot zones = Sheet.Read(RebarXTables.LongitudinalZones,
                Sheet.Row("P1", 1, 10000, 20, 25), Sheet.Row("P1", 2, 9000, 20, 25), Sheet.Row("P1", 3, 1000, 20, 25));

            Finding finding = Single(Example.Workbook(zones), PileRules.ZonesDoNotCover);
            Assert.Equal("P1's longitudinal zones add up to 20,000 mm, but its cage is 18,000 mm long.", finding.Title);
            Assert.Equal(3, finding.Subjects.Count);   // the Lengths of zones 2 and 3, and the cage's
        }

        [Fact]
        public void Zone_kinds_past_the_cage_by_one_total_are_one_finding_and_another_total_its_own()
        {
            // A cage typed 9 for 9,000 (case 13), then with rings to 8,000 alone.
            TableSnapshot[] Of(double rings) => new[]
            {
                Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 9, null)),
                Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 9000, 12, 25)),
                Sheet.Read(RebarXTables.SpiralZones, Sheet.Row("P1", 1, 9000, 12, 150)),
                Sheet.Read(RebarXTables.RingZones, Sheet.Row("P1", 1, rings, 20, 2000)),
            };
            Finding all = Single(Example.Workbook(Of(9000)), PileRules.ZonesDoNotCover);
            Assert.Equal("P1's longitudinal, spiral and ring zones add up to 9,000 mm, but its cage is 9 mm long.", all.Title);
            Assert.Equal("RebarX kept the zone lengths as entered, ending 8,991 mm past the cage bottom. Either length could be wrong. Check Cage length in Pile types and Length in Longitudinal zones, Spiral zones and Ring zones.", all.Detail);
            Assert.Equal(4, all.Subjects.Count);

            Assert.Equal(new[]
            {
                "P1's longitudinal and spiral zones add up to 9,000 mm, but its cage is 9 mm long.",
                "P1's ring zones add up to 8,000 mm, but its cage is 9 mm long.",
            }, RebarXFindings.Of(Example.Workbook(Of(8000)), CancellationToken.None).Findings
                             .Where(f => f.RuleId == PileRules.ZonesDoNotCover).Select(f => f.Title));
        }

        [Fact]
        public void Each_types_zones_are_counted_alone()
        {
            var sheet = Example.Workbook(
                Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 32000, null), Sheet.Row("P2", 1200, 75, 40000, null)),
                Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 21700, 20, 25), Sheet.Row("P2", 1, 30000, 20, 25)));

            Assert.Equal(new[] { "Longitudinal zones cover 21.7 m of the 32 m cage.", "Longitudinal zones cover 30 m of the 40 m cage." },
                         RebarXFindings.Of(sheet, CancellationToken.None).Findings
                                       .Where(f => f.RuleId == PileRules.ZonesDoNotCover && f.Title.StartsWith("Long")).Select(f => f.Title));
        }

        [Fact]
        public void Two_zones_of_one_number_past_the_cage_say_the_sentence_once()
        {
            TableSnapshot zones = Sheet.Read(RebarXTables.LongitudinalZones,
                Sheet.Row("P1", 1, 17500, 20, 25), Sheet.Row("P1", 2, 2000, 20, 25), Sheet.Row("P1", 2, 1000, 20, 25));

            Finding finding = Single(Example.Workbook(zones), PileRules.ZonesDoNotCover);

            Assert.Equal("P1's longitudinal zones add up to 20,500 mm, but its cage is 18,000 mm long.", finding.Title);
            Assert.StartsWith("RebarX kept the zone lengths as entered, ending 2,500 mm past the cage bottom.", finding.Detail);
            Assert.Equal(finding.Detail.IndexOf("RebarX kept", StringComparison.Ordinal), finding.Detail.LastIndexOf("RebarX kept", StringComparison.Ordinal));
        }

        [Fact]
        public void Zones_the_words_cannot_tell_keep_the_rule_id_and_data()
        {
            PileProject project = PileInput.Read(Covering(18000, PileTables.Longitudinal, 17000)).Project;
            Issue issue = PileSchedule.Build(project).Issues.Single(i => i.RuleId == PileRules.ZonesDoNotCover);
            Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2005, out _, out _, project));

            // No project to read the cage from, and one that does not hold the type.
            Assert.False(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2005, out string title, out _));
            Assert.Null(title);
            PileProject other = PileInput.Read(Example.Workbook(Sheet.Read(RebarXTables.PileTypes))).Project;
            Assert.False(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2005, out title, out _, other));
            Assert.Null(title);
            // A gap or an overlap between two zones, which the window's Lengths cannot type: the sentence would say the whole
            // cage is covered.
            foreach (string[] wrong in new[] { new[] { "problem", "overlap" }, new[] { "to", "9000" }, new[] { "role", "other" } })
            {
                Assert.False(IssueWords.TryWord(With(issue, wrong[0], wrong[1]), BarShapeReference.Bs8666Of2005, out title, out _, project), wrong[0]);
                Assert.Null(title);
            }
        }

        // The example with P1's cage and one zone of the table in place of its own.
        private static WorkbookSnapshot Covering(double cage, string table, double length)
        {
            object[] zone = table == PileTables.Longitudinal ? Sheet.Row("P1", 1, length, 20, 25)
                          : table == PileTables.Spiral ? Sheet.Row("P1", 1, length, 12, 100)
                          : Sheet.Row("P1", 1, length, 20, 2000);
            return Example.Workbook(Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, cage, null)), Sheet.Read(RebarXTables.All.Single(t => t.TableId == table), zone));
        }

        // The issue with one value of its data in place of its own.
        private static Issue With(Issue issue, string key, string value)
        {
            var data = issue.Data.ToDictionary(d => d.Key, d => d.Value);
            data[key] = value;
            ConstructorInfo make = typeof(Issue).GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic).Single();
            return (Issue)make.Invoke(new object[] { issue.RuleId, issue.Severity, null, null, data });
        }

        [Fact]
        public void An_issue_without_the_data_its_words_need_has_none()
        {
            // K-04 with a length that is no number: the summary then writes its rule id and data (BbsSummaryTests).
            Issue issue = HalfLap(CuttingKeys.Length, "long");

            Assert.False(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2005, out string title, out string detail));
            Assert.Null(title);
            Assert.Null(detail);
            Assert.False(IssueWords.TryWord(null, BarShapeReference.Bs8666Of2005, out title, out detail));
        }

        // The window reads neither grade until #1132, so the findings are taken from the core and worded here (#1527, #1800).
        [Theory]
        [InlineData("S400", null, "RebarX has no laps for steel grade S400.",
                    "The blank laps are those of fy 420. Type the laps, or a grade such as B500B.")]
        [InlineData(null, "C250", "RebarX cannot read concrete grade C250.",
                    "The blank laps are those of f'c 30 MPa. Type the laps, or a grade such as C30/37.")]
        [InlineData(null, "C20", "Concrete grade C20 is f'c 16 MPa, under ACI 318-25's least, 17.",
                    "The blank laps are worked out for it. One number is read as a cube's strength; type a pair, such as C20/25, to give the cylinder's.")]
        [InlineData(null, "C21.2", "Concrete grade C21.2 is f'c 16.96 MPa, under ACI 318-25's least, 17.",
                    "The blank laps are worked out for it. One number is read as a cube's strength; type a pair, such as C20/25, to give the cylinder's.")]
        [InlineData(null, "C16/20", "Concrete grade C16/20 is f'c 16 MPa, under ACI 318-25's least, 17.",
                    "The blank laps are worked out for it.")]
        [InlineData(null, "C40", "Concrete grade C40 is read as a cube's strength.",
                    "The blank laps are those of f'c 32 MPa. Type a pair, such as C30/37, to give the cylinder's.")]
        public void A_grade_the_blank_laps_could_not_take_as_typed_has_words(string steel, string concrete, string title, string detail)
        {
            var project = new PileProject(new PilePreferences(12000, double.NaN, double.NaN, double.NaN, 100, steelGrade: steel, concreteGrade: concrete, maxLiftedCageLength: Example.AnyCage),
                                          new PileTypeRow[0], new LongitudinalZoneRow[0], new SpiralZoneRow[0], new RingZoneRow[0], new PileRow[0]);
            Issue issue = Assert.Single(PileSchedule.Build(project).Issues);

            Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2020, out string said, out string under));
            Assert.Equal(title, said);
            Assert.Equal(detail, under);
        }

        [Theory]
        [InlineData(null, "H32 laps 1,280 mm; ACI asks for 2,304 mm. Type 72 bar diameters as the Longitudinal lap, or leave it blank.")]
        [InlineData("B500B", "H32 laps 1,280 mm; ACI asks for 3,110.4 mm, too long to stagger in 12,000 mm stock bars. "
                             + "Use longer stock, smaller bars or pairs.")]
        public void A_bundle_of_three_s_short_lap_has_words_with_what_to_do(string steel, string expected)
        {
            var project = new PileProject(new PilePreferences(12000, 40, 60, 40, 100, bundleLapStagger: BundleLapStagger.OneLap, steelGrade: steel, maxLiftedCageLength: Example.AnyCage),
                                          new[] { new PileTypeRow(0, "P1", 1200, null, 20000, 1) },
                                          new[] { new LongitudinalZoneRow(0, "P1", 0, 20000, 24, 32, 3) },
                                          new[] { new SpiralZoneRow(0, "P1", 0, 20000, 12, 150) }, new RingZoneRow[0], new PileRow[0]);
            Issue issue = Assert.Single(PileSchedule.Build(project).Issues, i => i.RuleId == PileRules.BundleLapShort);

            Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2020, out string said, out string under));
            Assert.Equal("The lap in P1's bundles of three is shorter than ACI 318-25 asks.", said);
            Assert.Equal(expected, under);
        }

        [Theory]
        [InlineData(BarRole.Longitudinal, "ACI 318-25 §25.4.2.3, §25.5.2.1 Class B (f'c 25, fy 500): blank = 72d to 19 mm, 88d from 20 mm")]
        [InlineData(BarRole.Spiral, "ACI 318-25 §13.4.4.1.1(e) Class B, min. 48d §25.7.3.6 (f'c 25, fy 500): blank = 72d to 19 mm, 88d from 20 mm")]
        [InlineData(BarRole.Ring, "Not from the code: blank = 72d, as a spiral under 20 mm; a welded ring takes its weld")]
        public void A_lap_s_Source_says_the_blank_of_the_project_s_own_grades(BarRole role, string source)
        {
            // One number where both sizes take it.
            Assert.EndsWith("(f'c 60, fy 420): blank = 48d", RebarXSettings.LapSource(BarRole.Spiral, new LapGrades("420", "C60/75")));
            Assert.Equal(source, RebarXSettings.LapSource(role, new LapGrades("B500B", "C25/30")));
        }

        private static Finding Single(WorkbookSnapshot workbook, string rule, string titleStart = "")
        {
            return Assert.Single(RebarXFindings.Of(workbook, CancellationToken.None).Findings,
                                 f => f.RuleId == rule && f.Title.StartsWith(titleStart, StringComparison.Ordinal));
        }
    }
}
