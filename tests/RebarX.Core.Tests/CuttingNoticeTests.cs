using System.Collections.Generic;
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
                                            CutLengthRounding rounding = CutLengthRounding.TwentyFiveMm)
        {
            zones = zones ?? Owners;
            // Blank laps take ACI 318-19's 60 diameters (#1368); the bars project 40 diameters into the cap. The bars that stop
            // run one lap past their zone, the rule the proposal's table was drawn under (#1447 -7950120655, before #1500's
            // zone end, the default since): its table is what these tests hold the core to.
            var preferences = new PilePreferences(stock, lap, double.NaN, double.NaN, 100, SizeChangeLapBar.Larger, position,
                                                  AddedBarsStart.OneLapAbove, LapClearSpacing.PairAsOneBar,
                                                  RingDistribution.FromTopWithBottomRing, SpiralEndTurns.OneAndAHalf,
                                                  rounding, BarShapeReference.Bs8666Of2005, KeyPlanPiles.Type,
                                                  cover: 75, projection: projection, embedment: 75,
                                                  barsPastZoneChange: BarsPastZoneChange.OneLap);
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

        [Fact]
        public void The_example_has_K04_on_both_runs_and_K05_on_p02()
        {
            PileSchedule schedule = Example();

            List<Issue> half = Notices(schedule, HalfLap);
            Assert.True(half.Count == 2, Expect.Describe(schedule));
            IsNotice(half[0], 0);
            Has(half[0], "type", "p", "mark", "p-02", "length", "2000", "lap", "1500", "excess", "500", "bar", "25",
                "run", "12500", "stock", "12000");
            IsNotice(half[1], 1);
            Has(half[1], "type", "p", "mark", "p-04", "length", "2400", "lap", "1200", "excess", "1200", "bar", "20",
                "run", "13200", "stock", "12000");
            Issue onLap = Expect.Single(schedule, OnLap);
            IsNotice(onLap, 0);
            Has(onLap, "type", "p", "mark", "p-02", "lapped", "p-01", "beside", "p-03", "from", "10000", "to", "11000");
            Expect.Only(schedule, HalfLap, OnLap, PileRules.ClearSpacing);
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
