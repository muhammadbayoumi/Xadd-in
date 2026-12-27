using System;
using System.Linq;
using mbi.rebarx.core;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    public class ShortZoneTests
    {
        private static Input Pile(double height, AddedBarsStart start, double lift = Input.AnyCage, int back = 20)
        {
            var input = new Input { Preferences = Input.With(addedStart: start, lifted: lift) };
            input.Types[0] = new PileTypeRow(0, "P1", 1200, 100, 18000, 1);
            input.Spiral[0] = new SpiralZoneRow(0, "P1", 0, 18000, 12, 150);
            input.Rings[0] = new RingZoneRow(0, "P1", 0, 18000, 20, 2000);
            input.Piles.Clear();
            return input.WithLongitudinal(0, 6000, 20, 25, 6000, 6000 + height, 10, 25, 6000 + height, 18000, back, 25);
        }

        [Fact]
        public void A_half_lap_is_not_a_splice()
        {
            // #1618. With the old setting a second run would start at 5500 and overlap the first by only 500.
            PileTypeSchedule type = Pile(500, AddedBarsStart.OneLapAbove).Build().Types.Single();
            Assert.Equal(new[] { (11000d, 12000d) }, type.Laps.Select(l => (l.From, l.To)));
            Assert.All(type.Lines, line => Assert.Equal(2, line.Bars.Count));
        }

        // #1511. Height, start, continuous, pieces and mass for a single lift and for two lifts.
        [Theory]
        [InlineData(500, AddedBarsStart.AtZoneTop, true, 40, 1464.3, 40, 1464.3)]
        [InlineData(500, AddedBarsStart.OneLapAbove, true, 40, 1464.3, 40, 1464.3)]
        [InlineData(1000, AddedBarsStart.AtZoneTop, false, 40, 1387.2, 50, 1425.7)]
        [InlineData(1000, AddedBarsStart.OneLapAbove, true, 40, 1464.3, 40, 1464.3)]
        [InlineData(1500, AddedBarsStart.AtZoneTop, false, 40, 1367.9, 50, 1406.5)]
        [InlineData(1500, AddedBarsStart.OneLapAbove, true, 40, 1464.3, 40, 1464.3)]
        [InlineData(2000, AddedBarsStart.OneLapAbove, false, 40, 1387.2, 50, 1425.7)]
        public void A_line_returns_within_one_lap_of_the_actual_end(int height, AddedBarsStart start, bool continuous,
                                                                   int pieces, double kg, int splitPieces, double splitKg)
        {
            foreach (bool split in new[] { false, true })
            {
                Input input = Pile(height, start, split ? 12000 : Input.AnyCage);
                PileSchedule schedule = input.Build();
                PileTypeSchedule type = schedule.Types.Single();
                var bars = Expect.Bars(type, BarRole.Longitudinal);
                Assert.Equal(split ? 2 : 1, type.Cages.Count);
                Assert.Equal(split ? splitPieces : pieces, bars.Sum(b => b.PerPile));
                Assert.Equal(split ? splitKg : kg, bars.Sum(b => b.KgEach * b.PerPile), 1);
                Assert.Equal(10, input.Longitudinal[1].Count);
                var notices = schedule.Issues.Where(i => i.RuleId == PileRules.BarsContinue);
                if (!continuous)
                {
                    Assert.Empty(notices);
                    continue;
                }
                Issue notice = Assert.Single(notices);
                Assert.Equal(IssueSeverity.Warning, notice.Severity);
                Assert.Empty(notice.Blocks);
                Assert.Equal(("10", "20"), (notice.Data["typed"], notice.Data["actual"]));
                Expect.Cell(notice.Cells.Single(), PileTables.Longitudinal, 1, PileTables.Count);
                Assert.Equal(type.Zones[0].ClearSpacing, type.Zones[1].ClearSpacing);
            }
        }

        [Fact]
        public void An_added_bar_starting_inside_a_joint_belongs_to_the_lower_cage()
        {
            var input = Pile(500, AddedBarsStart.AtZoneTop, 12000);
            input.WithLongitudinal(0, 11500, 10, 25, 11500, 18000, 20, 25);
            var type = input.Build().Types.Single();
            Assert.Equal(2, type.Cages.Count);
            var added = type.Lines.Skip(10).ToList();
            Assert.Equal(10, added.Count);
            Assert.All(added, line =>
            {
                var bar = Assert.Single(line.Bars);
                Assert.Equal((11500d, 18000d), (bar.From, bar.To));
            });
        }

        [Theory]
        [InlineData(AddedBarsStart.AtZoneTop, 18000, 7000, Input.AnyCage, 30, 1213.8)]
        [InlineData(AddedBarsStart.AtZoneTop, 18000, 7000, 12000, 40, 1271.6)]
        [InlineData(AddedBarsStart.OneLapAbove, 18000, 7000, Input.AnyCage, 40, 1329.4)]
        [InlineData(AddedBarsStart.OneLapAbove, 18000, 7000, 12000, 40, 1329.4)]
        [InlineData(AddedBarsStart.AtZoneTop, 20000, 6000, 12000, 40, 1464.3)]
        [InlineData(AddedBarsStart.OneLapAbove, 20000, 6000, 12000, 40, 1522.1)]
        public void Added_bars_respect_the_lift_limit(AddedBarsStart start, int cage, int change, double limit, int count, double kg)
        {
            var input = new Input { Preferences = Input.With(lapLong: 60, addedStart: start, projection: 40, lifted: limit) };
            input.Types[0] = new PileTypeRow(0, "P1", 1200, 100, cage, 1);
            input.Spiral[0] = new SpiralZoneRow(0, "P1", 0, cage, 12, 150);
            input.Rings[0] = new RingZoneRow(0, "P1", 0, cage, 20, 2000);
            input.Piles.Clear();
            input.WithLongitudinal(0, change, 10, 25, change, cage, 20, 25);
            var type = input.Build().Types.Single();
            var bars = Expect.Bars(type, BarRole.Longitudinal);
            Assert.Equal(count, bars.Sum(b => b.PerPile));
            Assert.Equal(kg, bars.Sum(b => b.KgEach * b.PerPile), 1);
            if (limit == 12000)
                Assert.All(type.Lines, line =>
                {
                    var lap = Assert.Single(line.Laps);
                    Assert.Equal((9500d, 11000d), (lap.From, lap.To));
                });
        }

        [Fact]
        public void Only_the_five_returning_bars_continue_and_the_fifteen_keep_their_positions()
        {
            var input = Pile(500, AddedBarsStart.AtZoneTop, back: 15);
            var schedule = input.Build();
            var type = schedule.Types.Single();
            Assert.Equal("15", Expect.Single(schedule, PileRules.BarsContinue).Data["actual"]);
            Assert.Equal(5, type.Lines.Count(l => l.Bars.Last().To == 6000));
            Assert.Equal(15, type.Lines.Count(l => l.Bars.First().To == 12000));
            // Fifteen of the twenty positions continue. Neighbours one original step apart set the minimum.
            Assert.Equal((1200 - 200 - 24 - 25) * Math.Sin(Math.PI / 20) - 25, type.Zones[1].ClearSpacing.Value, 8);
        }

        [Fact]
        public void Larger_bars_run_through_with_one_notice_for_size_and_count()
        {
            var input = Pile(500, AddedBarsStart.AtZoneTop);
            input.Longitudinal[1] = new LongitudinalZoneRow(1, "P1", 6000, 6500, 10, 20);
            var schedule = input.Build();
            var laid = schedule.Types.Single().LongitudinalZones[1];
            Assert.Equal(25, laid.Bar);
            Assert.Equal(20, laid.Count);
            Assert.Equal(20, input.Longitudinal[1].Bar);
            Assert.Equal(10, input.Longitudinal[1].Count);
            Issue notice = Expect.Single(schedule, PileRules.BarsContinue);
            Assert.Equal(IssueSeverity.Warning, notice.Severity);
            Assert.Empty(notice.Blocks);
            Assert.Equal(("10", "20"), (notice.Data["typed"], notice.Data["actual"]));
            Assert.Equal(("20", "25"), (notice.Data["typedBar"], notice.Data["bar"]));
            Expect.Cell(notice.Cells.Single(), PileTables.Longitudinal, 1, PileTables.Bar);
        }

        [Fact]
        public void A_size_change_after_the_short_zone_prevents_continuation()
        {
            var input = Pile(500, AddedBarsStart.AtZoneTop);
            input.Longitudinal[2] = new LongitudinalZoneRow(2, "P1", 6500, 18000, 20, 20);
            var schedule = input.Build();
            Assert.DoesNotContain(schedule.Issues, i => i.RuleId == PileRules.BarsContinue);
            Assert.Equal(10, schedule.Types.Single().LongitudinalZones[1].Count);
        }

        [Theory]
        [InlineData(1000, false)]  // 7000 to 8000, exactly one lap apart
        [InlineData(1001, true)]
        [InlineData(2500, true)]   // #1583's former 500 mm overlap
        [InlineData(2999, true)]
        [InlineData(3000, false)]  // 8000 to 9000, exactly a full overlap
        public void Both_boundaries_use_the_typed_extension(int extension, bool continues)
        {
            var input = Pile(3000, AddedBarsStart.OneLapAbove);
            input.Preferences = Input.With(addedStart: AddedBarsStart.OneLapAbove, pastChange: BarsPastZoneChange.TypedLength,
                                           pastChangeLength: extension);
            var result = input.Build();
            Assert.Equal(continues, result.Issues.Any(i => i.RuleId == PileRules.BarsContinue));
            Assert.Equal(continues ? 20 : 10, result.Types.Single().LongitudinalZones[1].Count);
        }

        [Fact]
        public void A_line_can_pass_through_two_short_zones_without_hiding_a_neighbours_full_lap()
        {
            // One lap above and one lap past. Lines 10-14 overlap by a full lap, lines 15-19 by only 500.
            var input = Pile(1500, AddedBarsStart.OneLapAbove);
            input.Preferences = Input.With(addedStart: AddedBarsStart.OneLapAbove, pastChange: BarsPastZoneChange.OneLap);
            input.WithLongitudinal(0, 6000, 20, 25, 6000, 6500, 15, 25, 6500, 7500, 10, 25, 7500, 18000, 20, 25);
            var result = input.Build();
            var type = result.Types.Single();
            Assert.Equal(new[] { 20d, 20d, 15d, 20d }, type.LongitudinalZones.Select(z => z.Count));
            Assert.Equal(2, result.Issues.Count(i => i.RuleId == PileRules.BarsContinue));
            Assert.Equal(5, type.Lines.Count(l => l.Bars.First().To == 7500));
            Assert.Equal(15, type.Lines.Count(l => l.Bars.First().To == 12000));
        }

        [Fact]
        public void The_third_bar_stays_in_its_bundle_and_keeps_its_stagger()
        {
            // #1716. Compare with the unbroken bundle, including all stock cuts.
            Input input = Pile(1300, AddedBarsStart.OneLapAbove);
            input.Preferences = Input.With(lapLong: 50, addedStart: AddedBarsStart.OneLapAbove, stagger: BundleLapStagger.OneLap);
            input.Types[0] = new PileTypeRow(0, "P1", 1600, 100, 23700, 1);
            input.Spiral[0] = new SpiralZoneRow(0, "P1", 0, 23700, 12, 150);
            input.Rings[0] = new RingZoneRow(0, "P1", 0, 23700, 20, 2000);
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 10200, 39, 32, 3);
            input.Longitudinal[1] = new LongitudinalZoneRow(1, "P1", 10200, 11500, 26, 32, 2);
            input.Longitudinal[2] = new LongitudinalZoneRow(2, "P1", 11500, 23700, 39, 32, 3);
            var actual = input.Build();
            input.Longitudinal[1] = new LongitudinalZoneRow(1, "P1", 10200, 11500, 39, 32, 3);
            var expected = input.Build();
            var type = actual.Types.Single();
            Assert.Equal(3, type.LongitudinalZones[1].BarsPerBundle);
            Assert.Equal(expected.Types[0].Lines.SelectMany(l => l.Bars.Select(b => (b.From, b.To, b.Mark))),
                         type.Lines.SelectMany(l => l.Bars.Select(b => (b.From, b.To, b.Mark))));
            Assert.Equal("39", Expect.Single(actual, PileRules.BarsContinue).Data["actual"]);
        }
    }
}
