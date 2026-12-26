using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.drawing.svg;
using Xunit;

namespace Platform.Tests.Drawing.Pdf
{
    public class FontMeasureTests
    {
        [Fact]
        public void The_longest_line_matches_the_svg_and_each_line_adds_one_pitch()
        {
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            var measure = FontMeasure.Of(font);
            Label Name(string text) => new Label(default, new Point2(0, 0), text, 10.5 * Label.CapHeightPerEm, SizeUnit.Device,
                LabelAlignment.BottomLeft, 0, "drawing.annotation", false);
            var label = Name("A-01 · P1");
            var scene = new Scene(default, new[] { new Layer("names", "drawing.annotation", new[] { label }, 0) }, 1, "v");
            var svg = XElement.Parse(SceneSvg.Write(scene, SceneSvg.PaperOf(scene, 10), font));
            double width = (double)svg.Descendants().Attributes("textLength").Single() * 96 / 25.4;
            var one = measure(label, 10.5);
            var two = measure(Name("A-01 · P1\r\nB"), 10.5);
            Assert.InRange(Math.Abs(width - one.Width), 0, 0.01);
            Assert.Equal(one.Width, two.Width);
            Assert.Equal(2 * one.Height, two.Height);
        }
    }
}
