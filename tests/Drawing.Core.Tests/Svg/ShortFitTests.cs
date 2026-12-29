using System;
using System.IO;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.drawing.svg;
using Xunit;

namespace Platform.Tests.Drawing.Svg
{
    /// <summary>
    /// ShortFit (#2827): the least height that keeps the labels of a drawing clear of each other and of its upright strokes.
    /// Each case is checked against the paper at the height it gives and at one pixel less.
    /// </summary>
    public class ShortFitTests
    {
        private const string Role = "drawing.structure";
        private const int Width = 300, Least = 24, Most = 280;

        // The machine's Segoe UI, read from the fonts folder and nowhere else, as SceneSvgTests reads it.
        private static readonly TrueTypeFont SegoeUI = new TrueTypeFont(
            File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));

        private static Label Name(string text, double x, double y, double size = 11)
            => new Label(default(EntityRef), new Point2(x, y), text, size, SizeUnit.Device, LabelAlignment.MiddleLeft, 0, Role);

        private static Polyline Upright(double x)
            => new Polyline(default(EntityRef), new[] { new Point2(x, 0), new Point2(x, 1) }, false,
                            new StrokeStyle(Role, LineKind.Solid, 1, SizeUnit.Device));

        private static int HeightOf(out Scene scene, params Primitive[] primitives)
        {
            scene = new Scene(new Point2(0, 0), new[] { new Layer("layer", Role, primitives, 0) }, 1, "model");
            int height = Least;
            ShortFit.Of(scene, Width, ref height, Most, FontMeasure.Of(SegoeUI), SegoeUI, null);
            return height;
        }

        private static PaperTransform Paper(Scene scene, int height)
            => SceneSvg.PaperOf(scene, Width, height, FontMeasure.Of(SegoeUI));

        [Fact]
        public void Two_labels_no_longer_meet_at_the_least_height()
        {
            Label low = Name("Low", 0, 0), high = Name("High", 0, 1);
            int height = HeightOf(out var scene, low, high);

            bool Meet(int at) => FontMeasure.OnPaper(low, Paper(scene, at), SegoeUI).Intersects(FontMeasure.OnPaper(high, Paper(scene, at), SegoeUI));
            Assert.InRange(height, Least + 1, Most - 1);
            Assert.Equal((true, false), (Meet(height - 1), Meet(height)));
        }

        [Theory]
        [InlineData("BARS")]
        [InlineData("Bars")]
        public void An_upright_stroke_no_longer_runs_through_a_label_at_the_least_height(string text)
        {
            var name = Name(text, 0, 0.5);
            var stroke = Upright(1);
            int height = HeightOf(out var scene, stroke, name);

            // The marked stroke is a pixel wider on either side, and its halo two more.
            bool Through(int at)
            {
                var paper = Paper(scene, at);
                double reach = paper.PaperLength(0.5 + 1 + Label.HaloDip, SizeUnit.Device);
                return paper.ToPaper(new Point2(1, 0)).X - reach <= FontMeasure.OnPaper(name, paper, SegoeUI).MaxX;
            }
            Assert.InRange(height, Least + 1, Most - 1);
            Assert.Equal((true, false), (Through(height - 1), Through(height)));
        }

        [Fact]
        public void A_drawing_that_is_never_clear_takes_the_full_height()
        {
            Assert.Equal(Most, HeightOf(out _, Name("One", 0, 0), Name("Other", 0, 0)));
        }

        [Fact]
        public void A_drawing_that_is_clear_at_once_keeps_the_height_it_was_given()
        {
            Assert.Equal(Least, HeightOf(out _, Name("One", 0, 0)));
        }
    }
}
