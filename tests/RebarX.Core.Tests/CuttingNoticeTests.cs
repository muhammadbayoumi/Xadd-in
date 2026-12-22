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
    /// ends, and f is "Lower bars run up". The proposal's table of what each change gives is what these tests hold the core to.
    /// </summary>
    public class CuttingNoticeTests
    {
        private const string HalfLap = PileRules.LastBarHalfLap;
        private const string OnLap = PileRules.LapOnLap;
        private const string OverStock = PileRules.RunOverStock;

        // The owner's longitudinal zones: from, to, count, bar.
        private static readonly double[] Owners = { 0, 10000, 20, 25, 10000, 22000, 20, 20, 22000, 30000, 10, 18 };

        private static PileSchedule Example(double stock = 12000, double[] zones = null, double cage = 30000,
                                            SizeChangeLapPosition position = SizeChangeLapPosition.UpperBarsRunDown,
                                            double lap = double.NaN, double projection = 40,
                                            CutLengthRounding rounding = CutLengthRounding.TwentyFiveMm,
                                            BarsPastZoneChange past = BarsPastZoneChange.OneLap, double pastLength = double.NaN,
                                            SizeChangeLapBar lapBar = SizeChangeLapBar.Larger, double diameter = 1200,
                                            double[] rings = null)
        {
            zones = zones ?? Owners;
            rings = rings ?? new[] { 0, cage, 25, 1600 };       // from, to, bar, spacing
            // Blank laps take ACI 318-19's 60 diameters (#1368); the bars project 40 diameters into the cap. The bars that stop
            // run one lap past their zone, the rule the proposal's table was drawn under (#1447 -7950120655, before #1500's
            // zone end, the default since): its table is what these tests hold the core to. The zone end's tests say so.
            var preferences = new PilePreferences(stock, lap, double.NaN, double.NaN, 100, lapBar, position,
                                                  AddedBarsStart.OneLapAbove, LapClearSpacing.PairAsOneBar,
                                                  RingDistribution.FromTopWithBottomRing, SpiralEndTurns.OneAndAHalf,
                                                  rounding, BarShapeReference.Bs8666Of2005, KeyPlanPiles.Type,
                                                  cover: 75, projection: projection, embedment: 75,
                                                  barsPastZoneChange: past, barsPastZoneChangeLength: pastLength);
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
        /// K-04's suggestion, after its eight pairs: the bar below the size change, how far the lap with it rises and where
        /// the lap then runs, the kg a pile within the tenth the words give, then each run it makes longer than one stock
        /// bar, as five values: its bar, its lines, its run, its zone and how its lines end.
        /// </summary>
        private static void Suggests(Issue issue, int nextBar, int rise, int from, int to, double kg, params string[] longer)
        {
            List<KeyValuePair<string, string>> data = issue.Data.ToList();
            Assert.Equal(new[] { "nextBar=" + nextBar, "rise=" + rise, "raisedFrom=" + from, "raisedTo=" + to },
                         data.Skip(8).Take(4).Select(d => d.Key + "=" + d.Value));
            Assert.Equal(CuttingKeys.Kg, data[12].Key);
            Assert.InRange(double.Parse(data[12].Value, CultureInfo.InvariantCulture), kg - 0.05, kg + 0.05);
            var expected = new List<string> { "longer=" + longer.Length / 5 };
            string[] keys = { "longerBar", "longerLines", "longerRun", "longerZone", "longerEnd" };
            for (int i = 0; i < longer.Length; i++)
                expected.Add(keys[i % 5] + (i / 5 + 1) + "=" + longer[i]);
            Assert.Equal(expected, data.Skip(13).Select(d => d.Key + "=" + d.Value));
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
            Suggests(half[0], 20, 500, 9500, 11000, -129.4);
            IsNotice(half[1], 1);
            // The 10 T20 lines that stop run one lap past zone 2's end, as far as the lap of the 10 that change size there,
            // and share their run: no lap ends the lines that stop, so no rise cuts the run as one bar.
            Has(half[1], "type", "p", "mark", "p-04", "length", "2400", "lap", "1200", "excess", "1200", "bar", "20",
                "run", "13200", "stock", "12000");
            Issue onLap = Expect.Single(schedule, OnLap);
            IsNotice(onLap, 0);
            Has(onLap, "type", "p", "mark", "p-02", "lapped", "p-01", "beside", "p-03", "from", "10000", "to", "11000");
            Expect.Only(schedule, HalfLap, OnLap, PileRules.ClearSpacing);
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
            Suggests(half[0], 20, 500, 9500, 11000, -99.8, "20", "10", "12500", "2", CuttingKeys.Stops);
            IsNotice(half[1], 1);
            Starts(half[1], "type", "p", "mark", "p-04", "length", "2400", "lap", "1200", "excess", "1200", "bar", "20",
                   "run", "13200", "stock", "12000");
            Suggests(half[1], 18, 1200, 20800, 22000, -35.1);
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
            Has(half, "type", "p", "mark", "p-05", "length", "1700", "lap", "1200", "excess", "500", "bar", "20",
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
            Suggests(half, 20, 500, 9500, 11000, -70.2, "20", "20", "12500", "2", CuttingKeys.ChangesSize);
        }

        [Fact]
        public void A_run_the_lap_rise_makes_longer_that_reaches_the_bottom_is_named()
        {
            // The owner's pile cut at 22,000: the T20 bars reach the bottom (the model's case lap-rise-bottom).
            PileSchedule schedule = Example(zones: new double[] { 0, 10000, 20, 25, 10000, 22000, 20, 20 }, cage: 22000,
                                            past: BarsPastZoneChange.None);

            Issue half = Expect.Single(schedule, HalfLap);
            IsNotice(half, 0);
            Suggests(half, 20, 500, 9500, 11000, -70.2, "20", "20", "12500", "2", CuttingKeys.ReachesBottom);
        }

        [Theory]
        [InlineData(11000.0, true)]     // the T25 run is 13,200: its lap rises 1,200, all of it, to 9,800 to 11,000
        [InlineData(11025.0, false)]    // 13,225: a rise of 1,225 would pass the whole lap
        public void A_lap_rises_at_most_its_whole_length(double zone1, bool suggests)
        {
            // Lapped by the smaller bar, the T25 bars run down a T20 lap of 1,200 mm. The lap may rise until all of it lies in
            // zone 1, and no further: the owner's limit (#1447 -7965792946; the model's case lap-rise-whole-lap).
            PileSchedule schedule = Example(zones: new[] { 0, zone1, 20, 25, zone1, 30000, 20, 20 }, past: BarsPastZoneChange.None,
                                            lapBar: SizeChangeLapBar.Smaller);

            Issue half = Expect.Single(schedule, HalfLap);
            IsNotice(half, 0);
            if (suggests) Suggests(half, 20, 1200, 9800, 11000, -148.8);
            else Assert.Equal(8, half.Data.Count);
        }

        [Fact]
        public void Lower_bars_run_up_leave_no_lap_to_raise()
        {
            // The T20 bars run their lap up into zone 1, so all of it lies there already: the T25 bars end at 11,500 and
            // run 12,500 (K-04), and nothing is suggested (the model's case lap-rise-lower-bars-run-up).
            PileSchedule schedule = Example(zones: new double[] { 0, 11500, 20, 25, 11500, 22000, 20, 20, 22000, 30000, 20, 18 },
                                            position: SizeChangeLapPosition.LowerBarsRunUp, past: BarsPastZoneChange.None);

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
        public void A_run_of_three_stock_bars_gets_no_suggestion()
        {
            // The H25 bars run 23,500 mm, three stock bars, the last half lap: the approved words cut a run as one bar.
            PileSchedule schedule = Example(zones: new double[] { 0, 21000, 20, 25, 21000, 30000, 20, 20 });

            Issue half = Expect.Single(schedule, HalfLap);
            IsNotice(half, 0);
            Has(half, "type", "p", "mark", "p-02", "length", "2500", "lap", "1500", "excess", "1000", "bar", "25",
                "run", "23500", "stock", "12000");
        }

        [Theory]
        [InlineData(25.0, false)]       // a T25 ring has 26 mm inside a T16 and none inside a T32, 83 - 64 - 25
        [InlineData(12.0, true)]        // a T12 ring has room inside both
        public void A_lap_rise_that_would_leave_a_ring_no_room_gives_no_suggestion(double ring, bool suggests)
        {
            // A Ø265 pile, the spiral's inside 83 mm: 4 T16 lines run down a T32 lap to 12,560 (K-04), and their lap would
            // rise 575 mm, putting the T32 from 9,425 under zone 1's last rings, at 9,600 and 9,700. With T25 rings there the
            // build that prices the rise has no room for them (F-01) and stops the rings, which the schedule does not, so its
            // kg would leave them out: nothing is suggested. Zone 2's T12 rings fit inside the T32 either way.
            PileSchedule schedule = Example(zones: new double[] { 0, 10000, 4, 16, 10000, 30000, 4, 32 },
                                            past: BarsPastZoneChange.None, diameter: 265,
                                            rings: new[] { 0, 9700, ring, 1600, 9700, 30000, 12, 1600 });

            Issue half = Expect.Single(schedule, HalfLap);
            Assert.Equal("p-02", half.Data[CuttingKeys.Mark]);
            Assert.Equal(suggests, half.Data.ContainsKey(CuttingKeys.Rise));
            Assert.DoesNotContain(schedule.Issues, i => i.RuleId == PileRules.NoRoom);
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
                                            position: SizeChangeLapPosition.LowerBarsRunUp);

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

            Issue half = Expect.Single(Example(zones: zones, cage: 12301, lap: 60, rounding: CutLengthRounding.OneMm), HalfLap);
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
            Expect.Only(schedule, OverStock);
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
            Expect.Only(schedule, HalfLap, OnLap, PileRules.ClearSpacing);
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
            Expect.Only(schedule, HalfLap, OnLap, PileRules.ClearSpacing);
        }

        [Fact]
        public void Changes_d_and_e_cut_every_run_as_one_bar_and_say_nothing()
        {
            Assert.Empty(Example(stock: 13200).Issues);
            Assert.Empty(Example(zones: new double[] { 0, 9500, 20, 25, 9500, 20300, 20, 20, 20300, 30000, 10, 18 }).Issues);
        }

        [Fact]
        public void Change_f_lower_bars_run_up_gives_each_T20_run_its_K06()
        {
            PileSchedule schedule = Example(position: SizeChangeLapPosition.LowerBarsRunUp);

            List<Issue> runs = Notices(schedule, OverStock);
            Assert.True(runs.Count == 2, Expect.Describe(schedule));
            // The 10 bar lines that stop run one lap past zone 2; the 10 that go on end where the T18 starts, a lap above it.
            IsNotice(runs[0], 1);
            Has(runs[0], "type", "p", "first", "p-02", "last", "p-03", "bar", "20", "run", "14700", "stock", "12000", "laps", "1",
                "from1", "19300", "to1", "20500");
            IsNotice(runs[1], 1);
            Has(runs[1], "type", "p", "first", "p-04", "last", "p-05", "bar", "20", "run", "13500", "stock", "12000", "laps", "1",
                "from1", "19300", "to1", "20500");
            Expect.Only(schedule, OverStock);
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
            // 22,900 as seven bars, p-03 six times and p-04 last; they go on again at 20,500, a lap above it, from 17,600 as
            // p-05, six times, and p-06 last. Three bars stand together where p-05 meets the fifth p-03 lap (17,600 to
            // 18,400), the sixth, p-04's (18,600 to 21,500), and p-05's own first lap (20,700 to 21,500); of those only p-04
            // is a run's last bar, as #1447's row B asks; S-01 warns where the full bars' laps crowd.
            PileSchedule schedule = Example(stock: 6000, lap: 116, projection: 0, cage: 40000,
                                            zones: new double[] { 0, 20000, 20, 25, 20000, 20500, 10, 25, 20500, 40000, 20, 25 });

            Issue onLap = Assert.Single(Notices(schedule, OnLap));
            IsNotice(onLap, 0);
            Has(onLap, "type", "p", "mark", "p-04", "lapped", "p-03", "beside", "p-05", "from", "18600", "to", "21500");
            Assert.Equal(new[] { "p-04", "p-06" }, Notices(schedule, HalfLap).Select(i => i.Data["mark"]));
            Assert.Contains(schedule.Issues, i => i.RuleId == PileRules.ClearSpacing);
        }

        [Fact]
        public void A_run_of_one_stock_bar_gets_no_notice()
        {
            // 1,000 above + 11,000: one bar of 12,000.
            PileSchedule schedule = Example(zones: new double[] { 0, 11000, 10, 25 }, cage: 11000);

            Assert.Empty(schedule.Issues);
        }
    }
}
