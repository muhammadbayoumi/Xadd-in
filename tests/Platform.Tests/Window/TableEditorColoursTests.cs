using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.designsystem;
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
        [InlineData("clay.light", 18.43, 16.75, 4.82)]
        [InlineData("clay.dark", 12.55, 10.49, 4.69)]
        public void The_row_menu_is_the_popover_with_the_contrast_the_sheet_measured(string id, double text, double hover, double off)
        {
            TableEditorColours colours = TableEditorColours.From(PackOf(id));

            Assert.Equal(Role(PackOf(id), t => t.Popover), colours.MenuBack);
            // W-S7's sheet (SHEET.md, contrast table): text and text under the pointer pass AA; an item turned off is exempt.
            Assert.Equal(text, Ratio(colours.MenuFore, colours.MenuBack), 2);
            Assert.Equal(hover, Ratio(colours.MenuFore, colours.MenuHover), 2);
            Assert.Equal(off, Ratio(colours.MenuOff, colours.MenuBack), 2);
            Assert.All(new[] { colours.MenuBack, colours.MenuFore, colours.MenuHover, colours.MenuBorder, colours.MenuOff }, c => Assert.Equal(255, c.A));
        }

        [Fact]
        public void A_contrast_theme_s_row_menu_is_windows_own()
        {
            TableEditorColours colours = TableEditorColours.Contrast();
            Assert.Equal(SystemColors.Menu, colours.MenuBack);
            Assert.Equal(SystemColors.MenuText, colours.MenuFore);
            Assert.Equal(SystemColors.GrayText, colours.MenuOff);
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

        public static TheoryData<string> DarkPacks
        {
            get
            {
                var data = new TheoryData<string>();
                foreach (Pack pack in PackRegistry.All.Where(PackColours.IsDark)) data.Add(pack.Id);
                return data;
            }
        }

        [Theory]
        [MemberData(nameof(DarkPacks))]
        public void A_dark_pack_draws_the_headers_in_secondary_with_foreground_text_and_an_input_edge(string id)
        {
            // #147 item 29: a dark pack's header is secondary over the background, its text foreground over that, and its
            // edge input over that. Each role is pinned exactly, so another role that also clears 4.5:1 fails here.
            Pack pack = PackOf(id);
            TableEditorColours dark = TableEditorColours.From(pack);
            var t = new WinFormsColors(pack.Colors);

            Assert.True(dark.Dark);
            Assert.Equal(Role(pack, x => x.Secondary), dark.HeaderBack);
            Assert.NotEqual(t.Background, dark.HeaderBack);
            Assert.Equal(PackColours.Over(dark.HeaderBack.Value, t.Foreground), dark.HeaderFore);
            Assert.Equal(PackColours.Over(dark.HeaderBack.Value, t.Input), dark.HeaderEdge);
            Assert.NotEqual(dark.HeaderBack, dark.HeaderEdge);
            Assert.True(Ratio(dark.HeaderFore.Value, dark.HeaderBack.Value) >= 4.5);
            Assert.Equal(255, dark.HeaderFore.Value.A);
            Assert.Equal(255, dark.HeaderEdge.Value.A);
        }

        [Fact]
        public void Every_dark_pack_in_the_pin_is_checked()
        {
            Assert.Contains("clay.dark", DarkPacks.Cast<object[]>().Select(row => (string)row[0]));
            Assert.Contains("supabase.dark", DarkPacks.Cast<object[]>().Select(row => (string)row[0]));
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

        [Fact]
        public void ApplyTo_colours_a_grid_in_each_theme_and_leaves_selection_to_Windows()
        {
            // #1022's review, S7: the shared helper the record uses (#1054's gate, tests SHOULD-5).
            TableEditorColours light = TableEditorColours.From(PackRegistry.ClayLight);
            TableEditorColours dark = TableEditorColours.From(PackRegistry.ClayDark);
            TableEditorColours contrast = TableEditorColours.Contrast();
            using (var grid = new DataGridView())
            {
                // A light pack: the cells in its colours, the headers Windows' own.
                light.ApplyTo(grid);
                Assert.Equal(light.Background, grid.BackgroundColor);
                Assert.Equal(light.GridLine, grid.GridColor);
                Assert.Equal(light.Foreground, grid.DefaultCellStyle.ForeColor);
                Assert.Equal(light.Background, grid.DefaultCellStyle.BackColor);
                Assert.True(grid.EnableHeadersVisualStyles);
                Assert.Equal(DataGridViewHeaderBorderStyle.Raised, grid.ColumnHeadersBorderStyle);
                Assert.Equal(DataGridViewHeaderBorderStyle.Raised, grid.RowHeadersBorderStyle);
                Assert.Equal(SystemColors.Highlight, grid.DefaultCellStyle.SelectionBackColor);
                Assert.Equal(SystemColors.HighlightText, grid.DefaultCellStyle.SelectionForeColor);

                // A dark pack draws its headers flat, in its colours.
                dark.ApplyTo(grid);
                Assert.Equal(dark.Background, grid.BackgroundColor);
                Assert.False(grid.EnableHeadersVisualStyles);
                Assert.Equal(DataGridViewHeaderBorderStyle.Single, grid.ColumnHeadersBorderStyle);
                Assert.Equal(DataGridViewHeaderBorderStyle.Single, grid.RowHeadersBorderStyle);
                Assert.Equal(dark.HeaderBack.Value, grid.ColumnHeadersDefaultCellStyle.BackColor);
                Assert.Equal(dark.HeaderFore.Value, grid.ColumnHeadersDefaultCellStyle.ForeColor);
                Assert.Equal(dark.HeaderBack.Value, grid.RowHeadersDefaultCellStyle.SelectionBackColor);
                Assert.Equal(SystemColors.Highlight, grid.DefaultCellStyle.SelectionBackColor);
                Assert.Equal(SystemColors.HighlightText, grid.DefaultCellStyle.SelectionForeColor);

                // A contrast theme: Windows' colours everywhere, selection included.
                contrast.ApplyTo(grid);
                Assert.Equal(contrast.HeaderBack ?? SystemColors.Control, grid.ColumnHeadersDefaultCellStyle.BackColor);
                Assert.Equal(contrast.HeaderFore ?? SystemColors.WindowText, grid.ColumnHeadersDefaultCellStyle.ForeColor);
                Assert.Equal(SystemColors.Highlight, grid.DefaultCellStyle.SelectionBackColor);
            }
            Assert.Throws<ArgumentNullException>(() => light.ApplyTo(null));
        }

        [Fact]
        public void PaintHeaderEdge_draws_the_edge_under_a_dark_pack_s_headers_and_none_under_contrast()
        {
            TableEditorColours dark = TableEditorColours.From(PackRegistry.ClayDark);
            Assert.True(dark.HeaderEdge.HasValue);
            Assert.True(Painted(dark, out Color under));
            Assert.Equal(dark.HeaderEdge.Value.ToArgb(), under.ToArgb());
            Assert.False(Painted(TableEditorColours.Contrast(), out under));
            Assert.Throws<ArgumentNullException>(() => dark.PaintHeaderEdge(null));
        }

        // Draws a grid of one column in the colours, never shown; true when PaintHeaderEdge drew a header, with the colour
        // of the header's last pixel row.
        private static bool Painted(TableEditorColours colours, out Color under)
        {
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(400, 200) })
            using (var grid = new DataGridView { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None })
            {
                grid.Columns.Add("a", "A");
                colours.ApplyTo(grid);
                bool drew = false;
                grid.CellPainting += (s, e) => { if (colours.PaintHeaderEdge(e)) drew = true; };
                form.Controls.Add(grid);
                IntPtr made = form.Handle;
                IntPtr g = grid.Handle;
                using (var bitmap = new Bitmap(grid.Width, grid.Height))
                {
                    grid.DrawToBitmap(bitmap, new Rectangle(0, 0, grid.Width, grid.Height));
                    under = bitmap.GetPixel(grid.RowHeadersWidth + 10, grid.ColumnHeadersHeight - 1);
                }
                return drew;
            }
        }
    }
}
