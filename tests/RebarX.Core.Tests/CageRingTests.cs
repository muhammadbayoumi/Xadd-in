using System;
using System.Collections.Generic;
using System.Linq;
using mbi.rebarx.core;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>The rings and sorted zone rows a <see cref="PileTypeSchedule"/> carries for the drawing.</summary>
    public class CageRingTests
    {
        [Fact]
        public void The_rings_stand_at_their_spacing_and_one_at_the_bottom()
        {
            var input = new Input();

            PileSchedule schedule = input.Build();

            Assert.Empty(schedule.Issues);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            ExpectRings(p1.Rings,
                        ("P1-04", 75, 16, 774),
                        ("P1-04", 2575, 16, 774),
                        ("P1-04", 5075, 16, 774),
                        ("P1-04", 7575, 16, 774),
                        ("P1-04", 10075, 16, 774),
                        ("P1-04", 12000, 16, 774));
            MatchesSchedule(p1);
        }

        [Fact]
        public void Rings_inside_the_larger_bar_are_cut_smaller()
        {
            var input = new Input().WithLongitudinal(0, 6000, 16, 25, 6000, 12000, 16, 20);

            PileSchedule schedule = input.Build();

            Assert.Empty(schedule.Issues);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            ExpectRings(p1.Rings,
                        ("P1-05", 75, 16, 764),
                        ("P1-05", 2575, 16, 764),
                        ("P1-05", 5075, 16, 764),
                        ("P1-06", 7575, 16, 774),
                        ("P1-06", 10075, 16, 774),
                        ("P1-06", 12000, 16, 774));
            MatchesSchedule(p1);
        }

        [Fact]
        public void A_ring_on_a_zone_boundary_belongs_to_the_zone_above()
        {
            var input = new Input
            {
                Rings = new List<RingZoneRow>
                {
                    new RingZoneRow(0, "P1", 0, 6000, 16, 2500),
                    new RingZoneRow(1, "P1", 6000, 12000, 16, 2500),
                },
            };

            PileSchedule schedule = input.Build();

            Assert.Empty(schedule.Issues);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            ExpectRings(p1.Rings,
                        ("P1-04", 75, 16, 774),
                        ("P1-04", 2575, 16, 774),
                        ("P1-04", 5075, 16, 774),
                        ("P1-04", 6000, 16, 774),
                        ("P1-05", 8500, 16, 774),
                        ("P1-05", 11000, 16, 774),
                        ("P1-05", 12000, 16, 774));
            MatchesSchedule(p1);
        }

        [Fact]
        public void Rings_of_each_ring_zone_take_its_own_bar()
        {
            var input = new Input
            {
                Rings = new List<RingZoneRow>
                {
                    new RingZoneRow(0, "P1", 0, 6000, 16, 2500),        // 75, 2575, 5075, 6000
                    new RingZoneRow(1, "P1", 6000, 12000, 12, 2000),    // 8000, 10000, 12000
                },
            };

            PileSchedule schedule = input.Build();

            Assert.Empty(schedule.Issues);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            // 830 - 2 x 20 - 16 = 774; 830 - 2 x 20 - 12 = 778.
            ExpectRings(p1.Rings,
                        ("P1-04", 75, 16, 774),
                        ("P1-04", 2575, 16, 774),
                        ("P1-04", 5075, 16, 774),
                        ("P1-04", 6000, 16, 774),
                        ("P1-05", 8000, 12, 778),
                        ("P1-05", 10000, 12, 778),
                        ("P1-05", 12000, 12, 778));
            MatchesSchedule(p1);
        }

        [Fact]
        public void Blocked_rings_have_no_rings()
        {
            var input = new Input();
            input.Rings[0] = new RingZoneRow(0, "P1", 0, 12000, 16, 0);     // a spacing of 0 places none

            PileSchedule schedule = input.Build();

            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.True(p1.IsBlocked(BarRole.Ring));
            Assert.Empty(p1.Rings);
        }

        [Fact]
        public void A_type_without_ring_zones_has_no_rings()
        {
            var input = new Input { Rings = new List<RingZoneRow>() };

            PileSchedule schedule = input.Build();

            Assert.Empty(schedule.Issues);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Empty(p1.Rings);
            Assert.Empty(p1.RingZones);
        }

        [Fact]
        public void Each_type_has_its_own_zones_sorted()
        {
            var longP1Bottom = new LongitudinalZoneRow(0, "P1", 6000, 12000, 16, 20);
            var longP2 = new LongitudinalZoneRow(1, " p2", 0, 12000, 16, 20);
            var longP1Top = new LongitudinalZoneRow(2, "P1", 0, 6000, 16, 20);
            var spiralP1 = new SpiralZoneRow(0, "P1", 0, 12000, 10, 150);
            var spiralP2 = new SpiralZoneRow(1, "P2", 0, 12000, 10, 150);
            var ringP1 = new RingZoneRow(0, "P1", 0, 12000, 16, 2500);
            var ringP2 = new RingZoneRow(1, "P2", 0, 12000, 16, 2500);
            var input = new Input
            {
                Types = new List<PileTypeRow>
                {
                    new PileTypeRow(0, "P1", 1000, 75, 12000, 2),
                    new PileTypeRow(1, "P2", 1000, 75, 12000, 2),
                },
                Longitudinal = new List<LongitudinalZoneRow> { longP1Bottom, longP2, longP1Top },
                Spiral = new List<SpiralZoneRow> { spiralP1, spiralP2 },
                Rings = new List<RingZoneRow> { ringP1, ringP2 },
                Piles = new List<PileRow>
                {
                    new PileRow(0, "A1", "P1", 1000.0, 2000.0, -2.5, -14.575),
                    new PileRow(1, "A2", "P1", 1003.6, 2000.0, -2.5, -14.575),
                    new PileRow(2, "B1", "P2", 1010.0, 2000.0, -2.5, -14.575),
                    new PileRow(3, "B2", "P2", 1013.6, 2000.0, -2.5, -14.575),
                },
            };

            PileSchedule schedule = input.Build();

            Assert.Empty(schedule.Issues);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            PileTypeSchedule p2 = Expect.Type(schedule, "P2");
            Assert.Equal(2, p1.LongitudinalZones.Count);
            Assert.Same(longP1Top, p1.LongitudinalZones[0]);
            Assert.Same(longP1Bottom, p1.LongitudinalZones[1]);
            Assert.Single(p2.LongitudinalZones);
            Assert.Same(longP2, p2.LongitudinalZones[0]);
            Assert.Single(p1.SpiralZones);
            Assert.Same(spiralP1, p1.SpiralZones[0]);
            Assert.Single(p2.SpiralZones);
            Assert.Same(spiralP2, p2.SpiralZones[0]);
            Assert.Single(p1.RingZones);
            Assert.Same(ringP1, p1.RingZones[0]);
            Assert.Single(p2.RingZones);
            Assert.Same(ringP2, p2.RingZones[0]);
        }

        [Fact]
        public void Spiral_and_ring_zones_given_bottom_first_are_listed_top_down()
        {
            var spiralBottom = new SpiralZoneRow(0, "P1", 6000, 12000, 10, 150);
            var spiralTop = new SpiralZoneRow(1, "P1", 0, 6000, 10, 100);
            var ringBottom = new RingZoneRow(0, "P1", 6000, 12000, 16, 2500);
            var ringTop = new RingZoneRow(1, "P1", 0, 6000, 16, 2500);
            var input = new Input
            {
                Spiral = new List<SpiralZoneRow> { spiralBottom, spiralTop },
                Rings = new List<RingZoneRow> { ringBottom, ringTop },
            };

            PileSchedule schedule = input.Build();

            Assert.Empty(schedule.Issues);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Equal(2, p1.SpiralZones.Count);
            Assert.Same(spiralTop, p1.SpiralZones[0]);
            Assert.Same(spiralBottom, p1.SpiralZones[1]);
            Assert.Equal(2, p1.RingZones.Count);
            Assert.Same(ringTop, p1.RingZones[0]);
            Assert.Same(ringBottom, p1.RingZones[1]);
        }

        private static void ExpectRings(IReadOnlyList<CageRing> rings,
                                        params (string Mark, double At, double Bar, double Diameter)[] expected)
        {
            Assert.Equal(expected.Length, rings.Count);
            for (int i = 0; i < expected.Length; i++)
            {
                CageRing actual = rings[i];
                Assert.Equal(expected[i].Mark, actual.Mark);
                Assert.Equal(expected[i].At, actual.At, 6);
                Assert.Equal(expected[i].Bar, actual.Bar);
                Assert.Equal(expected[i].Diameter, actual.Diameter, 6);
            }
        }

        /// <summary>
        /// Every ring carries a ring schedule bar's mark, matches its bar diameter and rounded cut length (at Input's 40d
        /// ring lap), and each ring schedule bar appears among the rings as many times as its <see cref="ScheduleBar.PerPile"/>.
        /// </summary>
        private static void MatchesSchedule(PileTypeSchedule type)
        {
            Dictionary<string, ScheduleBar> rings = Expect.Bars(type, BarRole.Ring)
                .ToDictionary(b => b.Mark);
            Dictionary<string, int> counts = rings.Keys.ToDictionary(m => m, m => 0);
            foreach (CageRing ring in type.Rings)
            {
                Assert.True(rings.ContainsKey(ring.Mark), "Unknown mark " + ring.Mark + ".");
                ScheduleBar scheduled = rings[ring.Mark];
                Assert.Equal(scheduled.Bar, ring.Bar);
                Assert.Equal(scheduled.Length, BarCutting.RoundUp(Math.PI * ring.Diameter + 40 * ring.Bar, 25));
                counts[ring.Mark]++;
            }
            foreach (ScheduleBar scheduled in rings.Values)
                Assert.Equal(scheduled.PerPile, counts[scheduled.Mark]);
        }
    }
}
