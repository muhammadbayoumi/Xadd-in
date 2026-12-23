using System;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.window;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// What the grid says to a screen reader (W-S7 part 4, #147 item 4): each refusal, refused change, answer and first
    /// wait is said once, in the words its glyph or tooltip shows. The words are read back from the editor; that Windows
    /// raised them needs a handle, which every test here makes.
    /// </summary>
    public partial class TableEditorAnswersTests
    {
        // Each sentence the grid may say gets its own words here, so a test tells which one was said (#1023's gate).
        private const string PartlyWritten = "Excel wrote part of the batch.";
        private const string DeletingRowLocked = "The row waits to be deleted.";
        private const string AlreadyDeleting = "The row is already being deleted.";

        private static void Distinct(TableEditor editor) => editor.Words = new TableEditorWords
        {
            PartlyWritten = PartlyWritten,
            DeletingRowLocked = DeletingRowLocked,
            AlreadyDeleting = AlreadyDeleting,
        };

        [Fact]
        public void A_stage_1_refusal_is_said_once_and_again_when_the_user_tries_again()
        {
            With(editor =>
            {
                IntPtr own = editor.Handle;
                DataGridViewCell easting = editor.Cell("A-02", "Easting");
                editor.Type(easting, "east");
                TryLeave(editor, editor.Cell("B-01", "Easting"));
                Assert.Equal(easting.ErrorText, editor.LastAnnouncement);
                Assert.StartsWith("Error: ", editor.LastAnnouncement);
                Assert.True(editor.LastAnnouncementRaised);
                Assert.Equal(1, editor.Announcements);

                // The user asks again with the same typing: said again.
                TryLeave(editor, editor.Cell("B-01", "Easting"));
                Assert.Equal(2, editor.Announcements);

                // Windows closes the editor itself with the same typing: the cell takes its value back, nothing more is said.
                editor.EndEdit();
                Assert.Equal(2, editor.Announcements);
                Assert.Equal(N(2), editor.FindRow("A-02")["Easting"]);
            });
        }

        [Fact]
        public void A_refusal_first_met_when_Windows_ends_the_edit_is_said_and_so_is_another_on_the_same_cell()
        {
            With(editor =>
            {
                IntPtr own = editor.Handle;
                DataGridViewCell easting = editor.Cell("A-02", "Easting");

                // No validation ran before: Windows ends the edit itself, and the refusal is new, so it is said.
                editor.Type(easting, "east");
                editor.EndEdit();
                Assert.Equal(1, editor.Announcements);
                Assert.StartsWith("Error: ", editor.LastAnnouncement);
                string first = editor.LastAnnouncement;

                // Another refusal on the cell that is already refused is new words, so it is said too.
                editor.Type(easting, string.Empty);
                editor.EndEdit();
                Assert.Equal(2, editor.Announcements);
                Assert.StartsWith("Error: ", editor.LastAnnouncement);
                Assert.NotEqual(first, editor.LastAnnouncement);
                Assert.Equal(easting.ErrorText, editor.LastAnnouncement);
            });
        }

        [Fact]
        public void An_added_row_s_wait_is_said_as_the_first_wait()
        {
            With(editor =>
            {
                IntPtr own = editor.Handle;
                editor.SetRowPending(editor.FindRow("A-01"), RowPending.None);
                Assert.Equal(0, editor.Announcements);
                editor.SetRowPending(editor.FindRow("A-01"), RowPending.Added);
                Assert.Equal(1, editor.Announcements);
                Assert.Equal("Waiting for Excel", editor.LastAnnouncement);
            });
        }

        [Fact]
        public void The_first_wait_is_said_once_and_again_only_after_every_wait_ended()
        {
            With(editor =>
            {
                IntPtr own = editor.Handle;
                TableEditorRow a01 = editor.FindRow("A-01");
                TableEditorRow b01 = editor.FindRow("B-01");
                editor.SetPending(a01, "Easting", true);
                Assert.Equal("Waiting for Excel", editor.LastAnnouncement);
                Assert.Equal(1, editor.Announcements);

                editor.SetPending(b01, "Easting", true);
                editor.SetRowPending(b01, RowPending.Deleted);
                Assert.Equal(1, editor.Announcements);

                editor.EndPending(a01, "Easting");
                editor.EndPending(b01, "Easting");
                editor.SetRowPending(b01, RowPending.None);
                Assert.Equal(1, editor.Announcements);

                editor.SetRowPending(a01, RowPending.Deleted);
                Assert.Equal(2, editor.Announcements);
                Assert.Equal("Waiting for Excel", editor.LastAnnouncement);
            });
        }

        [Fact]
        public void Excel_s_answers_are_said_with_Error_first()
        {
            With(editor =>
            {
                IntPtr own = editor.Handle;
                Distinct(editor);
                TableEditorRow a01 = editor.FindRow("A-01");
                editor.ShowConflict(a01, "Easting", N(9), "Easting changed in Excel.");
                Assert.Equal("Error: Easting changed in Excel.", editor.LastAnnouncement);

                editor.ShowRefusedDelete(editor.FindRow("A-02"), "The row is locked.");
                Assert.Equal("Row error: The row is locked.", editor.LastAnnouncement);

                editor.ShowPartlyWritten();
                Assert.Equal("Error: " + PartlyWritten, editor.LastAnnouncement);
                Assert.Equal(3, editor.Announcements);
            });
        }

        [Fact]
        public void A_read_only_table_says_why_on_each_change_it_refuses()
        {
            With(editor =>
            {
                IntPtr own = editor.Handle;
                const string Why = "The workbook is read-only.";
                editor.SetReadOnly(Why);
                editor.CurrentCell = editor.Cell("A-01", "Easting");

                Assert.False(editor.PasteText("4"));
                Assert.Equal("Error: " + Why, editor.LastAnnouncement);
                Assert.True(editor.Press(Keys.Delete));
                Assert.Equal(Why, editor.LastAnnouncement);
                Assert.True(editor.Press(Keys.Control | Keys.D0));
                Assert.Equal(3, editor.Announcements);
                editor.ClickCell(editor.Cell("A-01", editor.DeleteColumn.Name));
                Assert.Equal(Why, editor.LastAnnouncement);
                Assert.Equal(4, editor.Announcements);
                Assert.Empty(editor.Deletes);
            });
        }

        [Fact]
        public void A_row_waiting_to_be_deleted_says_why_it_takes_no_paste_clear_or_second_delete()
        {
            With(editor =>
            {
                IntPtr own = editor.Handle;
                Distinct(editor);
                editor.SetRowPending(editor.FindRow("A-01"), RowPending.Deleted);
                int waited = editor.Announcements;

                editor.CurrentCell = editor.Cell("A-01", "Pile");
                Assert.False(editor.PasteText("A-09"));
                Assert.Equal("Error: " + DeletingRowLocked, editor.LastAnnouncement);

                editor.CurrentCell = editor.Cell("A-01", "Length");
                Assert.True(editor.Press(Keys.Delete));
                Assert.Equal("Error: " + DeletingRowLocked, editor.LastAnnouncement);

                editor.ClickCell(editor.Cell("A-01", editor.DeleteColumn.Name));
                Assert.Equal(AlreadyDeleting, editor.LastAnnouncement);
                Assert.Equal(waited + 3, editor.Announcements);
            });
        }

        [Fact]
        public void A_paste_refused_on_a_row_it_would_add_is_said_though_no_cell_shows_it()
        {
            With(editor =>
            {
                IntPtr own = editor.Handle;
                editor.CurrentCell = editor.Cell("B-01", "Pile");
                Assert.False(editor.PasteText("B-01\tP2\t3\nB-09\tP1\teast"));
                PasteRefusedEventArgs refused = Assert.Single(editor.Refused);
                Assert.Null(refused.Row);
                Assert.Equal("Error: " + refused.Message, editor.LastAnnouncement);
            });
        }

        [Fact]
        public void An_editor_without_a_handle_keeps_the_words_and_raises_nothing()
        {
            using (var editor = new Editor())
            {
                editor.Bind(PilesRead());
                Assert.False(editor.IsHandleCreated);
                Distinct(editor);
                editor.ShowPartlyWritten();
                Assert.Equal("Error: " + PartlyWritten, editor.LastAnnouncement);
                Assert.False(editor.LastAnnouncementRaised);
                Assert.False(editor.IsHandleCreated);
                Assert.Empty(editor.DataErrors);
            }
        }

        /// <summary>Moves the current cell away from a cell being typed in, as Enter or a click would.</summary>
        private static void TryLeave(Editor editor, DataGridViewCell to)
        {
            try
            {
                editor.CurrentCell = to;
            }
            catch (InvalidOperationException)
            {
                // WinForms says so when a cell's validation keeps the current cell.
            }
        }
    }
}
