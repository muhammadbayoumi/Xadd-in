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
        private static Input Pile(int first, int next, AddedBarsStart start, LapSections lapSections = LapSections.None)
        {
            var input = new Input { Preferences = Input.With(lapLong: 60, addedStart: start, projection: 40, lifted: 12000, lapSections: lapSections) };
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

        [Theory]
        [InlineData(144.5, 0)]
        [InlineData(145, 2)]
        public void Uniform_pairs_and_stock_laps_check_the_gap_between_touching_bars(double minimum, int warnings)
        {
            // The 14 places each hold two H32s at the stock lap and again in the lower zone.
            // Measured on the DXF: 144.960145 mm between places (not the 144.280 mm width estimate).
            var input = Pile(14, 14, AddedBarsStart.AtZoneTop);
            input.Types[0] = new PileTypeRow(0, "P1", 1200, 100, 18000, 1);
            input.Preferences = new PilePreferences(12000, 60, 60, 40, minimum, projection: 40);
            input.WithLongitudinal(0, 6000, 14, 32, 6000, 12000, 14, 32, 12000, 18000, 28, 32);
            input.Longitudinal[2] = new LongitudinalZoneRow(2, "P1", 12000, 18000, 28, 32, 2);
            var schedule = input.Build();
            var checks = schedule.Issues.Where(i => i.RuleId == PileRules.ClearSpacing).ToList();
            Assert.Equal(warnings, checks.Count);
            Assert.Equal(144.960145, schedule.Types.Single().Zones[2].ClearSpacing.Value, 6);
            if (warnings == 0) return;
            Assert.Single(checks, i => i.Data.ContainsKey("lap"));
            Assert.Single(checks, i => i.Data.ContainsKey("bundle"));
            Assert.All(checks, i => Assert.Equal(144.960145, double.Parse(i.Data["clear"], CultureInfo.InvariantCulture), 6));
        }

        [Fact]
        public void A_lap_with_added_bars_checks_the_occupied_gaps()
        {
            var schedule = Pile(10, 14, AddedBarsStart.OneLapAbove).Build();
            var lap = Assert.Single(schedule.Issues, i => i.RuleId == PileRules.ClearSpacing && i.Data.ContainsKey("lap"));
            Assert.Equal(51.4, double.Parse(lap.Data["clear"], CultureInfo.InvariantCulture), 1);
        }

        [Fact]
        public void New_projects_leave_the_additional_lap_section_off()
        {
            var schedule = Pile(10, 14, AddedBarsStart.AtLowerCageStart).Build();
            Assert.Equal(LapSections.None, schedule.Preferences.LapSections);
            Assert.Null(Assert.Single(schedule.Types.Single().Laps).SectionAt);
            Assert.Single(schedule.Issues, i => i.RuleId == PileRules.ClearSpacing && i.Data.ContainsKey("lap"));
        }

        [Fact]
        public void Matching_uses_the_actual_lower_cage_and_never_moves_a_design_start_down()
        {
            var input = Pile(10, 14, AddedBarsStart.AtLowerCageStart, lapSections: LapSections.WhereNeeded);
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
        public void Bars_raised_to_the_joint_keep_their_angles_as_intermediate_places_fill_and_empty()
        {
            var input = Pile(10, 14, AddedBarsStart.AtLowerCageStart)
                .WithLongitudinal(0, 11000, 10, 32, 11000, 12000, 14, 32, 12000, 14000, 12, 32, 14000, 18000, 18, 32);
            var type = Assert.Single(input.Build().Types);
            int[] Keys(int depth) => type.Lines.SelectMany(l => l.Bars).Where(b => b.From < depth && b.To > depth)
                .Select(b => b.Place).Distinct().OrderBy(p => p).ToArray();
            var sparse = Keys(10500);
            Assert.Equal(Enumerable.Range(0, 18).Except(new[] { 12, 13 }), sparse);
            Assert.Equal(Enumerable.Range(0, 18), Keys(11500));
            Assert.Equal(sparse, Keys(13000));
            foreach (int key in sparse)
            {
                int index = Array.IndexOf(sparse, key);
                double angle = type.Layout.AngleAt(10500, index, sparse.Length);
                Assert.Equal(angle, type.Layout.AngleAt(11500, key, 18), 9);
                Assert.Equal(angle, type.Layout.AngleAt(13000, index, sparse.Length), 9);
            }
        }

        [Fact]
        public void Joined_additions_check_the_actual_bars_across_intermediate_zones()
        {
            var input = Pile(10, 14, AddedBarsStart.AtLowerCageStart)
                .WithLongitudinal(0, 11000, 10, 32, 11000, 14000, 14, 32, 14000, 18000, 18, 32);
            var schedule = input.Build();
            var type = schedule.Types.Single();
            Assert.Equal(14, type.LongitudinalZones[1].Count);
            Assert.Equal(18, type.Lines.Count(l => l.Bars.Any(b => b.From < 12500 && b.To > 12500)));
            Assert.Equal(83.1, type.Zones[1].ClearSpacing.Value, 1);
            Assert.Contains(schedule.Issues, i => i.RuleId == PileRules.ClearSpacing && i.Data["from"] == "11000"
                && i.Data["to"] == "14000" && i.Data["count"] == "18");
        }

        [Fact]
        public void Matching_checks_the_extra_length_outside_the_joint_before_the_zone_top()
        {
            var schedule = Pile(10, 14, AddedBarsStart.AtLowerCageStart)
                .WithLongitudinal(0, 15000, 10, 32, 15000, 18000, 14, 32).Build();
            Assert.Contains(schedule.Issues, i => i.RuleId == PileRules.ClearSpacing && i.Data["from"] == "10720"
                && i.Data["to"] == "15000" && !i.Data.ContainsKey("lap"));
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
            var outside = checks.Where(i => !i.Data.ContainsKey("lap")).ToArray();
            Assert.Equal(new[] { "8080", "10000" }, outside.Select(i => i.Data["from"]));
            Assert.All(outside, i => Assert.Equal("100", i.Data["minimum"]));
            Assert.Equal("80", Assert.Single(checks, i => i.Data.ContainsKey("lap")).Data["minimum"]);
        }
    }
}
