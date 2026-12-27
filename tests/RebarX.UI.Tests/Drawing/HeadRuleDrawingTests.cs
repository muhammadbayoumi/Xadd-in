using System.Linq;
using mbi.platform.drawing;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using Xunit;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>
    /// The drawings where the first zone ends in the top 75 mm, above or near the first ring and turn (#1561): a zone that
    /// made no bar has no cut and no detail, and the sheet is drawn.
    /// </summary>
    public class HeadRuleDrawingTests
    {
        private static PileTypeSchedule Type(double end)
        {
            return PileSchedule.Build(new PileProject(
                new PilePreferences(12000, 60, 60, 60, 100, roundAsCode: false, barShapeReference: BarShapeReference.Bs8666Of2005,
                                    cover: 75, projection: 40, maxLiftedCageLength: Example.AnyCage),
                new[] { new PileTypeRow(0, "P1", 1200, 75, 18000, 2) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 20, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, end, 12, 100), new SpiralZoneRow(1, "P1", end, 18000, 12, 150) },
                new[] { new RingZoneRow(0, "P1", 0, end, 20, 1000), new RingZoneRow(1, "P1", end, 18000, 20, 2000) },
                new[] { new PileRow(0, "A1", "P1", 1000, 2000, -2.5, -20.575), new PileRow(1, "A2", "P1", 1003.6, 2000, -2.5, -20.575) })).Types.Single();
        }

        [Theory]
        [InlineData(40.0, 1, 1)]        // neither a turn nor a ring in the first zones: one cut, of the second
        [InlineData(75.0, 2, 2)]        // no turn, one ring at 75
        [InlineData(80.0, 2, 2)]        // 5 mm of a turn, and rings at 75 and 80
        public void A_first_zone_that_ends_near_75_mm_is_drawn_with_the_bars_it_made(double end, int cuts, int ringZones)
        {
            PileTypeSchedule type = Type(end);

            Assert.Equal(cuts, PileSections.CutsOf(type).Count);
            Assert.Equal(ringZones, PileSections.CutsOf(type).Select(cut => cut.Ring).Distinct().Count());
            Assert.All(PileSections.CutsOf(type), cut => Assert.True(cut.Spiral == null || cut.Spiral.To > 75, "A cut shows a spiral zone with no turn."));
            Assert.NotNull(RebarXSheet2Tests.SheetOf(type));
        }

        [Theory]
        [InlineData(80.0)]              // cut at 40, above the zone's first turn at 75
        [InlineData(140.0)]             // cut at 70
        [InlineData(3000.0)]            // cut at 1500, inside the turns
        public void Each_section_shows_the_spiral_of_the_zone_it_stands_for(double end)
        {
            PileTypeSchedule type = Type(end);
            foreach (SectionCut cut in PileSections.CutsOf(type))
            {
                Arc spiral = Assert.IsType<Arc>(Assert.Single(SectionScene.Draw(type, cut, "v1").Layers.Single(layer => layer.Id == "spiral").Primitives));
                Assert.Equal(type.Placements.First(bar => bar.Role == BarRole.Spiral && bar.To == cut.Spiral.To).Mark, spiral.Entity.Key);
            }
        }
    }
}
