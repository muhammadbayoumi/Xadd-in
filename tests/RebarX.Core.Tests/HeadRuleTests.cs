using System;
using System.Linq;
using mbi.rebarx.core;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// The first ring and the first spiral turn sit 75 mm below the pile head (#1561 -7965409129, ACI MNL-66(20), FND-150
    /// item 9), while the zones stay typed from 0 and Z-01 checks them from the head.
    /// </summary>
    public class HeadRuleTests
    {
        private static PileTypeSchedule P1(Input input)
        {
            PileSchedule schedule = input.Build();
            Expect.Consistent(schedule);
            Assert.DoesNotContain(schedule.Issues, i => i.Severity == IssueSeverity.Error);
            return Expect.Type(schedule, "P1");
        }

        private static Input Zones(RingDistribution rings, double[] spiral, double[] ring)
        {
            var input = new Input { Preferences = Input.With(rings: rings, roundAsCode: false) };
            input.Types[0] = new PileTypeRow(0, "P1", 1200, 75, 18000, 2);
            input.WithLongitudinal(0, 18000, 20, 25);
            input.Piles.Clear();
            input.Spiral.Clear();
            for (int i = 0; i < spiral.Length / 3; i++)
                input.Spiral.Add(new SpiralZoneRow(i, "P1", spiral[3 * i], spiral[3 * i + 1], 12, spiral[3 * i + 2]));
            input.Rings.Clear();
            for (int i = 0; i < ring.Length / 3; i++)
                input.Rings.Add(new RingZoneRow(i, "P1", ring[3 * i], ring[3 * i + 1], 20, ring[3 * i + 2]));
            return input;
        }

        private static double[] Levels(PileTypeSchedule type) => type.Rings.Select(r => r.At).ToArray();

        [Fact]
        public void The_distance_is_75_mm() => Assert.Equal(75, PilePreferences.FirstTransverseBelowHead);

        [Fact]
        public void The_first_ring_is_75_below_the_head_the_next_at_its_spacing_and_the_bottom_ring_stays()
        {
            PileTypeSchedule type = P1(Zones(RingDistribution.FromTopWithBottomRing, new[] { 0.0, 18000, 150 }, new[] { 0.0, 18000, 2000 }));
            Assert.Equal(new[] { 75.0, 2075, 4075, 6075, 8075, 10075, 12075, 14075, 16075, 18000 }, Levels(type));
        }

        [Fact]
        public void Even_rings_are_spread_between_75_and_the_zones_bottom()
        {
            PileTypeSchedule type = P1(Zones(RingDistribution.EvenWithBothEnds, new[] { 0.0, 18000, 150 }, new[] { 0.0, 18000, 5975 }));
            Assert.Equal(new[] { 75.0, 6050, 12025, 18000 }, Levels(type));
        }

        [Fact]
        public void Rings_from_the_top_alone_start_at_75()
        {
            PileTypeSchedule type = P1(Zones(RingDistribution.FromTop, new[] { 0.0, 18000, 150 }, new[] { 0.0, 18000, 6000 }));
            Assert.Equal(new[] { 75.0, 6075, 12075 }, Levels(type));
        }

        [Fact]
        public void The_first_spiral_zone_starts_at_75_and_loses_the_turns_above_it_and_the_next_zone_does_not_move()
        {
            PileTypeSchedule type = P1(Zones(RingDistribution.FromTop, new[] { 0.0, 3000, 100, 3000, 18000, 150 }, new[] { 0.0, 18000, 2000 }));
            // The second zone's turns are its own 100, its end's 1.5 and its lap with the first, 60 x 12 mm of bar (#1214).
            Assert.Equal(new[] { 2925 / 100.0 + 1.5, Math.Round(15000 / 150.0 + 1.5 + 720 / BarCutting.HelixTurn(1038, 150), 9) },
                         type.Zones.Where(z => z.Table == PileTables.Spiral).Select(z => Math.Round(z.Turns.Value, 9)));
            Assert.Equal(new[] { (75.0, 3000.0), (3000.0, 18000.0) },
                         type.Bars.Where(b => b.Role == BarRole.Spiral).Select(b => (b.From, b.To)).Distinct());
            Assert.Equal(new[] { 0.0, 3000 }, type.SpiralZones.Select(z => z.From));     // the zones stay as typed
        }

        [Theory]
        [InlineData(40.0)]
        [InlineData(75.0)]
        public void A_first_zone_that_ends_in_the_top_75_makes_no_turn_and_the_next_zone_takes_the_end(double end)
        {
            PileTypeSchedule type = P1(Zones(RingDistribution.FromTop, new[] { 0.0, end, 100, end, 18000, 150 }, new[] { 0.0, end, 1000, end, 18000, 2000 }));
            CageZone[] spiral = type.Zones.Where(z => z.Table == PileTables.Spiral).ToArray();
            Assert.Equal((0.0, 0.0, 0), (spiral[0].Turns.Value, spiral[0].SpiralLength.Value, spiral[0].Marks.Count));
            Assert.Equal((18000 - 75) / 150.0 + 3, spiral[1].Turns.Value, 9);     // both ends' extra turns
            // One ring at 75 whichever zone holds it: a ring on a boundary is the zone above's.
            Assert.Equal(new[] { 75.0, 2075, 4075, 6075, 8075, 10075, 12075, 14075, 16075 }, Levels(type));
        }

        [Fact]
        public void A_zone_typed_from_75_is_still_a_gap_at_the_head()
        {
            PileSchedule schedule = Zones(RingDistribution.FromTop, new[] { 75.0, 18000, 150 }, new[] { 0.0, 18000, 2000 }).Build();
            Assert.Contains(schedule.Issues, i => i.RuleId == PileRules.ZonesDoNotCover && i.Severity == IssueSeverity.Error);
        }
    }
}
