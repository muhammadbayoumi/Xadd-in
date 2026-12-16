using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.gallery;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.ui;
using Xunit;

namespace Gallery.Tests
{
    /// <summary>
    /// The table editor's behaviour that W-S7's second stage-5 review asked for (#147, round 4): what a re-read keeps (N1,
    /// O5, N8), a row waiting to be deleted (N10), the names a screen reader hears (N11, N13), the editor's alignment (O3),
    /// the delete column's place (N7), selection (N3) and the contrast-theme path (N4). Each runs on RebarX's Piles from the
    /// gallery's samples, in a form off screen.
    /// </summary>
    public class TableEditorBehaviourTests
    {
        private static readonly Point OffScreen = new Point(-20000, -20000);

        private static void With(TableSchema schema, IReadOnlyList<CellValue[]> rows, Action<TestEditor> act, bool contrastTheme = false)
        {
            Sta.Run(() =>
            {
                var editor = new TestEditor(schema, EditorTheme.Light.Colours, contrastTheme) { NumberFormat = RebarXSamples.ExcelNumbers };
                using (var form = new Form { StartPosition = FormStartPosition.Manual, Location = OffScreen, Size = new Size(1000, 400), ShowInTaskbar = false })
                {
                    editor.Dock = DockStyle.Fill;
                    form.Controls.Add(editor);
                    editor.Bind(RebarXSamples.Read(schema, rows));
                    form.Show();
                    Application.DoEvents();
                    act(editor);
                }
            });
        }

        private static List<CellValue[]> Piles() => RebarXSamples.PilesRows().Select(r => r.ToArray()).ToList();

        private static Dictionary<string, CellValue> B03() => new Dictionary<string, CellValue>
        {
            ["Pile"] = CellValue.FromText("B-03"), ["Type"] = CellValue.FromText("P2"), ["Easting"] = CellValue.FromNumber(512347.40),
            ["Northing"] = CellValue.FromNumber(2731122.05), ["Cut-off"] = CellValue.FromNumber(-2.50), ["Toe"] = CellValue.FromNumber(-15.50),
        };

        private static CellValue[] Values(Dictionary<string, CellValue> row) =>
            RebarXTables.Piles.Columns.Select(c => row[c.Header]).ToArray();

        [Fact]
        public void A_reread_keeps_waiting_cells_a_waiting_delete_and_a_refusal()
        {
            With(RebarXTables.Piles, Piles(), editor =>
            {
                TableEditorRow a02 = editor.FindRow("A-02"), b02 = editor.FindRow("B-02");
                editor.CurrentCell = editor.Rows[1].Cells["Easting"];
                Assert.True(editor.PasteText("512343.85"));
                editor.SetPending(a02, "Easting", true);
                editor.SetRowPending(b02, RowPending.Deleted);
                editor.CurrentCell = editor.Rows[0].Cells["Northing"];
                Assert.False(editor.PasteText("2731 118.45"));
                string refusal = editor.Rows[0].Cells["Northing"].ErrorText;
                Assert.NotEmpty(refusal);

                List<CellValue[]> read = Piles();
                read[2][5] = CellValue.FromNumber(-15.00);
                editor.Bind(RebarXSamples.Read(RebarXTables.Piles, read));

                Assert.Same(a02, editor.FindRow("A-02"));
                Assert.Equal(CellValue.FromNumber(512343.85), a02["Easting"]);
                Assert.Contains(editor.Words.Waiting, editor.Rows[1].Cells["Easting"].AccessibilityObject.Description);
                Assert.Same(b02, editor.FindRow("B-02"));
                Assert.Equal(RowPending.Deleted, b02.Pending);
                Assert.True(editor.Rows[4].ReadOnly);
                Assert.Equal(refusal, editor.Rows[0].Cells["Northing"].ErrorText);
                Assert.Equal(CellValue.FromNumber(-15.00), editor.FindRow("A-03")["Toe"]);

                // An answer for a row the read found again still lands.
                Assert.True(editor.EndPending(a02, "Easting"));
                Assert.DoesNotContain(editor.Words.Waiting, editor.Rows[1].Cells["Easting"].AccessibilityObject.Description ?? string.Empty);
            });
        }

        [Fact]
        public void An_added_row_the_read_holds_is_shown_once_as_the_tables()
        {
            With(RebarXTables.Piles, Piles(), editor =>
            {
                TableEditorRow added = editor.InsertRow(B03());
                editor.SetRowPending(added, RowPending.Added);
                List<CellValue[]> read = Piles();
                read.Add(Values(B03()));
                editor.Bind(RebarXSamples.Read(RebarXTables.Piles, read));

                Assert.Equal(6, editor.EditorRows.Count);
                Assert.Single(editor.EditorRows, r => TableReading.KeyComparer.Equals(TableReading.KeyOf(editor.Schema, r.Values), "B-03"));
                Assert.Same(added, editor.FindRow("B-03"));
                Assert.Equal(RowPending.None, added.Pending);
                Assert.Equal(editor.FindRow("B-02").SheetRow + 1, added.SheetRow);
            });
        }

        [Fact]
        public void An_added_row_the_read_lacks_stays_waiting_at_the_end()
        {
            With(RebarXTables.Piles, Piles(), editor =>
            {
                TableEditorRow added = editor.InsertRow(B03());
                editor.SetRowPending(added, RowPending.Added);
                editor.Bind(RebarXSamples.Read(RebarXTables.Piles, Piles()));

                Assert.Equal(6, editor.EditorRows.Count);
                Assert.Same(added, editor.EditorRows.Last());
                Assert.True(added.IsNew);
                Assert.Equal(RowPending.Added, added.Pending);
            });
        }

        [Fact]
        public void A_reread_keeps_the_typing_in_a_row_with_a_blank_key()
        {
            List<CellValue[]> rows = Piles();
            rows[2][0] = CellValue.Empty;
            With(RebarXTables.Piles, rows, editor =>
            {
                editor.Focus();
                editor.CurrentCell = editor.Rows[2].Cells["Easting"];
                Assert.True(editor.BeginEdit(true));
                editor.EditingControl.Text = "512347.5";
                editor.NotifyCurrentCellDirty(true);
                editor.Bind(RebarXSamples.Read(RebarXTables.Piles, rows));

                Assert.True(editor.IsCurrentCellInEditMode);
                Assert.Equal(2, editor.CurrentCell.RowIndex);
                Assert.Equal("Easting", editor.Columns[editor.CurrentCell.ColumnIndex].Name);
                Assert.Equal("512347.5", editor.EditingControl.Text);
            });
        }

        [Fact]
        public void A_row_waiting_to_be_deleted_takes_no_edit_paste_or_clear()
        {
            With(RebarXTables.Piles, Piles(), editor =>
            {
                TableEditorRow b02 = editor.FindRow("B-02");
                var refused = new List<PasteRefusedEventArgs>();
                int edits = 0;
                editor.PasteRefused += (s, e) => refused.Add(e);
                editor.CellEdited += (s, e) => edits++;
                editor.EditsCommitted += (s, e) => edits++;
                editor.SetRowPending(b02, RowPending.Deleted);

                Assert.True(editor.Rows[4].ReadOnly);
                editor.CurrentCell = editor.Rows[4].Cells["Easting"];
                Assert.False(editor.BeginEdit(true));
                Assert.False(editor.PasteText("512343.9"));
                Assert.Equal(editor.Words.DeletingRowLocked, Assert.Single(refused).Message);
                editor.ClearSelection();
                editor.Rows[4].Cells["Easting"].Selected = true;
                editor.Press(Keys.Delete);
                Assert.Equal(editor.Words.DeletingRowLocked, editor.LastAnnouncement);
                Assert.Equal(0, edits);
                Assert.Equal(CellValue.FromNumber(512343.80), b02["Easting"]);

                editor.ShowRefusedDelete(b02, "The key 'B-02' is no longer on row 6.");
                Assert.False(editor.Rows[4].ReadOnly);
            });
        }

        [Fact]
        public void A_screen_reader_hears_rows_by_their_key_and_the_delete_column_by_name()
        {
            With(RebarXTables.Piles, Piles(), editor =>
            {
                Assert.Equal("Easting, A-02", editor.Rows[1].Cells["Easting"].AccessibilityObject.Name);
                Assert.Equal("Type, A-02", editor.Rows[1].Cells["Type"].AccessibilityObject.Name);
                Assert.Equal("A-02", editor.Rows[1].HeaderCell.AccessibilityObject.Name);
                Assert.Equal("A-02", editor.Rows[1].AccessibilityObject.Name);
                Assert.Equal("Delete", editor.Columns[editor.Columns.Count - 1].HeaderCell.AccessibilityObject.Name);
                Assert.Equal("Easting", editor.Columns["Easting"].HeaderCell.AccessibilityObject.Name);
            });
        }

        [Fact]
        public void A_table_without_keys_names_a_cell_by_its_header()
        {
            With(RebarXTables.Preferences, RebarXSamples.PreferencesRows(), editor =>
            {
                Assert.Equal("Cover", editor.Rows[0].Cells["Cover"].AccessibilityObject.Name);
            });
        }

        [Fact]
        public void A_number_cells_editor_lines_up_to_the_right_and_a_text_cells_to_the_left()
        {
            With(RebarXTables.Piles, Piles(), editor =>
            {
                editor.Focus();
                editor.CurrentCell = editor.Rows[1].Cells["Easting"];
                Assert.True(editor.BeginEdit(true));
                Assert.Equal(HorizontalAlignment.Right, ((TextBox)editor.EditingControl).TextAlign);
                editor.CancelEdit();
                editor.EndEdit();
                editor.CurrentCell = editor.Rows[1].Cells["Pile"];
                Assert.True(editor.BeginEdit(true));
                Assert.Equal(HorizontalAlignment.Left, ((TextBox)editor.EditingControl).TextAlign);
            });
        }

        [Fact]
        public void The_delete_column_can_stand_frozen_after_the_key_and_a_paste_runs_past_it()
        {
            With(RebarXTables.Piles, Piles(), editor =>
            {
                editor.DeletePlace = DeletePlace.AfterKey;
                DataGridViewColumn delete = editor.Columns[editor.Columns.Count - 1];
                Assert.Equal(editor.Columns["Pile"].DisplayIndex + 1, delete.DisplayIndex);
                Assert.True(delete.Frozen);
                Assert.False(editor.Columns["Type"].Frozen);

                editor.CurrentCell = editor.Rows[0].Cells["Pile"];
                Assert.True(editor.PasteText("A-09\tP2"));
                Assert.Equal(CellValue.FromText("P2"), editor.EditorRows[0]["Type"]);

                editor.DeletePlace = DeletePlace.Trailing;
                Assert.Equal(editor.Columns.Count - 1, delete.DisplayIndex);
                Assert.False(delete.Frozen);
                Assert.True(editor.Columns["Pile"].Frozen);
            });
        }

        [Fact]
        public void Selection_is_windows_highlight_and_the_contrast_theme_takes_windows_colours()
        {
            With(RebarXTables.Piles, Piles(), editor =>
            {
                Assert.Equal(SystemColors.Highlight, editor.DefaultCellStyle.SelectionBackColor);
                Assert.Equal(SystemColors.HighlightText, editor.DefaultCellStyle.SelectionForeColor);
                Assert.Equal(EditorTheme.Light.Colours.Background, editor.BackgroundColor);
            });
            With(RebarXTables.Piles, Piles(), editor =>
            {
                Assert.Equal(SystemColors.Window, editor.BackgroundColor);
                Assert.Equal(SystemColors.Window, editor.DefaultCellStyle.BackColor);
                Assert.Equal(SystemColors.WindowText, editor.DefaultCellStyle.ForeColor);
                Assert.False(editor.EnableHeadersVisualStyles);
            }, contrastTheme: true);
        }

        /// <summary>The editor, with a key press and the contrast-theme path within a test's reach.</summary>
        public sealed class TestEditor : TableEditor
        {
            private readonly bool _contrastTheme;

            public TestEditor(TableSchema schema, TableEditorColours colours, bool contrastTheme) : base(schema, colours)
            {
                _contrastTheme = contrastTheme;
                if (contrastTheme) Colours = colours;
            }

            protected override bool HighContrast => _contrastTheme;

            public void Press(Keys keys) => ProcessDataGridViewKey(new KeyEventArgs(keys));
        }
    }
}
