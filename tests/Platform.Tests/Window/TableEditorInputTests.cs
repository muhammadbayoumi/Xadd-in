using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.window;
using Oxygen.Tokens;
using Platform.Tests.Editing;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// The TableEditor's input part (W-S7 part 2, #147): typing checked by stage 1, the refusal and its glyph room, paste
    /// as one batch with lines past the last row inserted, clearing with Delete and Ctrl+0, Delete on selected rows, the
    /// row menu's items, rows the window adds, and what a re-read keeps of the typing. No window is shown: a form's handle
    /// is made, and nothing is drawn on screen; how an open editor, a glyph or the menu look is the pictures' check.
    /// </summary>
    public class TableEditorInputTests
    {
        private static readonly TableSchema Piles = new TableSchema("piles", "Piles", new[] { "Pile" }, new[]
        {
            new ColumnSpec("Pile", ColumnType.Text, true),
            new ColumnSpec("Type", ColumnType.Choice, true, choices: new[] { "P1", "P2" }),
            new ColumnSpec("Easting", ColumnType.Number, true, numberFormat: "#,##0.00"),
            new ColumnSpec("Length", ColumnType.Number, false),
        }, new TableSheetLayout("Piles"));

        private static readonly TableSchema Settings = new TableSchema("settings", "Settings", new string[0], new[]
        {
            new ColumnSpec("Cover", ColumnType.Number, false),
        }, new TableSheetLayout("Settings"));

        private static CellValue T(string s) => CellValue.FromText(s);

        private static CellValue N(double d) => CellValue.FromNumber(d);

        private static TableSnapshot Read(TableSchema schema, params CellValue[][] rows)
        {
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add(schema.TableId, schema.DefaultName, TableSheetLayout.HeaderRow, schema.Columns.Select(c => c.Header).ToArray(), rows);
            return store.Read(schema).Snapshot;
        }

        private static TableSnapshot PilesRead() => Read(Piles,
            new[] { T("A-01"), T("P1"), N(512340.5), N(12) },
            new[] { T("A-02"), T("P2"), N(1234.5), CellValue.Empty },
            new[] { T("B-01"), T("P2"), N(7), N(14.25) });

        /// <summary>
        /// An editor bound to Piles in a form whose handle is made, never shown, with Excel's separators "," and ".". A
        /// cell's data error is recorded and fails the test, so a broken cell never falls back to WinForms' modal box (#898).
        /// </summary>
        private static void With(Action<TestEditor> act, TableSchema schema = null, TableSnapshot read = null)
        {
            schema = schema ?? Piles;
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(900, 400) })
            using (var editor = new TestEditor(schema, TableEditorColours.From(PackRegistry.ClayLight)) { Dock = DockStyle.Fill })
            {
                editor.NumberFormat = new NumberFormatInfo { NumberDecimalSeparator = ",", NumberGroupSeparator = "." };
                form.Controls.Add(editor);
                IntPtr unused = form.Handle;
                editor.Bind(read ?? PilesRead());
                act(editor);
                Assert.Empty(editor.DataErrors);
            }
        }

        private sealed class TestEditor : TableEditor
        {
            public TestEditor(TableSchema schema, TableEditorColours colours) : base(schema, colours)
            {
                DataError += (s, e) =>
                {
                    DataErrors.Add(e.Exception);
                    e.ThrowException = false;
                };
                CellEdited += (s, e) => Edited.Add(e);
                EditsCommitted += (s, e) => Batches.Add(e);
                PasteRefused += (s, e) => Refused.Add(e);
                DeleteRequested += (s, e) => Deletes.Add(e);
                ShowInSheetRequested += (s, e) => Shown.Add(e.Row);
            }

            public List<Exception> DataErrors { get; } = new List<Exception>();
            public List<CellEditedEventArgs> Edited { get; } = new List<CellEditedEventArgs>();
            public List<EditsCommittedEventArgs> Batches { get; } = new List<EditsCommittedEventArgs>();
            public List<PasteRefusedEventArgs> Refused { get; } = new List<PasteRefusedEventArgs>();
            public List<RowDeleteEventArgs> Deletes { get; } = new List<RowDeleteEventArgs>();
            public List<TableEditorRow> Shown { get; } = new List<TableEditorRow>();

            public bool Press(Keys keys) => ProcessDataGridViewKey(new KeyEventArgs(keys));

            public void ClickCell(int column, int row) => OnCellContentClick(new DataGridViewCellEventArgs(column, row));

            /// <summary>Opens Windows' editor on a cell and types into it, as a keystroke does.</summary>
            public void Type(int row, string column, string text)
            {
                CurrentCell = Rows[row].Cells[column];
                Assert.True(BeginEdit(true));
                EditingControl.Text = text;
                NotifyCurrentCellDirty(true);
            }

            /// <summary>Moves the current cell, as Enter or Tab does; false when stage 1 kept it.</summary>
            public bool MoveTo(int row, string column)
            {
                try
                {
                    CurrentCell = Rows[row].Cells[column];
                }
                catch (InvalidOperationException)
                {
                    // WinForms says so when a cell's validation keeps the current cell.
                }
                return CurrentCell.RowIndex == row && Columns[CurrentCell.ColumnIndex].Name == column;
            }

            /// <summary>Focus leaves the grid: Windows ends the edit without holding it.</summary>
            public void FocusLeaves()
            {
                OnLeave(EventArgs.Empty);
                EndEdit();
                OnValidated(EventArgs.Empty);
            }

            public int Room(string column) => Columns[column].HasDefaultCellStyle ? Columns[column].DefaultCellStyle.Padding.Right : 0;
        }

        [Fact]
        public void A_typed_text_keeps_its_kind_in_a_text_column_and_takes_Excel_s_General_elsewhere()
        {
            With(editor =>
            {
                ColumnSpec pile = Piles.FindColumn("Pile"), easting = Piles.FindColumn("Easting");
                Assert.Equal(T("12"), editor.Typed("12", pile));
                Assert.Equal(N(512340.5), editor.Typed(" 512.340,5 ", easting));
                Assert.Equal(CellValue.FromBoolean(true), editor.Typed("true", easting));
                Assert.Equal(T("512 343,80"), editor.Typed("512 343,80", easting));
                Assert.Equal(CellValue.Empty, editor.Typed("  ", easting));
                Assert.Equal(CellValue.Empty, editor.Typed(null));
            });
        }

        [Fact]
        public void A_value_that_passes_stage_1_is_sent_once_with_the_value_before()
        {
            With(editor =>
            {
                editor.Type(1, "Easting", "7,5");
                Assert.True(editor.MoveTo(1, "Length"));
                CellEditedEventArgs edit = Assert.Single(editor.Edited);
                Assert.Same(editor.FindRow("A-02"), edit.Row);
                Assert.Equal("Easting", edit.Header);
                Assert.Equal(N(1234.5), edit.Before);
                Assert.Equal(N(7.5), edit.After);
                Assert.Equal(N(7.5), editor.FindRow("A-02")["Easting"]);
                Assert.Equal(string.Empty, editor.Rows[1].Cells["Easting"].ErrorText);
            });
        }

        [Fact]
        public void A_value_stage_1_refuses_keeps_the_editor_and_Escape_takes_it_and_the_glyph_back()
        {
            With(editor =>
            {
                editor.Type(1, "Easting", "512 343,80");
                Assert.False(editor.MoveTo(1, "Length"));
                Assert.True(editor.IsCurrentCellInEditMode);
                string refusal = editor.Rows[1].Cells["Easting"].ErrorText;
                Assert.Equal("Error: 'Easting' needs a number, not the text '512 343,80'.", refusal);
                Assert.Equal(refusal, editor.Rows[1].ErrorText);

                Assert.True(editor.Press(Keys.Escape));
                Assert.False(editor.IsCurrentCellInEditMode);
                Assert.Equal(string.Empty, editor.Rows[1].Cells["Easting"].ErrorText);
                Assert.Equal(string.Empty, editor.Rows[1].ErrorText);
                Assert.Equal(N(1234.5), editor.FindRow("A-02")["Easting"]);
                Assert.Empty(editor.Edited);
            });
        }

        [Fact]
        public void Focus_leaving_is_never_held_the_cell_takes_its_value_back_and_keeps_the_glyph()
        {
            With(editor =>
            {
                editor.Type(0, "Easting", "abc");
                editor.FocusLeaves();
                Assert.False(editor.IsCurrentCellInEditMode);
                Assert.Equal(N(512340.5), editor.Rows[0].Cells["Easting"].Value);
                Assert.StartsWith("Error: ", editor.Rows[0].Cells["Easting"].ErrorText);
                Assert.Empty(editor.Edited);
            });
        }

        [Fact]
        public void A_glyph_s_column_keeps_its_room_until_the_columns_are_laid_out_again_and_a_choice_cell_keeps_its_own()
        {
            With(editor =>
            {
                editor.Type(0, "Easting", "abc");
                editor.FocusLeaves();
                Assert.Equal(20, editor.Room("Easting"));

                // The glyph goes with the user's next good value; the room stays, so no value of the column moves.
                editor.Type(0, "Easting", "1");
                Assert.True(editor.MoveTo(0, "Length"));
                Assert.Equal(string.Empty, editor.Rows[0].Cells["Easting"].ErrorText);
                Assert.Equal(20, editor.Room("Easting"));
                editor.Bind(PilesRead());
                Assert.Equal(0, editor.Room("Easting"));

                editor.CurrentCell = editor.Rows[0].Cells["Type"];
                Assert.False(editor.PasteText("P9"));
                DataGridViewCell type = editor.Rows[0].Cells["Type"];
                Assert.NotEqual(string.Empty, type.ErrorText);
                Assert.Equal(0, editor.Room("Type"));
                Assert.Equal(20, type.Style.Padding.Right);
            });
        }

        [Fact]
        public void A_number_cell_s_editor_lines_up_to_the_right_and_a_text_cell_s_to_the_left()
        {
            With(editor =>
            {
                editor.Type(1, "Easting", "1");
                Assert.Equal(HorizontalAlignment.Right, ((TextBox)editor.EditingControl).TextAlign);
                editor.Press(Keys.Escape);
                editor.Type(1, "Pile", "A-02");
                Assert.Equal(HorizontalAlignment.Left, ((TextBox)editor.EditingControl).TextAlign);
                editor.Press(Keys.Escape);
            });
        }

        [Fact]
        public void A_paste_is_one_batch_and_its_lines_past_the_last_row_are_inserted_at_the_end()
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Rows[2].Cells["Pile"];
                Assert.True(editor.PasteText("B-01\tP1\t9\r\nB-02\tP2\t10\t3\r\n"));

                EditsCommittedEventArgs batch = Assert.Single(editor.Batches);
                Assert.Equal(new[] { "Pile", "Type", "Easting" }, batch.Edits.Select(e => e.Header));
                Assert.Equal(T("P2"), batch.Edits[1].Before);
                Assert.Equal(T("P1"), batch.Edits[1].After);
                TableEditorRow b02 = Assert.Single(batch.Inserted);
                Assert.True(b02.IsNew);
                Assert.Equal(string.Empty, b02.Key);
                Assert.Equal(T("B-02"), b02["Pile"]);
                Assert.Equal(N(3), b02["Length"]);
                Assert.Same(b02, editor.EditorRows.Last());
                Assert.Equal(4, editor.Rows.Count);
                Assert.Equal(N(9), editor.Rows[2].Cells["Easting"].Value);
                Assert.Empty(editor.Edited);
            });
        }

        [Fact]
        public void A_paste_with_a_value_stage_1_refuses_is_refused_whole_and_names_its_first_cell()
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Rows[0].Cells["Easting"];
                Assert.False(editor.PasteText("1\n2 3\n"));
                PasteRefusedEventArgs refused = Assert.Single(editor.Refused);
                Assert.Equal("Easting", refused.Header);
                Assert.Same(editor.FindRow("A-02"), refused.Row);
                Assert.Equal(2, refused.Line);
                Assert.Equal("'Easting' needs a number, not the text '2 3'.", refused.Message);
                Assert.Equal("Error: " + refused.Message, editor.Rows[1].Cells["Easting"].ErrorText);
                Assert.Equal(N(512340.5), editor.FindRow("A-01")["Easting"]);
                Assert.Empty(editor.Batches);

                // A line the paste would add names no row and no cell.
                editor.CurrentCell = editor.Rows[2].Cells["Easting"];
                Assert.False(editor.PasteText("1\nx"));
                Assert.Null(editor.Refused[1].Row);
                Assert.Equal(3, editor.Rows.Count);
            });
        }

        [Fact]
        public void A_paste_over_a_derived_column_or_past_the_last_column_is_refused_whole()
        {
            With(editor =>
            {
                editor.AddDerived(new DerivedColumn("Toe", "Easting", rows => rows.Select(r => N(0)).ToList(), refusal: "Toe is worked out."));
                editor.CurrentCell = editor.Rows[0].Cells["Easting"];
                Assert.False(editor.PasteText("1\t2"));
                Assert.Equal("Toe", editor.Refused[0].Header);
                Assert.Equal("Toe is worked out.", editor.Refused[0].Message);
                Assert.Equal("Error: Toe is worked out.", editor.Rows[0].Cells["Toe"].ErrorText);

                editor.CurrentCell = editor.Rows[0].Cells["Length"];
                Assert.False(editor.PasteText("1\t2"));
                Assert.Equal("Length", editor.Refused[1].Header);
                Assert.Equal(editor.Words.PastePastLastColumn, editor.Refused[1].Message);
                // One refusal shows at a time: the newest.
                Assert.Equal(string.Empty, editor.Rows[0].Cells["Toe"].ErrorText);
                Assert.Empty(editor.Batches);
            });
        }

        [Fact]
        public void Delete_over_cells_clears_them_as_one_batch_and_Ctrl_0_clears_the_current_cell()
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Rows[0].Cells["Length"];
                editor.Rows[2].Cells["Length"].Selected = true;
                Assert.True(editor.Press(Keys.Delete));
                EditsCommittedEventArgs batch = Assert.Single(editor.Batches);
                Assert.Equal(new[] { N(12), N(14.25) }, batch.Edits.Select(e => e.Before));
                Assert.True(batch.Edits.All(e => e.After == CellValue.Empty));
                Assert.Empty(batch.Inserted);
                Assert.True(editor.FindRow("B-01")["Length"].IsBlank);

                editor.ClearSelection();
                editor.CurrentCell = editor.Rows[1].Cells["Easting"];
                editor.CurrentCell = editor.Rows[1].Cells["Pile"];
                Assert.True(editor.Press(Keys.Control | Keys.D0));
                // The key may not be blank: the clear is refused and says why.
                Assert.Equal("Error: 'Pile' is empty, so the row has no key.", editor.Rows[1].Cells["Pile"].ErrorText);
                Assert.Equal(T("A-02"), editor.FindRow("A-02")["Pile"]);
                Assert.Empty(editor.Edited);
            });
        }

        [Fact]
        public void Delete_on_selected_rows_asks_to_delete_them_and_a_one_row_table_asks_nothing()
        {
            With(editor =>
            {
                editor.ClearSelection();
                editor.Rows[2].Selected = true;
                editor.Rows[0].Selected = true;
                Assert.True(editor.Press(Keys.Delete));
                RowDeleteEventArgs delete = Assert.Single(editor.Deletes);
                Assert.Equal(new[] { "A-01", "B-01" }, delete.Rows.Select(r => r.Key));
            });
            With(editor =>
            {
                editor.ClickCell(editor.DeleteColumn.Index, 0);
                Assert.Empty(editor.Deletes);
            }, Settings, Read(Settings, new[] { N(50) }));
        }

        [Fact]
        public void The_row_menu_deletes_the_row_and_shows_it_in_the_sheet_and_turns_off_what_does_not_apply()
        {
            With(editor =>
            {
                editor.PrepareMenu(1);
                Assert.Equal(new[] { "Delete row", "Show in sheet" }, editor.RowMenu.Items.Cast<ToolStripItem>().Select(i => i.Text));
                Assert.True(editor.RowMenu.Items.Cast<ToolStripItem>().All(i => i.Enabled));
                editor.RowMenu.Items[0].PerformClick();
                editor.RowMenu.Items[1].PerformClick();
                Assert.Same(editor.FindRow("A-02"), Assert.Single(editor.Deletes).Row);
                Assert.Same(editor.FindRow("A-02"), Assert.Single(editor.Shown));

                // A row the window added is not in the sheet yet.
                editor.InsertRow(new Dictionary<string, CellValue> { ["Pile"] = T("C-01") });
                editor.PrepareMenu(3);
                Assert.False(editor.RowMenu.Items[1].Enabled);
            });
        }

        [Fact]
        public void An_added_row_takes_the_current_cell_at_its_place_and_names_only_the_table_s_columns()
        {
            With(editor =>
            {
                TableEditorRow row = editor.InsertRow(new Dictionary<string, CellValue> { ["pile "] = T("A-00") }, 0);
                Assert.Same(row, editor.EditorRows[0]);
                Assert.True(row.IsNew);
                Assert.Equal(T("A-00"), row["Pile"]);
                Assert.Equal(0, editor.CurrentCell.RowIndex);
                Assert.Equal("Pile", editor.Columns[editor.CurrentCell.ColumnIndex].Name);
                Assert.Equal(4, editor.Rows.Count);

                Assert.Throws<ArgumentException>(() => editor.InsertRow(new Dictionary<string, CellValue> { ["Toe"] = N(1) }));
                Assert.Throws<ArgumentOutOfRangeException>(() => editor.InsertRow(new Dictionary<string, CellValue>(), 9));
                Assert.Equal(4, editor.Rows.Count);
                editor.BeginLoading();
                Assert.Throws<InvalidOperationException>(() => editor.InsertRow(new Dictionary<string, CellValue>()));
            });
        }

        [Fact]
        public void A_reread_keeps_what_the_user_is_typing_and_the_text_s_selection()
        {
            With(editor =>
            {
                editor.Type(1, "Easting", "512343,9");
                ((TextBox)editor.EditingControl).Select(2, 3);
                editor.Bind(Read(Piles,
                    new[] { T("A-01"), T("P1"), N(512340.5), N(12) },
                    new[] { T("A-02"), T("P2"), N(1234.5), CellValue.Empty },
                    new[] { T("B-01"), T("P2"), N(7), N(15) }));

                Assert.True(editor.IsCurrentCellInEditMode);
                Assert.Equal(1, editor.CurrentCell.RowIndex);
                var box = (TextBox)editor.EditingControl;
                Assert.Equal("512343,9", box.Text);
                Assert.Equal(2, box.SelectionStart);
                Assert.Equal(3, box.SelectionLength);
                Assert.Equal(N(15), editor.FindRow("B-01")["Length"]);
                Assert.Empty(editor.Edited);
            });
        }

        [Fact]
        public void A_paste_or_a_clear_changes_nothing_while_the_editor_is_open_or_the_table_loads()
        {
            With(editor =>
            {
                editor.Type(0, "Length", "5");
                Assert.False(editor.PasteText("9"));
                editor.Press(Keys.Escape);
                editor.BeginLoading();
                Assert.False(editor.PasteText("9"));
                Assert.False(editor.Press(Keys.Delete) && editor.Batches.Count > 0);
                Assert.Empty(editor.Batches);
            });
        }
    }
}
