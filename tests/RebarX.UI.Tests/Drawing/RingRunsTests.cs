using System.Linq;
using mbi.platform.drawing;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using Xunit;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>Rings of one mark standing together in a zone and the end details that name them.</summary>
    public class RingRunsTests
    {
        internal static PileTypeSchedule Pile(int length, params int[] bars) => Pile(RingDistribution.FromTopWithBottomRing, length, bars);

        private static PileTypeSchedule Pile(RingDistribution rings, int length, params int[] bars)
            => Pile(rings, length, bars, new[] { new RingZoneRow(0, "P1", 0, length, 20, 2000) });

        private static PileTypeSchedule Pile(RingDistribution rings, int length, int[] bars, RingZoneRow[] zones)
        {
            int[] ends = bars.Length == 1 ? new[] { length } : bars.Length == 2 ? new[] { 5000, length } : new[] { 3000, 7000, length };
            var project = new PileProject(
                new PilePreferences(12000, 60, 60, 48, 100, cover: 100, projection: 40, embedment: 75, bottomCover: 100, ringDistribution: rings),
                new[] { new PileTypeRow(0, "P1", 1200, 100, length, 1) },
                bars.Select((bar, i) => new LongitudinalZoneRow(i, "P1", i == 0 ? 0 : ends[i - 1], ends[i], 12, bar)),
                new[] { new SpiralZoneRow(0, "P1", 0, length, 12, 150) },
                zones,
                new[] { new PileRow(0, "A1", "P1", 0, 0, -2, -2.1 - length / 1000.0, cap: "PC1") },
                new[] { new PileCapRow(0, "PC1", 1500) });
            return Assert.Single(PileSchedule.Build(project).Types);
        }

        /// <summary>One size retains the original first and last gaps.</summary>
        [Fact]
        public void One_size_keeps_the_zones_gaps()
        {
            var type = Pile(9000, 25);
            var run = Assert.Single(DetailParts.RingRuns(type, type.RingZones[0]));
            Assert.Equal(type.Rings, run.Rings);
            Assert.Equal(("2000", "925"), (run.First, run.Last));
        }

        /// <summary>A lone bottom ring takes its spacing from the previous run.</summary>
        [Fact]
        public void The_second_run_counts_the_gap_from_the_ring_above_even_for_one_ring()
        {
            var type = Pile(7000, 25, 20);
            var runs = DetailParts.RingRuns(type, type.RingZones[0]).ToArray();
            Assert.Equal(2, runs.Length);
            Assert.Equal((4, "2000"), (runs[0].Rings.Length, runs[0].First));
            Assert.Single(runs[1].Rings);
            Assert.Equal("925", runs[1].First);
            Assert.All(runs, run => Assert.Null(run.Last));
        }

        /// <summary>
        /// Spread evenly, the rings stand closer than the spacing typed. A lone top ring has none over it, so it takes the gap
        /// to the ring under it, and the sheet gives no spacing that is nowhere on the pile.
        /// </summary>
        [Fact]
        public void A_lone_top_ring_takes_the_gap_to_the_ring_below()
        {
            var type = Pile(RingDistribution.EvenWithBothEnds, 11000, 25, 32, 25);
            var runs = DetailParts.RingRuns(type, type.RingZones[0]).ToArray();
            Assert.Single(runs[0].Rings);
            string gap = System.Math.Round(type.Rings[1].At - type.Rings[0].At).ToString(System.Globalization.CultureInfo.InvariantCulture);
            Assert.NotEqual("2000", gap);
            Assert.Equal((gap, (string)null), (runs[0].First, runs[0].Last));
            Assert.Equal(gap, runs[1].First);
        }

        /// <summary>Separate stretches of H25 have independent ring counts.</summary>
        [Fact]
        public void A_returning_bar_size_starts_a_new_count()
        {
            var type = Pile(11000, 25, 32, 25);
            var runs = DetailParts.RingRuns(type, type.RingZones[0]).ToArray();
            // H32 laps above 3000 and below 7000, enclosing the rings at 2075 through 8075.
            Assert.Equal(new[] { 1, 4, 2 }, runs.Select(r => r.Rings.Length));
            Assert.Equal(runs[0].Rings[0].Diameter, runs[2].Rings[0].Diameter);
            Assert.NotEqual(runs[0].Mark, runs[1].Mark);
            Assert.Equal(type.Rings, runs.SelectMany(r => r.Rings));
        }

        /// <summary>A repeated mark after another mark starts a new run.</summary>
        [Fact]
        public void A_returning_mark_starts_a_new_count()
        {
            // The core issues a fresh mark for a returning size. Substitute one ring from another
            // schedule at the same depth to exercise a mark returning unchanged.
            var rings = Pile(9000, 25).Rings.ToArray();
            rings[4] = Pile(9000, 25, 20).Rings[4];
            var runs = DetailParts.RingRuns(rings, 2000).ToArray();
            Assert.Equal(new[] { 4, 1, 1 }, runs.Select(r => r.Rings.Length));
            Assert.Equal(runs[0].Mark, runs[2].Mark);
            Assert.Equal("925", runs[2].First);
        }

        private static (string Mark, CageRing[] Rings, string First, string Last)[] Runs(PileTypeSchedule type)
        {
            var runs = type.RingZones.SelectMany(zone => DetailParts.CageRuns(type, zone)).ToArray();
            Assert.Equal(type.Rings, runs.SelectMany(run => run.Rings));
            Assert.All(runs, run => Assert.All(run.Rings, ring => Assert.Equal(run.Mark, ring.Mark)));
            return runs;
        }

        /// <summary>The upper cage ends at 11000. The ring at 10075 in the 9500-11000 joint stays above.</summary>
        [Fact]
        public void A_joint_ring_counts_with_the_upper_cage_even_when_the_mark_continues()
        {
            var type = Pile(18000, 25);
            var runs = Runs(type);
            Assert.Equal(new[] { 6, 4 }, runs.Select(run => run.Rings.Length));
            Assert.Equal(runs[0].Mark, runs[1].Mark);
            Assert.Equal(10075, runs[0].Rings.Last().At);
            Assert.InRange(runs[0].Rings.Last().At, type.Cages[1].From, type.Cages[0].To);
            Assert.Equal(("2000", (string)null), (runs[0].First, runs[0].Last));
            Assert.Equal(("2000", "1925"), (runs[1].First, runs[1].Last));
        }

        /// <summary>The last two rings are only 925 apart. Neither run uses the gap across the change.</summary>
        [Fact]
        public void Two_sizes_in_one_cage_measure_only_their_own_gaps()
        {
            var type = Pile(9000, 25, 20);
            Assert.Single(type.Cages);
            var runs = Runs(type);
            Assert.Equal(new[] { 4, 2 }, runs.Select(run => run.Rings.Length));
            Assert.NotEqual(runs[0].Mark, runs[1].Mark);
            Assert.Equal(("925", (string)null), (runs[1].First, runs[1].Last));
        }

        /// <summary>Neither typed spacing nor the gap across a joint belongs to one ring.</summary>
        [Fact]
        public void A_lone_ring_has_no_gap()
        {
            var runs = Runs(Pile(11500, 25));
            Assert.Equal(new[] { 6, 1 }, runs.Select(run => run.Rings.Length));
            Assert.Null(runs[1].First);
            Assert.Null(runs[1].Last);
        }

        /// <summary>The ring at 3000 belongs only to the first zone. The second begins one pitch below.</summary>
        [Fact]
        public void Two_zones_keep_their_own_rings()
        {
            var type = Pile(RingDistribution.FromTopWithBottomRing, 9000, new[] { 25 },
                new[] { new RingZoneRow(0, "P1", 0, 3000, 20, 1000), new RingZoneRow(1, "P1", 3000, 9000, 20, 2000) });
            var runs = Runs(type);
            Assert.Equal(new[] { 4, 3 }, runs.Select(run => run.Rings.Length));
            Assert.Equal(("1000", "925"), (runs[0].First, runs[0].Last));
            Assert.Equal(5000, runs[1].Rings[0].At);
            Assert.Equal(("2000", (string)null), (runs[1].First, runs[1].Last));
        }

        private static Label[] Labels(PileTypeSchedule type, Scene scene) => scene.Layers.SelectMany(l => l.Primitives)
            .OfType<Label>().Where(l => type.Rings.Any(r => r.Mark == l.Entity.Key)).ToArray();

        /// <summary>The last 1425 mm crosses the joint. The toe has just one ring.</summary>
        [Fact]
        public void End_details_count_each_cages_rings_even_with_the_same_mark()
        {
            var type = Pile(11500, 25);
            var head = HeadDetailScene.Draw(type, HeadDetailScene.PlanOf(type, 200, 125), "v1");
            var toe = ToeDetailScene.Draw(type, ToeDetailScene.PlanOf(type, 200, 80), "v1");
            Assert.Equal("(07) \u00B7 6 H20 @2000", Assert.Single(Labels(type, head)).Text);
            Assert.Equal("(07) \u00B7 1 H20", Assert.Single(Labels(type, toe)).Text);
        }

        /// <summary>Each end names just its visible size with the full count.</summary>
        [Fact]
        public void End_details_name_only_the_run_in_view_and_count_it_in_full()
        {
            var type = Pile(9000, 25, 20);
            var head = HeadDetailScene.Draw(type, HeadDetailScene.PlanOf(type, 200, 125), "v1");
            var toe = ToeDetailScene.Draw(type, ToeDetailScene.PlanOf(type, 200, 125), "v1");
            Assert.Equal("(05) \u00B7 4 H20 @2000", Assert.Single(Labels(type, head)).Text);
            // The last two rings stand at 8075 and 9000. The gap above 8075 belongs to neither run.
            Assert.Equal("(06) \u00B7 2 H20 @925", Assert.Single(Labels(type, toe)).Text);
        }

        /// <summary>Both leaders land on the right ends of their own rings.</summary>
        [Fact]
        public void Toe_showing_both_sizes_dots_the_first_visible_ring_of_each()
        {
            var type = Pile(7000, 25, 20);
            var toe = ToeDetailScene.Draw(type, ToeDetailScene.PlanOf(type, 200, 125), "v1");
            var lines = toe.Layers.Single(l => l.Id == "toe.ring").Primitives.Cast<Polyline>();
            // Only the ring at 7000 belongs to 06. The 925 above it is between marks.
            Assert.Equal(new[] { "(05) \u00B7 4 H20 @2000", "(06) \u00B7 1 H20" }, Labels(type, toe).Select(l => l.Text));
            foreach (var mark in type.Rings.Select(r => r.Mark).Distinct())
            {
                var dot = Assert.Single(toe.Layers.SelectMany(l => l.Primitives).OfType<Marker>(), d => d.Entity.Key == mark);
                Assert.Equal(lines.First(l => l.Entity.Key == mark).Points.Last(), dot.Point);
            }
        }
    }
}
