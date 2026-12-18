using System;
using System.Drawing;
using mbi.platform.window;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// The table editor's colours from Oxygen's packs (W-S7, #147): each part takes the role Oxygen's rules give it
    /// (decision 0036, app-window-table-delete-flat), laid over the background, and every colour is opaque.
    /// </summary>
    public class TableEditorColoursTests
    {
        private static Color Role(Pack pack, Func<WinFormsColors, Color> role)
        {
            var t = new WinFormsColors(pack.Colors);
            Color over = role(t), under = t.Background;
            float a = over.A / 255f;
            return over.A == 255 ? over : Color.FromArgb(
                (int)Math.Round(over.R * a + under.R * (1 - a)),
                (int)Math.Round(over.G * a + under.G * (1 - a)),
                (int)Math.Round(over.B * a + under.B * (1 - a)));
        }

        private static double Ratio(Color a, Color b)
        {
            Func<int, double> channel = v =>
            {
                double s = v / 255.0;
                return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
            };
            Func<Color, double> l = c => 0.2126 * channel(c.R) + 0.7152 * channel(c.G) + 0.0722 * channel(c.B);
            double la = l(a), lb = l(b);
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }

        public static TheoryData<string> Packs => new TheoryData<string> { "clay.light", "clay.dark", "supabase.light", "supabase.dark" };

        private static Pack PackOf(string id)
        {
            foreach (Pack pack in PackRegistry.All)
            {
                if (pack.Id == id) return pack;
            }
            throw new ArgumentException(id);
        }

        [Theory]
        [MemberData(nameof(Packs))]
        public void The_flat_delete_takes_the_roles_of_rule_0036(string id)
        {
            Pack pack = PackOf(id);
            TableEditorColours colours = TableEditorColours.From(pack);

            Assert.Equal(Role(pack, t => t.MutedForeground), colours.DeleteFore);
            Assert.Equal(Role(pack, t => t.Accent), colours.DeleteHover);
            Assert.Equal(Role(pack, t => t.Tertiary), colours.DeletePressed);
            Assert.Equal(Role(pack, t => t.TertiaryForeground), colours.DeleteOff);
            Assert.Equal(Role(pack, t => t.Muted), colours.Skeleton);
            Assert.Equal(Role(pack, t => t.Border), colours.GridLine);
            Assert.Equal(Role(pack, t => t.Foreground), colours.Foreground);
            Assert.Equal(new WinFormsColors(pack.Colors).Background, colours.Background);
            Assert.Equal(id, colours.Name);
        }

        [Theory]
        [InlineData("clay.light", 10.34, 9.39, 8.89)]
        [InlineData("clay.dark", 8.31, 7.04, 5.97)]
        public void The_flat_delete_reads_at_the_ratios_the_rule_quotes(string id, double rest, double hover, double pressed)
        {
            TableEditorColours colours = TableEditorColours.From(PackOf(id));

            Assert.Equal(rest, Math.Round(Ratio(colours.DeleteFore, colours.Background), 2));
            Assert.Equal(hover, Math.Round(Ratio(colours.DeleteFore, colours.DeleteHover), 2));
            Assert.Equal(pressed, Math.Round(Ratio(colours.DeleteFore, colours.DeletePressed), 2));
        }

        [Fact]
        public void A_light_pack_leaves_the_headers_to_Windows()
        {
            TableEditorColours light = TableEditorColours.From(PackRegistry.ClayLight);

            Assert.False(light.Dark);
            Assert.Null(light.HeaderBack);
            Assert.Null(light.HeaderFore);
            Assert.Null(light.HeaderEdge);
        }

        [Fact]
        public void A_dark_pack_draws_the_headers_in_secondary_with_an_input_edge()
        {
            Pack pack = PackRegistry.ClayDark;
            TableEditorColours dark = TableEditorColours.From(pack);
            var t = new WinFormsColors(pack.Colors);

            Assert.True(dark.Dark);
            Assert.Equal(Role(pack, x => x.Secondary), dark.HeaderBack);
            Assert.NotNull(dark.HeaderFore);
            Assert.NotNull(dark.HeaderEdge);
            Assert.NotEqual(dark.HeaderBack, dark.HeaderEdge);
            Assert.True(Ratio(dark.HeaderFore.Value, dark.HeaderBack.Value) >= 4.5);
            Assert.Equal(255, dark.HeaderEdge.Value.A);
            Assert.NotEqual(t.Background, dark.HeaderBack);
        }

        [Theory]
        [MemberData(nameof(Packs))]
        public void Every_colour_is_opaque(string id)
        {
            TableEditorColours c = TableEditorColours.From(PackOf(id));
            foreach (Color colour in new[] { c.Background, c.Foreground, c.GridLine, c.DeleteFore, c.DeleteHover, c.DeletePressed, c.DeleteOff, c.Skeleton })
                Assert.Equal(255, colour.A);
        }

        [Fact]
        public void A_pack_is_required()
        {
            Assert.Throws<ArgumentNullException>(() => TableEditorColours.From(null));
        }
    }
}
