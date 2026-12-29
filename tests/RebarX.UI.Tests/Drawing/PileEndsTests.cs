using System.Linq;
using System.Threading.Tasks;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.rebarx.ui;
using mbi.rebarx.pages;
using mbi.rebarx.ui.drawing;
using Xunit;

namespace RebarX.UI.Tests.Drawing
{
    public class PileEndsTests
    {
        [Fact]
        public async Task The_cases_use_the_standard_slots_without_making_a_sheet()
        {
            var font = new TrueTypeFont(SheetFontFile.Read());
            for (int n = 1; n <= 27; n++)
            {
                var sheets = PileDrawingBodiesTests.Sheets((await SheetTextFitTests.Book(n)).Tables.Values.ToArray());
                var bodies = new PileDrawingBodies();
                foreach (var type in sheets.Drawings.Types)
                {
                    var body = RebarXTabs.Drawing(sheets, type.Mark, _ => { }, bodies: bodies);
                    var ends = body.Shown.Parts.Where(p => p.GroupTitle == "Head and toe").ToArray();
                    if (sheets.WaitsForItsCage(type.Mark))
                    {
                        Assert.Equal("Cage not entered yet", Assert.Single(ends).Words);
                        continue;
                    }
                    Assert.Equal(2, ends.Length);
                    var head = ends[0].Viewport;
                    var toe = ends[1].Viewport;
                    Assert.Equal((177.88, 114.25), (head.Paper.Width, head.Paper.Height));
                    Assert.Equal((170.12, 91.0), (toe.Paper.Width, toe.Paper.Height));
                    Assert.Equal(head.Transform.Ratio, toe.Transform.Ratio);
                    // Compare every label against the sheet scenes planned for the standard slots.
                    var schedule = sheets.Schedule.Types.Single(t => t.Mark == type.Mark);
                    var plans = PileEnds.Plans(schedule, 177.88, 114.25, 170.12);
                    var reference = new[] { HeadDetailScene.Draw(schedule, plans.Head, sheets.Version),
                                            ToeDetailScene.Draw(schedule, plans.Toe, sheets.Version) };
                    foreach (var end in ends)
                    {
                        var shapes = end.Viewport.Scene.Layers.SelectMany(l => l.Primitives);
                        Assert.All(shapes, shape => Assert.True(shape.Entity.IsEmpty));
                        var labels = shapes.OfType<Label>();
                        Assert.Contains(end == ends[0] ? HeadDetailScene.Name : ToeDetailScene.Name, labels.Select(l => l.Text));
                        var original = reference[end == ends[0] ? 0 : 1].Layers.SelectMany(l => l.Primitives).OfType<Label>();
                        Assert.Equal(original.Select(l => l.Text.StartsWith("DETAIL:") ? l.Text.Split(new[] { "   " }, System.StringSplitOptions.None)[0] : l.Text),
                            labels.Select(l => l.Text));
                        if (n == 8) Assert.DoesNotContain(labels, label => label.Text == "PILE CAP");
                        if (n == 10 || n == 27)
                        {
                            var paper = end.Viewport.Transform;
                            var texts = shapes.SelectMany(s => s is Dimension dim ? dim.Parts(paper.View) : new[] { s }).OfType<Label>();
                            foreach (var text in texts)
                                Assert.True(end.Viewport.Paper.Contains(FontMeasure.OnPaper(text, paper, font)), text.Text);
                        }
                    }
                }
                Assert.Equal(0, sheets.Made);
            }
        }
    }
}
