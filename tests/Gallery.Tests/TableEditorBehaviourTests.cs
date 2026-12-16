using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.gallery;
using mbi.platform.editing;
using mbi.rebarx.core;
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

        private static void With(TableSchema schema, IReadOnlyList<CellValue[]> rows, Action<TestEditor> act, bool contrastTheme = false,
                                 Action<TestEditor> setUp = null)
        {
            Sta.Run(() =>
            {
                var editor = new TestEditor(schema, EditorTheme.Light.Colours, contrastTheme) { NumberFormat = RebarXSamples.ExcelNumbers };
                setUp?.Invoke(editor);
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
                // The clear is refused as the paste is: "Error:" first, on the cell's glyph (#147 third review).
                string locked = editor.Words.ErrorPrefix + " " + editor.Words.DeletingRowLocked;
                Assert.Equal(locked, editor.LastAnnouncement);
                Assert.Equal(locked, editor.Rows[4].Cells["Easting"].ErrorText);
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

        [Fact]
        public void A_read_row_under_another_key_on_a_waiting_rows_sheet_row_is_a_new_row()
        {
            With(RebarXTables.Piles, Piles(), editor =>
            {
                // A-01 waits for Excel; then A-01 is deleted in Excel and Z-09 typed into its sheet row (#147 S1).
                TableEditorRow a01 = editor.FindRow("A-01");
                editor.CurrentCell = editor.Rows[0].Cells["Easting"];
                Assert.True(editor.PasteText("512340.25"));
                Assert.True(editor.SetPending(a01, "Easting", true));
                List<CellValue[]> read = Piles();
                read[0][0] = CellValue.FromText("Z-09");
                editor.Bind(RebarXSamples.Read(RebarXTables.Piles, read));

                TableEditorRow z09 = editor.FindRow("Z-09");
                Assert.NotNull(z09);
                Assert.NotSame(a01, z09);
                Assert.Null(editor.FindRow("A-01"));
                Assert.Equal(CellValue.FromNumber(512340.20), z09["Easting"]);
                Assert.DoesNotContain(editor.Words.Waiting, editor.Rows[0].Cells["Easting"].AccessibilityObject.Description ?? string.Empty);
                Assert.False(editor.EndPending(a01, "Easting"));
                Assert.False(editor.ShowConflict(a01, "Easting", CellValue.FromNumber(512340.30), "no longer holds the value the window saw."));
            });

            List<CellValue[]> blank = Piles();
            blank[2][0] = CellValue.Empty;
            With(RebarXTables.Piles, blank, editor =>
            {
                // Both keys blank: the row on the same sheet row is the same row, and keeps its wait.
                TableEditorRow row = editor.EditorRows[2];
                Assert.True(editor.SetPending(row, "Toe", true));
                editor.Bind(RebarXSamples.Read(RebarXTables.Piles, blank));
                Assert.Same(row, editor.EditorRows[2]);
                Assert.Contains(editor.Words.Waiting, editor.Rows[2].Cells["Toe"].AccessibilityObject.Description);
            });
        }

        [Fact]
        public void After_a_reread_a_glyphed_cells_column_is_at_least_its_preferred_size()
        {
            With(RebarXTables.Piles, Piles(), editor =>
            {
                editor.CurrentCell = editor.Rows[0].Cells["Northing"];
                Assert.False(editor.PasteText("2731 118.45"));
                Assert.True(editor.ShowConflict(editor.FindRow("A-02"), "Northing", CellValue.FromNumber(2731118.46), "no longer holds the value the window saw."));
                editor.Bind(RebarXSamples.Read(RebarXTables.Piles, Piles()));

                foreach (DataGridViewCell cell in new[] { editor.Rows[0].Cells["Northing"], editor.Rows[1].Cells["Northing"] })
                {
                    Assert.NotEmpty(cell.ErrorText);
                    Assert.True(cell.OwningColumn.Width >= cell.PreferredSize.Width,
                                "Northing is " + cell.OwningColumn.Width + " px; row " + cell.RowIndex + " with its glyph needs " + cell.PreferredSize.Width + ".");
                }
            });
        }

        [Fact]
        public void Excels_refusing_answers_stay_across_a_reread_until_the_users_next_edit()
        {
            With(RebarXTables.Piles, Piles(), editor =>
            {
                TableEditorRow a02 = editor.FindRow("A-02"), b01 = editor.FindRow("B-01"), a03 = editor.FindRow("A-03");
                Assert.True(editor.ShowConflict(a02, "Easting", CellValue.FromNumber(512343.90), "'Easting' on row 3 no longer holds the value the window saw."));
                Assert.True(editor.ShowRefusedDelete(b01, "The key 'B-01' is no longer on row 5."));
                Assert.True(editor.ShowConflict(a03, "Toe", CellValue.FromNumber(-14.60), "'Toe' on row 4 no longer holds the value the window saw."));
                string conflict = editor.Rows[1].Cells["Easting"].ErrorText, refused = editor.Rows[3].ErrorText;
                Assert.StartsWith(editor.Words.ErrorPrefix, conflict);
                Assert.StartsWith(editor.Words.ErrorPrefix, refused);

                List<CellValue[]> read = Piles();
                read[1][2] = CellValue.FromNumber(512343.90);
                read.RemoveAt(2);
                editor.Bind(RebarXSamples.Read(RebarXTables.Piles, read));

                Assert.Same(a02, editor.FindRow("A-02"));
                Assert.Equal(conflict, editor.Rows[1].Cells["Easting"].ErrorText);
                Assert.Equal(conflict, editor.Rows[1].ErrorText);
                Assert.Same(b01, editor.EditorRows[2]);
                Assert.Equal(refused, editor.Rows[2].ErrorText);
                // A row the read no longer holds loses its answer.
                Assert.Null(editor.FindRow("A-03"));
                Assert.DoesNotContain(editor.Rows.Cast<DataGridViewRow>().SelectMany(r => r.Cells.Cast<DataGridViewCell>()), c => c.ErrorText.Contains("'Toe' on row 4"));

                // The user's next edit of the cell takes its answer away; an edit of another cell of the row, the row's.
                editor.CurrentCell = editor.Rows[1].Cells["Easting"];
                Assert.True(editor.PasteText("512343.95"));
                Assert.Empty(editor.Rows[1].Cells["Easting"].ErrorText);
                Assert.Empty(editor.Rows[1].ErrorText);
                editor.CurrentCell = editor.Rows[2].Cells["Toe"];
                Assert.True(editor.PasteText("-15.60"));
                Assert.Empty(editor.Rows[2].ErrorText);

                // A finding the user has not acted on stays across a second read too.
                Assert.True(editor.ShowConflict(a02, "Northing", CellValue.FromNumber(2731118.46), "'Northing' on row 3 no longer holds the value the window saw."));
                editor.Bind(RebarXSamples.Read(RebarXTables.Piles, read));
                editor.Bind(RebarXSamples.Read(RebarXTables.Piles, read));
                Assert.NotEmpty(editor.Rows[1].Cells["Northing"].ErrorText);
                editor.ClearFindings();
                Assert.Empty(editor.Rows[1].Cells["Northing"].ErrorText);
            });
        }

        [Fact]
        public void An_edit_open_on_a_row_the_window_deletes_is_cancelled_not_sent()
        {
            With(RebarXTables.Piles, Piles(), editor =>
            {
                TableEditorRow b02 = editor.FindRow("B-02");
                int edits = 0;
                editor.CellEdited += (s, e) => edits++;
                editor.EditsCommitted += (s, e) => edits++;
                editor.Focus();
                editor.CurrentCell = editor.Rows[4].Cells["Easting"];
                Assert.True(editor.BeginEdit(true));
                editor.EditingControl.Text = "512343.9";
                editor.NotifyCurrentCellDirty(true);

                Assert.True(editor.SetRowPending(b02, RowPending.Deleted));
                Assert.False(editor.IsCurrentCellInEditMode);
                Assert.Equal(0, edits);
                Assert.Equal(CellValue.FromNumber(512343.80), b02["Easting"]);
                Assert.Equal(CellValue.FromNumber(512343.80), editor.Rows[4].Cells["Easting"].Value);
            });
        }

        [Fact]
        public void The_delete_column_after_the_key_stands_before_derived_columns_in_either_order()
        {
            foreach (bool placeFirst in new[] { true, false })
            {
                With(RebarXTables.LongitudinalZones, RebarXSamples.RowsOf(RebarXTables.LongitudinalZones), editor =>
                {
                    if (!placeFirst) editor.DeletePlace = DeletePlace.AfterKey;
                    DataGridViewColumn delete = editor.Columns[editor.Columns.Count - 1];
                    DataGridViewColumn zone = editor.Columns[editor.Schema.KeyHeaders.Last()], length = editor.Columns[RebarXTables.Length];
                    DataGridViewColumn from = editor.Columns[PileTables.From], to = editor.Columns[PileTables.To];
                    string order = (placeFirst ? "placed first: " : "placed last: ")
                                   + string.Join(", ", editor.Columns.Cast<DataGridViewColumn>().OrderBy(c => c.DisplayIndex).Select(c => c.Name));
                    Assert.True(zone.DisplayIndex + 1 == delete.DisplayIndex, order);
                    Assert.True(length.DisplayIndex + 1 == from.DisplayIndex && from.DisplayIndex + 1 == to.DisplayIndex, order);
                    Assert.True(delete.Frozen);
                    Assert.True(zone.Frozen);
                    Assert.False(length.Frozen);
                    Assert.Equal(length.DisplayIndex + 1, from.DisplayIndex);
                    Assert.Equal(from.DisplayIndex + 1, to.DisplayIndex);
                    Assert.False(from.Frozen);
                    Assert.Equal(editor.Columns.Cast<DataGridViewColumn>().Count(), editor.Columns.Cast<DataGridViewColumn>().Select(c => c.DisplayIndex).Distinct().Count());

                    // A paste runs past the × and stops at a derived column; one into Length alone is taken.
                    var refused = new List<PasteRefusedEventArgs>();
                    editor.PasteRefused += (s, e) => refused.Add(e);
                    editor.CurrentCell = editor.Rows[0].Cells[zone.Index];
                    Assert.False(editor.PasteText("1\t12.5\t0"));
                    Assert.Equal(PileTables.From, Assert.Single(refused).Header);
                    CellValue fromBefore = (CellValue)editor.Rows[1].Cells[from.Index].Value;
                    editor.CurrentCell = editor.Rows[0].Cells[length.Index];
                    Assert.True(editor.PasteText("13"));
                    Assert.Equal(CellValue.FromNumber(13), editor.EditorRows[0][RebarXTables.Length]);
                    Assert.NotEqual(fromBefore, (CellValue)editor.Rows[1].Cells[from.Index].Value);
                }, setUp: editor =>
                {
                    if (placeFirst) editor.DeletePlace = DeletePlace.AfterKey;
                    RebarXSamples.AddFromTo(editor);
                });
            }
        }

        [Fact]
        public void Under_a_contrast_theme_a_waiting_cells_column_keeps_room_for_its_inset_frame()
        {
            With(RebarXTables.Piles, Piles(), editor =>
            {
                DataGridViewCell cell = editor.Rows[0].Cells["Northing"];
                int before = cell.OwningColumn.Width;
                Assert.True(editor.SetPending(editor.FindRow("A-01"), "Northing", true));
                Assert.True(cell.OwningColumn.Width > before, "Northing stayed " + before + " px with its frame inside.");
                Assert.True(cell.OwningColumn.Width >= cell.PreferredSize.Width);
            }, contrastTheme: true);
        }

        /// <summary>
        /// #147 S6, fourth review: Windows shows a glyph's tooltip over <see cref="DataGridViewCell.ErrorIconBounds"/>. The
        /// bounds lie in the room the column keeps, the red disc is drawn inside them, and the reviewer's probe holds:
        /// the pointer over the glyph shows the message, over the digits it does not.
        /// </summary>
        [Fact]
        public void A_glyphs_tooltip_shows_over_the_drawn_glyph_and_not_over_the_value()
        {
            With(RebarXTables.Piles, Piles(), editor =>
            {
                Assert.True(editor.ShowConflict(editor.FindRow("A-02"), "Easting", CellValue.FromNumber(512344.00), "no longer holds the value the window saw."));
                editor.CurrentCell = editor.Rows[0].Cells["Pile"];
                editor.ClearSelection();
                Application.DoEvents();
                DataGridViewCell cell = editor.Rows[1].Cells["Easting"];
                Rectangle bounds = editor.GetCellDisplayRectangle(cell.ColumnIndex, 1, false);
                int room = cell.InheritedStyle.Padding.Right;
                Assert.True(room > 0, "Easting keeps no room for its glyph.");
                var glyphRoom = Rectangle.FromLTRB(bounds.Width - 1 - room, 0, bounds.Width, bounds.Height);
                Rectangle icon = cell.ErrorIconBounds;
                Assert.True(glyphRoom.Contains(icon), "The glyph's bounds " + icon + " lie outside its room " + glyphRoom + ".");

                Rectangle red = RedIn(editor, bounds);
                Assert.False(red.IsEmpty, "No glyph is drawn.");
                Assert.True(icon.Contains(red), "The glyph is drawn at " + red + ", its bounds are " + icon + ".");

                Assert.Equal(cell.ErrorText, editor.TooltipAt(cell, icon.X + icon.Width / 2, icon.Y + icon.Height / 2));
                Assert.NotEqual(cell.ErrorText, editor.TooltipAt(cell, glyphRoom.Left - 10, icon.Y + icon.Height / 2));
            });
        }

        /// <summary>
        /// #147 S7, fourth review: the current choice cell shows Windows' drop-down arrow at its trailing end; its glyph
        /// stands clear of the arrow, its tooltip over it. The arrow is Windows' own, HorizontalScrollBarThumbWidth wide at
        /// the content's end (DataGridViewComboBoxCell), and the render shows its chevron there, with no red in it.
        /// </summary>
        [Fact]
        public void A_current_choice_cells_glyph_stands_clear_of_its_drop_down_arrow()
        {
            With(RebarXTables.Preferences, RebarXSamples.PreferencesRows().Select(r => r.ToArray()).ToList(), editor =>
            {
                DataGridViewCell cell = editor.Rows[0].Cells["Ring distribution"];
                Assert.True(editor.SetFinding(editor.EditorRows[0], "Ring distribution", FindingKind.Error, "a choice the rules refuse."));
                editor.FirstDisplayedScrollingColumnIndex = cell.ColumnIndex;
                editor.CurrentCell = cell;
                Application.DoEvents();

                Rectangle bounds = editor.GetCellDisplayRectangle(cell.ColumnIndex, 0, false);
                int arrowWidth = SystemInformation.HorizontalScrollBarThumbWidth;
                var arrow = Rectangle.FromLTRB(bounds.Width - 1 - arrowWidth - 2, 0, bounds.Width, bounds.Height);
                Rectangle icon = cell.ErrorIconBounds;
                Assert.False(icon.IsEmpty);
                Assert.False(icon.IntersectsWith(arrow), "The glyph " + icon + " overlaps the arrow's area " + arrow + ".");

                Rectangle red = RedIn(editor, bounds);
                Assert.True(icon.Contains(red), "The glyph is drawn at " + red + ", its bounds are " + icon + ".");
                Assert.False(red.IntersectsWith(arrow), "Red is drawn in the arrow's area " + arrow + ": " + red + ".");
                Assert.True(DarkIn(editor, bounds, arrow), "No arrow is drawn in " + arrow + ".");
                Assert.Equal(cell.ErrorText, editor.TooltipAt(cell, icon.X + icon.Width / 2, icon.Y + icon.Height / 2));
            });
        }

        /// <summary>
        /// #147 round 8, the sixth review: a choice column takes no column room, so when the current choice cell's glyph
        /// goes, Windows' drop-down arrow stands at the cell's trailing edge again, as far from it as before the glyph, and
        /// the open editor fills the cell. Drawn with visual styles, as the gallery and Excel draw, and without, as the
        /// reviewer's probe drew (ws7/r7rev/Probe.cs: the arrow stood at 148 of 170 with an empty strip after it); Windows'
        /// classic combo box lays its arrow out inside the cell's padding. Round 9 (the eighth review, ws7/r8rev/Probe9.cs:
        /// the column went from 170 back to 150 at the clear, and the next column moved): the column keeps the width the
        /// glyph took, as round 7 ruled, so the next column stays where it is; the width comes back at the next read.
        /// </summary>
        [Fact]
        public void A_choice_cells_arrow_and_editor_come_back_and_its_width_stays_until_the_next_read_when_its_glyph_clears()
        {
            System.Windows.Forms.VisualStyles.VisualStyleState styles = Application.VisualStyleState;
            // Every way it can be wrong, in every drawing, is told at once: the arrow, the width and the editor together.
            var wrong = new List<string>();
            try
            {
                foreach (bool visualStyles in new[] { true, false })
                    foreach (bool contrast in new[] { false, true })
                    {
                        Application.VisualStyleState = visualStyles ? styles : System.Windows.Forms.VisualStyles.VisualStyleState.NoneEnabled;
                        string how = (visualStyles ? "Visual styles, " : "Classic, ") + (contrast ? "contrast theme: " : "light: ");
                        List<CellValue[]> rows = RebarXSamples.PreferencesRows().Select(r => r.ToArray()).ToList();
                        With(RebarXTables.Preferences, rows, editor => ChoiceCellComesBack(editor, rows, how, wrong), contrastTheme: contrast);
                    }
            }
            finally
            {
                Application.VisualStyleState = styles;
            }
            Assert.True(wrong.Count == 0, string.Join("\n", wrong));
        }

        private static void ChoiceCellComesBack(TestEditor editor, List<CellValue[]> rows, string how, List<string> found)
        {
            DataGridViewCell cell = editor.Rows[0].Cells["Ring distribution"];
            DataGridViewColumn column = cell.OwningColumn;
            DataGridViewColumn next = editor.Columns.GetNextColumn(column, DataGridViewElementStates.Visible, DataGridViewElementStates.None);
            Assert.NotNull(next);
            editor.FirstDisplayedScrollingColumnIndex = cell.ColumnIndex;
            editor.CurrentCell = cell;
            Application.DoEvents();
            int width = column.Width, gap = width - LastInk(editor, cell);
            Assert.True(gap < SystemInformation.HorizontalScrollBarThumbWidth, how + "no arrow at the cell's end before the glyph: ink ends " + gap + " px from its edge.");

            Assert.True(editor.SetFinding(editor.EditorRows[0], "Ring distribution", FindingKind.Error, "a choice the rules refuse."));
            Application.DoEvents();
            Assert.True(column.Width > width, how + "the column stayed " + width + " px with the glyph.");
            int wide = column.Width, nextX = editor.GetColumnDisplayRectangle(next.Index, false).X;

            editor.ClearFindings();
            Application.DoEvents();
            Assert.Empty(cell.ErrorText);
            var wrong = new List<string>();
            int ink = LastInk(editor, cell);
            if (column.Width - ink != gap) wrong.Add("the arrow's ink ends at " + ink + " of " + column.Width + ", " + (column.Width - ink) + " px from the edge, before the glyph " + gap);
            if (column.Width != wide) wrong.Add("the column is " + column.Width + " px after the clear, with the glyph " + wide);
            int nextAfter = editor.GetColumnDisplayRectangle(next.Index, false).X;
            if (nextAfter != nextX) wrong.Add("the next column, " + next.Name + ", moved from x " + nextX + " to " + nextAfter);
            if (cell.InheritedStyle.Padding.Right != 0) wrong.Add("the cell keeps " + cell.InheritedStyle.Padding.Right + " px of trailing padding");

            editor.Focus();
            Assert.True(editor.BeginEdit(true));
            Application.DoEvents();
            Rectangle bounds = editor.GetCellDisplayRectangle(cell.ColumnIndex, 0, false);
            Control open = editor.EditingControl;
            Assert.NotNull(open);
            Rectangle panel = open.Parent.Bounds;
            if (panel.X > bounds.X || panel.Right < bounds.Right - 1) wrong.Add("the editor stands in " + panel + ", the cell is " + bounds);
            if (open.Right < panel.Width - 1) wrong.Add("the editor " + open.Bounds + " leaves its panel " + panel + " part empty");
            editor.CancelEdit();
            editor.EndEdit();

            editor.Bind(RebarXSamples.Read(RebarXTables.Preferences, rows));
            Application.DoEvents();
            if (column.Width != width) wrong.Add("the column is " + column.Width + " px after the next read, before the glyph " + width);
            if (wrong.Count > 0) found.Add(how + string.Join("; ", wrong) + ".");
        }

        /// <summary>The last pixel far from a cell's fill, relative to the cell, 3 px of its edges left out (ws7/r7rev/Probe.cs).</summary>
        private static int LastInk(DataGridView editor, DataGridViewCell cell)
        {
            Rectangle b = editor.GetCellDisplayRectangle(cell.ColumnIndex, cell.RowIndex, false);
            using (Bitmap bitmap = Render(editor))
            {
                Color back = bitmap.GetPixel(b.X + 1, b.Bottom - 3);
                int ink = -1;
                for (int x = b.X; x < b.Right - 1; x++)
                    for (int y = b.Y + 3; y < b.Bottom - 3; y++)
                        if (Distance(bitmap.GetPixel(x, y), back) > 150) ink = Math.Max(ink, x - b.X);
                return ink;
            }
        }

        /// <summary>
        /// #147 S8, fourth review: while a cell of a column shows a glyph, every value of the column ends at the same x, the
        /// glyph's cell's too, so the decimals line up; the room stays when the column has no glyph left, until the column
        /// is laid out again (#147 round 7).
        /// </summary>
        [Fact]
        public void A_glyphed_columns_right_aligned_values_share_one_right_edge()
        {
            With(RebarXTables.Piles, Piles(), editor =>
            {
                Assert.True(editor.SetFinding(editor.FindRow("A-02"), "Easting", FindingKind.Error, "a value the rules refuse."));
                editor.CurrentCell = editor.Rows[0].Cells["Pile"];
                editor.ClearSelection();
                Application.DoEvents();
                int column = editor.Columns["Easting"].Index;
                int room = editor.Rows[1].Cells[column].InheritedStyle.Padding.Right;
                Assert.True(room > 0, "Easting keeps no room for its glyph.");

                var ends = new List<int>();
                using (var bitmap = Render(editor))
                {
                    for (int r = 0; r < editor.Rows.Count; r++)
                    {
                        DataGridViewCell cell = editor.Rows[r].Cells[column];
                        Assert.Equal(room, cell.InheritedStyle.Padding.Right);
                        Rectangle bounds = editor.GetCellDisplayRectangle(column, r, false);
                        Rectangle icon = cell.ErrorText.Length > 0 ? cell.ErrorIconBounds : Rectangle.Empty;
                        Color back = bitmap.GetPixel(bounds.X + 2, bounds.Y + 2);
                        int end = -1;
                        for (int x = bounds.X; x < bounds.Right - 2; x++)
                            for (int y = bounds.Y + 1; y < bounds.Bottom - 2; y++)
                                if (!icon.Contains(x - bounds.X, y - bounds.Y) && Distance(bitmap.GetPixel(x, y), back) > 150) end = Math.Max(end, x - bounds.X);
                        ends.Add(end);
                    }
                }
                Assert.True(ends.All(e => e > 0), "A value is not drawn: " + string.Join(", ", ends) + ".");
                Assert.True(ends.Distinct().Count() == 1, "Easting's values end at " + string.Join(", ", ends) + ".");

                editor.ClearFindings();
                foreach (DataGridViewRow row in editor.Rows) Assert.Equal(room, row.Cells[column].InheritedStyle.Padding.Right);
                editor.Bind(RebarXSamples.Read(RebarXTables.Piles, Piles()));
                foreach (DataGridViewRow row in editor.Rows) Assert.Equal(0, row.Cells[column].InheritedStyle.Padding.Right);
            });
        }

        /// <summary>
        /// #147 round 7, the fifth review: when the user's edit takes a column's last glyph away, the column keeps its room
        /// and its width, so no value of it moves and no column to its right shifts; the next read lays it out again.
        /// </summary>
        [Fact]
        public void A_column_keeps_its_room_and_width_when_the_users_edit_clears_its_last_glyph()
        {
            With(RebarXTables.Piles, Piles(), editor =>
            {
                Assert.True(editor.ShowConflict(editor.FindRow("A-02"), "Easting", CellValue.FromNumber(512344.00), "no longer holds the value the window saw."));
                DataGridViewColumn easting = editor.Columns["Easting"];
                editor.CurrentCell = editor.Rows[0].Cells["Pile"];
                editor.ClearSelection();
                Application.DoEvents();
                int width = easting.Width, room = editor.Rows[0].Cells[easting.Index].InheritedStyle.Padding.Right;
                int northing = editor.GetColumnDisplayRectangle(editor.Columns["Northing"].Index, false).X;
                Assert.True(room > 0, "Easting keeps no room for its glyph.");
                List<int> before = ValueEnds(editor, easting.Index, 2);

                // The user types a value over Excel's: the conflict's glyph goes.
                editor.Focus();
                editor.CurrentCell = editor.Rows[1].Cells[easting.Index];
                Assert.True(editor.BeginEdit(true));
                editor.EditingControl.Text = "512344.5";
                Assert.True(editor.EndEdit());
                Assert.Empty(editor.Rows[1].Cells[easting.Index].ErrorText);
                Assert.Equal(CellValue.FromNumber(512344.5), editor.FindRow("A-02")["Easting"]);
                editor.CurrentCell = editor.Rows[0].Cells["Pile"];
                editor.ClearSelection();
                Application.DoEvents();

                List<int> after = ValueEnds(editor, easting.Index, 2);
                for (int r = 0; r < editor.Rows.Count; r++)
                    if (r != 1) Assert.True(before[r] == after[r], "Row " + r + "'s Easting ended at " + before[r] + " and now at " + after[r] + ".");
                Assert.Equal(width, easting.Width);
                Assert.Equal(northing, editor.GetColumnDisplayRectangle(editor.Columns["Northing"].Index, false).X);
                foreach (DataGridViewRow row in editor.Rows) Assert.Equal(room, row.Cells[easting.Index].InheritedStyle.Padding.Right);

                // The next read lays the column out again: the room is taken back and the column narrows.
                editor.Bind(RebarXSamples.Read(RebarXTables.Piles, Piles()));
                foreach (DataGridViewRow row in editor.Rows) Assert.Equal(0, row.Cells[easting.Index].InheritedStyle.Padding.Right);
                Assert.True(easting.Width < width, "Easting stayed " + easting.Width + " px after the read.");
            });
        }

        /// <summary>
        /// #147 round 7: under a contrast theme, a column holding a framed waiting cell keeps the frame's trailing width
        /// on every cell as well as the glyph's room, so the framed value ends where the rest of its column ends.
        /// </summary>
        [Fact]
        public void Under_a_contrast_theme_a_framed_cells_value_ends_with_the_rest_of_its_column()
        {
            With(RebarXTables.Piles, Piles(), editor =>
            {
                int column = editor.Columns["Easting"].Index;
                editor.CurrentCell = editor.Rows[1].Cells[column];
                Assert.True(editor.PasteText("512343.85"));
                Assert.True(editor.SetPending(editor.FindRow("A-02"), "Easting", true));
                foreach (bool glyph in new[] { false, true })
                {
                    if (glyph) Assert.True(editor.ShowConflict(editor.FindRow("A-01"), "Easting", CellValue.FromNumber(512340.00), "no longer holds the value the window saw."));
                    editor.CurrentCell = editor.Rows[0].Cells["Pile"];
                    editor.ClearSelection();
                    Application.DoEvents();
                    int room = editor.Rows[0].Cells[column].InheritedStyle.Padding.Right;
                    Assert.True(room > 0, "Easting keeps no room for the frame.");
                    foreach (DataGridViewRow row in editor.Rows) Assert.Equal(room, row.Cells[column].InheritedStyle.Padding.Right);
                    List<int> ends = ValueEnds(editor, column, 8);
                    Assert.True(ends.All(e => e > 0), "A value is not drawn: " + string.Join(", ", ends) + ".");
                    Assert.True(ends.Distinct().Count() == 1, (glyph ? "With a glyph" : "Framed alone") + ", Easting's values end at " + string.Join(", ", ends) + ".");
                    Assert.True(editor.Columns[column].Width >= editor.Rows[1].Cells[column].PreferredSize.Width);
                }
            }, contrastTheme: true);
        }

        /// <summary>
        /// Where each value of a column ends, relative to its cell: the last pixel far from the cell's fill, the glyph and
        /// the cell's edges, <paramref name="inset"/> px of them, left out (the reviewer's probe, ws7/r6rev/Probe.cs).
        /// </summary>
        private static List<int> ValueEnds(DataGridView editor, int column, int inset)
        {
            var ends = new List<int>();
            using (Bitmap bitmap = Render(editor))
            {
                for (int r = 0; r < editor.Rows.Count; r++)
                {
                    DataGridViewCell cell = editor.Rows[r].Cells[column];
                    Rectangle bounds = editor.GetCellDisplayRectangle(column, r, false);
                    Rectangle icon = cell.ErrorText.Length > 0 ? Rectangle.Inflate(cell.ErrorIconBounds, 1, 1) : Rectangle.Empty;
                    Color back = bitmap.GetPixel(bounds.X + 1, bounds.Bottom - 3);
                    int end = -1;
                    for (int x = bounds.X + inset; x < bounds.Right - inset; x++)
                        for (int y = bounds.Y + inset; y < bounds.Bottom - inset; y++)
                        {
                            if (icon.Contains(x - bounds.X, y - bounds.Y)) continue;
                            Color c = bitmap.GetPixel(x, y);
                            if (c.R > 200 && c.G < 60 && c.B < 60) continue;
                            if (Distance(c, back) > 150) end = Math.Max(end, x - bounds.X);
                        }
                    ends.Add(end);
                }
            }
            return ends;
        }

        private static Bitmap Render(Control control)
        {
            var bitmap = new Bitmap(control.Width, control.Height);
            control.DrawToBitmap(bitmap, new Rectangle(Point.Empty, control.Size));
            return bitmap;
        }

        private static int Distance(Color a, Color b) => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);

        /// <summary>The glyph's red disc in a cell, relative to the cell: pure red, as the raw pictures sample it.</summary>
        private static Rectangle RedIn(Control editor, Rectangle cell)
        {
            using (Bitmap bitmap = Render(editor))
            {
                int left = int.MaxValue, top = int.MaxValue, right = -1, bottom = -1;
                for (int x = cell.X; x < cell.Right; x++)
                    for (int y = cell.Y; y < cell.Bottom; y++)
                    {
                        Color c = bitmap.GetPixel(x, y);
                        if (c.R < 200 || c.G > 60 || c.B > 60) continue;
                        left = Math.Min(left, x); top = Math.Min(top, y); right = Math.Max(right, x); bottom = Math.Max(bottom, y);
                    }
                return right < 0 ? Rectangle.Empty : Rectangle.FromLTRB(left - cell.X, top - cell.Y, right - cell.X + 1, bottom - cell.Y + 1);
            }
        }

        /// <summary>Whether an area of a cell, relative to the cell, holds a grey or darker pixel, as Windows' arrow, a grey chevron on the combo box's white, is.</summary>
        private static bool DarkIn(Control editor, Rectangle cell, Rectangle area)
        {
            using (Bitmap bitmap = Render(editor))
            {
                for (int x = cell.X + area.X; x < Math.Min(cell.Right, cell.X + area.Right); x++)
                    for (int y = cell.Y + area.Y; y < Math.Min(cell.Bottom, cell.Y + area.Bottom); y++)
                    {
                        Color c = bitmap.GetPixel(x, y);
                        if (c.R + c.G + c.B < 500) return true;
                    }
                return false;
            }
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

            /// <summary>
            /// The tooltip DataGridView shows with the pointer at a point of a cell, relative to the cell: the reviewer's
            /// probe (ws7/r5rev/probe2.ps1), its leave, enter and move, then Windows' own caption.
            /// </summary>
            public string TooltipAt(DataGridViewCell cell, int x, int y)
            {
                var at = new DataGridViewCellEventArgs(cell.ColumnIndex, cell.RowIndex);
                OnCellMouseLeave(at);
                OnCellMouseEnter(at);
                OnCellMouseMove(new DataGridViewCellMouseEventArgs(cell.ColumnIndex, cell.RowIndex, x, y, new MouseEventArgs(MouseButtons.None, 0, x, y, 0)));
                return typeof(DataGridView).GetField("toolTipCaption", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                                           ?.GetValue(this) as string;
            }
        }
    }
}
