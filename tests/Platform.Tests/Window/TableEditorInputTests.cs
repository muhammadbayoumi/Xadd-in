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
        [Fact]
        public void No_word_of_a_row_is_a_placeholder()
        {
            var words = new TableEditorWords();
            Assert.All(new[]
            {
                words.OneRowRule, words.AlreadyDeleting, words.DeletingRowLocked,
                words.PartlyWritten, words.AddedRow, words.DeletedRow, words.UnnamedRow,
            }, word => Assert.DoesNotContain("words pending", word, StringComparison.OrdinalIgnoreCase));
        }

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
                ShowInSheetRequested += (s, e) => ShownInSheet.Add(e.Row);
            }

            public List<Exception> DataErrors { get; } = new List<Exception>();
            public List<CellEditedEventArgs> Edited { get; } = new List<CellEditedEventArgs>();
            public List<EditsCommittedEventArgs> Batches { get; } = new List<EditsCommittedEventArgs>();
            public List<PasteRefusedEventArgs> Refused { get; } = new List<PasteRefusedEventArgs>();
            public List<RowDeleteEventArgs> Deletes { get; } = new List<RowDeleteEventArgs>();
            public List<TableEditorRow> ShownInSheet { get; } = new List<TableEditorRow>();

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

        // #2059: "512343,80" was stored as 51234380 and "1,5" as 15, and nothing said so.
        [Theory]
        [InlineData("512343,80")]
        [InlineData("1,5")]
        public void A_comma_in_the_wrong_place_is_refused_typed_or_pasted_and_nothing_is_sent(string text)
        {
            With(editor =>
            {
                editor.NumberFormat = CultureInfo.InvariantCulture.NumberFormat;
                Assert.Equal(T(text), editor.Typed(text, Piles.FindColumn("Easting")));
                Assert.Equal(N(512343.8), editor.Typed("512,343.80", Piles.FindColumn("Easting")));

                Assert.True(editor.MoveTo(0, "Easting"));
                Assert.False(editor.PasteText("7\r\n" + text + "\r\n"));
                Assert.Single(editor.Refused);
                Assert.Empty(editor.Batches);

                editor.Type(1, "Easting", text);
                editor.MoveTo(1, "Length");
                Assert.Empty(editor.Edited);
                Assert.Equal(N(1234.5), editor.FindRow("A-02")["Easting"]);
            });
        }

        // #2097: the box opened with the text shown, so 512340.12345 was cut to 512340.123 by a character typed and taken back.
        [Fact]
        public void A_cell_opens_with_its_whole_number_and_a_value_typed_back_sends_nothing()
        {
            With(editor =>
            {
                editor.Bind(Read(Piles, Piles.Columns.Select(c => c.Header == "Pile" ? T("A-01") : c.Header == "Easting" ? N(512340.12345) : CellValue.Empty).ToArray()));
                editor.CurrentCell = editor.Rows[0].Cells["Easting"];
                Assert.True(editor.BeginEdit(true));
                Assert.Equal("512340,12345", editor.EditingControl.Text);
                editor.EditingControl.Text += "6";
                editor.EditingControl.Text = "512340,12345";
                Assert.True(editor.EndEdit());
                Assert.Empty(editor.Edited);
                Assert.Equal(N(512340.12345), editor.FindRow("A-01")["Easting"]);

                editor.Type(0, "Easting", "612340,12345");
                Assert.True(editor.MoveTo(0, "Length"));
                Assert.Equal(N(612340.12345), Assert.Single(editor.Edited).After);
            });
        }

        // 0.1 + 0.2 has more digits than a cell opens with: typed back as 0,3 it is the value held, and no edit.
        [Fact]
        public void A_number_of_more_digits_than_it_opens_with_typed_back_sends_nothing()
        {
            With(editor =>
            {
                editor.Bind(Holding("Length", N(0.1 + 0.2)));
                editor.Type(0, "Length", "0,3");
                Assert.True(editor.MoveTo(0, "Easting"));
                Assert.Empty(editor.Edited);
                Assert.Equal(N(0.1 + 0.2), editor.Rows[0].Cells["Length"].Value);
            });
        }

        // One pile whose cell of one column holds the value given.
        private static TableSnapshot Holding(string column, CellValue value) =>
            Read(Piles, Piles.Columns.Select(c => c.Header == column ? value : c.Header == "Pile" ? T("A-01") : c.Header == "Easting" ? N(1) : CellValue.Empty).ToArray());

        // Excel's "number stored as text": typing the number, as the note asks, makes it one, and leaving the cell is let go.
        [Theory]
        [InlineData("12", 12)]
        [InlineData(" 16 ", 16)]
        [InlineData("1.200", 1200)]
        public void A_number_held_as_text_becomes_one_by_typing_it(string held, double number)
        {
            With(editor =>
            {
                editor.Bind(Holding("Easting", T(held)));
                editor.Type(0, "Easting", held);
                Assert.True(editor.MoveTo(0, "Length"));
                Assert.Equal(N(number), Assert.Single(editor.Edited).After);
            });
        }

        [Fact]
        public void An_error_in_a_text_column_left_as_it_is_holds_nobody_and_stays()
        {
            With(editor =>
            {
                CellValue error = CellValue.FromError(2042);
                editor.Bind(Holding("Pile", error));
                editor.CurrentCell = editor.Rows[0].Cells["Pile"];
                Assert.True(editor.BeginEdit(true));
                Assert.True(editor.MoveTo(0, "Easting"));
                Assert.Empty(editor.Edited);
                Assert.Equal(error, editor.Rows[0].Cells["Pile"].Value);
            });
        }

        [Fact]
        public void A_cell_that_holds_only_a_space_opens_empty()
        {
            With(editor =>
            {
                editor.Bind(Holding("Pile", T(" ")));
                editor.CurrentCell = editor.Rows[0].Cells["Pile"];
                Assert.True(editor.BeginEdit(false));
                Assert.Equal(string.Empty, editor.EditingControl.Text);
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
                Assert.Equal(string.Empty, editor.Rows[1].Cells["Pile"].ErrorText);

                Assert.True(editor.Press(Keys.Escape));
                Assert.False(editor.IsCurrentCellInEditMode);
                Assert.Equal(string.Empty, editor.Rows[1].Cells["Easting"].ErrorText);
                Assert.Equal(string.Empty, editor.Rows[1].Cells["Pile"].ErrorText);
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
                Assert.Equal(25, editor.Room("Easting"));
                // The glyph stands off the cell's edge as the values do: 5 px beside the 4 Windows leaves by it (#1698).
                DataGridViewCell refused = editor.Rows[0].Cells["Easting"];
                int width = editor.Columns["Easting"].Width;
                Assert.InRange(refused.ErrorIconBounds.Right, 1, width - 9);
                // It stands in the room, clear of the number, and the column's values keep their left side too.
                Assert.InRange(refused.ErrorIconBounds.Left, width - 25, width);
                Assert.Equal(new Padding(5, 0, 25, 0), refused.InheritedStyle.Padding);
                Assert.Equal(new Padding(5, 0, 5, 0), editor.GlyphStyle(refused.InheritedStyle).Padding);

                // The glyph goes with the user's next good value; the room stays, so no value of the column moves.
                editor.Type(0, "Easting", "1");
                Assert.True(editor.MoveTo(0, "Length"));
                Assert.Equal(string.Empty, editor.Rows[0].Cells["Easting"].ErrorText);
                Assert.Equal(25, editor.Room("Easting"));
                editor.Bind(PilesRead());
                Assert.Equal(0, editor.Room("Easting"));

                editor.CurrentCell = editor.Rows[0].Cells["Type"];
                Assert.False(editor.PasteText("P9"));
                DataGridViewCell type = editor.Rows[0].Cells["Type"];
                Assert.NotEqual(string.Empty, type.ErrorText);
                Assert.Equal(0, editor.Room("Type"));
                Assert.Equal(new Padding(5, 0, 25, 0), type.Style.Padding); // the sides' 5, and the glyph's 20 (#1698)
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
                // B-01 is pasted over B-01: no edit (#979).
                Assert.Equal(new[] { "Type", "Easting" }, batch.Edits.Select(e => e.Header));
                Assert.Equal(T("P2"), batch.Edits[0].Before);
                Assert.Equal(T("P1"), batch.Edits[0].After);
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
                Assert.Equal(string.Format(editor.Words.PastePastLastColumn, "Length"), editor.Refused[1].Message);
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
                Assert.Equal(new[] { "Delete row", "Show in sheet", "Unpin Pile" }, editor.RowMenu.Items.Cast<ToolStripItem>().Select(i => i.Text));
                Assert.True(editor.RowMenu.Items.Cast<ToolStripItem>().All(i => i.Enabled));
                editor.RowMenu.Items[0].PerformClick();
                editor.RowMenu.Items[1].PerformClick();
                Assert.Same(editor.FindRow("A-02"), Assert.Single(editor.Deletes).Row);
                Assert.Same(editor.FindRow("A-02"), Assert.Single(editor.ShownInSheet));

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
                editor.Press(Keys.Delete);
                Assert.Empty(editor.Batches);
            });
        }

        // ---------------------------------------------------------------------------------------------------------------
        // #932's gate, round 1

        [Theory]
        [InlineData(Keys.D0)]
        [InlineData(Keys.NumPad0)]
        public void Ctrl_0_that_clears_one_cell_sends_it_alone_as_one_edit(Keys zero)
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Rows[0].Cells["Length"];
                Assert.True(editor.Press(Keys.Control | zero));
                CellEditedEventArgs edit = Assert.Single(editor.Edited);
                Assert.Equal("Length", edit.Header);
                Assert.Equal(N(12), edit.Before);
                Assert.Equal(CellValue.Empty, edit.After);
                Assert.Empty(editor.Batches);
                Assert.True(editor.FindRow("A-01")["Length"].IsBlank);
            });
        }

        [Fact]
        public void A_pasted_line_past_the_last_row_is_not_checked_on_its_blank_cells()
        {
            With(editor =>
            {
                // C-01's Type is blank. A row Excel holds may not leave it blank, but a row the paste adds is checked only
                // on the values it is given (#555).
                editor.CurrentCell = editor.Rows[2].Cells["Pile"];
                Assert.True(editor.PasteText("B-01\tP2\t7\r\nC-01\t\t5\r\n"));
                Assert.Empty(editor.Refused);
                TableEditorRow c01 = Assert.Single(Assert.Single(editor.Batches).Inserted);
                Assert.True(c01["Type"].IsBlank);
                Assert.Equal(N(5), c01["Easting"]);
            });
        }

        [Fact]
        public void The_row_menu_turns_Delete_row_off_with_the_x_s_reason_and_has_no_image_margin()
        {
            With(editor =>
            {
                Assert.False(editor.RowMenu.ShowImageMargin);
                Assert.True(editor.PrepareMenu(0));
                ToolStripItem delete = editor.RowMenu.Items[0];
                Assert.False(delete.Enabled);
                Assert.Equal(new TableEditorWords().OneRowRule, delete.ToolTipText);
                Assert.Equal(new TableEditorWords().OneRowRule, editor.DeleteOffReason(0));
            }, Settings, Read(Settings, new[] { N(50) }));
        }

        [Fact]
        public void A_blank_cell_that_shows_its_fallback_opens_an_empty_editor()
        {
            With(editor =>
            {
                editor.SetFallback(new BlankFallback("Length", r => N(30), "From Preferences"));
                editor.CurrentCell = editor.Rows[1].Cells["Length"];
                Assert.True(editor.BeginEdit(true));
                Assert.Equal(string.Empty, editor.EditingControl.Text);
                Assert.Equal(HorizontalAlignment.Right, ((TextBox)editor.EditingControl).TextAlign);
                editor.Press(Keys.Escape);
            });
        }

        [Fact]
        public void An_added_row_closes_the_open_editor_without_committing_what_it_holds()
        {
            With(editor =>
            {
                editor.Type(1, "Easting", "99");
                editor.InsertRow(new Dictionary<string, CellValue> { ["Pile"] = T("C-01") });
                Assert.False(editor.IsCurrentCellInEditMode);
                Assert.Empty(editor.Edited);
                Assert.Equal(N(1234.5), editor.FindRow("A-02")["Easting"]);
            });
        }

        [Fact]
        public void A_TRUE_cell_s_editor_sits_in_the_middle_as_the_cell_shows_it()
        {
            With(editor =>
            {
                editor.Type(0, "Cover", "FALSE");
                Assert.Equal(HorizontalAlignment.Center, ((TextBox)editor.EditingControl).TextAlign);
                editor.Press(Keys.Escape);
            }, Settings, Read(Settings, new[] { CellValue.FromBoolean(true) }));
        }

        [Theory]
        [InlineData("a\tb\r\nc\td\r\n", "a|b/c|d")]
        [InlineData("a\tb\nc\td", "a|b/c|d")]
        [InlineData("\"x\r\ny\"\tz\r\n", "x\r\ny|z")]                 // Excel quotes a cell with a line break
        [InlineData("\"say \"\"hi\"\"\"\t1\r\n", "say \"hi\"|1")]       // and doubles its quotes
        [InlineData("\"a\tb\"\r\n", "a\tb")]                           // a quoted tab stays in its cell
        [InlineData("\"A\tB\r\n", "\"A|B")]                            // a quote with no closing quote is text
        [InlineData("5\" pipe\r\n", "5\" pipe")]                       // and so is a quote inside a cell
        [InlineData("a\r\n\r\n", "a/")]                               // a blank last line is a line
        [InlineData("", "")]
        public void Excel_s_clipboard_text_is_read_as_its_cells(string text, string cells)
        {
            List<string[]> block = TableEditor.ClipboardBlock(text);
            Assert.Equal(cells, string.Join("/", block.Select(l => string.Join("|", l))));
        }

        [Fact]
        public void A_quoted_cell_with_a_line_break_is_pasted_as_one_value_and_adds_no_row()
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Rows[2].Cells["Pile"];
                Assert.True(editor.PasteText("\"B\n01\"\r\n"));
                Assert.Empty(Assert.Single(editor.Batches).Inserted);
                Assert.Equal(3, editor.Rows.Count);
                Assert.Equal(T("B\n01"), editor.EditorRows.Last()["Pile"]);
            });
        }

        [Fact]
        public void A_clipboard_another_program_holds_refuses_the_paste_on_the_current_cell_and_throws_nothing()
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Rows[1].Cells["Easting"];
                Assert.False(editor.PasteFromClipboard(() => throw new System.Runtime.InteropServices.ExternalException("Requested Clipboard operation did not succeed.")));
                PasteRefusedEventArgs refused = Assert.Single(editor.Refused);
                Assert.Equal("Easting", refused.Header);
                Assert.Same(editor.FindRow("A-02"), refused.Row);
                Assert.Equal("Another program is using the clipboard, so nothing was pasted. Try again.", refused.Message);
                Assert.Equal("Error: " + editor.Words.ClipboardBusy, editor.Rows[1].Cells["Easting"].ErrorText);
                Assert.Empty(editor.Batches);

                // A clipboard with no text pastes nothing and says nothing.
                editor.Press(Keys.Escape);
                Assert.False(editor.PasteFromClipboard(() => null));
                Assert.Single(editor.Refused);
            });
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void One_value_fills_every_selected_cell(bool contiguous)
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Rows[2].Cells["Easting"];
                editor.Rows[0].Cells["Easting"].Selected = true;
                if (contiguous) editor.Rows[1].Cells["Easting"].Selected = true;
                Assert.True(editor.PasteText("7"));
                Assert.Equal(N(7), editor.FindRow("A-01")["Easting"]);
                Assert.Equal(N(contiguous ? 7 : 1234.5), editor.FindRow("A-02")["Easting"]);
                Assert.Equal(N(7), editor.FindRow("B-01")["Easting"]);
                // The last row already holds 7.
                Assert.Equal(contiguous ? 2 : 1, Assert.Single(editor.Batches).Edits.Count);
            });
        }

        [Fact]
        public void A_paste_over_a_selection_leaves_the_new_row_line_alone()
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Rows[1].Cells["Cover"];
                editor.NewRowLineOn = true;
                editor.SelectAll();
                Assert.True(editor.PasteText("7"));
                var batch = Assert.Single(editor.Batches);
                Assert.Empty(batch.Inserted);
                Assert.Equal(2, batch.Edits.Count);
            }, Settings, Read(Settings, new[] { N(1) }, new[] { N(2) }));
        }

        [Fact]
        public void A_line_refused_in_a_new_row_shows_on_the_cell_where_the_paste_began()
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Rows[2].Cells["Length"];
                Assert.False(editor.PasteText("20\n30\nx"));
                Assert.Null(Assert.Single(editor.Refused).Row);
                Assert.Equal("Error: Line 3 of what you copied: 'Length' needs a number, not the text 'x'.", editor.CurrentCell.ErrorText);
                Assert.Empty(editor.Batches);
            });
        }

        [Fact]
        public void Ctrl_D_copies_the_first_row_down()
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Rows[0].Cells["Easting"];
                Assert.True(editor.PasteText("12,123456"));
                editor.Batches.Clear();
                editor.CurrentCell = editor.Rows[2].Cells["Easting"];
                editor.Rows[1].Cells["Easting"].Selected = true;
                editor.Rows[0].Cells["Easting"].Selected = true;
                Assert.True(editor.Press(Keys.Control | Keys.D));
                Assert.Equal(2, Assert.Single(editor.Batches).Edits.Count);
                Assert.Equal("Fill down", editor.Batches[0].Name);
                Assert.Equal(N(12.123456), editor.FindRow("B-01")["Easting"]);
                editor.CurrentCell = editor.Rows[1].Cells["Length"];
                Assert.True(editor.Press(Keys.Control | Keys.D));
                Assert.Equal(N(12), editor.FindRow("A-02")["Length"]);
            });
        }

        private const string ShownWarning = "Warning: The numbers were pasted as Excel shows them, so decimals it does not show are missing. " +
            "To keep them, show all the rows and columns you are copying, then copy again.";
        private const string ExactCell = "<s:Table xmlns:s='urn:schemas-microsoft-com:office:spreadsheet'><s:Row><s:Cell>" +
            "<s:Data s:Type='Number'>12.123456</s:Data></s:Cell></s:Row></s:Table>";

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Clipboard_format_missing_xml_warns_only_when_listed(bool listed)
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Rows[0].Cells["Easting"];
                Assert.True(editor.PasteFromClipboard(() => "12,12",
                    () => ExcelClipboard.ReadStream(() => null, () => listed)));
                Assert.Equal(N(12.12), editor.FindRow("A-01")["Easting"]);
                Assert.Equal(listed ? ShownWarning : string.Empty, editor.CurrentCell.ErrorText);
            });
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Clipboard_format_empty_text_refuses_only_when_listed(bool listed)
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Rows[0].Cells["Easting"];
                Assert.False(editor.PasteFromClipboard(() => ExcelClipboard.ReadText(() => "", () => listed)));
                Assert.Empty(editor.Batches);
                if (listed)
                    Assert.Equal("Another program is using the clipboard, so nothing was pasted. Try again.",
                        Assert.Single(editor.Refused).Message);
                else
                    Assert.Empty(editor.Refused);
            });
        }

        [Fact]
        public void Clipboard_format_success_needs_no_listing()
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Rows[0].Cells["Easting"];
                Assert.True(editor.PasteFromClipboard(
                    () => ExcelClipboard.ReadText(() => "12,12", () => throw new Exception()),
                    () => ExcelClipboard.ReadStream(() => new System.IO.MemoryStream(System.Text.Encoding.UTF8.GetBytes(ExactCell)),
                        () => throw new Exception())));
                Assert.Equal(N(12.123456), editor.FindRow("A-01")["Easting"]);
                Assert.Empty(editor.CurrentCell.ErrorText);
            });
        }

        [Fact]
        public void Mismatched_forms_warn_once_through_a_read_until_that_cell_changes()
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Rows[0].Cells["Easting"];
                Assert.True(editor.PasteFromClipboard(() => "12,12\t7", () => ExactCell));
                Assert.Equal(N(12.12), editor.FindRow("A-01")["Easting"]);
                Assert.Empty(editor.Refused);
                editor.Bind(PilesRead());
                Assert.Equal(ShownWarning, editor.Rows[0].Cells["Easting"].ErrorText);
                Assert.Empty(editor.Rows[0].Cells["Length"].ErrorText);
                editor.Type(0, "Length", "8");
                Assert.True(editor.MoveTo(0, "Easting"));
                Assert.Equal(ShownWarning, editor.CurrentCell.ErrorText);
                editor.Type(0, "Easting", "9");
                Assert.True(editor.MoveTo(0, "Length"));
                Assert.Empty(editor.Rows[0].Cells["Easting"].ErrorText);
            });
        }

        // The first row of the copy is hidden: its number is in the second form alone.
        [Theory]
        [InlineData("7\r\n9", new[] { "5", "7", "9" }, false)]
        [InlineData("7,5\r\n9,0", new[] { "5", "7.5", "9" }, false)]
        [InlineData("7\r\n9", new[] { "5", "7", "9.2" }, true)]
        // One of two that show the same is not whole, and which of them was hidden is not known.
        [InlineData("7\r\n9", new[] { "7.4", "7", "9" }, true)]
        [InlineData("7\r\n9", new[] { "5", "5", "9" }, true)]
        public void A_copy_over_a_hidden_row_warns_only_where_a_decimal_can_be_missing(string text, string[] copied, bool warns)
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Rows[0].Cells["Easting"];
                string xml = "<s:Table xmlns:s='urn:schemas-microsoft-com:office:spreadsheet'>" + string.Concat(copied.Select(n => "<s:Row><s:Cell><s:Data s:Type='Number'>" + n + "</s:Data></s:Cell></s:Row>")) + "</s:Table>";
                Assert.True(editor.PasteFromClipboard(() => text, () => xml));
                Assert.Equal(warns ? ShownWarning : string.Empty, editor.Rows[0].Cells["Easting"].ErrorText);
            });
        }

        [Fact]
        public void A_pasted_value_that_Excel_refused_says_only_why()
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Rows[0].Cells["Easting"];
                Assert.True(editor.PasteFromClipboard(() => "12,12", () => "<broken"));
                editor.ShowConflict(editor.FindRow("A-01"), "Easting", N(5), "Changed in Excel.");
                Assert.Equal("Error: Changed in Excel.", editor.Rows[0].Cells["Easting"].ErrorText);
            });
        }

        [Theory]
        [InlineData(ExactCell, 12.123456)]
        [InlineData(null, 12.12)]
        public void Matching_or_text_only_paste_leaves_no_warning(string xml, double expected)
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Rows[0].Cells["Easting"];
                Assert.True(editor.PasteFromClipboard(() => "12,12", () => xml));
                Assert.Equal(N(expected), editor.FindRow("A-01")["Easting"]);
                editor.Bind(PilesRead());
                Assert.Empty(editor.Rows[0].Cells["Easting"].ErrorText);
            });
        }

        [Theory]
        [InlineData("<broken")]
        [InlineData("invalid number")]
        [InlineData("99")]
        public void Unusable_exact_number_warns_until_another_paste_and_only_for_numbers(string second)
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Rows[0].Cells["Easting"];
                string xml = second == "<broken" ? second : ExactCell.Replace("12.123456", second);
                Assert.True(editor.PasteFromClipboard(() => "12,12", () => xml));
                Assert.Equal(N(12.12), editor.FindRow("A-01")["Easting"]);
                Assert.Equal(ShownWarning, editor.CurrentCell.ErrorText);
                editor.CurrentCell = editor.Rows[1].Cells["Pile"];
                Assert.True(editor.PasteFromClipboard(() => "123", () => "<broken"));
                Assert.Empty(editor.CurrentCell.ErrorText);
                Assert.Empty(editor.Rows[0].Cells["Easting"].ErrorText);
            });
        }

        [Fact]
        public void An_exact_number_the_clipboard_will_not_give_leaves_the_plain_text()
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Rows[0].Cells["Easting"];
                Assert.True(editor.PasteFromClipboard(() => "12,12", () => throw new System.Runtime.InteropServices.ExternalException()));
                Assert.Equal(N(12.12), editor.FindRow("A-01")["Easting"]);
                Assert.Equal(ShownWarning, editor.CurrentCell.ErrorText);
            });
        }

        [Fact]
        public void The_number_from_the_second_read_fills_each_selected_row()
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Rows[1].Cells["Easting"];
                editor.Rows[0].Cells["Easting"].Selected = true;
                Assert.True(editor.PasteFromClipboard(() => "12,12", () => ExactCell));
                Assert.Equal(new[] { N(12.123456), N(12.123456) }, Assert.Single(editor.Batches).Edits.Select(e => e.After));
            });
        }

        [Fact]
        public void Ctrl_D_refuses_a_worked_out_column_before_changing_any_value()
        {
            With(editor =>
            {
                editor.AddDerived(new DerivedColumn("Toe", "Easting", rows => rows.Select(r => N(0)).ToList()));
                editor.CurrentCell = editor.Rows[1].Cells["Easting"];
                editor.Rows[1].Cells["Toe"].Selected = true;
                Assert.True(editor.Press(Keys.Control | Keys.D));
                Assert.Equal("Toe", Assert.Single(editor.Refused).Header);
                Assert.Empty(editor.Batches);
            });
        }

        [Fact]
        public void A_blank_line_pasted_at_the_star_adds_a_blank_row_of_its_own()
        {
            With(editor =>
            {
                editor.NewRowLineOn = true;
                editor.CurrentCell = editor.Rows[3].Cells["Easting"];
                Assert.True(editor.PasteText("\r\n7\r\n"));
                var added = Assert.Single(editor.Batches).Inserted;
                Assert.Equal(2, added.Count);
                Assert.True(added[0]["Easting"].IsBlank);
                Assert.Equal(N(7), added[1]["Easting"]);
                Assert.Same(editor.NewRowLine, editor.EditorRows.Last());
            });
        }

        [Fact]
        public void A_rectangle_dragged_upwards_starts_at_its_top_left()
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Rows[2].Cells["Length"];
                editor.Rows[1].Cells["Length"].Selected = true;
                Assert.True(editor.PasteText("1\n2"));
                Assert.Equal(N(1), editor.FindRow("A-02")["Length"]);
                Assert.Equal(N(2), editor.FindRow("B-01")["Length"]);
                Assert.Empty(Assert.Single(editor.Batches).Inserted);
            });
        }

        [Fact]
        public void A_grid_closed_while_a_changed_value_is_being_typed_throws_nothing_and_sends_nothing()
        {
            var form = new Form { ShowInTaskbar = false, Size = new Size(900, 400) };
            var editor = new TestEditor(Piles, TableEditorColours.From(PackRegistry.ClayLight)) { Dock = DockStyle.Fill };
            form.Controls.Add(editor);
            IntPtr unused = form.Handle;
            editor.Bind(PilesRead());
            editor.Type(0, "Length", "99");
            form.Dispose();
            Assert.True(editor.IsDisposed);
            Assert.Empty(editor.Edited);
            Assert.Empty(editor.DataErrors);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Ctrl_D_never_fills_the_star_or_overwrites_its_source(bool includeLast)
        {
            With(editor =>
            {
                editor.NewRowLineOn = true;
                editor.CurrentCell = editor.Rows[includeLast ? 2 : 3].Cells["Length"];
                editor.Rows[3].Cells["Length"].Selected = true;
                Assert.True(editor.Press(Keys.Control | Keys.D));
                Assert.Empty(editor.Batches);
                Assert.Equal(N(14.25), editor.FindRow("B-01")["Length"]);
                Assert.Equal(4, editor.Rows.Count);
            });
        }

        [Fact]
        public void Ctrl_D_only_copies_selected_source_columns()
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Rows[0].Cells["Length"];
                editor.Rows[2].Cells["Easting"].Selected = true;
                Assert.True(editor.Press(Keys.Control | Keys.D));
                Assert.Empty(editor.Batches);
                Assert.Equal(N(7), editor.FindRow("B-01")["Easting"]);
                editor.Rows[2].Cells["Length"].Selected = true;
                editor.Press(Keys.Control | Keys.D);
                Assert.Equal(N(12), editor.FindRow("B-01")["Length"]);
                Assert.Equal(N(7), editor.FindRow("B-01")["Easting"]);
            });
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Ctrl_D_reads_the_first_selected_row_even_when_deleting(bool deleting)
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Rows[0].Cells["Easting"];
                editor.Press(Keys.Control | Keys.D);
                Assert.Empty(editor.Batches);
                if (deleting) editor.SetRowPending(editor.FindRow("A-02"), RowPending.Deleted);
                editor.CurrentCell = editor.Rows[2].Cells["Easting"];
                editor.Rows[1].Cells["Easting"].Selected = true;
                editor.Press(Keys.Control | Keys.D);
                Assert.Equal(N(1234.5), editor.FindRow("B-01")["Easting"]);
            });
        }

        [Theory]
        [InlineData("9", 9, 9, 0)]
        [InlineData("9\n8", 9, 1234.5, 8)]
        public void Apart_cells_take_one_value_or_a_block_from_the_cursor(string text, double first, double east, double length)
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Rows[0].Cells["Length"];
                editor.Rows[1].Cells["Easting"].Selected = true;
                Assert.True(editor.PasteText(text));
                Assert.Equal(2, Assert.Single(editor.Batches).Edits.Count);
                Assert.Equal(N(first), editor.FindRow("A-01")["Length"]);
                Assert.Equal(N(east), editor.FindRow("A-02")["Easting"]);
                Assert.Equal(text == "9" ? CellValue.Empty : N(length), editor.FindRow("A-02")["Length"]);
            });
        }

        [Fact]
        public void Whole_rows_start_at_the_first_shown_column()
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Rows[1].Cells["Length"];
                editor.Rows[0].Selected = editor.Rows[1].Selected = true;
                Assert.True(editor.PasteText("A-01\tP1\t8\t9"));
                Assert.Equal(N(8), editor.EditorRows[0]["Easting"]);
                Assert.Equal(N(9), editor.EditorRows[1]["Length"]);
            });
        }

        [Fact]
        public void A_hidden_column_inside_the_selection_keeps_its_values()
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Rows[0].Cells["Type"];
                editor.Rows[0].Cells["Length"].Selected = true;
                editor.Rows[0].Cells["Easting"].Selected = true;
                editor.Columns["Easting"].Visible = false;
                Assert.True(editor.PasteText("P2\t9"));
                Assert.Equal(N(512340.5), editor.FindRow("A-01")["Easting"]);
                Assert.Equal(N(9), editor.FindRow("A-01")["Length"]);
            });
        }

        [Fact]
        public void A_paste_uses_display_order()
        {
            With(editor =>
            {
                editor.Columns["Length"].DisplayIndex = editor.Columns["Easting"].DisplayIndex;
                editor.CurrentCell = editor.Rows[0].Cells["Easting"];
                editor.Rows[0].Cells["Length"].Selected = true;
                Assert.True(editor.PasteText("8\t9"));
                Assert.Equal(N(8), editor.FindRow("A-01")["Length"]);
                Assert.Equal(N(9), editor.FindRow("A-01")["Easting"]);
            });
        }

    }
}
