using System;
using System.Drawing;
using System.Linq;
using mbi.platform.drawing;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// The canvas's palettes (#149, C2): Clay's paper, ink, link and ring from Oxygen's pack, and the drawing roles the
    /// owner chose (#149 -7769594435 stage 3, #623 -7799822625 the 3.10:1 margin, #149 -7834551849 stage 6). Every ratio
    /// is WCAG 2.2's (1.4.11: a line needs 3:1; the owner's margin is 3.10:1).
    /// </summary>
    public class DrawingPalettesTests
    {
        private static readonly DrawingPalette Light = DrawingPalettes.From(PackRegistry.ClayLight);
        private static readonly DrawingPalette Dark = DrawingPalettes.From(PackRegistry.ClayDark);

        // The roles a line, a mark or a label is drawn in: every role but the concrete's area, which is a tint.
        private static readonly string[] LineRoles = DrawingPalettes.Roles.Where(r => r != DrawingPalettes.ConcreteArea).ToArray();

        [Fact]
        public void The_paper_ink_and_selection_are_Clays()
        {
            Assert.Equal(Color.FromArgb(0xFA, 0xF9, 0xF5).ToArgb(), Light.Background.ToArgb());
            Assert.Equal(Color.FromArgb(0x14, 0x14, 0x13).ToArgb(), Light.Ink.ToArgb());
            Assert.Equal(Color.FromArgb(0xAE, 0x56, 0x30).ToArgb(), Light.Selection.ToArgb());
            Assert.Equal(Color.FromArgb(0x26, 0x26, 0x24).ToArgb(), Dark.Background.ToArgb());
            Assert.Equal(Color.FromArgb(0xFA, 0xF9, 0xF5).ToArgb(), Dark.Ink.ToArgb());
            Assert.Equal(Color.FromArgb(0xD9, 0x77, 0x57).ToArgb(), Dark.Selection.ToArgb());
        }

        [Fact]
        public void The_link_is_the_selections_brand_colour()
        {
            Assert.Equal(Light.Selection.ToArgb(), Light.Of(DrawingPalettes.Link).ToArgb());
            Assert.Equal(Dark.Selection.ToArgb(), Dark.Of(DrawingPalettes.Link).ToArgb());
        }

        [Fact]
        public void The_ring_is_the_packs_ring_laid_over_the_paper()
        {
            // Clay's ring is the foreground at 70 % (0xB3): over the paper it is opaque.
            Assert.Equal(255, Light.Ring.A);
            Assert.Equal(255, Dark.Ring.A);
            Assert.Equal(Over(Light.Background, Color.FromArgb(0xB3, 0x14, 0x14, 0x13)).ToArgb(), Light.Ring.ToArgb());
            Assert.Equal(Over(Dark.Background, Color.FromArgb(0xB3, 0xFA, 0xF9, 0xF5)).ToArgb(), Dark.Ring.ToArgb());
        }

        [Fact]
        public void Light_concrete_is_the_owners_3_10_margin()
        {
            // Stage 6, answer 1 (#672): #938E81, 3.10:1 on the paper.
            Assert.Equal(Color.FromArgb(0x93, 0x8E, 0x81).ToArgb(), Light.Of("drawing.concrete").ToArgb());
            Assert.Equal(Color.FromArgb(0x93, 0x8E, 0x81).ToArgb(), Light.Of(DrawingPalettes.ConcreteArea).ToArgb());
            Assert.True(Ratio(Light.Of("drawing.concrete"), Light.Background) >= 3.10);
        }

        [Theory]
        [InlineData("light")]
        [InlineData("dark")]
        public void Every_line_role_holds_the_3_10_margin_on_the_paper(string theme)
        {
            DrawingPalette palette = theme == "light" ? Light : Dark;
            foreach (string role in LineRoles)
            {
                double ratio = Ratio(palette.Of(role), palette.Background);
                Assert.True(ratio >= 3.10, $"{theme} {role}: {ratio:0.00}");
            }
        }

        [Fact]
        public void Dark_roles_are_the_owners_margin_values()
        {
            // #623 Q2: each dark role lightened, hue kept, to the least value at 3.10:1 on #262624.
            Assert.Equal(0x256EDC, Rgb(Dark.Of("drawing.alignment")));
            Assert.Equal(0x256EDC, Rgb(Dark.Of("drawing.lap")));
            Assert.Equal(0xC34A1D, Rgb(Dark.Of("drawing.bar")));
            Assert.Equal(0xC34A1D, Rgb(Dark.Of("drawing.bar.1")));
            Assert.Equal(0x218151, Rgb(Dark.Of("drawing.bar.2")));
            Assert.Equal(0x885CBF, Rgb(Dark.Of("drawing.bar.3")));
            Assert.Equal(0x9C6600, Rgb(Dark.Of("drawing.bar.4")));
            Assert.Equal(0x0E7D87, Rgb(Dark.Of("drawing.ring")));
            Assert.Equal(0xD91B66, Rgb(Dark.Of("drawing.spiral")));
            Assert.Equal(0xFAF9F5, Rgb(Dark.Of("drawing.section-cut")));
            Assert.Equal(0xFAF9F5, Rgb(Dark.Of("drawing.annotation")));
            Assert.Equal(0xFAF9F5, Rgb(Dark.Of("drawing.structure")));
            Assert.Equal(0xA8A398, Rgb(Dark.Of("drawing.concrete")));
        }

        [Fact]
        public void Light_roles_are_the_test_palettes_of_457()
        {
            // Stage 3 (-7769594435): light keeps #457's test palette; concrete alone moved (stage 6, answer 1).
            Assert.Equal(0x1F5FBF, Rgb(Light.Of("drawing.alignment")));
            Assert.Equal(0x1F5FBF, Rgb(Light.Of("drawing.lap")));
            Assert.Equal(0x2B2B2B, Rgb(Light.Of("drawing.annotation")));
            Assert.Equal(0x2B2B2B, Rgb(Light.Of("drawing.structure")));
            Assert.Equal(0xB4441B, Rgb(Light.Of("drawing.bar")));
            Assert.Equal(0xB4441B, Rgb(Light.Of("drawing.bar.1")));
            Assert.Equal(0x1F7A4D, Rgb(Light.Of("drawing.bar.2")));
            Assert.Equal(0x6B3FA0, Rgb(Light.Of("drawing.bar.3")));
            Assert.Equal(0x8A5A00, Rgb(Light.Of("drawing.bar.4")));
            Assert.Equal(0x0E7C86, Rgb(Light.Of("drawing.ring")));
            Assert.Equal(0x111820, Rgb(Light.Of("drawing.section-cut")));
            Assert.Equal(0xC2185B, Rgb(Light.Of("drawing.spiral")));
        }

        [Fact]
        public void The_dark_concrete_area_is_recessed_to_191917_and_every_line_on_it_holds_3_60()
        {
            // Stage 6, answer 2: the area is drawn at Polygon.FillOpacity over the paper and comes out #191917.
            Color area = Over(Dark.Background, Color.FromArgb((int)Math.Round(255 * Polygon.FillOpacity), Dark.Of(DrawingPalettes.ConcreteArea)));
            Assert.Equal(0x191917, Rgb(area));
            foreach (string role in LineRoles)
            {
                double ratio = Ratio(Dark.Of(role), area);
                Assert.True(ratio >= 3.60, $"dark {role} on the area: {ratio:0.00}");
            }
        }

        [Fact]
        public void The_light_concrete_area_keeps_every_line_on_it_at_3_to_1()
        {
            Color area = Over(Light.Background, Color.FromArgb((int)Math.Round(255 * Polygon.FillOpacity), Light.Of(DrawingPalettes.ConcreteArea)));
            foreach (string role in LineRoles.Where(r => r != "drawing.concrete"))
            {
                double ratio = Ratio(Light.Of(role), area);
                Assert.True(ratio >= 3.0, $"light {role} on the area: {ratio:0.00}");
            }
        }

        [Fact]
        public void A_contrast_theme_takes_Windows_own_colours()
        {
            DrawingPalette contrast = DrawingPalettes.Contrast();
            Assert.Equal(Opaque(SystemColors.Window), contrast.Background.ToArgb());
            Assert.Equal(Opaque(SystemColors.WindowText), contrast.Ink.ToArgb());
            Assert.Equal(Opaque(SystemColors.Highlight), contrast.Selection.ToArgb());
            Assert.Equal(Opaque(SystemColors.WindowText), contrast.Ring.ToArgb());
            Assert.Equal(Opaque(SystemColors.HotTrack), contrast.Of(DrawingPalettes.Link).ToArgb());
            foreach (string role in LineRoles.Where(r => r != DrawingPalettes.Link))
                Assert.Equal(Opaque(SystemColors.WindowText), contrast.Of(role).ToArgb());
            // No fill shows: the outlines in WindowText carry the area.
            Assert.Equal(Opaque(SystemColors.Window), contrast.Of(DrawingPalettes.ConcreteArea).ToArgb());
        }

        [Fact]
        public void Every_role_the_palettes_name_is_named_in_each()
        {
            foreach (string role in DrawingPalettes.Roles)
            {
                Assert.True(Light.Names(role), "light " + role);
                Assert.True(Dark.Names(role), "dark " + role);
                Assert.True(DrawingPalettes.Contrast().Names(role), "contrast " + role);
            }
        }

        [Fact]
        public void A_null_pack_is_refused()
        {
            Assert.Throws<ArgumentNullException>(() => DrawingPalettes.From(null));
        }

        internal static Color Over(Color under, Color over)
        {
            double a = over.A / 255.0;
            return Color.FromArgb(
                (int)Math.Round(over.R * a + under.R * (1 - a)),
                (int)Math.Round(over.G * a + under.G * (1 - a)),
                (int)Math.Round(over.B * a + under.B * (1 - a)));
        }

        internal static double Ratio(Color a, Color b)
        {
            double la = Luminance(a), lb = Luminance(b);
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }

        private static double Luminance(Color c) => 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);

        private static double Channel(int v)
        {
            double s = v / 255.0;
            return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }

        private static int Rgb(Color c) => c.ToArgb() & 0xFFFFFF;

        private static int Opaque(Color c) => Color.FromArgb(255, c.R, c.G, c.B).ToArgb();
    }
}
