using System;
using System.Drawing;
using System.Linq;
using mbi.platform.drawing;
using Xunit;

namespace Platform.Tests.Drawing
{
    internal static class SamplePrint
    {
        internal static readonly PrintPalette Palette = new PrintPalette("T-",
            new[] { "drawing.rail", "drawing.rail.1", "drawing.rail.2", "drawing.hoop", "drawing.coil" }, new[] { "drawing.coil" });
    }

    /// <summary>Standard line weights and print colours, with a sample product's extra roles.</summary>
    public class PrintPaletteTests
    {
        [Fact]
        public void A_CAD_prefix_identifies_each_refused_character()
        {
            Assert.Throws<ArgumentNullException>(() => new PrintPalette(null));
            Assert.Equal("", new PrintPalette("").LayerPrefix);
            Assert.Equal("A 1-_.$", new PrintPalette("A 1-_.$").LayerPrefix);
            foreach (char c in "<>/\\\":;?*|,=`\0\t\n\r\u007f\u009f")
            {
                var error = Assert.Throws<ArgumentException>(() => new PrintPalette("A" + c + "B"));
                Assert.Equal("layerPrefix", error.ParamName);
                Assert.Contains(char.IsControl(c) ? $"U+{(int)c:X4}" : $"'{c}'", error.Message);
            }
        }

        [Fact]
        public void The_weights_are_ISO_128_20_line_group_0_5()
        {
            Assert.Equal(0.25, PrintPalette.ThinMm);
            Assert.Equal(0.5, PrintPalette.ThickMm);
        }

        [Theory]
        [InlineData("drawing.section-cut")]
        [InlineData("drawing.sheet.frame")]
        [InlineData("drawing.sheet.table")]
        public void Only_sheet_borders_and_cut_marks_print_thick_by_default(string role)
        {
            Assert.Equal(0.5, PrintPalette.Default.WeightMm(role));
        }

        [Theory]
        [InlineData("drawing.rail")]
        [InlineData("drawing.rail.1")]
        [InlineData("drawing.rail.2")]
        [InlineData("drawing.coil")]
        [InlineData("drawing.hoop")]
        [InlineData("drawing.concrete")]
        [InlineData("drawing.concrete.area")]
        [InlineData("drawing.structure")]
        [InlineData("drawing.alignment")]
        [InlineData("drawing.annotation")]
        [InlineData("drawing.lap")]
        [InlineData("drawing.link")]
        [InlineData("drawing.sheet.rule")]
        [InlineData("drawing.sheet.text")]
        public void The_concrete_and_the_rest_print_thin(string role)
        {
            Assert.Equal(0.25, PrintPalette.Default.WeightMm(role));
        }

        [Theory]
        [InlineData("drawing.unknown")]
        [InlineData("")]
        [InlineData(null)]
        [InlineData("DRAWING.RAIL")]   // a thick role's name in another case: the match is ordinal, as the screen palette's is
        public void A_role_it_does_not_know_prints_thin(string role)
        {
            Assert.Equal(0.25, SamplePrint.Palette.WeightMm(role));
        }

        [Fact]
        public void Every_screen_role_has_a_print_weight()
        {
            foreach (string role in DrawingRoles.All)
            {
                double mm = PrintPalette.Default.WeightMm(role);
                Assert.True(mm == PrintPalette.ThinMm || mm == PrintPalette.ThickMm, role + " prints at " + mm + " mm.");
            }

            Assert.Equal("", PrintPalette.Default.LayerPrefix);
        }

        [Fact]
        public void It_prints_black_on_white()
        {
            DrawingPalette print = PrintPalette.Colours();

            Assert.Equal(Color.White.ToArgb(), print.Background.ToArgb());
            Assert.Equal(Color.Black.ToArgb(), print.Ink.ToArgb());
            Assert.Equal(Color.Black.ToArgb(), print.Selection.ToArgb());
            Assert.Equal(Color.Black.ToArgb(), print.Ring.ToArgb());
        }

        [Fact]
        public void Every_role_is_black_but_the_concrete_area()
        {
            DrawingPalette print = PrintPalette.Colours();

            foreach (string role in DrawingRoles.All.Where(r => r != DrawingRoles.ConcreteArea))
            {
                Assert.True(print.Names(role), role);
                Assert.Equal(Color.Black.ToArgb(), print.Of(role).ToArgb());
            }

            // A concrete area is not tinted on paper: its outline carries it, as in a contrast theme.
            Assert.Equal(Color.White.ToArgb(), print.Of(DrawingRoles.ConcreteArea).ToArgb());
            Assert.Equal(Color.Black.ToArgb(), print.Of("drawing.unknown").ToArgb());
        }
    }
}
