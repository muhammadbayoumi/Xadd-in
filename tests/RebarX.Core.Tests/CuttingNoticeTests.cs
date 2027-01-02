using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.rebarx.core;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// K-04, K-05 and K-06, the cutting notices of #1447: the owner's «Build as proposed (Rec.)» on its proposal (#1447
    /// issuecomment-7950120655). The example is the owner's pile of 2026-12-22 as #1447's page gives it, its inputs alone:
    /// sizes, lengths and counts. Each change is the page's: a and c move a zone end, b and d the stock length, e both zone
    /// ends, and f has the smaller bars run on, up (its "Lower bars run up", before #1558). The proposal's table of what each change gives is what these tests hold the core to.
    /// </summary>
    public class CuttingNoticeTests
    {
        private const string HalfLap = PileRules.LastBarHalfLap;
        private const string OnLap = PileRules.LapOnLap;
        private const string OverStock = PileRules.RunOverStock;

        // The owner's longitudinal zones: from, to, count, bar.
        private static readonly double[] Owners = { 0, 10000, 20, 25, 10000, 22000, 20, 20, 22000, 30000, 10, 18 };

        private static PileSchedule Example(double stock = 12000, double[] zones = null, double cage = 30000,
                                            BarPastSizeChange pastSize = BarPastSizeChange.Larger,
                                            double lap = double.NaN, double projection = 40,
                                            bool roundAsCode = true,
                                            BarsPastZoneChange past = BarsPastZoneChange.OneLap, double pastLength = double.NaN,
                                            double diameter = 1200,
                                            double[] rings = null, double lifted = Input.AnyCage)
        {
            zones = zones ?? Owners;
            rings = rings ?? new[] { 0, cage, 25, 1600 };       // from, to, bar, spacing
            // Blank laps take ACI 318-19's 60 diameters (#1368); the bars project 40 diameters into the cap. The bars that stop
            // run one lap past their zone, the rule the proposal's table was drawn under (#1447 -7950120655, before #1500's
            // zone end, the default since): its table is what these tests hold the core to. The zone end's tests say so.
            var preferences = new PilePreferences(stock, lap, double.NaN, double.NaN, 100, pastSize,
                                                  AddedBarsStart.OneLapAbove, LapClearSpacing.PairAsOneBar,
                                                  RingDistribution.FromTopWithBottomRing, SpiralEndTurns.OneAndAHalf,
                                                  roundAsCode, BarShapeReference.Bs8666Of2005, KeyPlanPiles.Type,
                                                  cover: 75, projection: projection, embedment: 75,
                                                  barsPastZoneChange: past, barsPastZoneChangeLength: pastLength,
                                                  maxLiftedCageLength: lifted, bottomCover: 75);
            var longitudinal = new List<LongitudinalZoneRow>();
            for (int i = 0; i < zones.Length / 4; i++)
                longitudinal.Add(new LongitudinalZoneRow(i, "p", zones[4 * i], zones[4 * i + 1], zones[4 * i + 2], zones[4 * i + 3]));
            var ringZones = new List<RingZoneRow>();
            for (int i = 0; i < rings.Length / 4; i++)
                ringZones.Add(new RingZoneRow(i, "p", rings[4 * i], rings[4 * i + 1], rings[4 * i + 2], rings[4 * i + 3]));
            PileSchedule schedule = PileSchedule.Build(new PileProject(preferences,
                new List<PileTypeRow> { new PileTypeRow(0, "p", diameter, null, cage, null) }, longitudinal,
                new List<SpiralZoneRow> { new SpiralZoneRow(0, "p", 0, cage, 16, 125) }, ringZones,
                new List<PileRow> { new PileRow(0, "A1", "p", null, null, null, null) }, new List<PileCapRow>()));
            Expect.Consistent(schedule);
            return schedule;
        }

        private static List<Issue> Notices(PileSchedule schedule, string rule)
        {
            return schedule.Issues.Where(i => i.RuleId == rule).ToList();
        }

        /// <summary>An Info that blocks nothing and points at the zone's To, the window's Length, and at the stock length.</summary>
        private static void IsNotice(Issue issue, int zone)
        {
            Assert.Equal(IssueSeverity.Info, issue.Severity);
            Assert.Empty(issue.Blocks);
            Assert.Equal(2, issue.Cells.Count);
            Expect.Cell(issue.Cells[0], PileTables.Longitudinal, zone, PileTables.To);
            Expect.Cell(issue.Cells[1], PileTables.Settings, 0, PileTables.StockLength);
        }

        /// <summary>The issue's data is exactly these pairs, in this order.</summary>
        private static void Has(Issue issue, params string[] pairs)
        {
            var expected = new List<string>();
            for (int i = 0; i < pairs.Length; i += 2)
                expected.Add(pairs[i] + "=" + pairs[i + 1]);
            Assert.Equal(expected, issue.Data.Select(d => d.Key + "=" + d.Value));
        }

        /// <summary>K-04's own eight pairs, exactly these, in this order, before any suggestion.</summary>
        private static void Starts(Issue issue, params string[] pairs)
        {
            var expected = new List<string>();
            for (int i = 0; i < pairs.Length; i += 2)
                expected.Add(pairs[i] + "=" + pairs[i + 1]);
            Assert.Equal(expected, issue.Data.Take(8).Select(d => d.Key + "=" + d.Value));
        }

        /// <summary>
        /// K-04's suggestion, after its eight pairs: the bar below the size change, how far the lap with it rises, where the
        /// lap then runs and the stock bars the run is then cut from, the kg a pile within the tenth the words give, then each
        /// run it cuts from more stock bars, as seven values: its bar, its lines, its run, its zone, how its lines end, the
        /// stock bars that held them and those that then do.
        /// </summary>
        private static void Suggests(Issue issue, int nextBar, int rise, int from, int to, int bars, double kg,
                                     params string[] longer)
        {
            Assert.Equal(0, longer.Length % 7);
            List<KeyValuePair<string, string>> data = issue.Data.ToList();
            Assert.Equal(new[] { "nextBar=" + nextBar, "rise=" + rise, "raisedFrom=" + from, "raisedTo=" + to, "raisedBars=" + bars },
                         data.Skip(8).Take(5).Select(d => d.Key + "=" + d.Value));
            Assert.Equal(CuttingKeys.Kg, data[13].Key);
            Assert.InRange(double.Parse(data[13].Value, CultureInfo.InvariantCulture), kg - 0.05, kg + 0.05);
            var expected = new List<string> { "longer=" + longer.Length / 7 };
            string[] keys = { "longerBar", "longerLines", "longerRun", "longerZone", "longerEnd", "longerHeld", "longerBars" };
            for (int i = 0; i < longer.Length; i++)
                expected.Add(keys[i % 7] + (i / 7 + 1) + "=" + longer[i]);
            Assert.Equal(expected, data.Skip(14).Select(d => d.Key + "=" + d.Value));
        }

        [Fact]
        public void The_example_has_K04_on_both_runs_and_K05_on_p02()
        {
            PileSchedule schedule = Example();

            List<Issue> half = Notices(schedule, HalfLap);
            Assert.True(half.Count == 2, Expect.Describe(schedule));
            IsNotice(half[0], 0);
            Starts(half[0], "type", "p", "mark", "p-02", "length", "2000", "lap", "1500", "excess", "500", "bar", "25",
                   "run", "12500", "stock", "12000");
            // The T25 lap with the T20 rises 500 mm. One lap past zone 2, the 10 T20 lines that stop already run 13,200: no
            // run gets longer (the model's numbers).
            Suggests(half[0], 20, 500, 9500, 11000, 1, -129.4);
            IsNotice(half[1], 1);
            // The 10 T20 lines that stop run one lap past zone 2's end, as far as the lap of the 10 that change size there,
            // and share their run: no lap ends the lines that stop, so no rise cuts the run as one bar.
            Has(half[1], "type", "p", "mark", "p-04", "length", "2400", "lap", "1200", "excess", "1200", "bar", "20",
                "run", "13200", "stock", "12000");
            Issue onLap = Expect.Single(schedule, OnLap);
            IsNotice(onLap, 0);
            Has(onLap, "type", "p", "mark", "p-02", "lapped", "p-01", "beside", "p-03", "from", "10000", "to", "11000");
            Expect.Only(schedule, HalfLap, OnLap, PileRules.ClearSpacing, PileRules.BarsOutsideZone);
        }

        [Fact]
        public void Under_the_zone_end_K04_suggests_the_lap_rise_that_cuts_each_run_as_one_bar()
        {
            // The owner's lap rise (#1447 -7965792946), as a suggestion (-7965930660), with question 3's line (-7958877657),
            // on the owner's pile under the zone end, #1500's default: the words the owner confirmed (-7965998991), the
            // numbers the model's, its case lap-rise. The zones stay as typed. Raising the T25 lap 500 mm, to 9,500 to 11,000,
            // makes the T20 bars of the 10 lines that stop at zone 2's end run 12,500 mm: two stock bars where one held them.
            PileSchedule schedule = Example(past: BarsPastZoneChange.None);

            List<Issue> half = Notices(schedule, HalfLap);
            Assert.True(half.Count == 2, Expect.Describe(schedule));
            IsNotice(half[0], 0);
            Starts(half[0], "type", "p", "mark", "p-02", "length", "2000", "lap", "1500", "excess", "500", "bar", "25",
                   "run", "12500", "stock", "12000");
            Suggests(half[0], 20, 500, 9500, 11000, 1, -99.8, "20", "10", "12500", "2", CuttingKeys.Stops, "1", "2");
            IsNotice(half[1], 1);
            Starts(half[1], "type", "p", "mark", "p-04", "length", "2400", "lap", "1200", "excess", "1200", "bar", "20",
                   "run", "13200", "stock", "12000");
            Suggests(half[1], 18, 1200, 20800, 22000, 1, -35.1);
            Expect.Single(schedule, OnLap);
            Expect.Only(schedule, HalfLap, OnLap, PileRules.ClearSpacing);
        }

        [Fact]
        public void A_run_whose_lines_stop_gets_no_lap_rise()
        {
            // Zone 1 ending at 9,500 cuts the H25 bars as one stock bar. The 10 lines that go on run 13,700 mm, whose last bar
            // is no longer half lap (K-06); the 10 that stop run 12,500 mm, whose last bar is (K-04). They end where they stop,
            // by no lap, so K-04 suggests nothing (the model's case lap-rise-lines-that-stop).
            PileSchedule schedule = Example(zones: new double[] { 0, 9500, 20, 25, 9500, 22000, 20, 20, 22000, 30000, 10, 18 },
                                            past: BarsPastZoneChange.None);

            Issue over = Expect.Single(schedule, OverStock);
            IsNotice(over, 1);
            Has(over, "type", "p", "first", "p-02", "last", "p-03", "bar", "20", "run", "13700", "stock", "12000", "laps", "1",
                "from1", "20300", "to1", "21500");
            Issue half = Expect.Single(schedule, HalfLap);
            IsNotice(half, 1);
            Has(half, "type", "p", "mark", "p-04", "length", "1700", "lap", "1200", "excess", "500", "bar", "20",
                "run", "12500", "stock", "12000");
        }

        [Fact]
        public void A_run_the_lap_rise_makes_longer_that_changes_size_is_named()
        {
            // Zone 2 ending at 20,800, all 20 lines on to the bottom: the T20 bars run from 10,000 to the T18 lap's end at
            // 22,000, one stock bar, until the T25 lap rises 500 mm (the model's case lap-rise-size).
            PileSchedule schedule = Example(zones: new double[] { 0, 10000, 20, 25, 10000, 20800, 20, 20, 20800, 30000, 20, 18 },
                                            past: BarsPastZoneChange.None);

            Issue half = Expect.Single(schedule, HalfLap);
            IsNotice(half, 0);
            Starts(half, "type", "p", "mark", "p-02", "length", "2000", "lap", "1500", "excess", "500", "bar", "25",
                   "run", "12500", "stock", "12000");
            Suggests(half, 20, 500, 9500, 11000, 1, -70.2, "20", "20", "12500", "2", CuttingKeys.ChangesSize, "1", "2");
        }

        [Fact]
        public void A_run_the_lap_rise_makes_longer_that_reaches_the_bottom_is_named()
        {
            // The owner's pile cut at 22,000: the T20 bars reach the bottom (the model's case lap-rise-bottom).
            PileSchedule schedule = Example(zones: new double[] { 0, 10000, 20, 25, 10000, 22000, 20, 20 }, cage: 22000,
                                            past: BarsPastZoneChange.None);

            Issue half = Expect.Single(schedule, HalfLap);
            IsNotice(half, 0);
            Suggests(half, 20, 500, 9500, 11000, 1, -70.2, "20", "20", "12500", "2", CuttingKeys.ReachesBottom, "1", "2");
        }

        [Fact]
        public void A_lap_can_rise_by_its_whole_length()
        {
            // The T25 run is 13,500, so its lap rises 1,500, all of it, to 9,500 to 11,000, wholly in zone 1 (the model's case
            // lap-rise-whole-lap). A pile saves 20 bars of 3,000 T25 and takes 20 x 1,500 T20 more, 157.2 kg less, and one
            // ring, at 11,275, then goes round inside the T20 bars and is 25 mm longer: 157.1.
            PileSchedule schedule = Example(zones: new double[] { 0, 11000, 20, 25, 11000, 30000, 20, 20 }, past: BarsPastZoneChange.None);

            Issue half = Expect.Single(schedule, HalfLap);
            IsNotice(half, 0);
            Suggests(half, 20, 1500, 9500, 11000, 1, -157.1);
        }

        [Theory]
        [InlineData(10985.0, true)]     // the T25 run is 13,197.5: 1,197.5 goes up to a rise of 1,200
        [InlineData(10995.0, false)]    // 13,207.5: 1,207.5 goes up to 1,225, past the whole lap, 1,212.5
        public void A_lap_rises_no_further_than_its_whole_length(double zone1, bool suggests)
        {
            // The owner's limit (#1447 -7965792946; the model's case lap-rise-past-the-whole-lap), at 48.5 bar diameters.
            PileSchedule schedule = Example(zones: new[] { 0, zone1, 20, 25, zone1, 30000, 20, 20 }, past: BarsPastZoneChange.None, lap: 48.5);

            Issue half = Expect.Single(schedule, HalfLap);
            Assert.Equal(suggests, half.Data.ContainsKey(CuttingKeys.Rise));
            if (suggests) Assert.Equal("1200", half.Data[CuttingKeys.Rise]);
        }

        [Fact]
        public void Smaller_bars_that_run_up_leave_no_lap_to_raise()
        {
            // The T20 bars run their lap up into zone 1, so all of it lies there already: the T25 bars end at 11,500 and
            // run 12,500 (K-04), and nothing is suggested (the model's case lap-rise-lower-bars-run-up).
            PileSchedule schedule = Example(zones: new double[] { 0, 11500, 20, 25, 11500, 22000, 20, 20, 22000, 30000, 20, 18 },
                                            pastSize: BarPastSizeChange.Smaller, past: BarsPastZoneChange.None);

            Issue half = Expect.Single(schedule, HalfLap);
            IsNotice(half, 0);
            Has(half, "type", "p", "mark", "p-02", "length", "2000", "lap", "1500", "excess", "500", "bar", "25",
                "run", "12500", "stock", "12000");
        }

        [Fact]
        public void A_run_past_its_zone_to_the_cage_bottom_cites_the_last_zone_and_gets_no_suggestion()
        {
            // #1547: the 10 bars that stop at 10,000 would run 5,000 past it, past the bottom at 12,400, so they end there with
            // the 10 that go on, as one run. The last zone's To gives its end, so K-04 cites it, and no lap ends the run.
            PileSchedule schedule = Example(zones: new double[] { 0, 10000, 20, 20, 10000, 12400, 10, 20 }, cage: 12400,
                                            past: BarsPastZoneChange.TypedLength, pastLength: 5000);

            Issue half = Expect.Single(schedule, HalfLap);
            IsNotice(half, 1);
            Has(half, "type", "p", "mark", "p-02", "length", "2400", "lap", "1200", "excess", "1200", "bar", "20",
                "run", "13200", "stock", "12000");
        }

        [Fact]
        public void A_run_down_past_the_cage_bottom_cites_the_last_zone_and_gets_no_suggestion()
        {
            // #1547, at a size change: the H25 bars would run their lap down to 13,000, past the bottom at 12,500.
            PileSchedule schedule = Example(zones: new double[] { 0, 11500, 20, 25, 11500, 12500, 20, 20 }, cage: 12500);

            Issue half = Expect.Single(schedule, HalfLap);
            IsNotice(half, 1);
            Has(half, "type", "p", "mark", "p-02", "length", "3000", "lap", "1500", "excess", "1500", "bar", "25",
                "run", "13500", "stock", "12000");
        }

        [Fact]
        public void A_run_of_three_stock_bars_is_cut_as_two_when_its_lap_rises()
        {
            // #1595's review: the T25 bars run 23,500 mm, two stock bars and a 2,500 bar, half of it lap. Their lap with the
            // T20 rises 1,000 mm, to run from 20,000 to 21,500, so the run ends where its second bar does: two bars, and no
            // run gets longer (the model's case lap-rise-three-bars).
            PileSchedule schedule = Example(zones: new double[] { 0, 21000, 20, 25, 21000, 30000, 20, 20 });

            Issue half = Expect.Single(schedule, HalfLap);
            IsNotice(half, 0);
            Starts(half, "type", "p", "mark", "p-02", "length", "2500", "lap", "1500", "excess", "1000", "bar", "25",
                   "run", "23500", "stock", "12000");
            Suggests(half, 20, 1000, 20000, 21500, 2, -143.2);
        }

        [Fact]
        public void A_run_two_stock_bars_held_that_the_lap_rise_cuts_from_three_is_named()
        {
            // #1595's review: zone 2 to 31,400 in a 36,000 cage, the bars that stop ending at their zone. The 10 T20 lines that
            // change size at 31,400 run 22,600 mm, two stock bars; the T25 lap rising 500 mm makes them 23,100, three, which
            // the suggestion names with the two that held them and the three that then do (the model's case
            // lap-rise-two-to-three).
            PileSchedule schedule = Example(zones: new double[] { 0, 10000, 20, 25, 10000, 31400, 20, 20, 31400, 36000, 10, 18 },
                                            cage: 36000, past: BarsPastZoneChange.None);

            Issue half = Notices(schedule, HalfLap)[0];
            IsNotice(half, 0);
            Starts(half, "type", "p", "mark", "p-02", "length", "2000", "lap", "1500", "excess", "500", "bar", "25",
                   "run", "12500", "stock", "12000");
            Suggests(half, 20, 500, 9500, 11000, 1, -99.8, "20", "10", "23100", "2", CuttingKeys.ChangesSize, "2", "3");
        }

        [Fact]
        public void A_lap_rise_that_needs_more_bars_to_reach_a_cage_joint_is_not_suggested()
        {
            // Raising the H25 lap by 1,000 moves the joint to 21,500. The two H20 lines added at 9,300
            // then need two bars each to reach it. Their zone ends at 30,000 and cannot describe that run.
            PileSchedule schedule = Example(cage: 40000, lifted: 23000, past: BarsPastZoneChange.None,
                zones: new double[] { 0, 10500, 6, 25, 10500, 30000, 8, 20, 30000, 40000, 4, 16 });
            Issue notice = Assert.Single(Notices(schedule, HalfLap), i => i.Data["bar"] == "25");
            Assert.False(notice.Data.ContainsKey("rise"));
        }

        [Fact]
        public void A_lap_rise_that_cuts_another_runs_whole_stock_bar_short_is_not_suggested()
        {
            // #1595's review and the owner's answer (#1447 -7979059092, «ميقترحش الرفع ده»): 10 T25 to 11,700, 10 more from
            // there to 21,200, then 20 T20. Raising the lap at 21,200 by 1,200 mm would cut p-02's run, 23,700 mm, as two bars,
            // but the 10 lines added at 11,700, 12,500 mm, a whole stock bar and 2,000 mm, would then be one bar of 11,300: a
            // stock bar cut short, so p-02 gets no suggestion. Their own rise, 500 mm, cuts them from one whole stock bar, and
            // p-04 still suggests it (the model's case lap-rise-other-run-whole).
            PileSchedule schedule = Example(zones: new double[] { 0, 11700, 10, 25, 11700, 21200, 20, 25, 21200, 30000, 20, 20 },
                                            past: BarsPastZoneChange.None);

            List<Issue> half = Notices(schedule, HalfLap);
            Assert.True(half.Count == 2, Expect.Describe(schedule));
            IsNotice(half[0], 1);
            Starts(half[0], "type", "p", "mark", "p-02", "length", "2700", "lap", "1500", "excess", "1200", "bar", "25",
                   "run", "23700", "stock", "12000");
            Assert.Equal(8, half[0].Data.Count);
            IsNotice(half[1], 1);
            Starts(half[1], "type", "p", "mark", "p-03", "length", "2000", "lap", "1500", "excess", "500", "bar", "25",
                   "run", "12500", "stock", "12000");
            Suggests(half[1], 20, 500, 20700, 22200, 1, -71.6);
        }

        [Fact]
        public void The_lines_of_one_run_the_lap_rise_makes_longer_are_named_by_how_they_end()
        {
            // #1595's review: zone 2 to 20,800, then 10 T16. The 10 T20 lines that stop run one lap on, to 22,000, as far as
            // the 10 that change size run down, so all 20 are one run of 12,000 mm; the T25 lap rising 500 mm makes it 12,500,
            // named for the lines that stop, then for those that change size (the model's case lap-rise-two-ends).
            PileSchedule schedule = Example(zones: new double[] { 0, 10000, 20, 25, 10000, 20800, 20, 20, 20800, 30000, 10, 16 });

            Issue half = Expect.Single(schedule, HalfLap);
            IsNotice(half, 0);
            Suggests(half, 20, 500, 9500, 11000, 1, -70.2, "20", "10", "12500", "2", CuttingKeys.Stops, "1", "2",
                     "20", "10", "12500", "2", CuttingKeys.ChangesSize, "1", "2");
        }

        [Fact]
        public void Two_runs_the_lap_rise_makes_longer_are_named_in_mark_order()
        {
            // #1595's review: zone 1 to 10,725, zone 2 to 21,525, then 10 T16. The T25 lap rises 1,225 mm, to 9,500 to
            // 11,000: the 10 T20 lines that change size at 21,525 then run 13,225 mm and the 10 that stop there 12,025, the
            // longer first, as their marks go (the model's case lap-rise-two-runs).
            PileSchedule schedule = Example(zones: new double[] { 0, 10725, 20, 25, 10725, 21525, 20, 20, 21525, 30000, 10, 16 },
                                            past: BarsPastZoneChange.None);

            Issue half = Expect.Single(schedule, HalfLap);
            IsNotice(half, 0);
            Starts(half, "type", "p", "mark", "p-02", "length", "2725", "lap", "1500", "excess", "1225", "bar", "25",
                   "run", "13225", "stock", "12000");
            Suggests(half, 20, 1225, 9500, 11000, 1, -90.3, "20", "10", "13225", "2", CuttingKeys.ChangesSize, "1", "2",
                     "20", "10", "12025", "2", CuttingKeys.Stops, "1", "2");
        }

        [Fact]
        public void The_lines_of_one_run_the_lap_rise_makes_longer_are_named_by_the_zone_they_end_in()
        {
            // #1595's review: zone 2 ends at 20,000, where 10 T20 lines stop and run a typed 1,900 mm, to 21,900; the 10 that
            // go on to 20,700 run down 1,200 into the T18, to the same 21,900. One run of 11,900 mm, its lines ending in two
            // zones; the T25 lap rising 500 mm makes it 12,400, named by each line's own zone (the model's case
            // lap-rise-merged-run).
            PileSchedule schedule = Example(zones: new double[] { 0, 10000, 20, 25, 10000, 20000, 20, 20, 20000, 20700, 10, 20,
                                                                  20700, 30000, 10, 18 },
                                            past: BarsPastZoneChange.TypedLength, pastLength: 1900);

            Issue half = Expect.Single(schedule, HalfLap);
            IsNotice(half, 0);
            Suggests(half, 20, 500, 9500, 11000, 1, -70.2, "20", "10", "12400", "2", CuttingKeys.Stops, "1", "2",
                     "20", "10", "12400", "3", CuttingKeys.ChangesSize, "1", "2");
        }

        [Fact]
        public void A_lap_rise_that_would_start_the_lap_above_the_cut_off_gives_no_suggestion()
        {
            // #1595's review: 4 T32 to 500 mm, then 4 T25, with 5,000 mm stock bars and the bars 100 diameters above the
            // cut-off. The T32 run, 5,620 mm, is two bars; one would hold it were its lap with the T25 raised 625 mm, but the
            // lap would then start 125 mm above the cut-off, in the pile cap, so nothing is suggested (the model's case
            // lap-rise-cut-off). Without that check the priced build starts the T25 at their own projection instead.
            PileSchedule schedule = Example(stock: 5000, projection: 100, zones: new double[] { 0, 500, 4, 32, 500, 30000, 4, 25 },
                                            past: BarsPastZoneChange.None);

            Issue half = Expect.Single(schedule, HalfLap);
            IsNotice(half, 0);
            Has(half, "type", "p", "mark", "p-02", "length", "2550", "lap", "1920", "excess", "630", "bar", "32",
                "run", "5620", "stock", "5000");
        }

        [Theory]
        [InlineData(25.0, false)]       // a T25 ring has 26 mm inside a T16 and none inside a T32, 83 - 64 - 25
        [InlineData(12.0, true)]        // a T12 ring has room inside both
        public void A_lap_rise_that_would_leave_a_ring_no_room_gives_no_suggestion(double ring, bool suggests)
        {
            // A Ø265 pile, the spiral's inside 83 mm: 4 T16 lines, the smaller bars running on, run down a T32 lap to 12,560 (K-04), and their lap would
            // rise 575 mm, putting the T32 from 9,425 under zone 1's last rings, at 9,600 and 9,700. With T25 rings there the
            // build that prices the rise has no room for them (F-01) and stops the rings, which the schedule does not, so its
            // kg would leave them out: nothing is suggested. Zone 2's T12 rings fit inside the T32 either way.
            PileSchedule schedule = Example(zones: new double[] { 0, 10000, 4, 16, 10000, 30000, 4, 32 },
                                            past: BarsPastZoneChange.None, pastSize: BarPastSizeChange.Smaller, diameter: 265,
                                            rings: new[] { 0, 9700, ring, 1600, 9700, 30000, 12, 1600 });

            Issue half = Expect.Single(schedule, HalfLap);
            Assert.Equal("p-02", half.Data[CuttingKeys.Mark]);
            Assert.Equal(suggests, half.Data.ContainsKey(CuttingKeys.Rise));
            Assert.DoesNotContain(schedule.Issues, i => i.RuleId == PileRules.NoRoom);
        }

        /// <summary>
        /// K-04 suggests no lap rise that would run bars into each other (#1906). The 4 T16 bars run down the T32 lap to 12,920,
        /// over a 12 m stock bar; risen 925, that lap stands among all 14 T16 bars of zone 1. At Ø340 there is no room for it
        /// there, and at Ø400 there is. At Ø290 the bars already collide at the lap as it is, so the rise adds no collision.
        /// </summary>
        [Theory]
        [InlineData(290, true, true)]
        [InlineData(340, false, false)]
        [InlineData(400, false, true)]
        public void A_lap_rise_that_would_run_bars_into_each_other_gives_no_suggestion(double diameter, bool collide, bool suggests)
        {
            var input = new Input { Preferences = Input.With(lapLong: 60, addedStart: AddedBarsStart.AtZoneTop, pastSize: BarPastSizeChange.Smaller) }
                .WithLongitudinal(0, 11000, 14, 16, 11000, 14000, 4, 32);
            input.Types[0] = new PileTypeRow(0, "P1", diameter, 75, 14000, 1);
            input.Spiral[0] = new SpiralZoneRow(0, "P1", 0, 14000, 10, 150);
            input.Rings.Clear();
            input.Piles.Clear();

            PileSchedule schedule = input.Build();

            Issue half = Expect.Single(schedule, HalfLap);
            Assert.Equal("P1-02", half.Data[CuttingKeys.Mark]);
            Assert.Equal(suggests, half.Data.ContainsKey(CuttingKeys.Rise));
            Assert.Equal(collide, schedule.Types[0].BarsCollide);
        }

        [Fact]
        public void Two_bars_beside_one_lap_name_the_first_in_mark_order()
        {
            // Zone 3's bars are T20 too, so p-03 and p-05 both stand beside p-02's lap over 10,000 to 11,000: the overlaps tie
            // on start and length, and p-03 comes first in mark order (#1492's tests review, SHOULD-2).
            PileSchedule schedule = Example(zones: new double[] { 0, 10000, 20, 25, 10000, 22000, 20, 20, 22000, 30000, 10, 20 });

            Issue onLap = Assert.Single(Notices(schedule, OnLap), i => i.Data["mark"] == "p-02");
            IsNotice(onLap, 0);
            Has(onLap, "type", "p", "mark", "p-02", "lapped", "p-01", "beside", "p-03", "from", "10000", "to", "11000");
        }

        [Fact]
        public void Two_bars_beside_one_lap_name_the_first_in_mark_order_whichever_line_is_read_first()
        {
            // The tie above, with p-03 on the other side of the read: the T20 bars run up 1,500 past the size change at 12,000,
            // so three T20 marks stand beside p-02's lap over 10,500 to 11,000: p-03 on the 5 lines that stop at 24,000, p-05
            // on the 10 that go on into the T16, and p-07 on the 5 that stop at 16,000. A tie that the last line read wins
            // names another (#1492's tests review, round 2, SHOULD-1).
            PileSchedule schedule = Example(zones: new double[] { 0, 12000, 20, 25, 12000, 16000, 20, 20, 16000, 24000, 15, 20,
                                                                  24000, 30000, 10, 16 },
                                            pastSize: BarPastSizeChange.Smaller);

            Issue onLap = Assert.Single(Notices(schedule, OnLap), i => i.Data["mark"] == "p-02");
            IsNotice(onLap, 0);
            Has(onLap, "type", "p", "mark", "p-02", "lapped", "p-01", "beside", "p-03", "from", "10500", "to", "11000");
        }

        [Fact]
        public void K04_judges_the_last_bar_as_cut_at_a_1_mm_step()
        {
            // 10 T16 bars with a lap of 60 diameters typed in Settings, 960 mm, so two laps are 1,920. The 12,301 mm cage and
            // its 640 mm projection make a 12,941 mm run. Its last bar is 1,901 mm at a 1 mm step, two laps or less (K-04), and
            // 1,925 mm at 25 mm, more (K-06). (#1492's tests review, SHOULD-3.)
            double[] zones = { 0, 12301, 10, 16 };

            Issue half = Expect.Single(Example(zones: zones, cage: 12301, lap: 60, roundAsCode: false), HalfLap);
            Assert.Equal("1901", half.Data["length"]);
            Expect.Single(Example(zones: zones, cage: 12301, lap: 60), OverStock);
        }

        [Fact]
        public void Change_a_ending_zone_1_at_9500_leaves_K06_on_the_T20_run()
        {
            PileSchedule schedule = Example(zones: new double[] { 0, 9500, 20, 25, 9500, 22000, 20, 20, 22000, 30000, 10, 18 });

            Issue run = Expect.Single(schedule, OverStock);
            IsNotice(run, 1);
            Has(run, "type", "p", "first", "p-02", "last", "p-03", "bar", "20", "run", "13700", "stock", "12000", "laps", "1",
                "from1", "20300", "to1", "21500");
            Expect.Only(schedule, OverStock, PileRules.BarsOutsideZone);
        }

        [Fact]
        public void Change_b_a_12500_stock_bar_leaves_K04_and_K05_on_the_T20s_last_bar()
        {
            PileSchedule schedule = Example(stock: 12500);

            Issue half = Expect.Single(schedule, HalfLap);
            IsNotice(half, 1);
            // The 10 T20 lines that stop run one lap past zone 2's end and share the run of the 10 that change size there: no
            // lap ends the lines that stop, so no rise is suggested.
            Has(half, "type", "p", "mark", "p-03", "length", "1900", "lap", "1200", "excess", "700", "bar", "20",
                "run", "13200", "stock", "12500");
            // On the 10 lines that go on as T18, p-03's lap with p-02 (21,300 to 22,500) has the T18 beside it from 22,000.
            // The proposal's table missed it: its page looked at one line a mark, a line that stops (#1447).
            Issue onLap = Expect.Single(schedule, OnLap);
            IsNotice(onLap, 1);
            Has(onLap, "type", "p", "mark", "p-03", "lapped", "p-02", "beside", "p-04", "from", "22000", "to", "22500");
            Expect.Only(schedule, HalfLap, OnLap, PileRules.ClearSpacing, PileRules.BarsOutsideZone);
        }

        [Fact]
        public void Change_c_ending_zone_2_at_20800_leaves_K04_and_K05_on_the_T25s_last_bar()
        {
            PileSchedule schedule = Example(zones: new double[] { 0, 10000, 20, 25, 10000, 20800, 20, 20, 20800, 30000, 10, 18 });

            Issue half = Expect.Single(schedule, HalfLap);
            IsNotice(half, 0);
            Assert.Equal("p-02", half.Data["mark"]);
            Issue onLap = Expect.Single(schedule, OnLap);
            IsNotice(onLap, 0);
            Has(onLap, "type", "p", "mark", "p-02", "lapped", "p-01", "beside", "p-03", "from", "10000", "to", "11000");
            Expect.Only(schedule, HalfLap, OnLap, PileRules.ClearSpacing, PileRules.BarsOutsideZone);
        }

        [Fact]
        public void Changes_d_and_e_cut_every_run_as_one_bar_and_say_nothing()
        {
            Expect.Only(Example(stock: 13200), PileRules.BarsOutsideZone);
            Expect.Only(Example(zones: new double[] { 0, 9500, 20, 25, 9500, 20300, 20, 20, 20300, 30000, 10, 18 }), PileRules.BarsOutsideZone);
        }

        [Fact]
        public void Change_f_lower_bars_run_up_gives_each_T20_run_its_K06()
        {
            PileSchedule schedule = Example(pastSize: BarPastSizeChange.Smaller);

            List<Issue> runs = Notices(schedule, OverStock);
            Assert.True(runs.Count == 2, Expect.Describe(schedule));
            // The 10 bar lines that stop run one lap past zone 2; the 10 that go on end where the T18 starts, a lap above it.
            IsNotice(runs[0], 1);
            Has(runs[0], "type", "p", "first", "p-02", "last", "p-03", "bar", "20", "run", "14700", "stock", "12000", "laps", "1",
                "from1", "19300", "to1", "20500");
            IsNotice(runs[1], 1);
            Has(runs[1], "type", "p", "first", "p-02", "last", "p-04", "bar", "20", "run", "13500", "stock", "12000", "laps", "1",
                "from1", "19300", "to1", "20500");
            Expect.Only(schedule, OverStock, PileRules.BarsOutsideZone);
        }

        [Fact]
        public void A_run_of_three_stock_bars_gives_each_lap()
        {
            // 1,000 above the cut-off and 30,000 below: 12,000, 12,000 and 10,000, each lapped 1,500.
            PileSchedule schedule = Example(zones: new double[] { 0, 30000, 10, 25 });

            Issue run = Expect.Single(schedule, OverStock);
            IsNotice(run, 0);
            Has(run, "type", "p", "first", "p-01", "last", "p-02", "bar", "25", "run", "31000", "stock", "12000", "laps", "2",
                "from1", "9500", "to1", "11000", "from2", "20000", "to2", "21500");
            Expect.Only(schedule, OverStock);
        }

        [Theory]
        [InlineData(12500.0, HalfLap)]      // 1,000 above + 12,500: the last bar is 3,000, two laps of 1,500
        [InlineData(12525.0, OverStock)]    // 3,025: less than half of it is lap
        public void A_last_bar_of_exactly_two_laps_is_half_lap(double cage, string rule)
        {
            PileSchedule schedule = Example(zones: new[] { 0, cage, 10, 25 }, cage: cage);

            Issue notice = schedule.Issues.Single(i => i.RuleId == HalfLap || i.RuleId == OverStock);
            Assert.Equal(rule, notice.RuleId);
            IsNotice(notice, 0);
        }

        [Fact]
        public void Only_a_runs_last_bar_is_told_it_laps_two_bars_at_once()
        {
            // 6,000 mm stock bars lapped 2,900 (116 diameters), no projection. Ten bar lines stop at 20,000, so they run to
            // 22,900 as seven bars, p-01 six times and p-03 last; they go on again at 20,500, a lap above it, from 17,600 as
            // p-01, six times, and p-04 last. Three bars stand together where p-01 meets the fifth p-01 lap (17,600 to
            // 18,400), the sixth, p-03's (18,600 to 21,500), and p-01's own first lap (20,700 to 21,500); of those only p-03
            // is a run's last bar, as #1447's row B asks; S-01 warns where the full bars' laps crowd.
            PileSchedule schedule = Example(stock: 6000, lap: 116, projection: 0, cage: 40000,
                                            zones: new double[] { 0, 20000, 20, 25, 20000, 20500, 10, 25, 20500, 40000, 20, 25 });

            Issue onLap = Assert.Single(Notices(schedule, OnLap));
            IsNotice(onLap, 0);
            Has(onLap, "type", "p", "mark", "p-03", "lapped", "p-01", "beside", "p-01", "from", "18600", "to", "21500");
            Assert.Equal(new[] { "p-03", "p-04" }, Notices(schedule, HalfLap).Select(i => i.Data["mark"]));
            Assert.Contains(schedule.Issues, i => i.RuleId == PileRules.ClearSpacing);
        }

        [Fact]
        public void A_run_of_one_stock_bar_gets_no_notice()
        {
            // 1,000 above + 11,000: one bar of 12,000.
            PileSchedule schedule = Example(zones: new double[] { 0, 11000, 10, 25 }, cage: 11000);

            Expect.Only(schedule);
        }
    }
}
