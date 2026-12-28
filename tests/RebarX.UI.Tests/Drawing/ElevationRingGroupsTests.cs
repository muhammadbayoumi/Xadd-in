using System.Linq;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using Xunit;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>Repeated ring zones in the elevation, with the rings placed by the schedule.</summary>
    public class ElevationRingGroupsTests
    {
        internal static PileTypeSchedule Pile(int count = 45, int length = 200, double spacing = 74,
                                              int changeBarAt = -1, bool inCap = false, ElevationOptions options = null)
        {
            int cage = count * length;
            var project = new PileProject(
                new PilePreferences(12000, 60, 60, 48, 100, cover: 100, projection: 40, embedment: 75,
                                    bottomCover: 100, spiralIntoCap: inCap, elevation: options),
                new[] { new PileTypeRow(0, "P1", 1200, 100, cage, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, cage, 12, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, cage, 12, 150) },
                Enumerable.Range(0, count).Select(i =>
                    new RingZoneRow(i, "P1", i * length, (i + 1) * length, i + 1 == changeBarAt ? 16 : 20, spacing)),
                new[] { new PileRow(0, "P-01", "P1", 0, 0, -2, -2.1 - cage / 1000.0, cap: "PC1") },
                new[] { new PileCapRow(0, "PC1", 1500) });
            return Assert.Single(PileSchedule.Build(project).Types);
        }

        /// <summary>#1746: the first ring is at 75, the first ring of every later zone is 74 below its top.</summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Repeated_zones_keep_the_first_exception_and_every_ring(bool cageRings)
        {
            var type = Pile();
            var separate = ElevationRingGroups.For(type, false, cageRings);
            Assert.Equal(45, separate.Count);
            Assert.All(separate, g => Assert.Equal(3, g.Rings.Length));
            Assert.Equal(type.Rings, separate.SelectMany(g => g.Rings));

            var groups = ElevationRingGroups.For(type, true, cageRings);
            Assert.Equal(2, groups.Count);
            Assert.Equal((1, 1, "74", "51"), (groups[0].FirstZone, groups[0].LastZone, groups[0].Run.First, groups[0].Run.Last));
            Assert.Equal((2, 45, "74", "52"), (groups[1].FirstZone, groups[1].LastZone, groups[1].Run.First, groups[1].Run.Last));
            Assert.Equal(groups[0].Run.Mark, groups[1].Run.Mark);
            Assert.Equal((44, 3, 132), (groups[1].Count, groups[1].Run.Rings.Length, groups[1].Rings.Length));
            Assert.Equal((200d, 9000d, 4600d), (groups[1].From, groups[1].To, groups[1].Middle));
            Assert.Equal(new double[] { 75, 149, 200, 274, 348, 400 }, groups.SelectMany(g => g.Rings).Take(6).Select(r => r.At));
            Assert.Equal(type.Rings, groups.SelectMany(g => g.Rings));
        }

        /// <summary>Two unequal final gaps can round to the same whole millimetre.</summary>
        [Fact]
        public void Equal_printed_gaps_do_not_hide_different_offsets()
        {
            var type = Pile(spacing: 74.9);
            var groups = ElevationRingGroups.For(type, true);
            Assert.Equal(2, groups.Count);
            Assert.Equal("50", groups[0].Run.Last);
            Assert.Equal(groups[0].Run.Last, groups[1].Run.Last);
            Assert.Equal(1, groups[0].Count);
        }

        /// <summary>Zone 01 ends above the first permitted ring. It has no label and keeps its number.</summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Empty_zones_do_not_renumber_later_ones(bool cageRings)
        {
            var type = Pile(180, 50);
            var groups = ElevationRingGroups.For(type, true, cageRings);
            Assert.Equal(new[] { (2, 2), (3, 180) }, groups.Select(g => (g.FirstZone, g.LastZone)));
            Assert.Equal(new double[] { 75, 100 }, groups[0].Rings.Select(r => r.At));
            Assert.Single(groups[1].Run.Rings);
            Assert.Null(groups[1].Run.First);
            Assert.Equal(type.Rings, groups.SelectMany(g => g.Rings));
        }

        /// <summary>Returning to the original mark does not extend an earlier group.</summary>
        [Fact]
        public void Another_bar_in_the_middle_breaks_the_group()
        {
            var groups = ElevationRingGroups.For(Pile(changeBarAt: 11), true);
            Assert.Equal(new[] { (1, 1), (2, 10), (11, 11), (12, 45) }, groups.Select(g => (g.FirstZone, g.LastZone)));
            Assert.NotEqual(groups[1].Run.Mark, groups[2].Run.Mark);
            Assert.Equal(groups[1].Run.Mark, groups[3].Run.Mark);
        }

        /// <summary>The upper cage includes the ring at 11000. The next zone belongs to the lower cage.</summary>
        [Fact]
        public void Identical_zones_do_not_merge_across_a_cage_joint()
        {
            var type = Pile(18, 1000, 500);
            Assert.Equal(2, type.Cages.Count);
            var groups = ElevationRingGroups.For(type, true);
            Assert.Equal(new[] { (1, 1), (2, 11), (12, 18) }, groups.Select(g => (g.FirstZone, g.LastZone)));
            Assert.Equal(type.Rings, groups.SelectMany(g => g.Rings));
        }

        /// <summary>A zone spanning a joint retains its two leaders. The fallback retains the original combined count.</summary>
        [Fact]
        public void A_zone_with_two_cages_preserves_the_cage_runs()
        {
            var type = RingRunsTests.Pile(18000, 25);
            var groups = ElevationRingGroups.For(type, true);
            Assert.All(groups, g => Assert.True(g.Split));
            Assert.Equal(new[] { 6, 4 }, groups.Select(g => g.Rings.Length));
            var crowded = Assert.Single(ElevationRingGroups.For(type, true, false));
            Assert.False(crowded.Split);
            Assert.Equal(type.Rings, crowded.Rings);
        }

        /// <summary>The cap detail owns its loose ties, including a ring at cut-off.</summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Cap_rings_are_never_counted_as_zone_repetitions(bool cageRings)
        {
            var type = Pile(inCap: true);
            Assert.Contains(type.Rings, r => r.Placement.InCap);
            var groups = ElevationRingGroups.For(type, true, cageRings);
            Assert.Equal(type.Rings.Where(r => !r.Placement.InCap), groups.SelectMany(g => g.Rings));
            Assert.Equal(135, groups.Sum(g => g.Rings.Length));
        }
    }
}
