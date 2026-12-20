using System;
using System.Drawing;
using System.Linq;
using mbi.platform.drawing;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// The print palette (#1115, #1106 T2): black ink on white paper, at ISO 128-20 line group 0.5's two weights, which
    /// the owner chose for the approval sheet (#1106 issuecomment-7886138002, Q1). The reinforcement prints thick and
    /// the concrete outline thin, as ISO 3766 draws them (the coordinator's ruling, #1106 issuecomment-7886184799).
    /// A weight is compared exactly, as the constant it is, and a colour by <c>ToArgb()</c>, as DrawingPalettesTests
    /// compares them.
    /// </summary>
    public class PrintPaletteTests
    {
        [Fact]
        public void The_weights_are_ISO_128_20_line_group_0_5()
        {
            Assert.Equal(0.25, PrintPalette.ThinMm);
            Assert.Equal(0.5, PrintPalette.ThickMm);
        }

        [Theory]
        [InlineData("drawing.bar")]
        [InlineData("drawing.bar.1")]
        [InlineData("drawing.bar.2")]
        [InlineData("drawing.bar.3")]
        [InlineData("drawing.bar.4")]
        [InlineData("drawing.spiral")]
        [InlineData("drawing.ring")]
        [InlineData("drawing.section-cut")]
        [InlineData("drawing.sheet.frame")]
        [InlineData("drawing.sheet.table")]
        public void The_reinforcement_and_the_cut_marks_print_thick(string role)
        {
            Assert.Equal(0.5, PrintPalette.WeightMm(role));
        }

        [Theory]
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
            Assert.Equal(0.25, PrintPalette.WeightMm(role));
        }

        [Theory]
        [InlineData("drawing.unknown")]
        [InlineData("")]
        [InlineData(null)]
        [InlineData("DRAWING.BAR")]   // a thick role's name in another case: the match is ordinal, as the screen palette's is
        public void A_role_it_does_not_know_prints_thin(string role)
        {
            Assert.Equal(0.25, PrintPalette.WeightMm(role));
        }

        [Fact]
        public void Every_screen_role_has_a_print_weight()
        {
            foreach (string role in DrawingPalettes.Roles)
            {
                double mm = PrintPalette.WeightMm(role);
                Assert.True(mm == PrintPalette.ThinMm || mm == PrintPalette.ThickMm, role + " prints at " + mm + " mm.");
            }

            // Every thick role is a screen role or one of the sheet's paper roles (#1118); they are ten, each once, in order.
            foreach (string role in PrintPalette.ThickRoles)
                Assert.True(DrawingPalettes.Roles.Contains(role) || role.StartsWith("drawing.sheet.", StringComparison.Ordinal), role);
            Assert.Equal(10, PrintPalette.ThickRoles.Count);
            Assert.Equal(10, PrintPalette.ThickRoles.Distinct().Count());
            Assert.Equal(
                new[] { "drawing.bar", "drawing.bar.1", "drawing.bar.2", "drawing.bar.3", "drawing.bar.4", "drawing.ring", "drawing.section-cut", "drawing.spiral", "drawing.sheet.frame", "drawing.sheet.table" },
                PrintPalette.ThickRoles);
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

            foreach (string role in DrawingPalettes.Roles.Where(r => r != DrawingPalettes.ConcreteArea))
            {
                Assert.True(print.Names(role), role);
                Assert.Equal(Color.Black.ToArgb(), print.Of(role).ToArgb());
            }

            // A concrete area is not tinted on paper: its outline carries it, as in a contrast theme.
            Assert.Equal(Color.White.ToArgb(), print.Of(DrawingPalettes.ConcreteArea).ToArgb());
            Assert.Equal(Color.Black.ToArgb(), print.Of("drawing.unknown").ToArgb());
        }
    }
}
