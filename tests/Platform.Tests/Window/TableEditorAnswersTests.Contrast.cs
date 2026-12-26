using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.platform.window;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// The grid's marks under a Windows contrast theme (W-S7 part 4, #147 N4 and S4): Windows' colours only, so an added row
    /// has a 2-px WindowText edge and a waiting cell a 2-px WindowText frame set 2 px in from the grid lines, HighlightText
    /// when it is selected, and no fill; a deleted row and a row with a finding have no edge. The contrast path is the
    /// editor's colours' (<see cref="TableEditorColours.Contrast"/>), so the pixels are this machine's <see cref="SystemColors"/>.
    /// One test stays in the light pack, where the contrast frame must change nothing: a waiting cell is framed only when it
    /// is selected (#147 N3). No window is shown: a form's handle is made, and the grid is drawn into a bitmap.
    /// </summary>
    public partial class TableEditorAnswersTests
    {
        [Fact]
        public void Under_a_contrast_theme_a_waiting_cell_has_a_WindowText_frame_two_pixels_in()
        {
            With(editor =>
            {
                editor.Colours = TableEditorColours.Contrast();
                IntPtr own = editor.Handle;
                // A-02's Length is blank, so nothing but the frame is drawn in the cell.
                Assert.True(editor.SetPending(editor.FindRow("A-02"), "Length", true));
                editor.ClearSelection();
                Rectangle length = Place(editor, editor.Cell("A-02", "Length"));
                int middle = length.Top + length.Height / 2;
                using (Bitmap drawn = Drawn(editor))
                {
                    Assert.Equal(SystemColors.WindowText.ToArgb(), Pixel(drawn, length.Left + 2, middle));
                    Assert.Equal(SystemColors.WindowText.ToArgb(), Pixel(drawn, length.Left + 3, middle));
                    // Between the grid line and the frame, and inside the frame: no mark.
                    Assert.NotEqual(SystemColors.WindowText.ToArgb(), Pixel(drawn, length.Left + 1, middle));
                    Assert.NotEqual(SystemColors.WindowText.ToArgb(), Pixel(drawn, length.Left + 5, middle));
                }
            });
        }

        [Fact]
        public void Under_a_contrast_theme_a_selected_waiting_cell_s_frame_is_HighlightText()
        {
            With(editor =>
            {
                editor.Colours = TableEditorColours.Contrast();
                IntPtr own = editor.Handle;
                Assert.True(editor.SetPending(editor.FindRow("A-02"), "Length", true));
                DataGridViewCell cell = editor.Cell("A-02", "Length");
                // Another cell is the current one: the grid has no focus here, and the current cell's selection is drawn
                // only with it (#1377 record row 10, tested in TableEditorValueLooksTests).
                editor.CurrentCell = editor.Cell("A-01", "Length");
                cell.Selected = true;
                Rectangle length = Place(editor, cell);
                int middle = length.Top + length.Height / 2;
                using (Bitmap drawn = Drawn(editor))
                {
                    Assert.Equal(SystemColors.HighlightText.ToArgb(), Pixel(drawn, length.Left + 2, middle));
                    // A frame on Windows' highlight, not a fill: beside it and inside it the selection shows.
                    Assert.Equal(SystemColors.Highlight.ToArgb(), Pixel(drawn, length.Left + 1, middle));
                    Assert.Equal(SystemColors.Highlight.ToArgb(), Pixel(drawn, length.Left + 5, middle));
                }
            });
        }

        [Fact]
        public void Under_a_contrast_theme_the_current_waiting_cell_without_the_focus_is_framed_as_an_unselected_one()
        {
            // #1377 record row 10: the current cell's selection is not drawn without the focus, so its frame is WindowText on
            // Window, as an unselected waiting cell's is, never HighlightText on Window, which would not show.
            With(editor =>
            {
                editor.Colours = TableEditorColours.Contrast();
                IntPtr own = editor.Handle;
                Assert.True(editor.SetPending(editor.FindRow("A-02"), "Length", true));
                DataGridViewCell cell = editor.Cell("A-02", "Length");
                editor.CurrentCell = cell;
                cell.Selected = true;
                Assert.False(editor.SelectionShown);
                Rectangle length = Place(editor, cell);
                int middle = length.Top + length.Height / 2;
                using (Bitmap drawn = Drawn(editor))
                {
                    Assert.Equal(SystemColors.WindowText.ToArgb(), Pixel(drawn, length.Left + 2, middle));
                    Assert.Equal(SystemColors.Window.ToArgb(), Pixel(drawn, length.Left + 5, middle));
                }
            });
        }

        [Fact]
        public void Under_a_contrast_theme_an_added_row_has_a_WindowText_edge()
        {
            With(editor =>
            {
                editor.Colours = TableEditorColours.Contrast();
                IntPtr own = editor.Handle;
                TableEditorRow added = editor.InsertRow(new Dictionary<string, CellValue> { { "Pile", T("C-01") } }, 0);
                Assert.True(editor.SetRowPending(added, RowPending.Added));
                // The added row's first cell is selected, and its edge stands on a gutter, as the code draws it. The
                // selection is set here rather than left to InsertRow, which made the cell current: the grid has no focus
                // here, so the current cell's selection is not drawn (#1377 record row 10), and unselected, a contrast
                // theme's cell is Window already, so a gutter that went missing would still pass the checks below.
                DataGridViewCell first = editor.Rows[0].Cells["Pile"];
                editor.CurrentCell = editor.Rows[1].Cells["Pile"];
                first.Selected = true;
                Rectangle pile = Place(editor, first);
                // The edge starts on the line at the grid's left, which Windows counts as the first cell's.
                pile.X--;
                int middle = pile.Top + pile.Height / 2;
                using (Bitmap drawn = Drawn(editor))
                {
                    Assert.Equal(SystemColors.WindowText.ToArgb(), Pixel(drawn, pile.Left, middle));
                    Assert.Equal(SystemColors.WindowText.ToArgb(), Pixel(drawn, pile.Left + 1, middle));
                    // The gutter beside the edge, 2 × its width (#147 N3): in Window, and not in the selection's Highlight.
                    Assert.Equal(SystemColors.Window.ToArgb(), Pixel(drawn, pile.Left + 2, middle));
                    Assert.Equal(SystemColors.Window.ToArgb(), Pixel(drawn, pile.Left + 3, middle));
                }
            });
        }

        [Fact]
        public void Under_a_contrast_theme_a_deleted_row_and_an_error_row_have_no_edge()
        {
            With(editor =>
            {
                editor.Colours = TableEditorColours.Contrast();
                IntPtr own = editor.Handle;
                Assert.True(editor.SetRowPending(editor.FindRow("A-01"), RowPending.Deleted));
                Assert.True(editor.SetFinding(editor.FindRow("B-01"), "Easting", Severity.Error, "bad"));
                // A deleted row and a row with a finding keep only their strike-through and glyph: no edge.
                using (Bitmap drawn = Drawn(editor))
                {
                    foreach (string key in new[] { "A-01", "B-01" })
                    {
                        Rectangle pile = Place(editor, editor.Cell(key, "Pile"));
                        Assert.NotEqual(SystemColors.WindowText.ToArgb(), Pixel(drawn, pile.Left, pile.Top + pile.Height / 2));
                    }
                }
            });
        }

        [Fact]
        public void Under_a_contrast_theme_a_waiting_cell_takes_no_fill()
        {
            With(editor =>
            {
                editor.Colours = TableEditorColours.Contrast();
                IntPtr own = editor.Handle;
                DataGridViewCell length = editor.Cell("A-02", "Length");
                int before = editor.Format(length).BackColor.ToArgb();

                Assert.True(editor.SetPending(editor.FindRow("A-02"), "Length", true));

                Assert.Equal(before, editor.Format(length).BackColor.ToArgb());
                // BackColor alone tells nothing: the waiting fill is Window itself under a contrast theme. A fill would take
                // the selection's colour too, so that is what tells one.
                Assert.Equal(SystemColors.Highlight.ToArgb(), editor.Format(length).SelectionBackColor.ToArgb());
            });
        }

        [Fact]
        public void Outside_a_contrast_theme_a_waiting_cell_is_framed_only_when_selected()
        {
            // The packs' own frame stays as it was (#147 N3): the contrast theme's, drawn selected or not, must not have
            // reached the light pack.
            With(editor =>
            {
                IntPtr own = editor.Handle;
                Assert.True(editor.SetPending(editor.FindRow("A-02"), "Length", true));
                editor.ClearSelection();
                DataGridViewCell length = editor.Cell("A-02", "Length");
                Rectangle at = Place(editor, length);
                int middle = at.Top + at.Height / 2;
                int frame = editor.Colours.SelectionRing.ToArgb();
                int fill;
                using (Bitmap drawn = Drawn(editor))
                {
                    // A-02's Length is blank, so its centre shows the waiting fill, which reaches the grid lines unframed.
                    fill = Pixel(drawn, at.Left + at.Width / 2, middle);
                    Assert.NotEqual(frame, fill);
                    Assert.Equal(fill, Pixel(drawn, at.Left, middle));
                    Assert.Equal(fill, Pixel(drawn, at.Left + 1, middle));
                }

                editor.CurrentCell = length;
                using (Bitmap drawn = Drawn(editor))
                {
                    // The current cell without the focus: its selection is not drawn (#1377 record row 10), nor its frame.
                    Assert.Equal(fill, Pixel(drawn, at.Left, middle));
                    Assert.Equal(fill, Pixel(drawn, at.Left + 1, middle));
                }

                editor.CurrentCell = editor.Cell("A-01", "Length");
                length.Selected = true;
                using (Bitmap drawn = Drawn(editor))
                {
                    // Selected, the cell takes a 2-px frame on its edge and keeps its fill inside it.
                    Assert.Equal(frame, Pixel(drawn, at.Left, middle));
                    Assert.Equal(frame, Pixel(drawn, at.Left + 1, middle));
                    Assert.Equal(editor.Colours.WaitingBack.ToArgb(), Pixel(drawn, at.Left + at.Width / 2, middle));
                }
            });
        }

        /// <summary>
        /// Where a data cell lies in the grid. A form never shown lays out no displayed cell, so it is found from the sizes,
        /// as <see cref="A_row_with_an_error_shows_Windows_glyph_in_its_first_cell"/> finds a row's glyph: past
        /// the visible columns before it on screen, under the header and the rows above it.
        /// </summary>
        private static Rectangle Place(Editor editor, DataGridViewCell cell)
        {
            // A grid with no row headers draws the first column's left line itself, where its cells have lines (a contrast theme).
            int left = editor.CellBorderStyle == DataGridViewCellBorderStyle.Single ? 1 : 0;
            foreach (DataGridViewColumn column in editor.Columns.Cast<DataGridViewColumn>().OrderBy(c => c.DisplayIndex))
            {
                if (column.Index == cell.ColumnIndex) break;
                if (column.Visible) left += column.Width;
            }
            int top = editor.ColumnHeadersHeight;
            for (int above = 0; above < cell.RowIndex; above++) top += editor.Rows[above].Height;
            return new Rectangle(left, top, editor.Columns[cell.ColumnIndex].Width, editor.Rows[cell.RowIndex].Height);
        }

        /// <summary>
        /// A pixel of the drawn grid as a number: <see cref="Color.Equals"/> tells a system colour from the same colour read
        /// back from a bitmap.
        /// </summary>
        private static int Pixel(Bitmap drawn, int x, int y) => drawn.GetPixel(x, y).ToArgb();
    }
}
