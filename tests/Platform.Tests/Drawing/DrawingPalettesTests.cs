using System;
using System.Drawing;
using System.Linq;
using mbi.platform.designsystem;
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

        // The roles a line, a mark or a label is drawn in: every role but the concrete's area and the lap, which are tints.
        private static readonly string[] LineRoles = DrawingPalettes.Roles.Where(r => r != DrawingPalettes.ConcreteArea && r != "drawing.lap").ToArray();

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
        [InlineData("clay.light")]
        [InlineData("clay.dark")]
        [InlineData("supabase.light")]
        [InlineData("supabase.dark")]
        [InlineData("mbi.light")]
        [InlineData("mbi.dark")]
        public void Every_line_role_holds_the_3_10_margin_on_the_paper(string theme)
        {
            DrawingPalette palette = DrawingPalettes.From(PackOf(theme));
            foreach (string role in LineRoles)
            {
                double ratio = Ratio(palette.Of(role), palette.Background);
                Assert.True(ratio >= 3.10, $"{theme} {role}: {ratio:0.00}");
            }
        }

        [Fact]
        public void Dark_roles_keep_the_margins_with_grey_steel_from_2899()
        {
            AssertSteel(Dark, 0xC2C0B6, 0x9C9A92, 0x737169);
            Assert.Equal(0x256EDC, Rgb(Dark.Of("drawing.alignment")));
            Assert.Equal(0xFAF9F5, Rgb(Dark.Of("drawing.section-cut")));
            Assert.Equal(0xFAF9F5, Rgb(Dark.Of("drawing.annotation")));
            Assert.Equal(0xFAF9F5, Rgb(Dark.Of("drawing.structure")));
            Assert.Equal(0xA8A398, Rgb(Dark.Of("drawing.concrete")));
        }

        [Fact]
        public void Light_roles_keep_457_with_grey_steel_from_2899()
        {
            AssertSteel(Light, 0x3D3D3A, 0x73726C, 0x76756F);
            Assert.Equal(0x1F5FBF, Rgb(Light.Of("drawing.alignment")));
            Assert.Equal(0x2B2B2B, Rgb(Light.Of("drawing.annotation")));
            Assert.Equal(0x2B2B2B, Rgb(Light.Of("drawing.structure")));
            Assert.Equal(0x111820, Rgb(Light.Of("drawing.section-cut")));
        }

        [Theory]
        [InlineData("clay.light")]
        [InlineData("clay.dark")]
        [InlineData("supabase.light")]
        [InlineData("supabase.dark")]
        [InlineData("mbi.light")]
        [InlineData("mbi.dark")]
        public void A_lap_is_one_grey_that_shows_on_the_concrete_and_the_band_and_leaves_the_spiral_to_read(string theme)
        {
            DrawingPalette palette = DrawingPalettes.From(PackOf(theme));
            Color lap = palette.Of("drawing.lap");
            Assert.Equal(0x707070, Rgb(lap));
            var (area, band) = Grounds(theme);
            foreach (Color ground in new[] { area, band })
            {
                Color tint = Over(ground, Color.FromArgb((int)Math.Round(255 * Polygon.FillOpacity), lap));
                Assert.True(Ratio(tint, ground) >= 1.40, $"{theme} lap: {Ratio(tint, ground):0.00}");
                Assert.True(Ratio(palette.Of("drawing.spiral"), tint) >= 2, $"{theme} spiral on the lap: {Ratio(palette.Of("drawing.spiral"), tint):0.00}");
            }
        }

        [Fact]
        public void The_dark_concrete_area_is_recessed_to_191917()
        {
            // Stage 6, answer 2: the area is drawn at Polygon.FillOpacity over the paper and comes out #191917.
            Color area = Over(Dark.Background, Color.FromArgb((int)Math.Round(255 * Polygon.FillOpacity), Dark.Of(DrawingPalettes.ConcreteArea)));
            Assert.Equal(0x191917, Rgb(area));
        }

        private static void AssertSteel(DrawingPalette palette, int bar, int ring, int spiral)
        {
            foreach (string role in LineRoles.Where(r => r.StartsWith("drawing.bar", StringComparison.Ordinal)))
                Assert.Equal(bar, Rgb(palette.Of(role)));
            Assert.Equal(ring, Rgb(palette.Of("drawing.ring")));
            Assert.Equal(spiral, Rgb(palette.Of("drawing.spiral")));
        }

        [Fact]
        public void Mint_steel_uses_the_greys_from_2899()
        {
            AssertSteel(DrawingPalettes.From(PackRegistry.SupabaseLight), 0x464646, 0x696969, 0x767676);
            AssertSteel(DrawingPalettes.From(PackRegistry.SupabaseDark), 0xBCBDBC, 0x989A99, 0x696B6A);
        }

        [Fact]
        public void Mbi_steel_has_greys_of_its_own()
        {
            AssertSteel(DrawingPalettes.From(PackRegistry.MbiLight), 0x616161, 0x6F6F6F, 0x777777);
            AssertSteel(DrawingPalettes.From(PackRegistry.MbiDark), 0xCCCCCC, 0x9D9D9D, 0x777777);
        }

        [Theory]
        [InlineData("mbi.light")]
        [InlineData("mbi.dark")]
        public void Mbi_draws_from_white_to_black_with_no_hue(string theme)
        {
            DrawingPalette palette = DrawingPalettes.From(PackOf(theme));
            foreach (string role in DrawingPalettes.Roles) AssertNoHue(theme + " " + role, palette.Of(role));
            AssertNoHue(theme + " paper", palette.Background);
            AssertNoHue(theme + " ink", palette.Ink);
            AssertNoHue(theme + " selection", palette.Selection);
            AssertNoHue(theme + " focus", palette.Ring);
            // Nothing is told apart by hue, so the alignment must not have the selection's shade.
            Assert.NotEqual(Rgb(palette.Selection), Rgb(palette.Of("drawing.alignment")));
        }

        private static void AssertNoHue(string what, Color c) =>
            Assert.True(c.R == c.G && c.G == c.B, $"{what}: #{Rgb(c):X6}");

        // The concrete as drawn, and the light band over it.
        private static (Color Area, Color Band) Grounds(string id)
        {
            bool dark = PackOf(id).Appearance == "dark";
            DrawingPalette palette = DrawingPalettes.From(PackOf(id));
            Color concrete = palette.Of(DrawingPalettes.ConcreteArea);
            Color area = Over(palette.Background, Color.FromArgb((int)Math.Round(255 * Polygon.FillOpacity), concrete));
            Color ground = Over(area, Color.FromArgb((int)Math.Round(255 * (dark ? .65 : .85)), dark ? concrete : palette.Background));
            return (area, Over(ground, Color.FromArgb((int)Math.Round(255 * .15), palette.Selection)));
        }

        private static Pack PackOf(string id) => PackRegistry.All.Single(p => p.Id == id);

        [Theory]
        [InlineData("clay.light")]
        [InlineData("clay.dark")]
        [InlineData("supabase.light")]
        [InlineData("supabase.dark")]
        [InlineData("mbi.light")]
        [InlineData("mbi.dark")]
        public void Lines_hold_on_concrete_and_steel_holds_on_the_band(string id)
        {
            bool dark = PackOf(id).Appearance == "dark";
            DrawingPalette palette = DrawingPalettes.From(PackOf(id));
            var (area, band) = Grounds(id);
            foreach (string role in LineRoles)
            {
                Color line = palette.Of(role);
                if (dark || role != "drawing.concrete")
                    Assert.True(Ratio(line, area) >= (dark ? 3.60 : 3), $"{id} {role} on concrete: {Ratio(line, area)}");
                if (role.StartsWith("drawing.bar", StringComparison.Ordinal) || role == "drawing.ring" || role == "drawing.spiral")
                    Assert.True(Ratio(line, band) >= 3.10, $"{id} {role} on band: {Ratio(line, band)}");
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
