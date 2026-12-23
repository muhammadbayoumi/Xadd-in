using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform;
using mbi.platform.designsystem;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.window.core;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>The table's card (#1698 -7980521223, concept v26): its height, its edge, its corners and its ground.</summary>
    public partial class TableViewTests
    {
        private static TableSnapshot Many(int rows) =>
            Read(Enumerable.Range(1, rows).Select(i => new[] { CellValue.FromText("P" + i), CellValue.FromNumber(i) }).ToArray());

        private static int RowsHeight(TableView table) => table.Editor.Rows.GetRowsHeight(DataGridViewElementStates.Visible);

        private static Bitmap Drawn(TableView table)
        {
            var picture = new Bitmap(table.Width, table.Height);
            table.DrawToBitmap(picture, new Rectangle(Point.Empty, table.Size));
            return picture;
        }

        [Fact]
        public void The_card_ends_at_the_last_row_whose_line_is_the_cards_edge()
        {
            With(Light, (window, view, table) =>
            {
                table.Bind(TwoPiles());
                table.PerformLayout();
                // The edge over the headers, then the headers and the rows; the last row's own line is the edge under them.
                Assert.Equal(new Rectangle(0, 0, table.ClientSize.Width, 1 + table.Editor.ColumnHeadersHeight + RowsHeight(table)), table.Card);
                Assert.Equal(1, table.Editor.Left);
                Assert.Equal(1, table.Editor.Top);
                Assert.Equal(table.ClientSize.Width - 2, table.Editor.Width);
                Assert.Equal(table.Card.Bottom, table.Editor.Bottom);
                Assert.False(table.Editor.Region.IsVisible(new Point(table.Editor.Width / 2, table.Editor.Height - 1)), "the last row's line shows beside the edge");
                Assert.True(table.Editor.Region.IsVisible(new Point(table.Editor.Width / 2, table.Editor.Height - 2)));
            });
        }

        [Fact]
        public void A_table_higher_than_its_room_scrolls_inside_the_whole_edge()
        {
            With(Light, (window, view, table) =>
            {
                table.Bind(Many(60));
                table.PerformLayout();
                Assert.Equal(table.ClientRectangle, table.Card);
                Assert.Equal(Rectangle.Inflate(table.Card, -1, -1), table.Editor.Bounds);
                Assert.True(table.Editor.Region.IsVisible(new Point(table.Editor.Width / 2, table.Editor.Height - 1)));
            });
        }

        [Fact]
        public void An_empty_table_and_one_being_read_keep_the_whole_room_and_the_empty_state_stands_on_the_card()
        {
            With(Light, (window, view, table) =>
            {
                table.Bind(Read());
                table.PerformLayout();
                Assert.Equal(table.ClientRectangle, table.Card);
                Control empty = table.EmptyStateControl;
                Assert.Equal(TableEditorColours.For(Light).Background, empty.BackColor);
                Assert.True(empty.Left >= 1 && empty.Right < table.Card.Right, "the empty state covers the card's edge");
                Assert.True(empty.Bottom < table.Card.Bottom, "the empty state covers the card's edge");

                table.Bind(TwoPiles());
                Assert.True(table.Card.Height < table.ClientSize.Height);
                table.BeginLoading();
                Assert.Equal(table.ClientRectangle, table.Card);
            });
        }

        public static TheoryData<string> Packs()
        {
            var packs = new TheoryData<string>();
            foreach (Pack pack in PackRegistry.All) packs.Add(pack.Id);
            return packs;
        }

        [Theory]
        [MemberData(nameof(Packs))]
        public void The_corners_show_the_page_and_the_edge_the_border(string pack)
        {
            WindowTheme theme = WindowTheme.From(PackRegistry.All.Single(p => p.Id == pack));
            TableEditorColours colours = TableEditorColours.For(theme);
            With(theme, (window, view, table) =>
            {
                table.Bind(TwoPiles());
                table.PerformLayout();
                Assert.Equal(colours.Background, table.Editor.BackgroundColor);
                using (Bitmap drawn = Drawn(table))
                {
                    Rectangle card = table.Card;
                    foreach (Point corner in new[] { new Point(0, 0), new Point(card.Right - 1, 0), new Point(0, card.Bottom - 1), new Point(card.Right - 1, card.Bottom - 1) })
                        Assert.Equal(theme.Background.ToArgb(), drawn.GetPixel(corner.X, corner.Y).ToArgb());
                    foreach (Point side in new[] { new Point(card.Width / 2, 0), new Point(0, card.Height / 2), new Point(card.Right - 1, card.Height / 2), new Point(card.Width / 2, card.Bottom - 1) })
                        Assert.Equal(colours.GridLine.ToArgb(), drawn.GetPixel(side.X, side.Y).ToArgb());
                    // The page under the card, not the grid's ground.
                    Assert.Equal(theme.Background.ToArgb(), drawn.GetPixel(card.Width / 2, card.Bottom + 5).ToArgb());
                    // Inside the arc the header band meets the edge: no pixel of the page between them.
                    Assert.Equal(colours.HeaderBack.Value.ToArgb(), drawn.GetPixel(8, 8).ToArgb());
                }
            });
        }

        [Fact]
        public void The_card_follows_its_rows_its_caption_and_the_dpi()
        {
            With(Light, (window, view, table) =>
            {
                table.Bind(TwoPiles());
                table.PerformLayout();
                int two = table.Card.Height;
                table.Bind(Many(3));
                Assert.Equal(two + table.Editor.Rows[0].Height, table.Card.Height);

                table.Caption = "Spiral";
                table.PerformLayout();
                Assert.Equal(table.CaptionControl.Bottom, table.Card.Top);

                ChangeDpi(window, 144);
                table.PerformLayout();
                Assert.Equal(1 + table.Editor.ColumnHeadersHeight + RowsHeight(table), table.Card.Height);
                // The corner is 12 at 96 DPI and 18 at 144.
                Assert.False(table.Editor.Region.IsVisible(new Point(3, 3)));
            });
        }

        [Theory]
        [InlineData(96, 14, 6)]
        [InlineData(144, 21, 9)]
        public void A_heading_stands_close_over_its_table_and_a_block_apart_from_the_table_above_it(int dpi, int apart, int close)
        {
            With(Light, (window, view, table) =>
            {
                if (dpi != 96) ChangeDpi(window, dpi);
                table.Caption = "Spiral";
                Assert.Equal((0, close), (table.CaptionControl.Padding.Top, table.CaptionControl.Padding.Bottom));
                int first = table.CaptionControl.Height;

                table.UnderAnother = true;
                Assert.Equal((apart, close), (table.CaptionControl.Padding.Top, table.CaptionControl.Padding.Bottom));
                Assert.Equal(first + apart, table.CaptionControl.Height);
            });
        }

        [Fact]
        public void A_pages_body_stands_in_from_the_pages_sides_and_its_empty_state_does_not()
        {
            using (var area = new PageArea(Light, Light.Page, null) { Size = new Size(600, 400) })
            using (var body = new Panel())
            {
                IntPtr made = area.Handle;
                area.Show(new WindowPage("piles", "Piles"), body);
                area.PerformLayout();
                Assert.Equal(new Rectangle(14, 14, 572, 372), body.Bounds);

                area.ApplyDpi(144);
                area.PerformLayout();
                Assert.Equal(new Rectangle(21, 21, 558, 358), body.Bounds);

                area.Show(new WindowPage("piles", "Piles", emptyText: "Nothing yet.") { State = PageState.Empty }, body);
                area.PerformLayout();
                Assert.Equal(area.Content.ClientRectangle, area.Content.Controls[0].Bounds);
            }
        }

        [Theory]
        [InlineData(96, 14)]
        [InlineData(144, 21)]
        public void A_part_that_scrolls_reaches_the_pages_edge_with_the_room_inside_it(int dpi, int inset)
        {
            using (var area = new PageArea(Light, Light.Page, null) { Size = new Size(600, 400) })
            using (var body = new PageBody())
            {
                IntPtr made = area.Handle;
                if (dpi != 96) area.ApplyDpi(dpi);
                Panel scroll = PageBody.MakeScroll();
                var tables = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1 };
                var table = new Panel { Height = 900, Margin = Padding.Empty };
                tables.Controls.Add(table);
                var line = new Panel { Dock = DockStyle.Top, Height = 30 };
                scroll.Controls.Add(tables);
                body.Controls.AddRange(new Control[] { scroll, line });
                area.Show(new WindowPage("cage", "Cage"), body);
                area.PerformLayout();

                Rectangle page = area.Content.ClientRectangle;
                Assert.Equal(page, body.Bounds);
                Assert.Equal(new Rectangle(inset, inset, 600 - 2 * inset, 30), line.Bounds);
                Assert.Equal(Rectangle.FromLTRB(inset, inset + 30, 600, 400), scroll.Bounds);
                // The bar is at the edge, the tables keep the room up to it, and after the last one.
                Assert.True(scroll.VerticalScroll.Visible);
                Assert.Equal(600 - SystemInformation.VerticalScrollBarWidth - 2 * inset, tables.Width);
                scroll.AutoScrollPosition = new Point(0, 9999);
                Assert.Equal(scroll.ClientSize.Height - inset, scroll.PointToClient(table.PointToScreen(new Point(0, 900))).Y);

                // With no line, and with nothing to scroll, the room is the same.
                line.Visible = false;
                table.Height = 100;
                body.PerformLayout();
                Assert.Equal(inset, scroll.Top);
                Assert.False(scroll.VerticalScroll.Visible);
                Assert.Equal(600 - 2 * inset, tables.Width);
            }
        }

        [Fact]
        public void The_bar_of_the_part_that_scrolls_takes_the_windows_look()
        {
            // Left to Windows it is a white strip in a dark pack.
            var api = new DrawnFrameTests.FakeApi();
            using (var area = new PageArea(Dark, Dark.Page, api) { Size = new Size(600, 400) })
            using (var body = new PageBody())
            {
                IntPtr made = area.Handle;
                body.Controls.Add(PageBody.MakeScroll());
                area.Show(new WindowPage("cage", "Cage"), body);
                Assert.Equal("dark", api.ExplorerLookOf[body.Controls[0].Handle]);
                area.ApplyTheme(Light);
                Assert.Equal("light", api.ExplorerLookOf[body.Controls[0].Handle]);
                area.ApplyTheme(WindowTheme.Contrast());
                Assert.Equal("off", api.ExplorerLookOf[body.Controls[0].Handle]);

                // A page filled again, as a Recognize fills it.
                area.ApplyTheme(Dark);
                api.ExplorerLookOf.Clear();
                body.Controls[0].Dispose();
                body.Controls.Add(PageBody.MakeScroll());
                Assert.Equal("dark", api.ExplorerLookOf[body.Controls[0].Handle]);
            }
        }

        // The colour the table draws at a point of a row, from the row header's left edge.
        private static Color At(Bitmap picture, TableView table, int row, int x) =>
            picture.GetPixel(table.Editor.Left + x, table.Editor.Top + table.Editor.ColumnHeadersHeight + row * table.Editor.Rows[0].Height + 4);

        // Where a column starts in the grid, added up: Windows measures no cell of a grid that is not on screen.
        private static int LeftOf(TableView table, DataGridViewColumn column) =>
            table.Editor.RowHeadersWidth + table.Editor.Columns.Cast<DataGridViewColumn>().Where(c => c.DisplayIndex < column.DisplayIndex).Sum(c => c.Width);

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void The_current_row_is_shaded_with_a_bar_at_its_left_and_moves_with_the_cursor(bool dark)
        {
            WindowTheme theme = dark ? Dark : Light;
            TableEditorColours colours = TableEditorColours.For(theme);
            With(theme, (window, view, table) =>
            {
                table.Bind(TwoPiles());
                table.PerformLayout();
                for (int current = 0; current < 2; current++)
                {
                    table.Editor.CurrentCell = table.Editor.Rows[current].Cells[0];
                    using (Bitmap picture = Drawn(table))
                    {
                        Assert.Equal(colours.CurrentRowBar.ToArgb(), At(picture, table, current, 2).ToArgb());
                        Assert.Equal(colours.CurrentRow.Value.ToArgb(), At(picture, table, current, 3).ToArgb());
                        // The last data column, clear of its words, and the ×'s cell.
                        int last = LeftOf(table, table.Editor.Columns[1]) + 2;
                        Assert.Equal(colours.CurrentRow.Value.ToArgb(), At(picture, table, current, last).ToArgb());
                        int delete = LeftOf(table, table.Editor.Columns["mbi.delete"]) + 1;
                        Assert.Equal(colours.CurrentRow.Value.ToArgb(), At(picture, table, current, delete).ToArgb());
                        foreach (int x in new[] { 2, 3, last, delete })
                            Assert.Equal(colours.Background.ToArgb(), At(picture, table, 1 - current, x).ToArgb());
                    }
                }
            });
        }

        [Fact]
        public void A_current_row_with_an_edge_of_its_own_is_shaded_without_the_bar()
        {
            With(Light, (window, view, table) =>
            {
                table.Bind(TwoPiles());
                table.PerformLayout();
                table.Editor.CurrentCell = table.Editor.Rows[0].Cells[0];
                Assert.True(table.Editor.SetFinding(table.Editor.Rows[0].Tag as TableEditorRow, null, Severity.Warning, "Check this pile."));
                TableEditorColours colours = TableEditorColours.For(Light);
                using (Bitmap picture = Drawn(table))
                {
                    Assert.Equal(colours.CurrentRow.Value.ToArgb(), At(picture, table, 0, 1).ToArgb());
                    int first = LeftOf(table, table.Editor.Columns[0]);
                    Assert.Equal(colours.Warning.Value.ToArgb(), At(picture, table, 0, first).ToArgb());
                }
            });
        }

        [Fact]
        public void One_of_several_tables_shades_its_row_only_while_it_has_the_keys_and_a_contrast_theme_never()
        {
            With(Light, (window, view, table) =>
            {
                table.Bind(TwoPiles());
                table.Editor.CurrentCell = table.Editor.Rows[0].Cells[0];
                Assert.True(table.Editor.CurrentRowShownAt(0));
                table.OneOfSeveral = true;
                Assert.Equal(table.Editor.SelectionShown, table.Editor.CurrentRowShownAt(0));
                table.Editor.RowMenu.Show(table.Editor, Point.Empty);
                Assert.True(table.Editor.CurrentRowShownAt(0));
                table.Editor.RowMenu.Close();
                table.OneOfSeveral = false;
                table.ApplyTheme(WindowTheme.Contrast());
                Assert.False(table.Editor.CurrentRowShownAt(0));
            });
        }

        [Fact]
        public void Every_word_of_the_current_row_can_be_read_and_its_bar_seen_in_every_pack()
        {
            foreach (Pack pack in PackRegistry.All)
            {
                TableEditorColours c = TableEditorColours.From(pack);
                foreach (Color words in new[] { c.Foreground, c.DerivedText, c.CurrentRowInherited })
                    Assert.True(PackColours.ContrastRatio(words, c.CurrentRow.Value) >= 4.5, pack.Id);
                Assert.True(PackColours.ContrastRatio(c.CurrentRowBar, c.CurrentRow.Value) >= 3.0, pack.Id);
            }
        }

        [Fact]
        public void A_contrast_theme_and_a_record_draw_no_card()
        {
            With(Light, (window, view, table) =>
            {
                table.Bind(TwoPiles());
                view.ApplyTheme(WindowTheme.Contrast());
                table.PerformLayout();
                Assert.Equal(Rectangle.Empty, table.Card);
                Assert.Null(table.Editor.Region);
                Assert.Equal(TableEditorColours.Contrast().Page, table.Editor.BackgroundColor);
                Assert.Equal(table.ClientRectangle, table.Editor.Bounds);

                view.ApplyTheme(Dark);
                table.PerformLayout();
                Assert.NotEqual(Rectangle.Empty, table.Card);
                Assert.NotNull(table.Editor.Region);
            });
        }
    }
}
