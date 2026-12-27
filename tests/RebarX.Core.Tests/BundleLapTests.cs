using System;
using System.Collections.Generic;
using System.Linq;
using mbi.rebarx.core;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// The laps of three bars in a bundle (#1580, the coordinator's ruling of 2026-12-23, ACI 318-25 §25.6.1.5 and §25.6.1.7): a
    /// blank lap is 20 % longer there, a pair's is not, and a typed one never changes. H32 with no grade: 60d = 1,920 mm, and
    /// 72d = 2,304 mm in a bundle of three.
    /// </summary>
    public class BundleLapTests
    {
        private const double Blank = double.NaN;

        private static Input Pile(double lap, BundleLapStagger stagger, params double[] zones)       // from, to, count, bar, bundle
        {
            var input = new Input { Preferences = Input.With(lapLong: lap, stagger: stagger) };
            input.Longitudinal = Enumerable.Range(0, zones.Length / 5).Select(i => new LongitudinalZoneRow(
                i, "P1", zones[5 * i], zones[5 * i + 1], zones[5 * i + 2], zones[5 * i + 3], zones[5 * i + 4])).ToList();
            double cage = zones[zones.Length - 4];
            input.Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 1200, 75, cage, null) };
            input.Spiral = new List<SpiralZoneRow> { new SpiralZoneRow(0, "P1", 0, cage, 12, 150) };
            input.Rings = new List<RingZoneRow>();
            return input;
        }

        private static List<CageLineLap> Laps(PileSchedule schedule) =>
            Expect.Type(schedule, "P1").Lines.SelectMany(l => l.Laps).OrderBy(l => l.From).ToList();

        [Theory]
        [InlineData(false, 4088, 10936)]
        [InlineData(true, 4075, 10910)]
        public void Threes_that_need_the_grid_leave_the_lower_pairs_their_whole_first_bar(bool round, int shortBar, int longBar)
        {
            PileSchedule Build(int upper)
            {
                Input input = Pile(70, BundleLapStagger.OnePointThreeLaps, 0, 5000, 13, 32, 1,
                                   5000, 20900, 13 * upper, 32, upper, 20900, 34000, 13, 32, 1, 34000, 50000, 26, 32, 2);
                input.Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 1600, 100, 50000, null) };
                input.Preferences = Input.With(lapLong: 70, addedStart: AddedBarsStart.AtZoneTop, roundAsCode: round);
                return input.Build();
            }

            double[] Firsts(PileSchedule schedule, int from) =>
                Expect.Type(schedule, "P1").Lines.SelectMany(l => l.Bars).Where(b => b.From == from)
                      .Select(b => b.To - b.From).OrderBy(length => length).ToArray();

            PileSchedule together = Build(3);
            Assert.Equal(Enumerable.Repeat(12000d, 13), Firsts(Build(1), 34000));
            Assert.Equal(Enumerable.Repeat(12000d, 13), Firsts(together, 34000));
            Assert.Equal(Enumerable.Repeat((double)shortBar, 13).Concat(Enumerable.Repeat((double)longBar, 13)), Firsts(together, 5000));
            Assert.DoesNotContain(together.Issues, i => i.RuleId == PileRules.BundleStaggerShort);
        }

        [Fact]
        public void A_joint_in_the_lower_threes_limits_the_upper_pairs_first_bar()
        {
            // The short runs extend 5 m into the gaps. The third line's joint at 14,625 rules out
            // a whole first bar on the second line, whose lap would start at 13,220.
            Input input = Pile(40, BundleLapStagger.OnePointThreeLaps, 0, 2500, 13, 32, 1,
                               2500, 9525, 26, 32, 2, 9525, 9825, 13, 32, 1, 9825, 13525, 39, 32, 3,
                               13525, 14625, 13, 32, 1, 14625, 36525, 39, 32, 3);
            input.Preferences = Input.With(lapLong: 40, addedStart: AddedBarsStart.AtZoneTop, roundAsCode: true,
                                           pastChange: BarsPastZoneChange.TypedLength, pastChangeLength: 5000);
            var bars = Expect.Type(input.Build(), "P1").Lines.SelectMany(l => l.Bars).Where(b => b.From == 2500);
            Assert.Equal(Enumerable.Repeat(7825d, 13), bars.Select(b => b.To - b.From));
        }

        // #1846. The last two laps used to start at 35,660 and 38,272, only 2,612 mm apart.
        [Theory]
        [InlineData(1, 2, 3, false)]
        [InlineData(1, 2, 3, true)]
        [InlineData(3, 2, 1, false)]
        [InlineData(3, 2, 1, true)]
        [InlineData(3, 2, 3, false)]
        [InlineData(3, 2, 3, true)]
        public void Final_bundle_laps_clear_each_other_in_every_place(int top, int middle, int bottom, bool round)
        {
            Input input = Pile(Blank, BundleLapStagger.OnePointThreeLaps, 0, 13700, 13 * top, 32, top,
                               13700, 30100, 13 * middle, 32, middle, 30100, 42500, 13 * bottom, 32, bottom);
            input.Preferences = Input.With(lapLong: Blank, addedStart: AddedBarsStart.AtZoneTop, projection: 40, roundAsCode: round);
            PileSchedule schedule = input.Build();
            var lines = Expect.Type(schedule, "P1").Lines;
            Assert.Equal(39, lines.Count);
            Assert.All(lines.SelectMany(l => l.Bars), bar => Assert.InRange(bar.To - bar.From, 1, 12000));
            var places = Laps(schedule).GroupBy(l => l.Below.Place).ToList();
            Assert.Equal(13, places.Count);
            foreach (var place in places)
            {
                var laps = place.ToList();
                Assert.True(laps.Count >= 8);
                if (bottom == 1 && !round)
                    Assert.Equal(new double[] { 2424, 5420, 8416, 15500, 18496, 25580, 28576, 38656 }, laps.Select(l => l.From));
                for (int i = 1; i < laps.Count; i++)
                {
                    CageLineLap upper = laps[i - 1], lower = laps[i];
                    double needed = upper.Length + 0.3 * Math.Max(upper.Length, lower.Length);
                    Assert.True(lower.From - upper.From >= needed - 1e-6,
                                $"{upper.From} to {lower.From}: {lower.From - upper.From} mm, need {needed} mm");
                }
            }
            Assert.DoesNotContain(schedule.Issues, i => i.RuleId == PileRules.BundleStaggerShort);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void First_cut_stays_within_stock_when_the_anchor_lap_gets_shorter(bool round)
        {
            Input input = Pile(Blank, BundleLapStagger.OnePointThreeLaps, 0, 5450, 8, 32, 1,
                               5450, 8000, 24, 32, 3, 8000, 17500, 16, 32, 2, 17500, 55000, 24, 32, 3);
            input.Preferences = Input.With(lapLong: Blank, addedStart: AddedBarsStart.AtZoneTop, projection: 40, roundAsCode: round);
            PileSchedule schedule = input.Build();
            var type = Expect.Type(schedule, "P1");
            Assert.Contains(type.Lines.SelectMany(l => l.Bars), bar => bar.From == 5450);
            Assert.All(type.Lines.SelectMany(l => l.Bars), bar => Assert.InRange(bar.To - bar.From, 1, 12000));
        }

        [Theory]
        [InlineData(false, "13700", "2496", "P1-05", "P1-07")]
        [InlineData(true, "5416", "2995.2", "P1-01", "P1-01")]
        public void Coincident_laps_use_the_longer_overlap_then_the_mark(bool equalLengths, string depth,
                                                                       string required, string upper, string lower)
        {
            Input input = equalLengths
                ? Pile(Blank, BundleLapStagger.OnePointThreeLaps, 0, 13700, 39, 32, 3,
                       13700, 30100, 26, 32, 2, 30100, 42500, 13, 32, 1)
                : Pile(Blank, BundleLapStagger.OnePointThreeLaps, 0, 13700, 26, 32, 2,
                       13700, 14500, 26, 20, 2, 14500, 42500, 13, 20, 1);
            input.Preferences = Input.With(stock: equalLengths ? 9000 : 12000, lapLong: Blank,
                                           addedStart: AddedBarsStart.AtZoneTop, projection: 40);
            Issue warning = Expect.Single(input.Build(), PileRules.BundleStaggerShort);
            Assert.Equal(depth, warning.Data["from"]);
            Assert.Equal(depth, warning.Data["to"]);
            Assert.Equal(required, warning.Data["required"]);
            Assert.Equal(upper, warning.Data["upper"]);
            Assert.Equal(lower, warning.Data["lower"]);
        }

        [Fact]
        public void Final_bundle_warning_reports_the_worst_nonzero_shortfall_once()
        {
            Input input = Pile(Blank, BundleLapStagger.OnePointThreeLaps, 0, 13700, 13, 32, 1,
                               13700, 30100, 26, 32, 2, 30100, 42500, 39, 32, 3);
            input.Preferences = Input.With(stock: 9000, lapLong: Blank, addedStart: AddedBarsStart.AtZoneTop, projection: 40);
            Issue warning = Expect.Single(input.Build(), PileRules.BundleStaggerShort);
            Assert.Equal("820", warning.Data["actual"]);
            Assert.Equal("2995.2", warning.Data["required"]);
            Assert.Equal("33736", warning.Data["from"]);
            Assert.Equal("34556", warning.Data["to"]);
            Assert.Equal("P1-02", warning.Data["upper"]);
            Assert.Equal("P1-03", warning.Data["lower"]);
        }

        [Fact]
        public void Final_bundle_stagger_shortfall_is_a_warning_and_keeps_the_bars()
        {
            Input input = Pile(Blank, BundleLapStagger.OnePointThreeLaps, 0, 30000, 24, 32, 3);
            input.Preferences = Input.With(stock: 9000, lapLong: Blank);
            PileSchedule schedule = input.Build();
            Assert.NotEmpty(Laps(schedule));
            Issue warning = Expect.Single(schedule, PileRules.BundleStaggerShort);
            Assert.Equal(IssueSeverity.Warning, warning.Severity);
            Assert.Empty(warning.Blocks);
            Assert.Equal("0", warning.Data["actual"]);
            Assert.Equal("2995.2", warning.Data["required"]);
        }

        [Theory]
        [InlineData(1, Blank, BundleLapStagger.OnePointThreeLaps, 1920)]
        [InlineData(2, Blank, BundleLapStagger.OnePointThreeLaps, 1920)]
        [InlineData(3, Blank, BundleLapStagger.OnePointThreeLaps, 2304)]
        [InlineData(1, Blank, BundleLapStagger.OneLap, 1920)]
        [InlineData(2, Blank, BundleLapStagger.OneLap, 1920)]
        [InlineData(3, Blank, BundleLapStagger.OneLap, 2304)]
        [InlineData(1, 40, BundleLapStagger.OneLap, 1280)]
        [InlineData(2, 40, BundleLapStagger.OneLap, 1280)]
        [InlineData(3, 40, BundleLapStagger.OnePointThreeLaps, 1280)]
        [InlineData(3, 40, BundleLapStagger.OneLap, 1280)]
        public void Only_a_blank_lap_of_three_bars_in_a_bundle_is_longer(int bundle, double typed, BundleLapStagger stagger, double lap)
        {
            List<CageLineLap> laps = Laps(Pile(typed, stagger, 0, 30000, 8 * bundle, 32, bundle).Build());

            Assert.NotEmpty(laps);
            Assert.All(laps, l => Assert.Equal(lap, l.To - l.From, 6));
            Assert.All(laps, l => Assert.Equal(32, l.Bar));     // each is known as the bar's lap, so it is labelled
            double apart = stagger == BundleLapStagger.OneLap ? lap : 1.3 * lap;
            foreach (IGrouping<int, CageLineLap> place in laps.GroupBy(l => l.Below.Place))
            {
                double[] tops = place.Select(l => l.From).ToArray();
                for (int i = 1; i < tops.Length; i++) Assert.True(tops[i] - tops[i - 1] >= apart - 0.01, tops[i - 1] + " to " + tops[i]);
            }
        }

        /// <summary>
        /// Bundles of three to 10,000, then pairs. The first bars lap from 9,696 to 12,000, partly in the bundles of three, so
        /// 2,304; every lap wholly below 10,000 is the pair's 1,920.
        /// </summary>
        [Fact]
        public void A_bar_that_goes_on_into_pairs_takes_the_longer_lap_only_beside_the_bundles_of_three()
        {
            List<CageLineLap> laps = Laps(Pile(Blank, BundleLapStagger.OneLap, 0, 10000, 24, 32, 3, 10000, 40000, 16, 32, 2).Build());

            Assert.Contains(laps, l => Math.Abs(l.From - 9696) < 0.01 && Math.Abs(l.To - 12000) < 0.01);
            Assert.All(laps, l => Assert.Equal(l.From < 10000 ? 2304 : 1920, l.To - l.From, 6));
            Assert.Contains(laps, l => l.From > 10000);
        }

        /// <summary>The added bars start one 2,304 lap above their zone, and those that stop run 2,304 past it.</summary>
        [Fact]
        public void The_bars_a_bundle_of_three_adds_and_ends_take_its_lap()
        {
            Input input = Pile(Blank, BundleLapStagger.OnePointThreeLaps, 0, 6000, 8, 32, 1, 6000, 12000, 24, 32, 3, 12000, 20000, 8, 32, 1);
            input.Preferences = new PilePreferences(12000, Blank, 48, 48, 100, addedBarsStart: AddedBarsStart.OneLapAbove, cover: 75, barsPastZoneChange: BarsPastZoneChange.OneLap,
                                                    maxLiftedCageLength: Input.AnyCage);
            BarPlacement added = Expect.Placed(Expect.Type(input.Build(), "P1"), BarRole.Longitudinal).Single(b => b.PerPile == 16);

            Assert.Equal(6000 - 2304, added.From, 6);
            Assert.Equal(12000 + 2304, added.To, 6);
        }

        /// <summary>B500 at f'c 30 laps an H40 81d, 3,240, under half a 7 m stock bar; in a bundle of three 3,888 is over it, which
        /// is refused by the lap alone, before the stagger is read.</summary>
        [Theory]
        [InlineData(1, false)]
        [InlineData(3, true)]
        public void K01_reads_the_longer_lap(int bundle, bool refused)
        {
            Input input = Pile(Blank, BundleLapStagger.OneLap, 0, 20000, 8 * bundle, 40, bundle);
            input.Preferences = Input.With(stock: 7000, lapLong: Blank, stagger: BundleLapStagger.OneLap, steel: "B500B");
            List<Issue> found = input.Build().Issues.Where(i => i.RuleId == PileRules.LapTooLong).ToList();

            Assert.Equal(refused, found.Count == 1);
            if (!refused) return;
            Assert.Equal("3888", found[0].Data["lap"]);
            Assert.False(found[0].Data.ContainsKey("stagger"));
        }

        [Theory]
        [InlineData(3, 40, BundleLapStagger.OneLap, true)]
        [InlineData(3, 71.9, BundleLapStagger.OneLap, true)]
        [InlineData(3, 72, BundleLapStagger.OneLap, false)]       // ACI's: typing it clears the Warning
        [InlineData(3, 40, BundleLapStagger.OnePointThreeLaps, false)]
        [InlineData(2, 40, BundleLapStagger.OneLap, false)]
        [InlineData(3, Blank, BundleLapStagger.OneLap, false)]
        public void A_typed_lap_shorter_than_ACI_asks_of_a_bundle_of_three_is_warned_with_One_lap(int bundle, double typed,
                                                                                                   BundleLapStagger stagger, bool warned)
        {
            PileSchedule schedule = Pile(typed, stagger, 0, 20000, 8 * bundle, 32, bundle).Build();
            List<Issue> found = schedule.Issues.Where(i => i.RuleId == PileRules.BundleLapShort).ToList();

            Assert.Equal(warned, found.Count == 1);
            Assert.NotEmpty(Expect.Bars(Expect.Type(schedule, "P1"), BarRole.Longitudinal));
            if (!warned) return;
            Assert.Equal(IssueSeverity.Warning, found[0].Severity);
            Assert.Empty(found[0].Blocks);
            Assert.Equal("2304", found[0].Data[BundleLapKeys.Asked]);
            Assert.Equal(new[] { PileTables.LapLongitudinal, PileTables.BundleLapStagger, PileTables.BarsPerBundle },
                         found[0].Cells.Select(c => c.Column));
        }

        /// <summary>
        /// ACI's lap is the one for the project's own steel: 72d is enough for 420, and B500 asks for 1.2 × 81 = 97.2, 3,110.4. Of
        /// two bars, the one that asks most in diameters is named: an H25 asks 97.2 too, an H16 1.2 × 65 = 78.
        /// </summary>
        [Fact]
        public void K10_reads_the_project_s_grades_and_names_the_bar_that_asks_most()
        {
            Input input = Pile(72, BundleLapStagger.OneLap, 0, 20000, 24, 32, 3);
            Assert.DoesNotContain(input.Build().Issues, i => i.RuleId == PileRules.BundleLapShort);
            input.Preferences = Input.With(lapLong: 72, stagger: BundleLapStagger.OneLap, steel: "B500B");
            Assert.Equal("3110.4", Expect.Single(input.Build(), PileRules.BundleLapShort).Data[BundleLapKeys.Asked]);

            input.Longitudinal = new List<LongitudinalZoneRow> { new LongitudinalZoneRow(0, "P1", 0, 10000, 24, 16, 3),
                                                                 new LongitudinalZoneRow(1, "P1", 10000, 20000, 24, 25, 3) };
            Assert.Equal("25", input.Build().Issues.Single(i => i.RuleId == PileRules.BundleLapShort).Data[BundleLapKeys.Bar]);
        }

        /// <summary>The third bars run one 2,304 lap past 9,000, to 11,304, so the first bars' lap from 9,696 to 12,000 stands beside them.</summary>
        [Fact]
        public void A_lap_beside_the_bars_that_run_on_past_a_bundle_of_three_is_the_longer_one()
        {
            Input input = Pile(Blank, BundleLapStagger.OnePointThreeLaps, 0, 2000, 8, 32, 1, 2000, 9000, 24, 32, 3, 9000, 20000, 8, 32, 1);
            input.Preferences = Input.With(lapLong: Blank, pastChange: BarsPastZoneChange.OneLap);

            Assert.Contains(Laps(input.Build()), l => Math.Abs(l.From - 9696) < 0.01 && Math.Abs(l.To - 12000) < 0.01);
        }

        /// <summary>
        /// An H40's lap is 2,400, and 2,880 beside a bundle of three. The change of size stands in single bars 1 or 2 m from the
        /// bundles, whose stopping or added bars reach it: 2,880 below 10,000 where the H40 runs down, above it where it runs up.
        /// </summary>
        [Theory]
        [InlineData(10000, 12880, new double[] { 0, 8000, 24, 40, 3, 8000, 10000, 8, 40, 1, 10000, 20000, 8, 32, 1 })]
        [InlineData(7120, 10000, new double[] { 0, 10000, 8, 32, 1, 10000, 11000, 8, 40, 1, 11000, 20000, 24, 40, 3 })]
        public void The_lap_at_a_size_change_beside_a_bundle_of_three_is_the_longer_one(double from, double to, double[] zones)
        {
            Input input = Pile(Blank, BundleLapStagger.OneLap, zones);
            input.Preferences = Input.With(lapLong: Blank, stagger: BundleLapStagger.OneLap, pastChange: BarsPastZoneChange.OneLap);

            Assert.Contains(Laps(input.Build()), l => Math.Abs(l.From - from) < 0.01 && Math.Abs(l.To - to) < 0.01 && l.Bar == 40);
        }

        /// <summary>B500's H32 asks for 97.2 bars, 3,110.4: three such laps, 9,331, do not fit a 12 m bar less a lap, 8,889.6.</summary>
        [Theory]
        [InlineData(null, 12000, "true")]
        [InlineData("B500B", 12000, "false")]
        [InlineData("B500B", 13000, "true")]
        public void K10_says_whether_the_stock_bars_can_take_the_lap_ACI_asks(string steel, double stock, string fits)
        {
            Input input = Pile(40, BundleLapStagger.OneLap, 0, 30000, 24, 32, 3);
            input.Preferences = Input.With(stock: stock, lapLong: 40, stagger: BundleLapStagger.OneLap, steel: steel);
            Assert.Equal(fits, Expect.Single(input.Build(), PileRules.BundleLapShort).Data[BundleLapKeys.Fits]);

            input.Preferences = Input.With(stock: stock, lapLong: Blank, stagger: BundleLapStagger.OneLap, steel: steel);
            Assert.Equal(fits == "false", input.Build().Issues.Any(i => i.RuleId == PileRules.LapTooLong));     // K-01 says the same
        }

        [Fact]
        public void Sheet_2_s_laps_note_gives_both_laps_where_only_some_bars_stand_in_bundles_of_three()
        {
            Assert.Equal(new[] { "LAPS: LONGITUDINAL 60d = 1,920 mm (H32), SPIRAL 60d = 720 mm (H12),",
                                 " LONGITUDINAL IN BUNDLES OF THREE 72d = 2,304 mm (H32)." },
                         Note(Pile(Blank, BundleLapStagger.OneLap, 0, 10000, 24, 32, 3, 10000, 30000, 8, 32, 1)));
            // On 20 m the single bars below do not lap each other: the only lap is the one beside the bundles, 2,304 mm (#2243).
            Assert.Equal(new[] { "LAPS: LONGITUDINAL IN BUNDLES OF THREE 72d = 2,304 mm (H32), SPIRAL 60d = 720 mm (H12)." },
                         Note(Pile(Blank, BundleLapStagger.OneLap, 0, 10000, 24, 32, 3, 10000, 20000, 8, 32, 1)));
            Assert.Equal(new[] { "LAPS: LONGITUDINAL IN BUNDLES OF THREE 72d = 2,304 mm (H32), SPIRAL 60d = 720 mm (H12)." },
                         Note(Pile(Blank, BundleLapStagger.OneLap, 0, 20000, 24, 32, 3)));
            Assert.Equal(new[] { "LAPS: LONGITUDINAL 40d = 1,280 mm (H32), SPIRAL 60d = 720 mm (H12)." },
                         Note(Pile(40, BundleLapStagger.OneLap, 0, 10000, 24, 32, 3, 10000, 20000, 8, 32, 1)));
        }

        private static string[] Note(Input input)
        {
            PileSchedule schedule = input.Build();
            List<string> lines = SheetNotes.Lines(Expect.Type(schedule, "P1"), input.Preferences, new string[0]).ToList();
            int at = lines.FindIndex(l => l.StartsWith("LAPS: ", StringComparison.Ordinal));
            return new[] { lines[at] }.Concat(lines.Skip(at + 1).TakeWhile(l => l.StartsWith(" ", StringComparison.Ordinal))).ToArray();
        }
    }
}
