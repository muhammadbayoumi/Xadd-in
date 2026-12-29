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
        // A name in Arabic, a character the font lacks, a pair and half a pair, as in a name that was cut.
        [Theory]
        [InlineData("A-01 \u00B7 P1")]
        [InlineData("\u0628\u0644\u0627 1")]
        [InlineData("\u4E2D 1")]
        [InlineData("P \uD83D\uDE00")]
        public void A_line_is_as_wide_as_the_svg_writes_it(string text)
        {
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            var measure = FontMeasure.Of(font);
            Label Name(string text) => new Label(default, new Point2(0, 0), text, 10.5 * Label.CapHeightPerEm, SizeUnit.Device,
                LabelAlignment.BottomLeft, 0, "drawing.annotation", false);
            var label = Name(text);
            var scene = new Scene(default, new[] { new Layer("names", "drawing.annotation", new[] { label }, 0) }, 1, "v");
            var svg = XElement.Parse(SceneSvg.Write(scene, SceneSvg.PaperOf(scene, 10), font, PrintPalette.Default));
            double width = (double)svg.Descendants().Attributes("textLength").Single() * 96 / 25.4;
            var one = measure(label, 10.5);
            var two = measure(Name(text + "\r\ni"), 10.5);
            Assert.InRange(Math.Abs(width - one.Width), 0, 0.01);
            Assert.Equal(one.Width, two.Width);
            Assert.Equal(2 * one.Height, two.Height);
            Assert.Equal(measure(Name("P \u4E2D"), 10.5), measure(Name("P \uD83D"), 10.5));   // Neither is in the font.
        }
    }
}
