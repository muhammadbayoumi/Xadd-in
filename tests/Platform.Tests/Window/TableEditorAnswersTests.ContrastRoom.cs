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
    /// The room a waiting cell keeps for the contrast theme's frame (W-S7 part 4, #147 S4): under a contrast theme the frame stands
    /// 2 px in from the grid lines and is 2 px wide, so the cell keeps 5 px each side for it at 96 DPI, and its column the frame's
    /// trailing width, that the framed value ends where the rest of the column ends; the column widens when the framed value no
    /// longer fits. A choice cell keeps its frame's room itself, as it keeps its glyph's (#147 round 8), and its column none. In a
    /// light pack a waiting cell keeps no room: the packs' frame is drawn on the cell's edge and takes none (#147 N3). The room
    /// follows a switch of theme, and goes with the wait when a conflict ends it; a read that finds the row again gives it back. No
    /// window is shown: a form's handle is made.
    /// </summary>
    public partial class TableEditorAnswersTests
    {
        [Fact]
        public void Under_a_contrast_theme_a_waiting_cells_column_keeps_room_for_its_inset_frame()
        {
            With(editor =>
            {
                editor.Colours = TableEditorColours.Contrast();
                IntPtr own = editor.Handle;
                DataGridViewColumn easting = editor.Columns["Easting"];
                int width = easting.Width;

                Assert.True(editor.SetPending(editor.FindRow("A-01"), "Easting", true));

                Padding padding = editor.Cell("A-01", "Easting").Style.Padding;
                // 2 px in from the grid line, the frame's 2 px, and 1 px between the frame and the value.
                Assert.Equal(5, padding.Left);
                Assert.True(padding.Right >= 5, $"The cell keeps {padding.Right} px at its trailing side.");
                Assert.True(RoomOf(editor, "Easting") >= 5, $"The column keeps {RoomOf(editor, "Easting")} px.");
                Assert.True(easting.Width >= width, $"The column went from {width} px to {easting.Width}.");
            });
        }

        [Fact]
        public void Under_a_contrast_theme_the_column_widens_when_a_framed_value_no_longer_fits()
        {
            With(editor =>
            {
                editor.Colours = TableEditorColours.Contrast();
                IntPtr own = editor.Handle;
                // The grid as wide as its columns need, so each column the grid scrolls is at its least width, with no room to
                // share out: in a wider grid those columns fill it (#1377 task 3), and a framed value would fit without a wider column.
                editor.Dock = DockStyle.None;
                editor.Width = editor.ColumnsNeed();
                DataGridViewColumn easting = editor.Columns["Easting"];
                int width = easting.Width;

                Assert.True(editor.SetPending(editor.FindRow("A-01"), "Easting", true));

                // A-01's Easting is the column's widest value, laid out to fit it exactly: only a wider column holds its frame.
                DataGridViewCell cell = editor.Cell("A-01", "Easting");
                Assert.True(easting.Width > width, $"The column stayed at {width} px.");
                Assert.True(easting.Width >= cell.PreferredSize.Width, $"The framed value takes {cell.PreferredSize.Width} px; the column is {easting.Width}.");
            }, PilesRead(a01Easting: 123456789.5));
        }

        [Fact]
        public void A_framed_cell_keeps_its_column_s_glyph_room_too()
        {
            With(editor =>
            {
                editor.Colours = TableEditorColours.Contrast();
                IntPtr own = editor.Handle;
                Assert.True(editor.SetPending(editor.FindRow("A-01"), "Easting", true));
                DataGridViewCell waiting = editor.Cell("A-01", "Easting");
                Assert.Equal(5, waiting.Style.Padding.Right);

                // A glyph on another cell of the column gives the column the glyph's room.
                Assert.True(editor.SetFinding(editor.FindRow("A-02"), "Easting", Severity.Error, "Off the grid."));

                // The glyph's 20 px and the frame's 5 px at 96 DPI: the framed value ends where the rest of the column ends.
                Assert.Equal(25, RoomOf(editor, "Easting"));
                Assert.Equal(new Padding(5, 0, 25, 0), waiting.Style.Padding);
            });
        }

        [Fact]
        public void In_a_light_pack_a_waiting_cell_keeps_no_frame_room()
        {
            With(editor =>
            {
                IntPtr own = editor.Handle;
                DataGridViewCell cell = editor.Cell("A-01", "Easting");
                Padding padding = cell.Style.Padding;
                int room = RoomOf(editor, "Easting");

                Assert.True(editor.SetPending(editor.FindRow("A-01"), "Easting", true));

                Assert.Equal(padding, cell.Style.Padding);
                Assert.Equal(room, RoomOf(editor, "Easting"));
            });
        }

        [Fact]
        public void A_waiting_choice_cell_keeps_its_frame_room_itself()
        {
            With(editor =>
            {
                editor.Colours = TableEditorColours.Contrast();
                IntPtr own = editor.Handle;

                Assert.True(editor.SetPending(editor.FindRow("A-01"), "Type", true));

                Assert.Equal(new Padding(5, 0, 5, 0), editor.Cell("A-01", "Type").Style.Padding);
                Assert.Equal(0, RoomOf(editor, "Type"));
            });
        }

        [Fact]
        public void Switching_into_a_contrast_theme_gives_a_waiting_cell_its_room()
        {
            With(editor =>
            {
                IntPtr own = editor.Handle;
                Assert.True(editor.SetPending(editor.FindRow("A-01"), "Easting", true));

                editor.Colours = TableEditorColours.Contrast();

                Assert.Equal(5, editor.Cell("A-01", "Easting").Style.Padding.Left);
            });
        }

        [Fact]
        public void Switching_into_a_contrast_theme_gives_the_column_its_frame_room()
        {
            With(editor =>
            {
                Assert.True(editor.SetPending(editor.FindRow("A-01"), "Easting", true));

                editor.Colours = TableEditorColours.Contrast();

                // The switch was made with no handle of the editor's. With one, the setter lays the columns out again
                // (FitColumns), and that gives the column its room as well; without one, only the setter's own call does.
                Assert.False(editor.IsHandleCreated, "The editor's handle was made, so the columns were laid out again as well.");
                Assert.True(RoomOf(editor, "Easting") >= 5, $"The column keeps {RoomOf(editor, "Easting")} px.");
            });
        }

        [Fact]
        public void Switching_out_of_a_contrast_theme_takes_a_waiting_cell_s_frame_room_back()
        {
            With(editor =>
            {
                TableEditorColours light = editor.Colours;
                editor.Colours = TableEditorColours.Contrast();
                IntPtr own = editor.Handle;
                Assert.True(editor.SetPending(editor.FindRow("A-01"), "Easting", true));
                DataGridViewCell cell = editor.Cell("A-01", "Easting");
                Assert.Equal(5, cell.Style.Padding.Left);

                editor.Colours = light;

                Assert.Equal(Padding.Empty, cell.Style.Padding);
                // The cell still waits: only its frame's room went with the theme.
                Assert.Equal("Waiting for Excel", cell.ToolTipText);
            });
        }

        [Fact]
        public void Switching_out_of_a_contrast_theme_takes_a_waiting_choice_cell_s_frame_room_back()
        {
            With(editor =>
            {
                TableEditorColours light = editor.Colours;
                editor.Colours = TableEditorColours.Contrast();
                IntPtr own = editor.Handle;
                Assert.True(editor.SetPending(editor.FindRow("A-01"), "Type", true));
                DataGridViewCell cell = editor.Cell("A-01", "Type");
                Assert.Equal(new Padding(5, 0, 5, 0), cell.Style.Padding);

                editor.Colours = light;

                // A choice column takes no room, so no column laid out again reaches the cell: the setter pads it itself.
                Assert.Equal(Padding.Empty, cell.Style.Padding);
                Assert.Equal("Waiting for Excel", cell.ToolTipText);
            });
        }

        [Fact]
        public void A_cell_that_stops_waiting_gives_back_its_own_room()
        {
            With(editor =>
            {
                editor.Colours = TableEditorColours.Contrast();
                IntPtr own = editor.Handle;
                Assert.True(editor.SetPending(editor.FindRow("A-01"), "Easting", true));
                DataGridViewCell cell = editor.Cell("A-01", "Easting");
                int room = RoomOf(editor, "Easting");
                Assert.True(room >= 5, $"The column keeps {room} px.");

                Assert.True(editor.SetPending(editor.FindRow("A-01"), "Easting", false));

                Assert.Equal(0, cell.Style.Padding.Left);
                // The column keeps its room, as it keeps a gone glyph's (#147 round 7): no value moves until the columns are laid
                // out again.
                Assert.Equal(room, RoomOf(editor, "Easting"));
            });
        }

        [Fact]
        public void A_conflict_ends_the_wait_and_its_frame_room()
        {
            With(editor =>
            {
                editor.Colours = TableEditorColours.Contrast();
                IntPtr own = editor.Handle;
                Assert.True(editor.SetPending(editor.FindRow("A-01"), "Easting", true));
                DataGridViewCell cell = editor.Cell("A-01", "Easting");
                Assert.Equal(5, cell.Style.Padding.Left);

                Assert.True(editor.ShowConflict(editor.FindRow("A-01"), "Easting", N(8), "Changed in Excel."));

                Assert.Equal("Error: Changed in Excel.", cell.ErrorText);
                Assert.Equal(0, cell.Style.Padding.Left);
                // The column keeps its room, as it keeps a gone glyph's (#147 round 7).
                Assert.True(RoomOf(editor, "Easting") >= 5, $"The column keeps {RoomOf(editor, "Easting")} px.");
            });
        }

        [Fact]
        public void A_read_that_finds_a_waiting_row_again_gives_it_its_frame_room()
        {
            With(editor =>
            {
                editor.Colours = TableEditorColours.Contrast();
                IntPtr own = editor.Handle;
                Assert.True(editor.SetPending(editor.FindRow("A-01"), "Easting", true));

                editor.Bind(PilesRead());

                // The read found the row again, so its Easting cell waits still, in a new cell of the grid.
                DataGridViewCell cell = editor.Cell("A-01", "Easting");
                Assert.Equal("Waiting for Excel", cell.ToolTipText);
                Assert.Equal(5, cell.Style.Padding.Left);
                Assert.True(RoomOf(editor, "Easting") >= 5, $"The column keeps {RoomOf(editor, "Easting")} px.");
            });
        }

        /// <summary>The room a column keeps at its trailing side, or none while the column has no style of its own.</summary>
        private static int RoomOf(Editor editor, string column) =>
            editor.Columns[column].HasDefaultCellStyle ? editor.Columns[column].DefaultCellStyle.Padding.Right : 0;
    }
}
