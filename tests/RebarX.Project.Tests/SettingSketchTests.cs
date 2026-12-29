using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.drawing.svg;
using mbi.rebarx.ui.drawing;
using RebarX.Tests;
using Xunit;

namespace RebarX.Project.Tests
{
    public sealed class SettingSketchTests
    {
        private static readonly TrueTypeFont Font = new TrueTypeFont(SheetFontOfWindows.Read());
        private const double Mm = 25.4 / 96;
        private static readonly PaperTransform Paper = new PaperTransform(new Bounds(0, 0, 600 * Mm, 168 * Mm), Mm, 1, new Point2(300, 84));
        private readonly Dictionary<string, string> values = new Dictionary<string, string>
        {
            ["Cover"] = "75 mm", ["Bottom cover"] = "85 mm",
            ["Minimum clear spacing"] = "100 mm", ["Lap clear spacing"] = "Pair as one bar",
            ["Embedment"] = "100 mm", ["Bar projection"] = "40 d",
            ["Spiral into the pile cap"] = "On", ["Spiral height in the pile cap"] = "250 mm",
            ["Spiral and rings 75 mm from head"] = "On"
        };

        private SettingSketch Draw(string topic, string setting) => SettingSketch.Of(topic, setting, name => values[name]);
        private static IEnumerable<T> Shapes<T>(SettingSketch drawing) where T : Primitive =>
            drawing.Scene.Layers.SelectMany(layer => layer.Primitives).OfType<T>();
        private static bool Marked(Primitive shape) => !shape.Entity.IsEmpty;
        private static Label At(SettingSketch sketch, int x, int y) =>
            Shapes<Label>(sketch).Single(t => t.Anchor.X == x && t.Anchor.Y == sketch.Height - y);

        [Theory]
        [InlineData("Cover", "75 mm", true)]
        [InlineData("Cover", "By pile type", true)]
        [InlineData("Bottom cover", "75 mm", false)]
        public void CoverAndToeKeepTheirOwnValuesAndTicks(string setting, string cover, bool side)
        {
            values["Cover"] = cover;
            var sketch = Draw("cover", setting);
            Assert.Equal(cover, At(sketch, 239, 29).Text);
            Assert.Equal("85 mm", At(sketch, 559, 121).Text);
            Assert.Equal(side, Marked(At(sketch, 239, 29)));
            Assert.Equal(!side, Marked(At(sketch, 559, 121)));
            var lines = Shapes<Polyline>(sketch).ToList();
            Assert.Equal(side, Marked(lines.Single(l => l.Bounds.MinX == 180 && l.Bounds.MaxX == 209)));
            Assert.Equal(!side, Marked(lines.Single(l => l.Bounds.MinX == 518 && l.Bounds.Height == 33)));
        }

        [Theory]
        [InlineData("Minimum clear spacing", "Pair as one bar", 4, 192)]
        [InlineData("Lap clear spacing", "Pair as one bar", 4, 192)]
        [InlineData("Lap clear spacing", "Each bar alone", 2, 160)]
        public void SpacingIsBetweenInsideEdges(string setting, string lap, int bars, int start)
        {
            values["Lap clear spacing"] = lap;
            var sketch = Draw("cover", setting);
            // Solid, as in a pile's section: an area would let the concrete show through them.
            var dots = Shapes<Marker>(sketch).ToList();
            Assert.Equal(bars, dots.Count);
            Assert.All(dots, d => Assert.Equal((MarkerKind.Dot, 32.0, SizeUnit.World, "drawing.bar.1"), (d.Kind, d.Size, d.Unit, d.Role)));
            Assert.DoesNotContain(Shapes<Polygon>(sketch), p => p.FillRole == "drawing.bar.1");
            // The circle that tells the running bar from the lapped one stands over the bars.
            var roles = sketch.Scene.Layers.Select(l => l.Role).ToList();
            Assert.Equal(2, Shapes<Arc>(sketch).Count(a => a.Radius == 10 && a.Stroke.Role == PileRoles.Spiral));
            Assert.True(roles.IndexOf(PileRoles.Spiral) > roles.IndexOf("drawing.bar.1"));
            var span = Shapes<Polyline>(sketch).Single(l => Marked(l) && l.Bounds.Height == 0);
            Assert.Equal(start - 7, span.Bounds.MinX);
            Assert.Equal(600 - start + 7, span.Bounds.MaxX);
            Assert.Equal(setting == "Lap clear spacing", Marked(At(sketch, 300, 152)));
        }

        [Theory]
        [InlineData("Embedment", 129)]
        [InlineData("Bar projection", 409)]
        [InlineData("Spiral into the pile cap", 0)]
        [InlineData("Spiral height in the pile cap", 0)]
        [InlineData("Spiral and rings 75 mm from head", 0)]
        public void HeadMarksOnlyTheChosenDimensionOrTurns(string setting, int x)
        {
            var sketch = Draw("head", setting);
            Assert.Equal(x == 129, Marked(At(sketch, 79, 77)));
            Assert.Equal(x == 409, Marked(At(sketch, 476, 48)));
            var marked = Shapes<Polyline>(sketch).Where(Marked).ToList();
            Assert.Equal(x == 0 ? 8 : 5, marked.Count);
            Assert.All(marked, l => Assert.Equal(x == 0 ? 272 : x, l.Bounds.Centre.X));
            if (x == 0) return;
            // Both go to the pile's top, at 65: the embedment up from the cap's bottom, and the projection down from the bars' ends.
            var span = marked.Single(l => l.Bounds.Width == 0);
            Assert.Equal(x == 129 ? (65, 81) : (13, 65), (sketch.Height - span.Bounds.MaxY + 6, sketch.Height - span.Bounds.MinY - 6));
        }

        [Fact]
        public void TurnsFollowBothFlags()
        {
            int Turns() => Shapes<Polyline>(Draw("head", "Spiral into the pile cap")).Count(Marked);
            Assert.Equal(8, Turns());
            values["Spiral into the pile cap"] = "Off";
            Assert.Equal(4, Turns());
            values["Spiral and rings 75 mm from head"] = "Off";
            Assert.Equal(5, Turns());
        }

        [Theory]
        [InlineData("On", "TRUE", 8)]
        [InlineData("Off", "FALSE", 5)]
        public void DisplayAndTableFlagsDrawTheSameHead(string display, string table, int turns)
        {
            string[] flags = { "Spiral into the pile cap", "Spiral and rings 75 mm from head" };
            foreach (string chosen in flags)
            {
                SettingSketch Head(string word)
                {
                    foreach (string flag in flags) values[flag] = word;
                    return Draw("head", chosen);
                }
                var shown = Head(display);
                var stored = Head(table);
                Assert.Equal(turns, Shapes<Polyline>(shown).Count(Marked));
                Assert.Equal(shown.Caption, stored.Caption);
                Assert.Equal(SceneSvg.Write(shown.Scene, Paper, Font), SceneSvg.Write(stored.Scene, Paper, Font));
            }
        }

        [Fact]
        public void ElisionKeepsWholeCharactersAndTheFullCaption()
        {
            foreach (var prefix in new[] { new string('a', 12), "اختبار للغات", "12345678901🌍" })
            {
                values["Cover"] = prefix + new string('b', 28);
                var sketch = Draw("cover", "Cover");
                Assert.Equal(prefix + "…", At(sketch, 239, 29).Text);
                Assert.Equal("Cover · " + values["Cover"], sketch.Caption);
            }
        }

        [Fact]
        public void VersionIncludesCompanionValuesAndAnEmptyCaptionOmitsTheSeparator()
        {
            var first = Draw("cover", "Cover").Scene.Version;
            Assert.Equal(first, Draw("cover", "Cover").Scene.Version);
            Assert.Equal(string.Join("\u001f", "cover", "Cover", "75 mm", "85 mm"), first);
            values["Bottom cover"] = "By pile type";
            Assert.NotEqual(first, Draw("cover", "Cover").Scene.Version);
            values["Cover"] = "";
            Assert.Equal("Cover", Draw("cover", "Cover").Caption);
            Assert.Null(SettingSketch.Of("unknown", "Cover", _ => throw new Exception()));
        }

        [Fact]
        public void EverySettingFitsAndExportsItsMarkInOneLayerPerRole()
        {
            foreach (var setting in values.Keys)
            {
                var sketch = Draw(setting == "Cover" || setting == "Bottom cover" || setting.EndsWith("spacing", StringComparison.Ordinal)
                    ? "cover" : "head", setting);
                Assert.Equal(600, sketch.Width);
                Assert.Equal(168, sketch.Height);
                Assert.Equal(setting + " · " + values[setting], sketch.Caption);
                var scene = sketch.Scene;
                Assert.Equal(scene.Layers.Count, scene.Layers.Select(l => l.Role).Distinct().Count());
                Assert.True(scene.Extents.MinX >= 0 && scene.Extents.MaxX <= sketch.Width);
                Assert.True(scene.Extents.MinY >= 0 && scene.Extents.MaxY <= sketch.Height);
                Assert.All(Shapes<Label>(sketch), t =>
                {
                    Assert.False(string.IsNullOrWhiteSpace(t.Text));
                    Assert.Equal(LabelAlignment.BottomCentre, t.Alignment);
                    Assert.Equal(SizeUnit.Device, t.Unit);
                    Assert.Equal(14 * Label.CapHeightPerEm, t.Size);
                });
                Assert.All(Shapes<Polyline>(sketch).Where(Marked), l => Assert.Equal(2.3, l.Stroke.Width));
                var mark = new EntityRef("setting", setting);
                Assert.All(Shapes<Primitive>(sketch).Where(Marked), shape => Assert.Equal(mark, shape.Entity));
                Assert.Contains("data-entity=\"" + mark + "\"", SceneSvg.Write(scene, Paper, Font));
            }
        }
    }
}
