using System.Linq;
using mbi.platform.drawing;
using mbi.rebarx.pages;
using mbi.rebarx.ui;
using mbi.window.pages;
using Xunit;

namespace RebarX.Pages.Tests
{
    public sealed partial class RebarXProductPagesTests
    {
        [Theory]
        [InlineData("LongitudinalZones", "Longitudinal", "Bar 25 mm", "Count 12")]
        [InlineData("RingZones", "Ring", "Bar 20 mm", "Spacing 2,000 mm")]
        public void HelpGuide_only_zone_of_its_type(string table, string title, string bar, string detail)
        {
            Open("12-three-types");
            var guides = Guides(RebarXTables.Find(table));
            Assert.NotEmpty(guides);
            Assert.Equal(title + " zones down the cage · P1", guides[0].Caption);
            Assert.Equal("No. 1", Assert.Single(Texts(guides), t => t.StartsWith("No.")));
            Assert.Contains("Length 9,000 mm", Texts(guides));
            Assert.Contains(bar, Texts(guides.Last()));
            Assert.Contains(detail, Texts(guides.Last()));
        }

        [Fact]
        public void HelpGuide_spiral_has_names_only_and_stays_the_same_between_rows()
        {
            Open("11-four-sections");
            var first = Assert.Single(Guides(RebarXTables.SpiralZones));
            var second = Assert.Single(Guides(RebarXTables.SpiralZones, 1));
            Assert.Equal(first.Caption, second.Caption);
            Assert.Equal(first.Says, second.Says);
            Assert.Equal(Texts(first), Texts(second));
            Point2[] Points(GuideSketch g) => g.Scene.Layers.Single().Primitives.OfType<Polyline>()
                .SelectMany(l => l.Points).ToArray();
            Assert.NotEmpty(Points(first));
            Assert.Equal(Points(first), Points(second));
            Assert.DoesNotMatch(@"\d", first.Caption + first.Says + string.Join("", Texts(first)));
            Assert.Contains("Not to scale", first.Caption);
            Assert.DoesNotContain("No.", Texts(first));
            RebarXPropertiesTests.CheckClearance(first);
            RebarXPropertiesTests.CheckLap(first, 120);
            foreach (string word in new[] { "A", "B", "Pitch", "Lap", "Bar", "Length" })
                Assert.Contains(word, Texts(first));
        }
        [Fact]
        public void HelpGuide_long_caption_keeps_eight_letters()
        {
            var schema = RebarXTables.LongitudinalZones;
            var read = RebarXPropertiesTests.Typed(null, null, (schema, new[] { new object[] { "WWWWWWWW", 1, 9000, 12, 25 } }));
            var table = read.Reads[schema].Snapshot;
            var body = RebarXHelp.Of(new TablePart(schema), "Length", table, table.Rows[0]);
            Assert.Equal("Longitudinal zones down the cage · WWWWWWWW", body.Sections.Last().Sketches[0].Caption);
        }

        [Fact]
        public void HelpGuide_pairs_and_singles()
        {
            Open("16-bundled-bars");
            var pair = Guides(RebarXTables.LongitudinalZones)[1];
            var single = Guides(RebarXTables.LongitudinalZones, 1)[1];
            Assert.Equal("Section", pair.Caption);
            Assert.Contains("Bars per bundle 2", Texts(pair));
            Assert.Contains("Bars per bundle", Texts(single));
            Assert.Contains("Raise lap by", Texts(Guides(RebarXTables.LongitudinalZones)[0]));
            int Bars(GuideSketch g) => g.Scene.Layers.Single().Primitives.OfType<Arc>().Count(a => a.Stroke.Role == "drawing.bar");
            Assert.True(Bars(single) > 0);
            Assert.Equal(2 * Bars(single), Bars(pair));
        }
    }
}
