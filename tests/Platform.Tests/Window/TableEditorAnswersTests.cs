using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.platform.window;
using Oxygen.Tokens;
using Platform.Tests.Editing;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// The TableEditor's answers part (W-S7 part 3, #147): waiting cells and rows, what a re-read keeps of them, the row
    /// a read finds again, a key Excel changed, findings and Excel's refusals on the glyph, the deleted-row lock and a
    /// read-only table; and #976's frame, header height and refit. No window is shown: a form's handle is made, and
    /// nothing is drawn on screen.
    /// </summary>
    public partial class TableEditorAnswersTests
    {
        private static readonly TableSchema Piles = new TableSchema("piles", "Piles", new[] { "Pile" }, new[]
        {
            new ColumnSpec("Pile", ColumnType.Text, true),
            new ColumnSpec("Type", ColumnType.Choice, true, choices: new[] { "P1", "P2" }),
            new ColumnSpec("Easting", ColumnType.Number, true, numberFormat: "0.00"),
            new ColumnSpec("Length", ColumnType.Number, false),
        }, new TableSheetLayout("Piles"));

        private static CellValue T(string s) => CellValue.FromText(s);

        private static CellValue N(double d) => CellValue.FromNumber(d);

        private static TableSnapshot Read(params CellValue[][] rows) => Read(Piles.Columns.Select(c => c.Header).ToArray(), rows);

        private static TableSnapshot Read(string[] headers, params CellValue[][] rows)
        {
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add(Piles.TableId, Piles.DefaultName, TableSheetLayout.HeaderRow, headers, rows);
            return store.Read(Piles).Snapshot;
        }

        private static TableSnapshot PilesRead(double a01Easting = 1) => Read(
            new[] { T("A-01"), T("P1"), N(a01Easting), N(12) },
            new[] { T("A-02"), T("P2"), N(2), CellValue.Empty },
            new[] { T("B-01"), T("P2"), N(3), N(14) });

        /// <summary>An editor bound to Piles in a form whose handle is made, never shown; a cell's data error fails the test (#898).</summary>
        private static void With(Action<Editor> act, TableSnapshot read = null)
        {
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(900, 400) })
            using (var editor = new Editor())
            {
                form.Controls.Add(editor);
                IntPtr unused = form.Handle;
                editor.Bind(read ?? PilesRead());
                act(editor);
                Assert.Empty(editor.DataErrors);
            }
        }

        [Fact]
        public void A_new_editor_makes_no_handle_and_fills_its_host_with_a_header_as_high_as_a_row()
        {
            // #984's red CI: the header height set in the constructor made the grid's handle before it had a parent, and
            // the grid never took its host's Dock = Fill: every gallery TableEditor drew an empty client area.
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(900, 400) })
            using (var editor = new Editor())
            {
                Assert.False(editor.IsHandleCreated, "The constructor makes no handle.");
                form.Controls.Add(editor);
                IntPtr unused = form.Handle;
                Assert.Equal(form.ClientSize, editor.Size);
                IntPtr own = editor.Handle; // showing the form makes it; the header takes its height then
                Assert.Equal(editor.RowTemplate.Height, editor.ColumnHeadersHeight);
                Assert.Empty(editor.DataErrors);
            }
        }

        [Fact]
        public void A_row_with_an_error_shows_Windows_glyph_in_its_first_cell()
        {
            // The owner's mark for an error or a warning is Windows' glyph (#147 -7748702806). A row has no header to show its own
            // in (#1698), so its first cell does.
            With(editor =>
            {
                IntPtr own = editor.Handle;
                // A form never shown lays out no displayed rows, so the first cell of row 2 is found from the sizes.
                int top = editor.ColumnHeadersHeight + editor.Rows[0].Height + editor.Rows[1].Height;
                Assert.True(editor.SetFinding(editor.EditorRows[2], null, Severity.Error, "Refused."));
                // The glyph stands in the room at the cell's right, past the value; the room stays as the glyph goes.
                int room = editor.Columns["Pile"].DefaultCellStyle.Padding.Right;
                var first = new Rectangle(editor.Columns["Pile"].Width - room, top, room, editor.Rows[2].Height);
                using (Bitmap before = Drawn(editor))
                {
                    editor.ClearFindings();
                    Assert.Equal(first.Right, editor.Columns["Pile"].Width);
                    using (Bitmap after = Drawn(editor))
                    {
                        int changed = 0;
                        for (int y = first.Top; y < first.Bottom; y++)
                            for (int x = first.Left; x < first.Right; x++)
                                if (before.GetPixel(x, y) != after.GetPixel(x, y)) changed++;
                        Assert.True(changed >= 40, $"The row drew no glyph: {changed} pixel(s) changed.");
                    }
                }
            });
        }

        private static Bitmap Drawn(Control control)
        {
            var bitmap = new Bitmap(control.Width, control.Height);
            control.DrawToBitmap(bitmap, new Rectangle(Point.Empty, control.Size));
            return bitmap;
        }

        private sealed class Editor : TableEditor
        {
            public Editor() : base(Piles, TableEditorColours.From(PackRegistry.ClayLight))
            {
                Dock = DockStyle.Fill;
                DataError += (s, e) =>
                {
                    DataErrors.Add(e.Exception);
                    e.ThrowException = false;
                };
                CellEdited += (s, e) => Edited.Add(e);
                EditsCommitted += (s, e) => Batches.Add(e);
                PasteRefused += (s, e) => Refused.Add(e);
                DeleteRequested += (s, e) => Deletes.Add(e);
            }

            public List<Exception> DataErrors { get; } = new List<Exception>();
            public List<CellEditedEventArgs> Edited { get; } = new List<CellEditedEventArgs>();
            public List<EditsCommittedEventArgs> Batches { get; } = new List<EditsCommittedEventArgs>();
            public List<PasteRefusedEventArgs> Refused { get; } = new List<PasteRefusedEventArgs>();
            public List<RowDeleteEventArgs> Deletes { get; } = new List<RowDeleteEventArgs>();

            public bool Press(Keys keys) => ProcessDataGridViewKey(new KeyEventArgs(keys));

            public DataGridViewCell Cell(string key, string column) => Rows[EditorRows.ToList().IndexOf(FindRow(key))].Cells[column];

            public DataGridViewCellStyle Format(DataGridViewCell cell) =>
                FormatCell(cell.ColumnIndex, cell.RowIndex, cell.Value, new DataGridViewCellStyle(DefaultCellStyle)).CellStyle;

            public void Type(DataGridViewCell cell, string text)
            {
                CurrentCell = cell;
                Assert.True(BeginEdit(true));
                EditingControl.Text = text;
                NotifyCurrentCellDirty(true);
            }

            public void ClickCell(DataGridViewCell cell) => OnCellContentClick(new DataGridViewCellEventArgs(cell.ColumnIndex, cell.RowIndex));
        }

        [Fact]
        public void A_waiting_cell_shows_the_waiting_fill_and_says_so_until_its_wait_ends()
        {
            With(editor =>
            {
                TableEditorRow a01 = editor.FindRow("A-01");
                DataGridViewCell easting = editor.Cell("A-01", "Easting");
                Assert.True(editor.SetPending(a01, "easting", true));

                DataGridViewCellStyle style = editor.Format(easting);
                Assert.Equal(editor.Colours.WaitingBack, style.BackColor);
                Assert.Equal(editor.Colours.WaitingBack, style.SelectionBackColor);
                Assert.Equal(editor.Colours.WaitingFore, style.ForeColor);
                Assert.Equal("Waiting for Excel", easting.ToolTipText);

                Assert.True(editor.EndPending(a01, "Easting"));
                Assert.NotEqual(editor.Colours.WaitingBack, editor.Format(easting).BackColor);
                Assert.Equal(string.Empty, easting.ToolTipText);
            });
        }

        [Fact]
        public void A_reread_keeps_a_waiting_cell_with_the_value_sent_and_the_same_row()
        {
            With(editor =>
            {
                TableEditorRow a01 = editor.FindRow("A-01");
                TableEditorRow b01 = editor.FindRow("B-01");
                editor.Type(editor.Cell("A-01", "Easting"), "5");
                Assert.True(editor.EndEdit());
                editor.SetPending(a01, "Easting", true);

                // Excel has not written it yet: the read still holds 1, and a change by hand in Length.
                editor.Bind(Read(
                    new[] { T("A-01"), T("P1"), N(1), N(20) },
                    new[] { T("A-02"), T("P2"), N(2), CellValue.Empty }));

                Assert.Same(a01, editor.FindRow("A-01"));
                Assert.Equal(N(5), a01["Easting"]);
                Assert.Equal(N(5), editor.Cell("A-01", "Easting").Value);
                Assert.Equal(N(20), a01["Length"]);
                Assert.Equal("Waiting for Excel", editor.Cell("A-01", "Easting").ToolTipText);
                Assert.Null(editor.FindRow("B-01"));
                Assert.False(editor.SetPending(b01, "Easting", true));
            });
        }

        [Fact]
        public void An_added_row_stays_at_the_end_until_a_read_holds_it_then_it_is_the_table_s()
        {
            With(editor =>
            {
                TableEditorRow added = editor.InsertRow(new Dictionary<string, CellValue> { { "Pile", T("C-01") }, { "Type", T("P1") } }, 0);
                Assert.True(editor.SetRowPending(added, RowPending.Added));
                Assert.Same(added, editor.EditorRows[0]);
                Assert.Equal(editor.Colours.Added, editor.Format(editor.Rows[0].Cells["Pile"]).ForeColor);

                editor.Bind(PilesRead());
                Assert.Same(added, editor.EditorRows.Last());
                Assert.Equal(RowPending.Added, added.Pending);
                Assert.Equal(4, editor.Rows.Count);

                TableSnapshot holds = Read(
                    new[] { T("A-01"), T("P1"), N(1), N(12) },
                    new[] { T("A-02"), T("P2"), N(2), CellValue.Empty },
                    new[] { T("B-01"), T("P2"), N(3), N(14) },
                    new[] { T("C-01"), T("P1"), N(9), CellValue.Empty });
                editor.Bind(holds);
                Assert.Equal(4, editor.Rows.Count);
                Assert.Same(added, editor.FindRow("C-01"));
                Assert.Equal(RowPending.None, added.Pending);
                Assert.False(added.IsNew);
                Assert.Equal(N(9), added["Easting"]);
            });
        }

        [Fact]
        public void EndRowPending_makes_an_added_row_the_table_s_and_takes_a_deleted_row_out()
        {
            With(editor =>
            {
                TableEditorRow added = editor.InsertRow(new Dictionary<string, CellValue> { { "Pile", T("C-01") } });
                editor.SetRowPending(added, RowPending.Added);
                Assert.Throws<ArgumentOutOfRangeException>(() => editor.EndRowPending(added, 0));
                Assert.True(editor.EndRowPending(added, 9));
                Assert.Equal("C-01", added.Key);
                Assert.Equal(9, added.SheetRow);
                Assert.Equal(RowPending.None, added.Pending);

                TableEditorRow a02 = editor.FindRow("A-02");
                editor.SetRowPending(a02, RowPending.Deleted);
                Assert.True(editor.EndRowPending(a02, 0));
                Assert.Null(editor.FindRow("A-02"));
                Assert.Equal(3, editor.Rows.Count);
                // A late answer for a row the grid no longer shows changes nothing.
                Assert.False(editor.SetPending(a02, "Easting", true));
                Assert.False(editor.ShowRefusedDelete(a02, "Too late."));
            });
        }

        [Fact]
        public void A_row_waiting_to_be_deleted_is_struck_and_takes_no_edit_paste_clear_or_second_delete()
        {
            With(editor =>
            {
                TableEditorRow a01 = editor.FindRow("A-01");
                DataGridViewCell easting = editor.Cell("A-01", "Easting");
                editor.Type(easting, "7");
                Assert.True(editor.SetRowPending(a01, RowPending.Deleted));
                Assert.False(editor.IsCurrentCellInEditMode);
                Assert.Empty(editor.Edited);

                Assert.True(easting.OwningRow.ReadOnly);
                Assert.True(editor.Format(easting).Font.Strikeout);
                Assert.Equal(editor.Colours.Deleted, editor.Format(easting).ForeColor);
                Assert.Equal(new TableEditorWords().DeletingRowLocked, easting.ToolTipText);

                editor.CurrentCell = editor.Cell("A-01", "Pile");
                Assert.False(editor.PasteText("A-09\tP2"));
                Assert.Equal(new TableEditorWords().DeletingRowLocked, Assert.Single(editor.Refused).Message);
                Assert.Equal("Error: " + new TableEditorWords().DeletingRowLocked, editor.Cell("A-01", "Pile").ErrorText);

                // Length is optional, so only the lock refuses blanking it.
                DataGridViewCell length = editor.Cell("A-01", "Length");
                editor.CurrentCell = length;
                Assert.True(editor.Press(Keys.Delete));
                Assert.Empty(editor.Edited);
                Assert.Empty(editor.Batches);
                Assert.Equal(N(12), a01["Length"]);
                Assert.Equal("Error: " + new TableEditorWords().DeletingRowLocked, length.ErrorText);

                editor.ClickCell(editor.Cell("A-01", editor.DeleteColumn.Name));
                Assert.Empty(editor.Deletes);

                // A re-read keeps the wait and its lock.
                editor.Bind(PilesRead());
                Assert.Equal(RowPending.Deleted, a01.Pending);
                Assert.True(editor.Cell("A-01", "Pile").OwningRow.ReadOnly);
            });
        }

        [Fact]
        public void A_swap_of_two_keys_follows_both_rows_and_the_next_read_finds_them_with_their_waits()
        {
            With(editor =>
            {
                TableEditorRow a01 = editor.FindRow("A-01");
                TableEditorRow a02 = editor.FindRow("A-02");
                editor.SetPending(a01, "Length", true);
                int a01Row = a01.SheetRow, a02Row = a02.SheetRow;

                int rekeyed = editor.Rekey(new[]
                {
                    new KeyChange("piles", "A-01", "A-02", a02Row, 1),
                    new KeyChange("piles", "A-02", "A-01", a01Row, 1),
                    new KeyChange("other", "B-01", "B-09", 9, 1),
                });
                Assert.Equal(2, rekeyed);
                Assert.Same(a01, editor.FindRow("A-02"));
                Assert.Same(a02, editor.FindRow("A-01"));
                Assert.Equal(a02Row, a01.SheetRow);
                Assert.Equal(a01Row, a02.SheetRow);

                editor.Bind(Read(
                    new[] { T("A-01"), T("P2"), N(2), CellValue.Empty },
                    new[] { T("A-02"), T("P1"), N(1), N(12) },
                    new[] { T("B-01"), T("P2"), N(3), N(14) }));
                Assert.Same(a01, editor.FindRow("A-02"));
                Assert.Equal("Waiting for Excel", editor.Cell("A-02", "Length").ToolTipText);
            });
        }

        [Fact]
        public void A_blank_key_row_is_found_again_by_its_sheet_row_and_another_key_there_is_another_row()
        {
            TableSnapshot blank = Read(
                new[] { CellValue.Empty, T("P1"), N(1), N(12) },
                new[] { T("A-02"), T("P2"), N(2), CellValue.Empty });
            With(editor =>
            {
                TableEditorRow first = editor.EditorRows[0];
                editor.SetPending(first, "Easting", true);
                editor.Bind(blank);
                Assert.Same(first, editor.EditorRows[0]);
                Assert.Equal("Waiting for Excel", editor.Rows[0].Cells["Easting"].ToolTipText);

                // A pile typed into that row by hand is another row: the old row's wait goes with it.
                editor.Bind(Read(
                    new[] { T("Z-01"), T("P1"), N(1), N(12) },
                    new[] { T("A-02"), T("P2"), N(2), CellValue.Empty }));
                Assert.NotSame(first, editor.EditorRows[0]);
                Assert.Equal(string.Empty, editor.Rows[0].Cells["Easting"].ToolTipText);
                Assert.False(editor.EndPending(first, "Easting"));
            }, blank);
        }

        [Fact]
        public void A_finding_shows_on_its_cell_and_a_row_s_own_on_its_first_and_colours_the_row()
        {
            With(editor =>
            {
                TableEditorRow b01 = editor.FindRow("B-01");
                Assert.Throws<ArgumentOutOfRangeException>(() => editor.SetFinding(b01, "Easting", Severity.Info, "Noted."));
                Assert.True(editor.SetFinding(b01, "Length", Severity.Warning, "Long."));
                Assert.True(editor.SetFinding(b01, "Length", Severity.Error, "Not kept: a cell keeps its first."));
                DataGridViewCell length = editor.Cell("B-01", "Length");
                Assert.Equal("Warning: Long.", length.ErrorText);
                Assert.Equal(string.Empty, length.OwningRow.Cells[0].ErrorText);
                Assert.Equal(editor.Colours.Warning, editor.Format(editor.Cell("B-01", "Pile")).ForeColor);

                Assert.True(editor.SetFinding(b01, "Easting", Severity.Error, "Off the grid."));
                Assert.Equal(editor.Colours.Error, editor.Format(editor.Cell("B-01", "Pile")).ForeColor);
                Assert.Equal(string.Empty, length.OwningRow.Cells[0].ErrorText);
                Assert.True(editor.SetFinding(b01, null, Severity.Warning, "Check this pile."));
                Assert.Equal("Row warning: Check this pile.", length.OwningRow.Cells[0].ErrorText);
                Assert.Equal("Warning: Long.", length.ErrorText);
                Assert.True(editor.Columns["Pile"].DefaultCellStyle.Padding.Right > 0);
                Assert.True(editor.Columns["Easting"].DefaultCellStyle.Padding.Right > 0);

                // The row takes its gravest finding's colour, not its first on screen's.
                TableEditorRow a01 = editor.FindRow("A-01");
                editor.SetFinding(a01, "Length", Severity.Error, "Too long.");
                editor.SetFinding(a01, "Easting", Severity.Warning, "Near the edge.");
                Assert.Equal(editor.Colours.Error, editor.Format(editor.Cell("A-01", "Pile")).ForeColor);

                editor.ClearFindings();
                Assert.Equal(string.Empty, length.ErrorText);
                Assert.Equal(string.Empty, length.OwningRow.Cells[0].ErrorText);
                Assert.Equal(editor.Colours.Foreground, editor.Format(editor.Cell("B-01", "Pile")).ForeColor);
            });
        }

        [Fact]
        public void A_read_s_problems_stand_on_their_cell_or_their_column_s_header()
        {
            TableSnapshot read = Read(new[] { "Pile", "Type", "Easting" },
                new[] { T("A-01"), T("P1"), T("east") },
                new[] { T("A-02"), T("P2"), N(2) });
            With(editor =>
            {
                Assert.StartsWith("Error: ", editor.Cell("A-01", "Easting").ErrorText);
                Assert.Equal(editor.Colours.Error, editor.Format(editor.Cell("A-01", "Pile")).ForeColor);
                Assert.StartsWith("Warning: ", editor.Columns["Length"].HeaderCell.ErrorText);
                Assert.Empty(editor.TableProblems);

                // The next read without them takes them away.
                editor.Bind(PilesRead());
                Assert.Equal(string.Empty, editor.Cell("A-01", "Easting").ErrorText);
                Assert.Equal(string.Empty, editor.Columns["Length"].HeaderCell.ErrorText);
            }, read);
        }

        [Fact]
        public void ClearFindings_takes_a_column_header_s_glyph_away()
        {
            TableSnapshot read = Read(new[] { "Pile", "Type", "Easting" }, new[] { T("A-01"), T("P1"), N(1) });
            With(editor =>
            {
                Assert.StartsWith("Warning: ", editor.Columns["Length"].HeaderCell.ErrorText);
                editor.ClearFindings();
                Assert.Equal(string.Empty, editor.Columns["Length"].HeaderCell.ErrorText);
            }, read);
        }

        [Fact]
        public void Each_row_role_has_its_own_colour()
        {
            TableEditorColours colours = TableEditorColours.From(PackRegistry.ClayLight);
            Assert.NotEqual(colours.Added, colours.Deleted);
            Assert.NotEqual(colours.Warning, colours.Error);
        }

        [Fact]
        public void A_conflict_shows_Excel_s_value_and_stays_across_a_read_until_the_user_changes_the_cell()
        {
            With(editor =>
            {
                TableEditorRow a01 = editor.FindRow("A-01");
                editor.SetPending(a01, "Easting", true);
                Assert.True(editor.ShowConflict(a01, "Easting", N(8), "Changed in Excel."));
                DataGridViewCell easting = editor.Cell("A-01", "Easting");
                Assert.Equal(N(8), easting.Value);
                Assert.Equal(N(8), a01["Easting"]);
                Assert.Equal("Error: Changed in Excel.", easting.ErrorText);
                Assert.NotEqual("Waiting for Excel", easting.ToolTipText);

                editor.Bind(PilesRead(a01Easting: 8));
                easting = editor.Cell("A-01", "Easting");
                Assert.Equal("Error: Changed in Excel.", easting.ErrorText);

                editor.Type(easting, "9");
                Assert.True(editor.EndEdit());
                Assert.Equal(string.Empty, easting.ErrorText);
                Assert.Single(editor.Edited);
            });
        }

        [Fact]
        public void A_conflict_on_the_cell_being_typed_in_leaves_the_grid_and_the_row_agreeing()
        {
            // #984's gate: a conflict can come while the user has the same cell open again; the open typing then measured
            // itself against a stale "before", and the cell, the row and the glyph disagreed.
            With(editor =>
            {
                TableEditorRow a01 = editor.FindRow("A-01");
                DataGridViewCell easting = editor.Cell("A-01", "Easting");
                editor.Type(easting, "5");
                Assert.True(editor.EndEdit()); // sent: 1 -> 5
                editor.SetPending(a01, "Easting", true);
                editor.Type(easting, "5"); // the user opens the cell again
                Assert.True(editor.ShowConflict(a01, "Easting", N(8), "Changed in Excel."));
                Assert.True(editor.EndEdit());
                Assert.Equal(N(8), a01["Easting"]);
                Assert.Equal(N(8), easting.Value);
                Assert.Equal("Error: Changed in Excel.", easting.ErrorText);
                Assert.Single(editor.Edited);
            });
        }

        [Fact]
        public void A_conflict_on_the_cell_being_typed_sends_nothing_when_the_typing_is_cancelled()
        {
            With(editor =>
            {
                TableEditorRow a01 = editor.FindRow("A-01");
                DataGridViewCell easting = editor.Cell("A-01", "Easting");
                editor.Type(easting, "5");
                Assert.True(editor.ShowConflict(a01, "Easting", N(8), "Changed in Excel."));
                editor.CancelEdit(); // Escape
                editor.EndEdit();
                Assert.Empty(editor.Edited);
                Assert.Equal(N(8), a01["Easting"]);
                Assert.Equal("Error: Changed in Excel.", easting.ErrorText);
            });
        }

        [Fact]
        public void A_refused_delete_ends_the_wait_and_stays_on_the_row_until_it_is_asked_again()
        {
            With(editor =>
            {
                TableEditorRow a02 = editor.FindRow("A-02");
                editor.SetRowPending(a02, RowPending.Deleted);
                Assert.True(editor.ShowRefusedDelete(a02, "The row is locked."));
                DataGridViewRow gridRow = editor.Cell("A-02", "Pile").OwningRow;
                Assert.Equal(RowPending.None, a02.Pending);
                Assert.False(gridRow.ReadOnly);
                Assert.Equal("Row error: The row is locked.", gridRow.Cells[0].ErrorText);

                editor.Bind(PilesRead());
                gridRow = editor.Cell("A-02", "Pile").OwningRow;
                Assert.Equal("Row error: The row is locked.", gridRow.Cells[0].ErrorText);

                editor.ClickCell(editor.Cell("A-02", editor.DeleteColumn.Name));
                Assert.Single(editor.Deletes);
                Assert.Equal(string.Empty, gridRow.Cells[0].ErrorText);
            });
        }

        [Fact]
        public void A_stage_1_refusal_keeps_its_glyph_with_the_typing_across_a_read()
        {
            With(editor =>
            {
                DataGridViewCell easting = editor.Cell("A-02", "Easting");
                editor.Type(easting, "east");
                try
                {
                    // Enter: stage 1 refuses, and Windows keeps the editor open on the cell.
                    editor.CurrentCell = editor.Cell("B-01", "Easting");
                }
                catch (InvalidOperationException)
                {
                    // WinForms says so when a cell's validation keeps the current cell.
                }
                Assert.True(editor.IsCurrentCellInEditMode);
                Assert.StartsWith("Error: ", easting.ErrorText);

                editor.Bind(PilesRead());
                easting = editor.Cell("A-02", "Easting");
                Assert.True(editor.IsCurrentCellInEditMode);
                Assert.Equal("east", editor.EditingControl.Text);
                Assert.StartsWith("Error: ", easting.ErrorText);
                Assert.Equal(string.Empty, easting.OwningRow.Cells[0].ErrorText);
            });
        }

        [Fact]
        public void A_read_only_table_takes_no_change_and_says_why_then_takes_changes_again()
        {
            With(editor =>
            {
                Assert.Throws<ArgumentException>(() => editor.SetReadOnly(" "));
                editor.SetReadOnly("The workbook is read-only.");
                Assert.Equal("The workbook is read-only.", editor.ReadOnlyReason);
                Assert.Equal("The workbook is read-only.", editor.Cell("A-01", editor.DeleteColumn.Name).ToolTipText);

                editor.CurrentCell = editor.Cell("A-01", "Easting");
                Assert.False(editor.PasteText("4"));
                Assert.Equal("The workbook is read-only.", Assert.Single(editor.Refused).Message);
                Assert.True(editor.Press(Keys.Delete));
                Assert.Empty(editor.Edited);
                editor.ClickCell(editor.Cell("A-01", editor.DeleteColumn.Name));
                Assert.Empty(editor.Deletes);
                Assert.Throws<InvalidOperationException>(() => editor.InsertRow(new Dictionary<string, CellValue>()));

                editor.SetReadOnly(null);
                Assert.Null(editor.ReadOnlyReason);
                Assert.False(editor.Columns["Easting"].ReadOnly);
                Assert.True(editor.DeleteColumn.ReadOnly);
                Assert.True(editor.PasteText("4"));
                Assert.Equal(N(4), editor.FindRow("A-01")["Easting"]);
            });
        }

        [Fact]
        public void The_grid_draws_no_frame_and_its_header_row_is_as_high_as_a_row()
        {
            With(editor =>
            {
                Assert.Equal(BorderStyle.None, editor.BorderStyle);
                IntPtr own = editor.Handle; // showing the form makes it; the header takes its height then
                Assert.Equal(editor.RowTemplate.Height, editor.ColumnHeadersHeight);
                editor.ApplyDpi(144);
                Assert.Equal(51, editor.ColumnHeadersHeight);
                Assert.Equal(51, editor.RowTemplate.Height);
            });
        }

        [Fact]
        public void A_change_of_pack_lays_the_columns_out_again_so_no_header_is_cut()
        {
            With(editor =>
            {
                editor.Colours = TableEditorColours.From(PackRegistry.ClayDark);
                editor.Colours = TableEditorColours.From(PackRegistry.ClayLight);
                foreach (DataGridViewColumn column in editor.Columns)
                {
                    if (column == editor.DeleteColumn) continue;
                    Assert.True(column.Width >= column.GetPreferredWidth(DataGridViewAutoSizeColumnMode.ColumnHeader, true), column.Name + " is cut.");
                }
            });
        }

        [Fact]
        public void A_paste_that_changes_nothing_raises_nothing()
        {
            With(editor =>
            {
                editor.CurrentCell = editor.Cell("A-01", "Pile");
                Assert.True(editor.PasteText("A-01\tP1"));
                Assert.Empty(editor.Batches);
                Assert.Empty(editor.Edited);
            });
        }
    }
}
