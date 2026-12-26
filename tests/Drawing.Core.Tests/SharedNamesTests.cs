using mbi.platform;
using mbi.platform.drawing;
using Xunit;
using static Platform.Tests.Drawing.DrawingSamples;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// What the painter, the picking, the sheet and its PDF read from one place (#1956 task 11): the sizes a label is drawn at,
    /// the words of a scale bar, and the names of the colour roles.
    /// </summary>
    public class SharedNamesTests
    {
        [Theory]
        [InlineData(9.99, 96, false)]     // under 10 DIP: too small to read
        [InlineData(10, 96, true)]
        [InlineData(19.99, 192, false)]   // the same 10 DIP on a screen of twice the density
        [InlineData(20, 192, true)]
        [InlineData(2048, 96, true)]      // the largest em GDI+ makes a font for
        [InlineData(2048.1, 96, false)]
        [InlineData(double.NaN, 96, false)]
        public void A_label_is_drawn_from_ten_device_independent_pixels_up_to_the_largest_em(double emPixels, double dpi, bool drawn)
            => Assert.Equal(drawn, LabelSizes.Drawn(emPixels, dpi));

        [Fact]
        public void A_label_too_small_or_too_large_to_draw_is_not_picked()
        {
            var label = new Label(new EntityRef("t", "name"), Grid, "P1", 0.4, SizeUnit.World, LabelAlignment.Centre, 0, "drawing.annotation");
            var scene = new Scene(Grid, new[] { new Layer("names", "drawing.annotation", new Primitive[] { label }, 0) }, 1, "one label");
            // Whether a click on the label finds it where its em is this many device pixels.
            bool Picked(double emPixels, double dpi = 96)
                => HitTesting.Pick(scene, new ViewTransform(emPixels / label.Em, 1, Grid, Screen, dpi), Grid, 4, Box) != null;

            Assert.False(Picked(9.9));
            Assert.True(Picked(10.1));
            Assert.True(Picked(2040));
            Assert.False(Picked(2056));
            Assert.False(Picked(19.8, 192));   // the same size to the eye on a screen of twice the density
            Assert.True(Picked(20.2, 192));
        }

        [Fact]
        public void A_scale_bar_says_its_length_in_metres_in_the_view()
        {
            Assert.Equal("60 m", SymbolLayout.ScaleBarText(new ViewTransform(1, 1, Grid, Screen, 96), 60));
            Assert.Equal("0.6 m", SymbolLayout.ScaleBarText(new ViewTransform(100, 1, Grid, Screen, 96), 60));
        }

        [Fact]
        public void The_roles_are_the_fifteen_every_palette_names()
            => Assert.Equal(new[]
            {
                "drawing.alignment", "drawing.annotation", "drawing.bar", "drawing.bar.1", "drawing.bar.2", "drawing.bar.3", "drawing.bar.4",
                "drawing.concrete", "drawing.concrete.area", "drawing.lap", "drawing.link", "drawing.ring", "drawing.section-cut",
                "drawing.spiral", "drawing.structure",
            }, DrawingRoles.All);
    }
}
