using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using mbi.platform;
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
        public async Task The_pane_says_all_that_the_sheet_says_of_the_head_and_the_toe()
        {
            var font = new TrueTypeFont(SheetFontFile.Read());
            var less = new List<string>();
            var bands = new List<string>(); // An empty band over a drawing.
            int compared = 0;
            for (int n = 1; n <= 27; n++)
            {
                var sheets = PileDrawingBodiesTests.Sheets((await SheetTextFitTests.Book(n)).Tables.Values.ToArray());
                var bodies = new PileDrawingBodies();
                foreach (var type in sheets.Drawings.Types)
                {
                    int made = sheets.Made;
                    var ends = RebarXTabs.Drawing(sheets, type.Mark, _ => { }, bodies: bodies).Shown.Parts
                        .Where(p => p.GroupTitle == "Head and toe").ToArray();
                    Assert.Equal(made, sheets.Made);
                    if (sheets.WaitsForItsCage(type.Mark))
                    {
                        Assert.Equal("Cage not entered yet", Assert.Single(ends).Words);
                        continue;
                    }
                    Assert.Equal(new[] { "Head, " + type.Mark, "Toe, " + type.Mark }, ends.Select(e => e.Caption));
                    Assert.Equal(new[] { PileEnds.HeadWidth, PileEnds.ToeWidth }, ends.Select(e => e.Viewport.Paper.Width));
                    Assert.Equal(ends[0].Viewport.Transform.Ratio, ends[1].Viewport.Transform.Ratio);
                    var sheet = sheets.SheetOf(type.Mark, out string why);
                    // A cage of 9 mm: the sheet refuses it, and says why.
                    if (sheet == null) Assert.True(n == 13 || n == 18, n + ": " + why);
                    foreach (var (end, slot, title) in new[] { (ends[0].Viewport, RebarXSheet2.HeadDetailSlot, HeadDetailScene.Name),
                                                               (ends[1].Viewport, RebarXSheet2.ToeDetailSlot, ToeDetailScene.Name) })
                    {
                        var shapes = end.Scene.Layers.SelectMany(l => l.Primitives).ToList();
                        Assert.All(shapes, shape => Assert.True(shape.Entity.IsEmpty));
                        Assert.Contains(shapes.OfType<Label>(), label => label.Text == title);
                        RebarXSheet2.Holding(end); // Throws where a line leaves the paper.
                        double ink = shapes.Where(s => !(s is Label)).Max(s => end.Transform.ToPaper(new Point2(0, s.Bounds.MaxY)).Y);
                        if (end.Paper.MaxY - ink > 16) bands.Add(n + " " + title + " " + (end.Paper.MaxY - ink).ToString("0") + " of " + end.Paper.Height.ToString("0"));
                        foreach (var text in shapes.SelectMany(s => s is Dimension dim ? dim.Parts(end.Transform.View) : new[] { s }).OfType<Label>())
                            Assert.True(end.Paper.Contains(FontMeasure.OnPaper(text, end.Transform, font)), n + " " + text.Text);
                        if (sheet == null) continue;
                        compared++;
                        var pane = Words(end.Scene);
                        // The pane may say more, where the sheet has no room for it, and may keep on one line what the sheet wraps.
                        var printed = Words(sheet.Find(slot).Scene);
                        // On these narrow toes the sheet puts the pitch below the mark and turns.
                        // Check both rows together against the full callout in the wider pane.
                        if (slot == RebarXSheet2.ToeDetailSlot && (n == 10 || n == 27))
                        {
                            string mark = n == 10 ? "(03)" : "(06)";
                            int first = printed.IndexOf(mark + "+1.5TURNS");
                            Assert.True(first >= 0);
                            Assert.Equal("H12@150", printed[first + 1]);
                            Assert.Contains(mark + "H12@150+1.5TURNS", pane);
                            printed[first] = mark + "H12@150+1.5TURNS";
                        }
                        // Case 27's sheet has the head at 1:25 and one row. The pane has it at 1:30 and the same words in two.
                        if (slot == RebarXSheet2.HeadDetailSlot && n == 27)
                        {
                            int first = pane.IndexOf("(03)+1.5TURNS");
                            Assert.True(first >= 0);
                            Assert.Equal("H12@100", pane[first + 1]);
                            pane[first] = "(03)H12@100+1.5TURNS";
                        }
                        less.AddRange(printed.Where(word => !pane.Any(said => said.Contains(word)))
                            .Select(word => n + " " + type.Mark + " " + slot + ": " + word));
                        if (n == 8) Assert.DoesNotContain(pane, word => word.StartsWith("PILE") && word.EndsWith("CAP") || word.StartsWith("CAPTOP") || word.StartsWith("SOFFIT"));
                    }
                }
            }
            // Workbook 18 is in metres: its cage of 9 mm fills no paper.
            Assert.Equal(new[] { "18 DETAIL: PILE TOE 41 of 91" }, bands);
            Assert.Empty(less);
            Assert.Equal(54, compared);
        }

        private static List<string> Words(Scene scene) => scene.Layers.SelectMany(l => l.Primitives)
            .Select(p => p is Label label ? label.Text : (p as Dimension)?.Text)
            .Where(text => text != null && !text.StartsWith("DETAIL:"))
            .Select(text => text.Replace("\n", "").Replace(" ", "").Replace("\u00B7", "")).ToList();

        [Fact]
        public async Task Only_the_links_and_the_scale_in_the_title_are_left_out()
        {
            var sheets = PileDrawingBodiesTests.Sheets((await SheetTextFitTests.Book(1)).Tables.Values.ToArray());
            var type = sheets.Schedule.Types.Single();
            var ends = PileEnds.Of(SheetSize.A1, type, sheets.Version).Value;
            double tall = ends.Toe.Paper.Height / PileEnds.ToeHeight;
            var plans = PileEnds.Plans(SheetSize.A1, type, PileEnds.HeadWidth, PileEnds.HeadHeight * tall, PileEnds.ToeWidth, PileEnds.ToeHeight * tall);
            foreach (var (drawn, source) in new[] { (ends.Head.Scene, HeadDetailScene.Draw(type, plans.Head, sheets.Version)),
                                                    (ends.Toe.Scene, ToeDetailScene.Draw(type, plans.Toe, sheets.Version)) })
            {
                Assert.Equal(source.Layers.Select(l => (l.Id, l.Role, l.HitPriority)), drawn.Layers.Select(l => (l.Id, l.Role, l.HitPriority)));
                var pairs = source.Layers.SelectMany(l => l.Primitives).Zip(drawn.Layers.SelectMany(l => l.Primitives), (a, b) => (a, b)).ToList();
                Assert.Equal(source.Layers.Sum(l => l.Primitives.Count), pairs.Count);
                foreach (var (a, b) in pairs)
                {
                    Assert.Equal(a.GetType(), b.GetType());
                    foreach (var property in a.GetType().GetProperties().Where(p => p.Name != nameof(Primitive.Entity) && p.GetIndexParameters().Length == 0))
                    {
                        if (property.Name == nameof(Label.Text) && ((string)property.GetValue(a)).StartsWith("DETAIL:")) continue;
                        object before = property.GetValue(a), after = property.GetValue(b);
                        if (a is Label title && title.Text.StartsWith("DETAIL:") && before is Bounds) continue;
                        if (before is IEnumerable all && !(before is string))
                            Assert.Equal(all.Cast<object>().SelectMany(Flat), ((IEnumerable)after).Cast<object>().SelectMany(Flat));
                        else if (before is StrokeStyle stroke)
                            Assert.Equal((stroke.Role, stroke.Kind, stroke.Width, stroke.Unit), (((StrokeStyle)after).Role, ((StrokeStyle)after).Kind,
                                ((StrokeStyle)after).Width, ((StrokeStyle)after).Unit));
                        else Assert.True(Equals(before, after), a.GetType().Name + "." + property.Name);
                    }
                }
            }
        }

        private static IEnumerable<object> Flat(object value) => value is IEnumerable many && !(value is string) ? many.Cast<object>() : new[] { value };
    }
}
