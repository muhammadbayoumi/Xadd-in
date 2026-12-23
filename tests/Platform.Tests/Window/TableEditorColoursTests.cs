using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.designsystem;
using mbi.platform.editing;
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
            Color over = role(t), under = t.Card; // the rows' ground, opaque in every pack (#1698)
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
            Assert.Equal(new WinFormsColors(pack.Colors).Card, colours.Background);
            Assert.Equal(new WinFormsColors(pack.Colors).Background, colours.Page);
            Assert.Equal(255, colours.Background.A);
            Assert.Equal(id, colours.Name);
        }

        [Theory]
        [InlineData("clay.light", 10.9, 9.9, 9.31)]
        [InlineData("clay.dark", 7.25, 6.06, 5.18)]
        public void The_flat_delete_reads_well_on_the_rows_card_in_every_state(string id, double rest, double hover, double pressed)
        {
            TableEditorColours colours = TableEditorColours.From(PackOf(id));

            Assert.Equal(rest, Math.Round(Ratio(colours.DeleteFore, colours.Background), 2));
            Assert.Equal(hover, Math.Round(Ratio(colours.DeleteFore, colours.DeleteHover), 2));
            Assert.Equal(pressed, Math.Round(Ratio(colours.DeleteFore, colours.DeletePressed), 2));
        }

        [Fact]
        public void Clay_light_s_header_band_is_a_shade_of_the_rows_ground()
        {
            // #1698 -7980782972: v26's band is #F3F1EA; the nearest role is muted, over the rows' card.
            TableEditorColours light = TableEditorColours.From(PackRegistry.ClayLight);

            Assert.False(light.Dark);
            Assert.Equal(Color.FromArgb(0xF4, 0xF4, 0xF3).ToArgb(), light.HeaderBack.Value.ToArgb());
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
        [MemberData(nameof(Packs))]
        public void Every_pack_draws_the_headers_as_a_shaded_band_in_quieter_words_with_a_border_edge(string id)
        {
            // #1698, as concept v26 draws them: muted over the rows' card in a light pack, the page's background in a dark one, the
            // words in muted-foreground, the edge in border. Each role is pinned exactly, so another that also clears
            // 4.5:1 fails here.
            Pack pack = PackOf(id);
            TableEditorColours c = TableEditorColours.From(pack);
            var t = new WinFormsColors(pack.Colors);

            Assert.Equal(PackColours.IsDark(pack), c.Dark);
            Assert.Equal(c.Dark ? t.Background : Role(pack, x => x.Muted), c.HeaderBack);
            Assert.NotEqual(c.Background, c.HeaderBack);
            Assert.Equal(PackColours.Over(c.HeaderBack.Value, t.MutedForeground), c.HeaderFore);
            Assert.Equal(PackColours.Over(c.HeaderBack.Value, t.Border), c.HeaderEdge);
            Assert.NotEqual(c.HeaderBack, c.HeaderEdge);
            Assert.True(Ratio(c.HeaderFore.Value, c.HeaderBack.Value) >= 4.5);
            Assert.Equal(255, c.HeaderFore.Value.A);
            Assert.Equal(255, c.HeaderEdge.Value.A);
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
                // A light pack: the cells in its colours, a shaded header band, and lines between the rows alone (#1698).
                light.ApplyTo(grid);
                Assert.Equal(light.Page, grid.BackgroundColor);
                Assert.Equal(light.GridLine, grid.GridColor);
                Assert.Equal(light.Foreground, grid.DefaultCellStyle.ForeColor);
                Assert.Equal(light.Background, grid.DefaultCellStyle.BackColor);
                Assert.Equal(light.HeaderBack.Value, grid.ColumnHeadersDefaultCellStyle.BackColor);
                RowLinesOnly(grid, light);
                Assert.Equal(SystemColors.Highlight, grid.DefaultCellStyle.SelectionBackColor);
                Assert.Equal(SystemColors.HighlightText, grid.DefaultCellStyle.SelectionForeColor);

                // A dark pack, the same way.
                dark.ApplyTo(grid);
                Assert.Equal(dark.Page, grid.BackgroundColor);
                RowLinesOnly(grid, dark);
                Assert.Equal(dark.HeaderBack.Value, grid.ColumnHeadersDefaultCellStyle.BackColor);
                Assert.Equal(dark.HeaderFore.Value, grid.ColumnHeadersDefaultCellStyle.ForeColor);
                Assert.Equal(SystemColors.Highlight, grid.DefaultCellStyle.SelectionBackColor);
                Assert.Equal(SystemColors.HighlightText, grid.DefaultCellStyle.SelectionForeColor);

                // A contrast theme: Windows' colours everywhere, selection included, and a line on every side.
                contrast.ApplyTo(grid);
                Assert.Equal(DataGridViewCellBorderStyle.Single, grid.CellBorderStyle);
                Assert.Equal(DataGridViewHeaderBorderStyle.Single, grid.ColumnHeadersBorderStyle);
                Assert.Equal(DataGridViewHeaderBorderStyle.Single, grid.RowHeadersBorderStyle);
                Assert.Equal(contrast.HeaderBack ?? SystemColors.Control, grid.ColumnHeadersDefaultCellStyle.BackColor);
                Assert.Equal(contrast.HeaderFore ?? SystemColors.WindowText, grid.ColumnHeadersDefaultCellStyle.ForeColor);
                Assert.Equal(SystemColors.Highlight, grid.DefaultCellStyle.SelectionBackColor);
            }
            Assert.Throws<ArgumentNullException>(() => light.ApplyTo(null));
        }

        // One line between rows, as v26's border-bottom: none beside a cell or a header, and a row header that is the row's.
        private static void RowLinesOnly(DataGridView grid, TableEditorColours colours)
        {
            Assert.False(grid.EnableHeadersVisualStyles);
            Assert.Equal(DataGridViewCellBorderStyle.SingleHorizontal, grid.CellBorderStyle);
            Assert.Equal(DataGridViewHeaderBorderStyle.None, grid.ColumnHeadersBorderStyle);
            Assert.Equal(DataGridViewAdvancedCellBorderStyle.Single, grid.AdvancedRowHeadersBorderStyle.Bottom);
            Assert.Equal(DataGridViewAdvancedCellBorderStyle.None, grid.AdvancedRowHeadersBorderStyle.Right);
            Assert.Equal(DataGridViewAdvancedCellBorderStyle.None, grid.AdvancedRowHeadersBorderStyle.Left);
            Assert.Equal(DataGridViewAdvancedCellBorderStyle.None, grid.AdvancedRowHeadersBorderStyle.Top);
            Assert.Equal(colours.Background, grid.RowHeadersDefaultCellStyle.BackColor);
            Assert.Equal(colours.Background, grid.RowHeadersDefaultCellStyle.SelectionBackColor);
        }

        [Theory]
        [MemberData(nameof(Packs))]
        public void The_editor_takes_the_colours_ApplyTo_gives_the_record(string id)
        {
            // #1074: the grid and its record take their colours from one helper, so a change reaches both. The editor starts
            // in another theme, so the switch must leave nothing of it behind.
            AssertTheEditorMatches(TableEditorColours.Contrast(), TableEditorColours.From(PackOf(id)));
        }

        [Fact]
        public void The_editor_takes_the_colours_ApplyTo_gives_the_record_under_a_contrast_theme()
        {
            AssertTheEditorMatches(TableEditorColours.From(PackRegistry.ClayDark), TableEditorColours.Contrast());
        }

        private static void AssertTheEditorMatches(TableEditorColours before, TableEditorColours colours)
        {
            var schema = new TableSchema("t", "T", new string[0], new[] { new ColumnSpec("A", ColumnType.Number, false) },
                                         new TableSheetLayout("T"));
            using (var editor = new TableEditor(schema, before))
            using (var grid = new DataGridView())
            {
                editor.Colours = colours;
                colours.ApplyTo(grid);
                Assert.Equal(grid.BackgroundColor, editor.BackgroundColor);
                Assert.Equal(grid.GridColor, editor.GridColor);
                AssertSameColours(grid.DefaultCellStyle, editor.DefaultCellStyle);
                Assert.Equal(grid.DefaultCellStyle.WrapMode, editor.DefaultCellStyle.WrapMode);
                Assert.Equal(grid.RowsDefaultCellStyle.BackColor, editor.RowsDefaultCellStyle.BackColor);
                Assert.Equal(grid.EnableHeadersVisualStyles, editor.EnableHeadersVisualStyles);
                AssertSameColours(grid.ColumnHeadersDefaultCellStyle, editor.ColumnHeadersDefaultCellStyle);
                Assert.Equal(grid.ColumnHeadersDefaultCellStyle.WrapMode, editor.ColumnHeadersDefaultCellStyle.WrapMode);
                AssertSameColours(grid.RowHeadersDefaultCellStyle, editor.RowHeadersDefaultCellStyle);
                Assert.Equal(grid.ColumnHeadersBorderStyle, editor.ColumnHeadersBorderStyle);
                Assert.Equal(grid.RowHeadersBorderStyle, editor.RowHeadersBorderStyle);
            }
        }

        private static void AssertSameColours(DataGridViewCellStyle expected, DataGridViewCellStyle actual)
        {
            Assert.Equal(expected.BackColor, actual.BackColor);
            Assert.Equal(expected.ForeColor, actual.ForeColor);
            Assert.Equal(expected.SelectionBackColor, actual.SelectionBackColor);
            Assert.Equal(expected.SelectionForeColor, actual.SelectionForeColor);
        }

        [Fact]
        public void The_editor_s_skeleton_is_the_record_s_block_at_the_window_s_dpi()
        {
            // #1074: while the table is read, the grid draws the record's block (SkeletonBlock) in each row of each column but
            // the delete column, in the skeleton colour, at the window's DPI. 144 sets the DPI apart: 3 px under the block's
            // top edge at 144 is above the block a DPI of 96 would draw.
            const int dpi = 144;
            TableEditorColours colours = TableEditorColours.From(PackRegistry.ClayLight);
            Assert.NotEqual(colours.Background.ToArgb(), colours.Skeleton.ToArgb());
            var schema = new TableSchema("t", "T", new string[0], new[]
            {
                new ColumnSpec("A", ColumnType.Number, false),
                new ColumnSpec("B", ColumnType.Number, false),
            }, new TableSheetLayout("T"));
            // No parent, as the corner's tests (#898): a form never shown reads as not visible, and no column is displayed.
            using (var editor = new TableEditor(schema, colours) { Size = new Size(700, 400) })
            {
                IntPtr own = editor.Handle;
                editor.ApplyDpi(dpi);
                editor.BeginLoading();
                using (var bitmap = new Bitmap(editor.Width, editor.Height))
                {
                    editor.DrawToBitmap(bitmap, new Rectangle(0, 0, editor.Width, editor.Height));
                    Func<int, int, int> at = (x, y) => bitmap.GetPixel(x, y).ToArgb();
                    int height = editor.RowTemplate.Height;
                    int drawn = 0, left = 0;
                    foreach (DataGridViewColumn column in editor.Columns)
                    {
                        if (!column.Visible) continue;
                        Rectangle header = editor.GetColumnDisplayRectangle(column.Index, true);
                        for (int row = 0; row < 2; row++)
                        {
                            Rectangle? found = SkeletonBlock.In(header.X, header.Width, editor.ColumnHeadersHeight + row * height, height, dpi);
                            Assert.True(found.HasValue, column.Name);
                            Rectangle block = found.Value;
                            int centre = block.X + block.Width / 2, middle = block.Y + block.Height / 2;
                            if (column == editor.DeleteColumn)
                            {
                                // A column wide enough for a block, left without one.
                                Assert.Equal(colours.Background.ToArgb(), at(centre, middle));
                                left++;
                                continue;
                            }
                            Assert.Equal(colours.Skeleton.ToArgb(), at(centre, middle));
                            Assert.Equal(colours.Skeleton.ToArgb(), at(centre, block.Y + 3));
                            Assert.Equal(colours.Background.ToArgb(), at((block.Right + header.Right) / 2, middle));
                            drawn++;
                        }
                    }
                    Assert.Equal(4, drawn);
                    Assert.Equal(2, left);
                    // The rows' ground starts under the headers, which stay in sight (#1698).
                    Rectangle first = editor.GetColumnDisplayRectangle(0, true);
                    Assert.Equal(colours.HeaderBack.Value.ToArgb(), at(first.X + first.Width / 2, 3));
                }
            }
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
