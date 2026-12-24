using System;
using System.Globalization;
using System.Linq;
using mbi.rebarx.core;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    public class AddedBarSpacingTests
    {
        private static Input Pile(int first, int next, AddedBarsStart start)
        {
            var input = new Input { Preferences = Input.With(lapLong: 60, addedStart: start, projection: 40, lifted: 12000) };
            input.Piles.Clear();
            input.Types[0] = new PileTypeRow(0, "P1", 1000, 100, 18000, 1);
            input.Spiral[0] = new SpiralZoneRow(0, "P1", 0, 18000, 16, 150);
            input.Rings[0] = new RingZoneRow(0, "P1", 0, 18000, 20, 2000);
            return input.WithLongitudinal(0, 10000, first, 32, 10000, 18000, next, 32);
        }

        [Theory]
        [InlineData(10, 14, AddedBarsStart.OneLapAbove, 83.1)]
        [InlineData(10, 14, AddedBarsStart.AtZoneTop, 83.1)]
        [InlineData(13, 20, AddedBarsStart.AtZoneTop, 56.7)]
        [InlineData(10, 20, AddedBarsStart.AtZoneTop, 83.1)]
        [InlineData(10, 21, AddedBarsStart.AtZoneTop, 44.9)]
        public void The_zone_reports_the_smallest_gap_beside_an_inserted_bar(int first, int next, AddedBarsStart start, double gap)
        {
            var schedule = Pile(first, next, start).Build();
            var type = schedule.Types.Single();
            Assert.Equal(gap, type.Zones[1].ClearSpacing.Value, 1);
            var zone = Assert.Single(schedule.Issues, i => i.RuleId == PileRules.ClearSpacing
                && !i.Data.ContainsKey("lap") && i.Data["from"] == "10000");
            Assert.Equal(IssueSeverity.Warning, zone.Severity);
            Assert.Equal(gap, double.Parse(zone.Data["clear"], CultureInfo.InvariantCulture), 1);
            Assert.Equal(next, type.Lines.Count);
        }

        [Fact]
        public void A_lap_with_added_bars_checks_the_occupied_gaps()
        {
            var schedule = Pile(10, 14, AddedBarsStart.OneLapAbove).Build();
            var lap = Assert.Single(schedule.Issues, i => i.RuleId == PileRules.ClearSpacing && i.Data.ContainsKey("lap"));
            Assert.Equal(51.4, double.Parse(lap.Data["clear"], CultureInfo.InvariantCulture), 1);
        }

        [Fact]
        public void Matching_uses_the_actual_lower_cage_and_never_moves_a_design_start_down()
        {
            var input = Pile(10, 14, AddedBarsStart.AtLowerCageStart);
            var type = input.Build().Types.Single();
            Assert.All(type.Lines.Skip(10), line => Assert.Equal(8800, Assert.Single(line.Bars).From));
            Assert.Equal(9760, Assert.Single(type.Laps).SectionAt.Value);
            Assert.Equal(83.1, type.Zones[1].ClearSpacing.Value, 1);

            // A different projection moves the joint. A single lift has no lower cage.
            input.Preferences = Input.With(lapLong: 60, addedStart: AddedBarsStart.AtLowerCageStart, projection: 30, lifted: 12000);
            Assert.All(input.Build().Types.Single().Lines.Skip(10), line => Assert.Equal(9120, Assert.Single(line.Bars).From));
            input.Preferences = Input.With(lapLong: 60, addedStart: AddedBarsStart.AtLowerCageStart, projection: 40);
            Assert.All(input.Build().Types.Single().Lines.Skip(10), line => Assert.Equal(10000, Assert.Single(line.Bars).From));
        }

        [Fact]
        public void Matching_never_bridges_a_previous_stop_with_a_partial_lap()
        {
            var input = Pile(10, 14, AddedBarsStart.AtLowerCageStart)
                .WithLongitudinal(0, 7800, 14, 32, 7800, 10000, 10, 32, 10000, 18000, 14, 32);
            var type = input.Build().Types.Single();
            Assert.All(type.Lines.Skip(10), line =>
            {
                Assert.Equal(7800, line.Bars.First().To);
                Assert.Equal(10000, line.Bars.Last().From);
            });
        }

        [Fact]
        public void A_second_increase_uses_the_remaining_wide_gaps()
        {
            var input = Pile(10, 14, AddedBarsStart.AtZoneTop);
            input.WithLongitudinal(0, 6000, 10, 32, 6000, 12000, 14, 32, 12000, 18000, 18, 32);
            var type = input.Build().Types.Single();
            Assert.Equal(83.1, type.Zones[1].ClearSpacing.Value, 1);
            Assert.Equal(83.1, type.Zones[2].ClearSpacing.Value, 1);
        }

        [Fact]
        public void A_known_small_aggregate_changes_only_the_lap_limit()
        {
            var input = Pile(10, 14, AddedBarsStart.OneLapAbove);
            input.Preferences = new PilePreferences(12000, 60, 60, 40, 100, addedBarsStart: AddedBarsStart.OneLapAbove,
                                                   projection: 40, maxLiftedCageLength: 12000, maxAggregateSize: 20);
            var checks = input.Build().Issues.Where(i => i.RuleId == PileRules.ClearSpacing).ToList();
            Assert.Equal("100", Assert.Single(checks, i => !i.Data.ContainsKey("lap")).Data["minimum"]);
            Assert.Equal("80", Assert.Single(checks, i => i.Data.ContainsKey("lap")).Data["minimum"]);
        }
    }
}
