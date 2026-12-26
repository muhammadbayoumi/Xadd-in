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
                    projectionUnit: ProjectionUnit.Millimetres, embedment: 100, bottomCover: 100)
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
        public void A_limit_between_the_two_lap_gaps_flags_only_the_first_lap()
        {
            var schedule = Book1(40).Build();
            var warning = Assert.Single(schedule.Issues, i => i.RuleId == PileRules.ClearSpacing);
            Assert.Equal("8380", warning.Data["from"]);
        }
    }
}
