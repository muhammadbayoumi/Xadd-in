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
                                            BarsPastZoneChange past = BarsPastZoneChange.OneLap, double pastLength = double.NaN)
        {
            zones = zones ?? Owners;
            // Blank laps take ACI 318-19's 60 diameters (#1368); the bars project 40 diameters into the cap. The bars that stop
            // run one lap past their zone, the rule the proposal's table was drawn under (#1447 -7950120655, before #1500's
            // zone end, the default since): its table is what these tests hold the core to. The zone end's tests say so.
            var preferences = new PilePreferences(stock, lap, double.NaN, double.NaN, 100, SizeChangeLapBar.Larger, position,
                                                  AddedBarsStart.OneLapAbove, LapClearSpacing.PairAsOneBar,
                                                  RingDistribution.FromTopWithBottomRing, SpiralEndTurns.OneAndAHalf,
                                                  rounding, BarShapeReference.Bs8666Of2005, KeyPlanPiles.Type,
                                                  cover: 75, projection: projection, embedment: 75,
                                                  barsPastZoneChange: past, barsPastZoneChangeLength: pastLength);
            var longitudinal = new List<LongitudinalZoneRow>();
            for (int i = 0; i < zones.Length / 4; i++)
                longitudinal.Add(new LongitudinalZoneRow(i, "p", zones[4 * i], zones[4 * i + 1], zones[4 * i + 2], zones[4 * i + 3]));
            PileSchedule schedule = PileSchedule.Build(new PileProject(preferences,
                new List<PileTypeRow> { new PileTypeRow(0, "p", 1200, null, cage, null) }, longitudinal,
                new List<SpiralZoneRow> { new SpiralZoneRow(0, "p", 0, cage, 16, 125) },
                new List<RingZoneRow> { new RingZoneRow(0, "p", 0, cage, 25, 1600) },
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
        /// K-04's suggestion, after its eight pairs: the zone, its Length and the next zone's, the kg a pile within the tenth
        /// the words give, then each run it makes longer than one stock bar, as five values: its bar, its lines, its run, its
        /// zone and how its lines end.
        /// </summary>
        private static void Suggests(Issue issue, int zone, double zoneLength, double nextLength, double kg, params string[] longer)
        {
            List<KeyValuePair<string, string>> data = issue.Data.ToList();
            Assert.Equal(new[] { "zone=" + zone, "zoneLength=" + zoneLength, "nextLength=" + nextLength },
                         data.Skip(8).Take(3).Select(d => d.Key + "=" + d.Value));
            Assert.Equal(CuttingKeys.Kg, data[11].Key);
            Assert.InRange(double.Parse(data[11].Value, CultureInfo.InvariantCulture), kg - 0.05, kg + 0.05);
            var expected = new List<string> { "longer=" + longer.Length / 5 };
            string[] keys = { "longerBar", "longerLines", "longerRun", "longerZone", "longerEnd" };
            for (int i = 0; i < longer.Length; i++)
                expected.Add(keys[i % 5] + (i / 5 + 1) + "=" + longer[i]);
            Assert.Equal(expected, data.Skip(12).Select(d => d.Key + "=" + d.Value));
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
            // One lap past zone 2, the 10 T20 lines that stop already run 13,200: no run gets longer (the model's numbers).
            Suggests(half[0], 1, 9500, 12500, -129.4);
            IsNotice(half[1], 1);
            Starts(half[1], "type", "p", "mark", "p-04", "length", "2400", "lap", "1200", "excess", "1200", "bar", "20",
                   "run", "13200", "stock", "12000");
            Suggests(half[1], 2, 10800, 9200, -94.3);
            Issue onLap = Expect.Single(schedule, OnLap);
            IsNotice(onLap, 0);
            Has(onLap, "type", "p", "mark", "p-02", "lapped", "p-01", "beside", "p-03", "from", "10000", "to", "11000");
            Expect.Only(schedule, HalfLap, OnLap, PileRules.ClearSpacing);
        }

        [Fact]
        public void Under_the_zone_end_K04_suggests_the_zone_lengths_that_cut_each_run_as_one_bar()
        {
            // «Zone end only» (#1447 -7953917413), with question 3's line (-7958877657), on the owner's pile under the zone
            // end, #1500's default: revision 4 of #1447's page gives these numbers, from the model. Ending zone 1 at 9,500 makes
            // the H20 bars of the 10 lines that stop at zone 2's end run 12,500 mm: two stock bars where one held them.
            PileSchedule schedule = Example(past: BarsPastZoneChange.None);

            List<Issue> half = Notices(schedule, HalfLap);
            Assert.True(half.Count == 2, Expect.Describe(schedule));
            IsNotice(half[0], 0);
            Starts(half[0], "type", "p", "mark", "p-02", "length", "2000", "lap", "1500", "excess", "500", "bar", "25",
                   "run", "12500", "stock", "12000");
            Suggests(half[0], 1, 9500, 12500, -99.8, "20", "10", "12500", "2", CuttingKeys.Stops);
            IsNotice(half[1], 1);
            Starts(half[1], "type", "p", "mark", "p-04", "length", "2400", "lap", "1200", "excess", "1200", "bar", "20",
                   "run", "13200", "stock", "12000");
            Suggests(half[1], 2, 10800, 9200, -64.7);
            Expect.Single(schedule, OnLap);
            Expect.Only(schedule, HalfLap, OnLap, PileRules.ClearSpacing);
        }

        [Fact]
        public void Ending_zone_1_at_9500_under_the_zone_end_turns_p04s_K04_into_K06_and_gives_the_lines_that_stop_one()
        {
            // p-02's suggestion taken: the H25 bars are one stock bar. The 10 lines that go on run 13,700 mm, whose last bar is
            // no longer half lap (K-06); the 10 that stop run 12,500 mm, whose last bar is (K-04). Its own suggestion ends zone 2
            // at 21,500, the Lengths of revision 3's choice C, and makes no run longer.
            PileSchedule schedule = Example(zones: new double[] { 0, 9500, 20, 25, 9500, 22000, 20, 20, 22000, 30000, 10, 18 },
                                            past: BarsPastZoneChange.None);

            Issue over = Expect.Single(schedule, OverStock);
            IsNotice(over, 1);
            Has(over, "type", "p", "first", "p-02", "last", "p-03", "bar", "20", "run", "13700", "stock", "12000", "laps", "1",
                "from1", "20300", "to1", "21500");
            Issue half = Expect.Single(schedule, HalfLap);
            IsNotice(half, 1);
            Starts(half, "type", "p", "mark", "p-05", "length", "1700", "lap", "1200", "excess", "500", "bar", "20",
                   "run", "12500", "stock", "12000");
            Suggests(half, 2, 12000, 8500, -44.3);
        }

        [Fact]
        public void A_run_past_its_zone_to_the_cage_bottom_cites_the_last_zone_and_gets_no_suggestion()
        {
            // #1547: the 10 bars that stop at 10,000 would run 5,000 past it, past the bottom at 12,400, so they end there with
            // the 10 that go on, as one run. The last zone's To gives its end, so K-04 cites it, and no zone end moves the run.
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

        [Fact]
        public void A_zone_that_cannot_give_up_the_length_gives_no_suggestion()
        {
            // The 10 lines that stop at zone 2's end run 12,600 mm: zone 2 would give up 600 mm, all its length, which V-01
            // refuses, so nothing is suggested.
            PileSchedule schedule = Example(zones: new double[] { 0, 11000, 20, 25, 11000, 11600, 20, 25, 11600, 30000, 10, 25 },
                                            past: BarsPastZoneChange.None);

            Issue half = Expect.Single(schedule, HalfLap);
            IsNotice(half, 1);
            Has(half, "type", "p", "mark", "p-04", "length", "2100", "lap", "1500", "excess", "600", "bar", "25",
                "run", "12600", "stock", "12000");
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
            Starts(half, "type", "p", "mark", "p-03", "length", "1900", "lap", "1200", "excess", "700", "bar", "20",
                   "run", "13200", "stock", "12500");
            Suggests(half, 2, 11300, 8700, -79.7);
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
