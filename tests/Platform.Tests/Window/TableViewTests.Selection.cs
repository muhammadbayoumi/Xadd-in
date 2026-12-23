using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.designsystem;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.window.core;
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
            for (int i = 0; i < 40 && !TakeFocus(table); i++) System.Threading.Thread.Sleep(50);
            Assert.True(table.Editor.SelectionShown, "The table did not get the keyboard's focus, in 40 tries.");
        }

        private static bool TakeFocus(TableView table)
        {
            TableEditor editor = table.Editor;
            if (editor.SelectionShown) return true;
            table.FindForm().Activate();
            ((Control)editor.EditingControl ?? editor).Focus();
            Application.DoEvents();
            return editor.SelectionShown;
        }

        // The picture while the table holds the keyboard's focus, before and after it is taken: the ring is drawn only then, and
        // other tests, which run beside this one, bring their windows to the front.
        private static Bitmap DrawnFocused(TableView table)
        {
            TableEditor editor = table.Editor;
            for (int i = 0; i < 40; i++)
            {
                bool before = TakeFocus(table);
                Bitmap picture = Drawn(table);
                if (before && editor.SelectionShown) return picture;
                picture.Dispose();
                System.Threading.Thread.Sleep(50);
            }
            throw new Xunit.Sdk.XunitException("The table did not keep the keyboard's focus while it was drawn, in 40 tries.");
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
                using (Bitmap picture = DrawnFocused(table))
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
                using (Bitmap picture = DrawnFocused(table))
                {
                    Assert.Equal(0, Count(picture, SystemColors.Highlight, new Rectangle(Point.Empty, picture.Size)));
                    Rectangle above = PlaceOf(table, 0, "Length"), below = PlaceOf(table, 1, "Length");
                    int x = above.Left + 4, ring = colours.SelectionRing.ToArgb();
                    Assert.Equal(ring, picture.GetPixel(x, above.Top).ToArgb());
                    Assert.Equal(ring, picture.GetPixel(x, below.Bottom - 2).ToArgb());
                    Assert.NotEqual(ring, picture.GetPixel(x, above.Bottom - 2).ToArgb());
                    // Its sides run over the line between the rows.
                    Assert.Equal(ring, picture.GetPixel(above.Left, above.Bottom - 1).ToArgb());
                    Assert.Equal(ring, picture.GetPixel(above.Right - 1, above.Bottom - 1).ToArgb());
                    Assert.NotEqual(ring, picture.GetPixel(x, below.Top).ToArgb());
                    Assert.Equal(colours.CurrentRow.Value.ToArgb(), picture.GetPixel(x, above.Top + 4).ToArgb());
                    Assert.Equal(colours.SelectionFill.Value.ToArgb(), picture.GetPixel(x, below.Top + 4).ToArgb());
                }

                // One cell again: the ring closes round it.
                editor.CurrentCell = editor.Rows[1].Cells["Length"];
                using (Bitmap picture = DrawnFocused(table))
                {
                    Rectangle at = PlaceOf(table, 1, "Length");
                    Assert.Equal(colours.SelectionRing.ToArgb(), picture.GetPixel(at.Left + 4, at.Top).ToArgb());
                }
            });
        }

        [Fact]
        public void Cells_selected_beside_each_other_have_no_line_between_them_and_the_row_s_bar_stays()
        {
            TableEditorColours colours = TableEditorColours.For(Light);
            With(Light, (window, view, table) =>
            {
                Shown(table);
                TableEditor editor = table.Editor;
                editor.CurrentCell = editor.Rows[0].Cells["Pile"];
                DataGridViewColumn next = editor.Columns.GetNextColumn(editor.Columns["Pile"], DataGridViewElementStates.Visible, DataGridViewElementStates.None);
                editor.Rows[0].Cells[next.Index].Selected = true;
                int ring = colours.SelectionRing.ToArgb();
                using (Bitmap picture = DrawnFocused(table))
                {
                    Rectangle first = PlaceOf(table, 0, "Pile"), second = PlaceOf(table, 0, next.Name);
                    int y = first.Top + 4;
                    Assert.NotEqual(ring, picture.GetPixel(first.Right - 2, y).ToArgb());
                    Assert.NotEqual(ring, picture.GetPixel(second.Left, y).ToArgb());
                    Assert.Equal(ring, picture.GetPixel(second.Right - 2, y).ToArgb());
                    // The current row's bar, 3 px, and the ring after it.
                    for (int x = 0; x < 3; x++)
                        Assert.Equal(colours.CurrentRowBar.ToArgb(), picture.GetPixel(first.Left + x, y).ToArgb());
                    Assert.Equal(ring, picture.GetPixel(first.Left + 3, y).ToArgb());
                }
            });
        }

        [Fact]
        public void The_delete_cell_on_the_keyboard_keeps_its_row_s_ground()
        {
            With(Light, (window, view, table) =>
            {
                Shown(table);
                TableEditor editor = table.Editor;
                DataGridViewColumn delete = editor.Columns.GetLastColumn(DataGridViewElementStates.Visible, DataGridViewElementStates.None);
                Assert.IsType<TableDeleteCell>(editor.Rows[0].Cells[delete.Index]);
                editor.CurrentCell = editor.Rows[0].Cells[delete.Index];
                using (Bitmap picture = DrawnFocused(table))
                {
                    Rectangle at = PlaceOf(table, 0, delete.Name);
                    Assert.Equal(TableEditorColours.For(Light).CurrentRow.Value.ToArgb(), picture.GetPixel(at.Left + 3, at.Top + 3).ToArgb());
                }
            });
        }

        [Theory]
        [InlineData("Length", false)]
        [InlineData("Pile", false)]
        [InlineData("Length", true)]
        public void The_ring_stays_whole_round_the_box_a_value_is_typed_in(string column, bool list)
        {
            int ring = TableEditorColours.For(Light).SelectionRing.ToArgb();
            // A drop-down's typing box completes what is typed, which Windows allows on an STA thread only.
            Sta.Run(() => With(Light, (window, view, table) =>
            {
                if (list) table.SetList(column, new[] { "12", "16", "20" }, v => v + " is not in the list.");
                Shown(table);
                TableEditor editor = table.Editor;
                editor.CurrentCell = editor.Rows[0].Cells[column];
                Padding padding = editor.CurrentCell.InheritedStyle.Padding;
                Assert.True(editor.BeginEdit(true));
                Application.DoEvents();
                Rectangle at = PlaceOf(table, 0, column);
                int mark = column == "Pile" ? 3 : 0;
                using (Bitmap picture = DrawnFocused(table))
                {
                    for (int x = at.Left + mark; x < at.Right; x++)
                    {
                        Assert.Equal(ring, picture.GetPixel(x, at.Top + 1).ToArgb());
                        Assert.Equal(ring, picture.GetPixel(x, at.Bottom - 3).ToArgb());
                    }
                    for (int y = at.Top; y < at.Bottom - 1; y++)
                    {
                        Assert.Equal(ring, picture.GetPixel(at.Left + mark + 1, y).ToArgb());
                        Assert.Equal(ring, picture.GetPixel(at.Right - 2, y).ToArgb());
                    }
                }
                Assert.Equal(list, editor.EditingControl is TableChoiceBox);
                // The value stands where it stood with no ring: at the cell's padding and the 3 px Windows sets a text box in by.
                if (!list) Assert.Equal(at.Left + padding.Left + 3, table.Editor.Left + editor.EditingPanel.Left + editor.EditingControl.Left);
                editor.CancelEdit();
                editor.EndEdit();
            }));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Windows_dotted_box_is_drawn_in_a_contrast_theme_alone(bool contrast)
        {
            With(Light, (window, view, table) =>
            {
                Shown(table);
                if (contrast) table.ApplyTheme(WindowTheme.Contrast());
                // WM_UPDATEUISTATE, UIS_CLEAR with UISF_HIDEFOCUS: the keyboard is in use, so Windows shows its cues.
                Message keys = Message.Create(table.FindForm().Handle, 0x0128, (System.IntPtr)((1 << 16) | 2), System.IntPtr.Zero);
                table.FindForm().GetType().GetMethod("WndProc", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                     .Invoke(table.FindForm(), new object[] { keys });
                bool cues = (bool)typeof(TableEditor).GetProperty("ShowFocusCues", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                                                     .GetValue(table.Editor);
                Assert.Equal(contrast, cues);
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
                using (Bitmap picture = DrawnFocused(table))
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
                using (Bitmap picture = DrawnFocused(table))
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
                    using (Bitmap picture = DrawnFocused(table))
                    {
                        Rectangle at = PlaceOf(table, 1, "Length");
                        Rectangle room = editor.Rows[1].Cells["Length"].ErrorIconBounds;
                        room.Offset(at.Location);
                        AssertSign(picture, room, severity, severity == Severity.Error ? colours.Error.Value : colours.Warning.Value);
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

        // Every whole pixel of the kind's own sign, a warning's or an error's, is on the picture where the cell lays its icon.
        private static void AssertSign(Bitmap picture, Rectangle room, Severity severity, Color colour)
        {
            string name = BannerBar.IconOf(severity == Severity.Error ? BannerKind.StopsWork : BannerKind.Warning);
            using (Bitmap sign = LucideIcons.Draw(name, colour, 96))
            {
                // The cell's icon place, over which its tooltip opens, is the whole sign.
                Assert.True(room.Width == sign.Width && room.Height == sign.Height, room + " for a sign of " + sign.Size);
                int left = room.X + (room.Width - sign.Width) / 2, top = room.Y + (room.Height - sign.Height) / 2, whole = 0;
                for (int y = 0; y < sign.Height; y++)
                    for (int x = 0; x < sign.Width; x++)
                    {
                        if (sign.GetPixel(x, y).A != 255) continue;
                        whole++;
                        Assert.Equal(colour.ToArgb(), picture.GetPixel(left + x, top + y).ToArgb());
                    }
                Assert.True(whole > 0);
            }
        }

        [Fact]
        public void A_first_cell_with_a_warning_of_its_own_shows_its_row_s_error()
        {
            TableEditorColours colours = TableEditorColours.For(Light);
            With(Light, (window, view, table) =>
            {
                Shown(table);
                TableEditor editor = table.Editor;
                editor.CurrentCell = editor.Rows[0].Cells["Length"];
                var row = (TableEditorRow)editor.Rows[1].Tag;
                Assert.True(editor.SetFinding(row, null, Severity.Error, "The row is wrong."));
                Assert.True(editor.SetFinding(row, "Pile", Severity.Warning, "Look here."));
                using (Bitmap picture = DrawnFocused(table))
                {
                    Rectangle room = editor.Rows[1].Cells["Pile"].ErrorIconBounds;
                    room.Offset(PlaceOf(table, 1, "Pile").Location);
                    AssertSign(picture, room, Severity.Error, colours.Error.Value);
                }
            });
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
