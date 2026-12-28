using System.Linq;
using mbi.platform.drawing;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using Xunit;

namespace RebarX.UI.Tests.Drawing
{
    public class ElevationLabelsTests
    {
        // #1746: one 51 mm final gap, then 44 adjacent zones with 52 mm final gaps.
        private static Scene Paper(ElevationOptions options = null)
        {
            var type = ElevationRingGroupsTests.Pile(options: options);
            return RebarXSheet2Tests.SheetOf(type).Find(RebarXSheet2.ElevationId).Scene;
        }

        [Theory]
        [InlineData(RingLabelMode.Grouped, 2)]
        [InlineData(RingLabelMode.PerZone, 45)]
        [InlineData(RingLabelMode.Table, 1)]
        public void Same_positions_and_final_gaps_in_each_convention(RingLabelMode mode, int leaders)
        {
            Scene paper = Paper(mode == RingLabelMode.Grouped ? null : new ElevationOptions(ringLabels: mode));
            var all = paper.Layers.SelectMany(l => l.Primitives).ToArray();
            var rings = paper.Layers.Single(l => l.Id == "ring").Primitives.Cast<Polyline>().ToArray();
            var expected = new[] { 75, 149, 200 }.Concat(Enumerable.Range(1, 44)
                .SelectMany(i => new[] { 200 * i + 74, 200 * i + 148, 200 * i + 200 }));
            Assert.Equal(expected, rings.Select(r => (int)System.Math.Round(-1000 * r.Points[0].Y)));
            var dots = all.OfType<Marker>().Where(m => m.Entity.Key == rings[0].Entity.Key).ToArray();
            Assert.Equal(leaders, dots.Length);
            Assert.All(dots, dot => Assert.Contains(rings, r => r.Points[1].Y == dot.Point.Y && r.Points[1].X == dot.Point.X));
            string[] names = all.OfType<Label>().Select(l => l.Text).ToArray();
            Assert.DoesNotContain(names, s => s.Contains("12 H25") && s.StartsWith("("));
            Assert.Contains(names, s => s.Contains("H12 @150") && s.StartsWith("("));
            var dimensions = all.OfType<Dimension>().Select(d => d.Text).ToArray();
            Assert.Equal(mode == RingLabelMode.PerZone ? 45 : 1, dimensions.Count(s => s == "200"));
            if (mode != RingLabelMode.PerZone) Assert.Contains("44 × 200 = 8800", dimensions);
            if (mode == RingLabelMode.Table)
            {
                Assert.Contains("02-45", names);
                Assert.Contains("51", names);
                Assert.Contains("52", names);
                Assert.Contains("135 RINGS", names);
                Assert.Equal(2, names.Count(s => s == "74"));
            }
            else
            {
                Assert.Single(names, s => s == "LAST 51");
                if (mode == RingLabelMode.Grouped)
                {
                    Assert.Contains("ZONES 02-45", names);
                    Assert.Contains("LAST 52 PER ZONE", names);
                    Assert.Contains("44 × 3 = 132 RINGS", names);
                }
                else Assert.Equal(44, names.Count(s => s == "LAST 52"));
            }
        }

        [Fact]
        public void Standard_keeps_a_distinct_bar_bottom_without_repeating_the_bar_mark()
        {
            var type = PileBottomTests.Type(new double?[] { 100 }, runs: new[]
            {
                new LongitudinalZoneRow(0, "P1", 0, 5000, 12, 25),
                new LongitudinalZoneRow(1, "P1", 5000, 8000, 12, 20)
            });
            var paper = RebarXSheet2Tests.SheetOf(type).Find(RebarXSheet2.ElevationId).Scene;
            string[] labels = paper.Layers.SelectMany(l => l.Primitives).OfType<Label>().Select(l => l.Text).ToArray();
            Assert.Contains("BAR BOTTOM \u221210.000", labels);
            Assert.DoesNotContain(labels, s => s.StartsWith("(") && s.Contains("12 H20"));
        }

        [Fact]
        public void One_table_for_three_cages_can_point_at_the_middle_cage_without_crossing_the_lap()
        {
            var type = ElevationSceneTests.PairedPile(fewer: true, elevation: new ElevationOptions(ringLabels: RingLabelMode.Table));
            var scene = RebarXSheet2Tests.SheetOf(type).Find(RebarXSheet2.ElevationId).Scene;
            var items = scene.Layers.Single(l => l.Id == "annotation").Primitives;
            var dot = Assert.Single(items.OfType<Marker>(), m => m.Entity.Key == type.Rings[0].Mark);
            var title = Assert.Single(items.OfType<Label>(), l => l.Text.StartsWith("RING ("));
            Assert.Equal(dot.Point.Y, title.Anchor.Y, 6);
            Assert.Contains(items.OfType<Label>(), l => l.Text == "825");
            Assert.Contains(items.OfType<Label>(), l => l.Text == "14 RINGS");
        }

        [Fact]
        public void Custom_can_repeat_main_bars_alone_while_keeping_the_cage()
        {
            var paper = Paper(new ElevationOptions(ElevationProfile.Custom, mainLeader: true, spiralLeader: false, ringLeader: false));
            var labels = paper.Layers.SelectMany(l => l.Primitives).OfType<Label>()
                .Where(l => l.Text.StartsWith("(")).Select(l => l.Text).ToArray();
            Assert.Contains("12 H25", Assert.Single(labels));
            Assert.Equal(135, paper.Layers.Single(l => l.Id == "ring").Primitives.Count);
        }
    }
}
