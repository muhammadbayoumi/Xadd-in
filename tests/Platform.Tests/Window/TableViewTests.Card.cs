using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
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

        // The owner's words on #1887: the new row shows at once, and nothing is cut off. A page sizes a stacked table to its need.
        [Theory]
        [InlineData(96, 700)]
        [InlineData(144, 700)]
        [InlineData(192, 900)]
        [InlineData(96, 100)]
        public void An_empty_table_shows_its_new_row_over_its_words_and_cuts_neither(int dpi, int width)
        {
            With(Light, (window, view, table) =>
            {
                if (dpi != 96) ChangeDpi(window, dpi);
                table.Dock = DockStyle.None;
                table.Bind(Read());
                table.SetEmpty("No longitudinal zones for this pile type yet.", null, null);
                table.ShowNewRowLine = true;
                table.Size = table.GetPreferredSize(new Size(width, 0));
                table.PerformLayout();

                Assert.True(table.ShowsEmpty);
                Control empty = table.EmptyStateControl;
                // The grid is never on screen here, so its rows are placed by their heights.
                Assert.True(empty.Top >= table.Editor.Top + table.Editor.ColumnHeadersHeight + table.Editor.Rows[0].Height, "the words' panel covers the new row");
                Control words = empty.Controls["C1.words"];
                Assert.True(words.Top >= 0 && words.Bottom <= empty.ClientSize.Height, "the words are cut: " + words.Bounds + " in " + empty.ClientSize);
                bool across = table.Editor.ColumnsNeed() > width - 2;
                Assert.Equal(width == 100, across);
                if (across) Assert.True(empty.Bottom <= table.Editor.Bottom - SystemInformation.HorizontalScrollBarHeight, "the words' panel covers the scroll bar");

                // Typed in, the new row is a row: the words go.
                table.Editor.CurrentCell = table.Editor.Rows[0].Cells[table.Editor.Columns["Pile"].Index];
                table.GoToNewRowLine();
                Assert.True(table.ShowsEmpty);
                Assert.Equal(1, table.Editor.RowCount);
                Assert.Equal(0, table.Editor.CurrentCell.RowIndex);

                // One that cannot be changed has no new row: the words stand under its headers.
                table.Editor.SetReadOnly("The workbook is read-only.");
                table.PerformLayout();
                Assert.Equal(table.Editor.Top + table.Editor.ColumnHeadersHeight, table.EmptyStateControl.Top);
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
            (table.Editor.RowHeadersVisible ? table.Editor.RowHeadersWidth : 0) + table.Editor.Columns.Cast<DataGridViewColumn>().Where(c => c.DisplayIndex < column.DisplayIndex).Sum(c => c.Width);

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
                    int first = LeftOf(table, table.Editor.Columns[0]);
                    Assert.Equal(colours.Warning.Value.ToArgb(), At(picture, table, 0, first).ToArgb());
                    Assert.Equal(colours.CurrentRow.Value.ToArgb(), At(picture, table, 0, first + 4).ToArgb());
                }
            });
        }

        // The dark or light pixels of the words in a part of a row, whatever they say: those far from the row's own ground.
        private static int Inked(Bitmap picture, TableView table, int row, int from, int to)
        {
            Color ground = At(picture, table, row, from);
            int inked = 0;
            Rectangle at = table.Editor.GetRowDisplayRectangle(row, false);
            for (int y = 3; y < at.Height - 3; y++)
                for (int x = from; x < to; x++)
                {
                    Color c = picture.GetPixel(table.Editor.Left + x, table.Editor.Top + at.Top + y);
                    if (Math.Abs(c.R - ground.R) + Math.Abs(c.G - ground.G) + Math.Abs(c.B - ground.B) > 60) inked++;
                }
            return inked;
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void The_new_row_says_its_grey_words_over_its_blank_cells_and_shows_no_delete(bool marks)
        {
            With(Light, (window, view, table) =>
            {
                table.Bind(TwoPiles());
                table.ShowRowMarks = marks;
                table.NewRowText = "New pile with words that run on past its first cell";
                table.ShowNewRowLine = true;
                Form form = table.FindForm();
                form.Show();
                Application.DoEvents();
                TableEditor editor = table.Editor;
                int star = editor.RowCount - 1;
                editor.CurrentCell = editor.Rows[0].Cells[0];
                int second = LeftOf(table, editor.Columns["Length"]);
                int delete = LeftOf(table, editor.DeleteColumn);
                using (Bitmap picture = Drawn(table))
                {
                    Assert.True(Inked(picture, table, star, second - 20, second) > 0);
                    Assert.True(Inked(picture, table, star, second + 2, second + 40) > 0);
                    Assert.Equal(0, Inked(picture, table, star, delete + 2, delete + editor.DeleteColumn.Width - 2));
                    Assert.True(Inked(picture, table, 0, delete + 2, delete + editor.DeleteColumn.Width - 2) > 0);
                }
                Assert.Equal(string.Empty, editor.Rows[star].Cells[editor.DeleteColumn.Index].ToolTipText);
                Assert.Equal(table.NewRowText, editor.RowName(star));

                // The first value makes it a row like any other: its words go, its × comes, and a new line follows.
                editor.CurrentCell = editor.Rows[star].Cells["Length"];
                Assert.True(editor.BeginEdit(false));
                editor.EditingControl.Text = "12";
                Assert.True(editor.EndEdit());
                Application.DoEvents();
                Assert.Equal(star + 2, editor.RowCount);
                editor.CurrentCell = editor.Rows[0].Cells[0];
                using (Bitmap picture = Drawn(table))
                {
                    Assert.Equal(0, Inked(picture, table, star, second + 2, second + 20));
                    Assert.True(Inked(picture, table, star, delete + 2, delete + editor.DeleteColumn.Width - 2) > 0);
                }
            });
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void The_new_rows_words_go_while_the_cursor_or_a_typed_value_would_cut_them_and_come_back(bool marks)
        {
            With(Light, (window, view, table) =>
            {
                table.Bind(TwoPiles());
                table.ShowRowMarks = marks;
                table.NewRowText = "New pile with words that run on past its first cell";
                table.ShowNewRowLine = true;
                var other = new TextBox { Dock = DockStyle.Top };
                table.FindForm().Controls.Add(other);
                table.FindForm().Show();
                TableEditor editor = table.Editor;
                for (int i = 0; i < 40 && !TakeFocus(table); i++) System.Threading.Thread.Sleep(50);
                int star = editor.RowCount - 1;
                int first = LeftOf(table, editor.Columns["Pile"]);
                int second = LeftOf(table, editor.Columns["Length"]);
                // The cursor is drawn only while the table holds the keys, which another test's window may take (#1934).
                bool keys = true;
                bool Words(int from, int to)
                {
                    using (Bitmap picture = keys ? DrawnFocused(table) : Drawn(table)) return Inked(picture, table, star, from, to) > 0;
                }

                editor.CurrentCell = editor.Rows[0].Cells["Pile"];
                Assert.True(Words(second + 2, second + 40));

                // The cursor on the first cell: the words do not go on after it in another colour.
                editor.CurrentCell = editor.Rows[star].Cells["Pile"];
                Assert.False(Words(second + 2, second + 40));

                // On the next cell, which they run over: none before it, but the star where no column at the left has it.
                Assert.True(TakeFocus(table) && DrawsTheRow(editor, () => editor.CurrentCell = editor.Rows[star].Cells["Length"]));
                Assert.False(Words(first + 30, second - 2));
                Assert.Equal(!marks, Words(first + 6, first + 25));

                // Short words end before that cell, so they stay until a value is typed, and come back on Esc.
                table.NewRowText = "N";
                int from = marks ? first + 6 : first + 18;
                Assert.True(Words(from, first + 40));
                // Beside the left column's star, the words have none of their own: the one letter ends where it would begin.
                if (marks) Assert.False(Words(first + 24, first + 40));
                Assert.True(TakeFocus(table) && DrawsTheRow(editor, () => editor.BeginEdit(false)));
                Assert.True(editor.IsCurrentCellInEditMode);
                Assert.False(Words(from, first + 40));
                Assert.True(TakeFocus(table) && DrawsTheRow(editor, () => { editor.CancelEdit(); editor.EndEdit(); }));
                Assert.True(Words(from, first + 40));

                // Without the keys the cursor is not drawn, so it cuts nothing.
                table.NewRowText = "New pile with words that run on past its first cell";
                Assert.False(Words(second + 2, second + 40));
                keys = false;
                Assert.True(other.Focus());
                Application.DoEvents();
                Assert.False(editor.SelectionShown);
                Assert.True(Words(second + 2, second + 40));
            });
        }

        // Windows moves the scrolled columns' pixels and draws only the strip that comes into view, while the words start in the
        // key, which does not scroll: without the row drawn again, "* New pile type" became "* New type" (#1869's gate).
        [Fact]
        public void The_new_row_is_drawn_whole_again_as_the_table_scrolls_sideways()
        {
            With(Light, (window, view, table) =>
            {
                table.Bind(TwoPiles());
                table.NewRowText = "New pile type";
                table.ShowNewRowLine = true;
                TableEditor editor = table.Editor;
                DataGridViewColumn wide = editor.Columns["Length"];
                wide.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                wide.MinimumWidth = 1200;
                table.FindForm().Show();
                Application.DoEvents();
                Assert.Contains(editor.RowCount - 1, RowsDrawn(editor, () => editor.HorizontalScrollingOffset = 25));
                Assert.Equal(25, editor.HorizontalScrollingOffset);
            });
        }

        [Fact]
        public void Unpinning_and_scrolling_past_the_key_keeps_the_whole_new_row_prompt()
        {
            With(Light, (window, view, table) =>
            {
                table.Bind(TwoPiles());
                table.ShowRowMarks = true;
                table.NewRowText = "New pile";
                table.ShowNewRowLine = true;
                TableEditor editor = table.Editor;
                DataGridViewColumn wide = editor.Columns["Length"];
                wide.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                wide.MinimumWidth = 1200;
                table.FindForm().Show();
                Application.DoEvents();
                int left = LeftOf(table, editor.Columns["Pile"]);
                int Ink()
                {
                    using (Bitmap picture = Drawn(table))
                        return Inked(picture, table, editor.RowCount - 1, left + 3, left + 100);
                }
                int before = Ink();
                Assert.True(before > 0);
                Assert.True(editor.PrepareMenu(0));
                editor.RowMenu.Items[2].PerformClick();
                editor.HorizontalScrollingOffset = 200;
                Assert.True(editor.FirstDisplayedScrollingColumnIndex > 0);
                Assert.Equal(before, Ink());
            });
        }

        [Fact]
        public void The_new_rows_words_are_the_inherited_grey_and_the_current_rows_own_on_the_current_row()
        {
            With(Light, (window, view, table) =>
            {
                table.Bind(TwoPiles());
                table.NewRowText = "H";
                table.ShowNewRowLine = true;
                table.FindForm().Show();
                Application.DoEvents();
                TableEditor editor = table.Editor;
                TableEditorColours colours = TableEditorColours.For(Light);
                Color grey = colours.LookOf(ValueKind.Inherited).Text;
                Assert.NotEqual(grey, colours.CurrentRowInherited);
                Assert.NotEqual(colours.Foreground, colours.CurrentRowInherited);
                int star = editor.RowCount - 1;
                editor.CurrentCell = editor.Rows[0].Cells["Pile"];
                Assert.Equal(grey.ToArgb(), Darkest(table, star).ToArgb());
                editor.CurrentCell = editor.Rows[star].Cells["Length"];
                Assert.True(editor.CurrentRowShownAt(star));
                Assert.Equal(colours.CurrentRowInherited.ToArgb(), Darkest(table, star).ToArgb());
            });
        }

        // The darkest pixel of the words in a row's first cell, past the bar at its left: on a light ground, the words' own colour.
        private static Color Darkest(TableView table, int row)
        {
            Rectangle at = table.Editor.GetRowDisplayRectangle(row, false);
            int left = LeftOf(table, table.Editor.Columns["Pile"]) + 6;
            Color darkest = Color.White;
            using (Bitmap picture = Drawn(table))
                for (int y = at.Top + 3; y < at.Bottom - 3; y++)
                    for (int x = left; x < left + 40; x++)
                    {
                        Color c = picture.GetPixel(table.Editor.Left + x, table.Editor.Top + y);
                        if (c.GetBrightness() < darkest.GetBrightness()) darkest = c;
                    }
            return darkest;
        }

        [Fact]
        public void Shift_and_Space_select_the_whole_row_where_no_column_at_the_left_does()
        {
            With(Light, (window, view, table) =>
            {
                table.Bind(TwoPiles());
                table.FindForm().Show();
                TableEditor editor = table.Editor;
                Assert.False(editor.RowHeadersVisible);
                editor.CurrentCell = editor.Rows[1].Cells["Length"];
                MethodInfo process = typeof(TableEditor).GetMethod("ProcessDataGridViewKey", BindingFlags.Instance | BindingFlags.NonPublic);
                process.Invoke(editor, new object[] { new KeyEventArgs(Keys.Shift | Keys.Space) });
                Assert.Equal(new[] { 1 }, editor.SelectedRows.Cast<DataGridViewRow>().Select(r => r.Index));
            });
        }

        [Theory]
        [InlineData(Keys.End, 0, 1)]
        [InlineData(Keys.Control | Keys.End, 1, 1)]
        [InlineData(Keys.Control | Keys.Right, 0, 1)]
        [InlineData(Keys.Shift | Keys.End, 0, 2)]
        public void End_goes_to_the_rows_last_value_and_not_onto_the_delete_after_it(Keys key, int row, int selected)
        {
            With(Light, (window, view, table) =>
            {
                table.Bind(TwoPiles());
                table.FindForm().Show();
                TableEditor editor = table.Editor;
                editor.CurrentCell = editor.Rows[0].Cells["Pile"];
                MethodInfo process = typeof(TableEditor).GetMethod("ProcessDataGridViewKey", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.Equal(true, process.Invoke(editor, new object[] { new KeyEventArgs(key) }));
                Assert.Equal(new Point(editor.Columns["Length"].Index, row), editor.CurrentCellAddress);
                Assert.Equal(selected, editor.SelectedCells.Count);
                Assert.DoesNotContain(editor.SelectedCells.Cast<DataGridViewCell>(), c => c.OwningColumn == editor.DeleteColumn);

                // The arrow still goes on to it, so the keyboard can delete.
                process.Invoke(editor, new object[] { new KeyEventArgs(Keys.Right) });
                Assert.Same(editor.DeleteColumn, editor.CurrentCell.OwningColumn);
            });
        }

        [Fact]
        public void A_press_on_the_new_rows_end_asks_for_no_delete()
        {
            With(Light, (window, view, table) =>
            {
                table.Bind(TwoPiles());
                table.ShowNewRowLine = true;
                TableEditor editor = table.Editor;
                int asked = 0;
                editor.DeleteRequested += (s, e) => asked++;
                MethodInfo click = typeof(TableEditor).GetMethod("OnCellContentClick", BindingFlags.Instance | BindingFlags.NonPublic);
                click.Invoke(editor, new object[] { new DataGridViewCellEventArgs(editor.DeleteColumn.Index, editor.RowCount - 1) });
                Assert.Equal(0, asked);
                click.Invoke(editor, new object[] { new DataGridViewCellEventArgs(editor.DeleteColumn.Index, 0) });
                Assert.Equal(1, asked);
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

        // Windows draws only the current cell again when the window itself loses or takes the keys, with no Enter or Leave.
        [Theory]
        [InlineData("OnLostFocus")]
        [InlineData("OnGotFocus")]
        public void The_whole_current_row_is_drawn_again_as_the_window_loses_or_takes_the_keys(string change)
        {
            With(Light, (window, view, table) =>
            {
                table.Bind(TwoPiles());
                table.OneOfSeveral = true;
                table.FindForm().Show();
                TableEditor editor = table.Editor;
                editor.CurrentCell = editor.Rows[0].Cells[1];
                Assert.True(DrawsTheRow(editor, () => Raise(editor, change)));

                // While a cell is typed in, its box has the keys, not the grid.
                Assert.True(editor.BeginEdit(true));
                Assert.True(DrawsTheRow(editor, () => Raise(editor.EditingControl, change)));
                editor.CancelEdit();
                editor.EndEdit();
            });
        }

        private static void Raise(Control control, string change) =>
            typeof(Control).GetMethod(change, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(control, new object[] { EventArgs.Empty });

        // Whether the current row was asked to be drawn again from its first column to its last.
        private static bool DrawsTheRow(TableEditor editor, Action change) => RowsDrawn(editor, change).Contains(editor.CurrentCell.RowIndex);

        // The rows asked to be drawn again, each from its first column to its last.
        private static int[] RowsDrawn(TableEditor editor, Action change)
        {
            var drawn = new List<Rectangle>();
            InvalidateEventHandler asked = (s, e) => drawn.Add(e.InvalidRect);
            editor.Invalidated += asked;
            change();
            editor.Invalidated -= asked;
            return Enumerable.Range(0, editor.Rows.Count).Where(row => drawn.Any(d => d.Contains(editor.GetRowDisplayRectangle(row, true)))).ToArray();
        }

        [Fact]
        public void The_row_the_cursor_leaves_and_the_one_it_enters_are_drawn_again_whole()
        {
            With(Light, (window, view, table) =>
            {
                table.Bind(Many(3));
                table.FindForm().Show();
                TableEditor editor = table.Editor;
                editor.CurrentCell = editor.Rows[0].Cells[0];
                Application.DoEvents();
                Assert.Equal(new[] { 0, 1 }, RowsDrawn(editor, () => editor.CurrentCell = editor.Rows[1].Cells[0]));
            });
        }

        [Fact]
        public void An_inherited_value_takes_the_darker_words_on_the_current_row_alone()
        {
            With(Light, (window, view, table) =>
            {
                table.Editor.SetFallback(new BlankFallback("Length", r => CellValue.FromNumber(10), "From Settings"));
                table.Bind(Read(new[] { CellValue.FromText("A-01"), CellValue.Empty }, new[] { CellValue.FromText("A-02"), CellValue.Empty }));
                TableEditor editor = table.Editor;
                editor.CurrentCell = editor.Rows[0].Cells[0];
                TableEditorColours colours = TableEditorColours.For(Light);
                Assert.NotEqual(colours.InheritedText, colours.CurrentRowInherited);
                Assert.Equal(new[] { colours.CurrentRowInherited, colours.InheritedText }, new[] { 0, 1 }.Select(row =>
                {
                    DataGridViewCell cell = editor.Rows[row].Cells["Length"];
                    var asked = new DataGridViewCellFormattingEventArgs(cell.ColumnIndex, row, cell.Value, typeof(string), new DataGridViewCellStyle());
                    typeof(DataGridView).GetMethod("OnCellFormatting", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { asked.GetType() }, null)
                                        .Invoke(editor, new object[] { asked });
                    return asked.CellStyle.ForeColor;
                }));
            });
        }

        // Cage's page: a table as high as its rows, in the part that scrolls.
        private static Panel InAPageThatScrolls(TableView table)
        {
            Form form = table.FindForm();
            var body = new PageBody { Inset = 14 };
            Panel scroll = PageBody.MakeScroll();
            var stack = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1 };
            stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            table.Dock = DockStyle.None;
            table.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            table.AutoSize = true;
            table.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            stack.Controls.Add(table);
            scroll.Controls.Add(stack);
            body.Controls.Add(scroll);
            form.Controls.Add(body);
            form.Show();
            Application.DoEvents();
            return scroll;
        }

        private static void AssertInView(Panel scroll, TableEditor editor)
        {
            DataGridViewCell cell = editor.CurrentCell;
            Rectangle seen = scroll.RectangleToClient(editor.RectangleToScreen(editor.GetCellDisplayRectangle(cell.ColumnIndex, cell.RowIndex, false)));
            Assert.True(seen.Height > 0 && seen.Top >= 0 && seen.Bottom <= scroll.ClientSize.Height, "row " + cell.RowIndex + " at " + seen + " of " + scroll.ClientSize);
        }

        [Theory]
        [InlineData("ProcessDataGridViewKey", Keys.Down)]
        [InlineData("ProcessDataGridViewKey", Keys.Tab)]
        [InlineData("ProcessDialogKey", Keys.Tab)]
        public void The_page_follows_the_cursor_as_the_keys_move_it_out_of_view_and_back(string how, Keys key)
        {
            With(Light, (window, view, table) =>
            {
                table.Bind(Many(40));
                Panel scroll = InAPageThatScrolls(table);
                TableEditor editor = table.Editor;
                Assert.True(editor.Height > 2 * scroll.ClientSize.Height);
                editor.CurrentCell = editor.Rows[0].Cells[0];
                MethodInfo process = typeof(TableEditor).GetMethod(how, BindingFlags.Instance | BindingFlags.NonPublic);
                Action<Keys> press = pressed => process.Invoke(editor, new[] { how == "ProcessDialogKey" ? pressed : (object)new KeyEventArgs(pressed) });
                while (editor.CurrentCell.RowIndex < 30)
                {
                    int row = editor.CurrentCell.RowIndex, column = editor.CurrentCell.ColumnIndex;
                    press(key);
                    Assert.True(editor.CurrentCell.RowIndex > row || editor.CurrentCell.ColumnIndex > column);
                    AssertInView(scroll, editor);
                }
                Assert.True(scroll.AutoScrollPosition.Y < 0);
                Keys back = key == Keys.Down ? Keys.Up : Keys.Shift | Keys.Tab;
                while (editor.CurrentCell.RowIndex > 0) press(back);
                AssertInView(scroll, editor);
            });
        }

        // Cage's page with a second table under the first, each higher than the page (#1860).
        private static void WithTwoTables(Action<Panel, TableEditor, TableEditor> act)
        {
            With(Light, (window, view, table) =>
            {
                table.Bind(Many(30));
                TableView below = view.CreateTable(Piles);
                below.Bind(Many(30));
                below.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
                below.AutoSize = true;
                below.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                Panel scroll = InAPageThatScrolls(table);
                table.Parent.Controls.Add(below);
                Application.DoEvents();
                act(scroll, table.Editor, below.Editor);
            });
        }

        [Theory]
        [InlineData(Keys.Tab, 0)]
        [InlineData(Keys.Tab, 20)]
        [InlineData(Keys.Shift | Keys.Tab, 0)]
        [InlineData(Keys.Shift | Keys.Tab, 20)]
        public void Tab_from_one_table_into_the_next_brings_its_current_cell_into_view(Keys key, int left)
        {
            WithTwoTables((scroll, first, second) =>
            {
                bool back = key != Keys.Tab;
                TableEditor from = back ? second : first, to = back ? first : second;
                to.CurrentCell = to.Rows[left].Cells["Length"];
                from.CurrentCell = back ? from.Rows[0].Cells["Pile"] : from.Rows[29].Cells["Length"];
                from.FindForm().Activate();
                from.Focus();
                Assert.True(from.Focused);
                MethodInfo process = typeof(TableEditor).GetMethod("ProcessDataGridViewKey", BindingFlags.Instance | BindingFlags.NonPublic);
                process.Invoke(from, new object[] { new KeyEventArgs(key) });
                // Tab moves focus synchronously. Finish layout without pumping messages that can give another window focus.
                scroll.PerformLayout();
                Assert.True(to.Focused);
                Assert.Equal(left, to.CurrentCell.RowIndex);
                AssertInView(scroll, to);
            });
        }

        [Theory]
        [InlineData(2)]
        [InlineData(25)]
        public void The_page_stays_as_the_window_takes_the_keys_back(int row)
        {
            WithTwoTables((scroll, first, second) =>
            {
                second.Focus();
                second.CurrentCell = second.Rows[row].Cells["Length"];
                TableView.ScrollPageTo(second);
                AssertInView(scroll, second);
                Point place = scroll.AutoScrollPosition;
                // What WinForms asks of each part that scrolls as the focus comes back to the control that had it.
                scroll.ScrollControlIntoView(second);
                Assert.Equal(place, scroll.AutoScrollPosition);
            });
        }

        [Fact]
        public void A_press_of_the_mouse_in_another_table_leaves_the_page_where_it_is()
        {
            WithTwoTables((scroll, first, second) =>
            {
                second.CurrentCell = second.Rows[20].Cells["Length"];
                first.Focus();
                scroll.AutoScrollPosition = new Point(0, first.Height - 100);
                Point place = scroll.AutoScrollPosition;
                Func<bool> before = PageBody.MouseIsDown;
                PageBody.MouseIsDown = () => true;
                try { second.Focus(); }
                finally { PageBody.MouseIsDown = before; }
                Assert.True(second.Focused);
                Assert.Equal(place, scroll.AutoScrollPosition);
            });
        }

        [Fact]
        public void A_button_out_of_view_is_still_scrolled_to_as_it_takes_the_keys()
        {
            WithTwoTables((scroll, first, second) =>
            {
                var button = new Button { Height = 24, Margin = Padding.Empty };
                first.Parent.Parent.Controls.Add(button);
                Application.DoEvents();
                button.Focus();
                int top = scroll.PointToClient(button.PointToScreen(Point.Empty)).Y;
                Assert.True(top >= 0 && top + button.Height <= scroll.ClientSize.Height, "at " + top);
            });
        }

        [Fact]
        public void A_row_added_under_the_pages_foot_is_brought_into_view()
        {
            With(Light, (window, view, table) =>
            {
                table.Bind(Many(40));
                Panel scroll = InAPageThatScrolls(table);
                table.AddRow();
                Assert.Equal(40, table.Editor.CurrentCell.RowIndex);
                AssertInView(scroll, table.Editor);
            });
        }

        [Fact]
        public void A_record_on_a_page_reaches_its_edges_with_the_room_inside_it()
        {
            With(Light, (window, view, table) =>
            {
                table.ShowAsRecord(new[] { new RecordSection("Piles", null, new[] { RecordRow.Column("Pile", null), RecordRow.Column("Length", null) }) });
                table.Bind(TwoPiles());
                Form form = table.FindForm();
                form.ClientSize = new Size(500, 90);
                using (var body = new PageBody { Inset = 14 })
                {
                    body.Controls.Add(table);
                    form.Controls.Add(body);
                    form.Show();
                    Application.DoEvents();
                    TableRecord record = table.Record;
                    Assert.Equal(Rectangle.FromLTRB(14, 14, 500, 90), table.Bounds);
                    Assert.Equal(table.ClientSize, record.Size);
                    Assert.True(record.VerticalScroll.Visible);
                    DataGridView grid = record.Grids.Single();
                    Assert.Equal(record.ClientSize.Width - 14, grid.Right);
                    record.AutoScrollPosition = new Point(0, 9999);
                    Assert.Equal(record.ClientSize.Height - 14, grid.Bottom);
                    form.Controls.Add(table);
                }
            });
        }

        [Theory]
        [InlineData("key column")]
        [InlineData("least width")]
        [InlineData("derived")]
        public void A_column_grown_past_the_width_leaves_the_last_row_in_full_view(string grown)
        {
            With(Light, (window, view, table) =>
            {
                string words = "OK";
                table.AddDerived(new DerivedColumn("Checks", "Length", rows => rows.Select(r => CellValue.FromText(words)).ToList()));
                table.Bind(TwoPiles());
                Form form = table.FindForm();
                form.ClientSize = new Size(table.Editor.ColumnsNeed() + 12, 400);
                form.Show();
                Application.DoEvents();
                TableEditor editor = table.Editor;
                int last = editor.Rows.GetLastRow(DataGridViewElementStates.Visible);
                Assert.True(editor.ColumnsNeed() <= table.ClientSize.Width - 2);

                if (grown == "key column") editor.Columns["Pile"].Width += 40;
                else if (grown == "least width") editor.Columns["Length"].MinimumWidth += 120;
                else
                {
                    words = "1 error and 1 warning, and longer";
                    table.RecomputeDerived();
                }
                Application.DoEvents();

                // The bar is there: Windows shows none where the frozen key column leaves the others no room.
                Assert.True(editor.Controls.OfType<HScrollBar>().Single().Visible);
                Assert.Equal(editor.Rows[last].Height, editor.GetRowDisplayRectangle(last, true).Height);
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
