using System;
using System.Globalization;
using System.Linq;
using mbi.rebarx.core;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    public class DecreasingBarSpacingTests
    {
        private static Input Book1(double minimum)
        {
            var input = new Input
            {
                Preferences = new PilePreferences(12000, 60, 60, 60, minimum, projection: 1700,
                    projectionUnit: ProjectionUnit.Millimetres, embedment: 100, bottomCover: 100, lapSections: LapSections.WhereNeeded)
            };
            input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, 25000, 14);
            input.Piles.Clear();
            input.Rings.Clear();
            input.Spiral[0] = new SpiralZoneRow(0, "P1", 0, 20100, 16, 150);
            input.Spiral.Add(new SpiralZoneRow(1, "P1", 20100, 25000, 12, 150));
            return input.WithLongitudinal(0, 20100, 26, 32, 20100, 25000, 13, 32);
        }

        [Fact]
        public void The_second_lap_measures_a_pair_beside_a_single_instead_of_two_pairs()
        {
            var schedule = Book1(100).Build();
            var type = Assert.Single(schedule.Types);
            Assert.Equal(19280, type.Laps.Last().SectionAt.Value);
            var warnings = schedule.Issues.Where(i => i.RuleId == PileRules.ClearSpacing && i.Data.ContainsKey("lap"))
                .OrderBy(i => double.Parse(i.Data["from"], CultureInfo.InvariantCulture)).ToArray();
            Assert.Equal(2, warnings.Length);
            Assert.Equal(30.90, double.Parse(warnings[0].Data["clear"], CultureInfo.InvariantCulture), 2);
            // 26 centres on R393. A pair takes half its contact angle off the step to a single.
            double gap = 786 * Math.Sin(Math.PI / 26 - Math.Asin(32.0 / 786) / 2) - 32;
            Assert.Equal(gap, double.Parse(warnings[1].Data["clear"], CultureInfo.InvariantCulture), 6);
        }

        [Fact]
        public void A_second_drop_selects_by_angle_when_the_middle_grid_has_gaps()
        {
            var input = new Input().WithLongitudinal(0, 4000, 16, 20, 4000, 8000, 12, 20, 8000, 12000, 8, 20);
            var type = Assert.Single(input.Build().Types);
            // The middle grid skips every fourth slot. Every second original slot still exists.
            for (int k = 0; k < 8; k++)
            {
                double angle = Math.PI / 2 - k * Math.PI / 4;
                Assert.Equal(angle, type.Layout.AngleAt(2000, k, 16), 9);
                Assert.Equal(angle, type.Layout.AngleAt(6000, k, 12), 9);
                Assert.Equal(angle, type.Layout.AngleAt(10000, k, 8), 9);
            }
            Assert.Equal(810 * Math.Sin(Math.PI / 8) - 20, type.Zones[2].ClearSpacing.Value, 8);
        }

        [Fact]
        public void A_repeated_count_after_a_run_on_does_not_reuse_the_first_drop()
        {
            var input = new Input { Preferences = Input.With(pastChange: BarsPastZoneChange.OneLap, addedStart: AddedBarsStart.AtZoneTop) }
                .WithLongitudinal(0, 2000, 26, 20, 2000, 4000, 15, 20, 4000, 6000, 6, 20,
                                  6000, 8000, 17, 20, 8000, 12000, 15, 20);
            var schedule = input.Build();
            var type = Assert.Single(schedule.Types);
            // At 8000 the two stops run on to 8800. Neither stretch uses the old 15-place grid.
            Assert.Equal(77.635, type.Zones[1].ClearSpacing.Value, 3);
            Assert.Equal(109.933137, type.Zones[4].ClearSpacing.Value, 6);
            Assert.DoesNotContain(schedule.Issues, i => i.RuleId == PileRules.ClearSpacing && i.Data["from"] == "8000");
        }

        [Fact]
        public void A_change_in_diameter_cannot_turn_an_expired_layout_into_a_collision()
        {
            var input = new Input { Preferences = Input.With(pastChange: BarsPastZoneChange.OneLap, addedStart: AddedBarsStart.AtZoneTop) }
                .WithLongitudinal(0, 2000, 26, 16, 2000, 4000, 15, 16, 4000, 6000, 6, 16,
                                  6000, 8000, 6, 40, 8000, 10000, 17, 40, 10000, 12000, 15, 40);
            input.Types[0] = new PileTypeRow(0, "P1", 535, 75, 12000, 2);
            var schedule = input.Build();
            var type = Assert.Single(schedule.Types);
            Assert.Equal(12.134, type.Zones[5].ClearSpacing.Value, 3);
            Assert.DoesNotContain(schedule.Issues, i => i.RuleId == PileRules.ClearSpacing && i.Severity == IssueSeverity.Error);
        }

        [Fact]
        public void Early_additions_can_skip_the_nominal_count_for_a_whole_zone()
        {
            var input = new Input { Preferences = Input.With(lapLong: 60, addedStart: AddedBarsStart.AtLowerCageStart, lifted: 12000) };
            input.Types[0] = new PileTypeRow(0, "P1", 900, 75, 18000, 1);
            input.Piles.Clear();
            input.Rings.Clear();
            input.Spiral[0] = new SpiralZoneRow(0, "P1", 0, 18000, 12, 150);
            input.WithLongitudinal(0, 3000, 20, 20, 3000, 6000, 12, 20, 6000, 11500, 6, 20,
                                   11500, 14000, 12, 20, 14000, 18000, 13, 20);
            var schedule = input.Build();
            var type = Assert.Single(schedule.Types);
            Assert.Equal(13, type.Lines.Count(l => l.Bars.Any(b => b.From < 12750 && b.To > 12750)));
            Assert.Equal(126.78565, type.Zones[3].ClearSpacing.Value, 5);
            Assert.DoesNotContain(schedule.Issues, i => i.RuleId == PileRules.ClearSpacing && i.Data["from"] == "11500");
        }

        [Fact]
        public void An_unequal_split_matches_the_lap_pairs_to_their_actual_places()
        {
            var input = Book1(100).WithLongitudinal(0, 20100, 26, 32, 20100, 25000, 12, 32);
            var check = Assert.Single(input.Build().Issues, i => i.RuleId == PileRules.ClearSpacing &&
                i.Data.ContainsKey("lap") && i.Data["from"] == "18460");
            // Twelve separate pairs, fourteen singles. Listing the stops first would put two pairs side by side.
            Assert.Equal(46.84, double.Parse(check.Data["clear"], CultureInfo.InvariantCulture), 2);
        }

        [Fact]
        public void A_limit_between_the_two_lap_gaps_flags_only_the_first_lap()
        {
            var schedule = Book1(40).Build();
            var warning = Assert.Single(schedule.Issues, i => i.RuleId == PileRules.ClearSpacing);
            Assert.Equal("8380", warning.Data["from"]);
        }
    }
}
