using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// The words of a drawing laid out for its pane (#1593): a shaft with its levels, two letters and a name, all in one column.
    /// A character is 5 px wide and a line 12.5 px high (<see cref="DrawingSamples.Box"/>), so no test here needs a font.
    /// </summary>
    public class AnnotationFitTests
    {
        private const string Role = "drawing.annotation", Name = "P1", Note = "drawn to fit";
        private static readonly EntityRef Pile = new EntityRef("pile", "P1");
        private static readonly StrokeStyle Thin = new StrokeStyle(Role, LineKind.Solid, 1, SizeUnit.Device);
        private static readonly Point2 CutA = new Point2(-1, 0.2), CutB = new Point2(-1, 0.1);

        // One a unit, and two close together at the foot, where the second then fills the margin.
        private static readonly double[] Depths = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 9.9, 10 };
        private static readonly string[] Levels = Depths.Select(d => "level " + d).ToArray();

        /// <summary>Today's window lays the words out again at each zoom, and the drawing stays where the user put it.</summary>
        [Fact]
        public void A_zoomed_drawing_stays_where_it_is_and_shows_every_word()
        {
            var size = new Size(100, 400);
            string name = "P4-NORTH-ABUTMENT";   // wider than the pane, so it wraps here too
            ViewTransform zoom = LabelledFit.Of(Scene(name), size, 96, 1e9, DrawingSamples.Box).ZoomAt(new PointF(50, 200), 3);

            var (words, _, view) = Laid(name, size, zoom);

            Assert.Same(zoom, view);
            Assert.Equal(Levels.Concat(new[] { "A", "B", Note, name }).OrderBy(t => t), words.Select(w => w.Text.Replace("\n", "")).OrderBy(t => t));
            AssertClear(words, view);
        }

        [Fact]
        public void A_letter_that_moved_has_one_line_to_its_cut()
        {
            var (words, lines, _) = Laid(Name, new Size(400, 600));

            Label letter = words.Single(w => w.Text == "A");
            Assert.NotEqual(CutA.Y, letter.Anchor.Y);
            Polyline leader = Assert.Single(lines, l => l.Points[0].Equals(CutA));
            Assert.Equal(letter.Anchor, leader.Points[1]);
        }

        /// <summary>In a low pane the first letter takes the note's place, and the second, which finds none, is not drawn over the others.</summary>
        [Theory]
        [InlineData(600, "A B " + Note)]
        [InlineData(300, "A")]
        public void The_note_gives_way_to_a_letter_and_a_letter_to_the_levels(int height, string besides)
        {
            var (words, _, view) = Laid(Name, new Size(400, height));

            Assert.Equal(besides, string.Join(" ", words.Select(w => w.Text).Except(Levels).Where(t => t != Name)));
            Assert.Empty(Levels.Except(words.Select(w => w.Text)));
            AssertClear(words, view);
        }

        [Fact]
        public void A_long_name_breaks_at_its_spaces_and_hyphens()
        {
            // 13 characters fit on a line.
            var (words, _, _) = Laid("P4-NORTH-ABUTMENT TEMPORARY WORKS", new Size(100, 600));

            Assert.Equal(new[] { "P4-NORTH-", "ABUTMENT", "TEMPORARY", "WORKS" },
                         words.Single(w => w.Text.StartsWith("P4")).Text.Split('\n').Select(line => line.Trim()));
        }

        // ---------- helpers ----------

        private static (Label[] Words, Polyline[] Lines, ViewTransform View) Laid(string name, Size size, ViewTransform zoom = null)
        {
            var (scene, view) = AnnotationFit.ForLayer("words")(Scene(name), size, 96, 1e9, DrawingSamples.Box, zoom);
            IReadOnlyList<Primitive> layer = scene.Layers.Single(l => l.Id == "words").Primitives;
            return (layer.OfType<Label>().ToArray(), layer.OfType<Polyline>().ToArray(), view);
        }

        // Both letters stand on the first level, each with a line from its cut, and the name on the last one.
        private static Scene Scene(string name)
        {
            Polyline Line(Point2 from, Point2 to) => new Polyline(Pile, new[] { from, to }, false, Thin);
            Label Word(string text, double y) => new Label(Pile, new Point2(0, y), text, 10 * Label.CapHeightPerEm, SizeUnit.Device, LabelAlignment.Centre, 0, Role);
            Polyline a = Line(CutA, new Point2(0, 0.2)), b = Line(CutB, new Point2(0, 0.1));
            var words = new List<Primitive>
            {
                a, Word("A", 0.2).WithAnnotation(AnnotationKind.Mark, CutA, a), b, Word("B", 0.1).WithAnnotation(AnnotationKind.Mark, CutB, b),
                Word(name, -10.1).WithAnnotation(AnnotationKind.Title), Word(Note, -10.2).WithAnnotation(AnnotationKind.Note)
            };
            words.AddRange(Depths.Select((d, i) => Word(Levels[i], -d)));
            return new Scene(default, new[] { new Layer("shaft", Role, new[] { Line(new Point2(0, 0), new Point2(0, -10)) }, 0), new Layer("words", Role, words, 1) }, 1, "v");
        }

        private static void AssertClear(Label[] words, ViewTransform view)
        {
            var boxes = words.Select(w =>
            {
                SizeF box = DrawingSamples.Box(w, view.DeviceLength(w.Em, w.Unit));
                PointF at = view.ToDevice(w.Anchor);
                return (w.Text, Box: new RectangleF(at.X - box.Width / 2, at.Y - box.Height / 2, box.Width, box.Height));
            }).ToArray();
            Assert.Empty(boxes.SelectMany((b, i) => boxes.Take(i).Where(o => o.Box.IntersectsWith(b.Box)).Select(o => o.Text + " / " + b.Text)));
        }
    }
}
