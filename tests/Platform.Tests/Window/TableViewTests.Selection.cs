using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.designsystem;
using mbi.platform.validation;
using mbi.platform.window;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>The selection, the findings' signs and the current row's one mark, in the pack's colours (#1887).</summary>
    public partial class TableViewTests
    {
        public static TheoryData<string> AllPacks()
        {
            var ids = new TheoryData<string>();
            foreach (Pack pack in PackRegistry.All) ids.Add(pack.Id);
            return ids;
        }

        private static WindowTheme ThemeOf(string id) => WindowTheme.From(PackRegistry.All.Single(p => p.Id == id));

        private static int Count(Bitmap picture, Color colour, Rectangle at)
        {
            int count = 0;
            for (int y = at.Top; y < at.Bottom; y++)
                for (int x = at.Left; x < at.Right; x++)
                    if (picture.GetPixel(x, y).ToArgb() == colour.ToArgb()) count++;
            return count;
        }

        private static Rectangle PlaceOf(TableView table, int row, string column)
        {
            Rectangle at = table.Editor.GetCellDisplayRectangle(table.Editor.Columns[column].Index, row, false);
            at.Offset(table.Editor.Left, table.Editor.Top);
            return at;
        }

        private static void Shown(TableView table)
        {
            table.Bind(TwoPiles());
            table.FindForm().Show();
            Assert.True(table.Editor.Focus());
            Application.DoEvents();
            Assert.True(table.Editor.SelectionShown);
        }

        [Theory]
        [MemberData(nameof(AllPacks))]
        public void The_selected_cell_is_ringed_in_the_packs_colour_with_none_of_Windows_highlight(string id)
        {
            WindowTheme theme = ThemeOf(id);
            TableEditorColours colours = TableEditorColours.For(theme);
            var tokens = new WinFormsColors(PackRegistry.All.Single(p => p.Id == id).Colors);
            Assert.Equal(PackColours.Over(PackColours.Over(tokens.Background, tokens.Card), tokens.Ring).ToArgb(), colours.SelectionRing.ToArgb());
            With(theme, (window, view, table) =>
            {
                Shown(table);
                table.Editor.CurrentCell = table.Editor.Rows[0].Cells["Length"];
                using (Bitmap picture = Drawn(table))
                {
                    Assert.Equal(0, Count(picture, SystemColors.Highlight, new Rectangle(Point.Empty, picture.Size)));
                    Rectangle at = PlaceOf(table, 0, "Length");
                    int middle = at.Top + at.Height / 2;
                    foreach (int x in new[] { at.Left, at.Left + 1, at.Right - 1, at.Right - 2 })
                        Assert.Equal(colours.SelectionRing.ToArgb(), picture.GetPixel(x, middle).ToArgb());
                    foreach (int y in new[] { at.Top, at.Top + 1, at.Bottom - 2, at.Bottom - 3 })
                        Assert.Equal(colours.SelectionRing.ToArgb(), picture.GetPixel(at.Left + at.Width / 2, y).ToArgb());
                    // Inside it, the row's own ground.
                    Assert.Equal(colours.CurrentRow.Value.ToArgb(), picture.GetPixel(at.Left + 3, at.Top + 4).ToArgb());
                }
            });
        }

        [Theory]
        [MemberData(nameof(AllPacks))]
        public void Cells_selected_side_by_side_take_one_ring_and_the_current_one_no_fill(string id)
        {
            WindowTheme theme = ThemeOf(id);
            TableEditorColours colours = TableEditorColours.For(theme);
            With(theme, (window, view, table) =>
            {
                Shown(table);
                TableEditor editor = table.Editor;
                editor.CurrentCell = editor.Rows[0].Cells["Length"];
                editor.Rows[1].Cells["Length"].Selected = true;
                using (Bitmap picture = Drawn(table))
                {
                    Assert.Equal(0, Count(picture, SystemColors.Highlight, new Rectangle(Point.Empty, picture.Size)));
                    Rectangle above = PlaceOf(table, 0, "Length"), below = PlaceOf(table, 1, "Length");
                    int x = above.Left + 4, ring = colours.SelectionRing.ToArgb();
                    Assert.Equal(ring, picture.GetPixel(x, above.Top).ToArgb());
                    Assert.Equal(ring, picture.GetPixel(x, below.Bottom - 2).ToArgb());
                    Assert.NotEqual(ring, picture.GetPixel(x, above.Bottom - 2).ToArgb());
                    Assert.NotEqual(ring, picture.GetPixel(x, below.Top).ToArgb());
                    Assert.Equal(colours.CurrentRow.Value.ToArgb(), picture.GetPixel(x, above.Top + 4).ToArgb());
                    Assert.Equal(colours.SelectionFill.Value.ToArgb(), picture.GetPixel(x, below.Top + 4).ToArgb());
                }

                // One cell again: the ring closes round it.
                editor.CurrentCell = editor.Rows[1].Cells["Length"];
                using (Bitmap picture = Drawn(table))
                {
                    Rectangle at = PlaceOf(table, 1, "Length");
                    Assert.Equal(colours.SelectionRing.ToArgb(), picture.GetPixel(at.Left + 4, at.Top).ToArgb());
                }
            });
        }

        [Fact]
        public void A_growing_selection_draws_the_cells_beside_it_again()
        {
            With(Light, (window, view, table) =>
            {
                Shown(table);
                TableEditor editor = table.Editor;
                editor.CurrentCell = editor.Rows[0].Cells["Length"];
                Assert.Contains(0, RowsDrawn(editor, () => editor.Rows[1].Cells["Length"].Selected = true));
                Assert.Contains(0, RowsDrawn(editor, () => editor.Rows[1].Cells["Length"].Selected = false));
            });
        }

        [Fact]
        public void A_contrast_theme_keeps_Windows_highlight_and_draws_no_ring()
        {
            With(Light, (window, view, table) =>
            {
                Shown(table);
                table.ApplyTheme(WindowTheme.Contrast());
                table.Editor.CurrentCell = table.Editor.Rows[0].Cells["Length"];
                using (Bitmap picture = Drawn(table))
                {
                    Rectangle at = PlaceOf(table, 0, "Length");
                    Assert.Equal(SystemColors.Highlight.ToArgb(), picture.GetPixel(at.Left + 3, at.Top + 3).ToArgb());
                }
            });
        }

        [Fact]
        public void With_a_left_column_the_bar_is_the_rows_one_mark_and_stands_on_its_first_cell()
        {
            TableEditorColours colours = TableEditorColours.For(Light);
            With(Light, (window, view, table) =>
            {
                table.ShowRowMarks = true;
                Shown(table);
                table.Editor.CurrentCell = table.Editor.Rows[0].Cells["Length"];
                using (Bitmap picture = Drawn(table))
                {
                    Rectangle first = PlaceOf(table, 0, "Pile");
                    var header = new Rectangle(table.Editor.Left, first.Top, first.Left - table.Editor.Left, first.Height - 1);
                    Assert.True(header.Width > 20);
                    // Not a pixel of the arrow, and none of the bar.
                    Assert.Equal(header.Width * header.Height, Count(picture, colours.CurrentRow.Value, header));
                    Assert.Equal(colours.CurrentRowBar.ToArgb(), picture.GetPixel(first.Left, first.Top + 4).ToArgb());
                    Assert.Equal(colours.CurrentRowBar.ToArgb(), picture.GetPixel(first.Left + 2, first.Top + 4).ToArgb());
                }
            });
        }

        [Theory]
        [InlineData(Severity.Error)]
        [InlineData(Severity.Warning)]
        public void A_finding_shows_its_kinds_own_sign(Severity severity)
        {
            foreach (string id in PackRegistry.All.Select(p => p.Id))
            {
                WindowTheme theme = ThemeOf(id);
                TableEditorColours colours = TableEditorColours.For(theme);
                With(theme, (window, view, table) =>
                {
                    Shown(table);
                    TableEditor editor = table.Editor;
                    editor.CurrentCell = editor.Rows[0].Cells["Pile"];
                    Assert.True(editor.SetFinding(editor.Rows[1].Tag as TableEditorRow, "Length", severity, "Look here."));
                    using (Bitmap picture = Drawn(table))
                    {
                        Rectangle at = PlaceOf(table, 1, "Length");
                        Rectangle room = editor.Rows[1].Cells["Length"].ErrorIconBounds;
                        room.Offset(at.Location);
                        room.Inflate(2, 2);
                        Color own = severity == Severity.Error ? colours.Error.Value : colours.Warning.Value;
                        Color drawn = editor.SignColour(severity, colours.Background);
                        Assert.Equal(own, drawn);
                        Assert.True(Count(picture, drawn, room) > 0, id + " draws no sign of its kind");
                    }
                    foreach (Color ground in new[] { colours.Background, colours.CurrentRow.Value, colours.SelectionFill.Value })
                        Assert.True(PackColours.ContrastRatio(editor.SignColour(severity, ground), ground) >= 3.0, id);
                });
            }
        }

        [Theory]
        [MemberData(nameof(AllPacks))]
        public void The_ring_is_seen_on_every_ground_a_cell_takes(string id)
        {
            TableEditorColours c = TableEditorColours.For(ThemeOf(id));
            foreach (Color ground in new[] { c.Background, c.CurrentRow.Value, c.SelectionFill.Value, c.WaitingBack })
                Assert.True(PackColours.ContrastRatio(c.SelectionRing, ground) >= 3.0, id);
            Assert.True(PackColours.ContrastRatio(c.Foreground, c.SelectionFill.Value) >= 4.5, id);
        }
    }
}
