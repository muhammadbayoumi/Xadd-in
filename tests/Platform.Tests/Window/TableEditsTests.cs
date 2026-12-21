using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.window;
using Oxygen.Tokens;
using Platform.Tests.Editing;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// A window table connected to an <see cref="EditService"/> (#1280, #1277 part 2): what the user types becomes batches,
    /// one gesture one batch (#550) and one undo step (#770), and what the service answers shows in the table. The view is
    /// never shown: handles are made, nothing is drawn on screen, and the store is in memory, with no Excel.
    /// </summary>
    public class TableEditsTests
    {
        private static readonly WindowTheme Light = WindowTheme.From(PackRegistry.ClayLight);

        private static readonly TableSchema Piles = new TableSchema("piles", "Piles", new[] { "Pile" }, new[]
        {
            new ColumnSpec("Pile", ColumnType.Text, true),
            new ColumnSpec("Length", ColumnType.Number, false),
        }, new TableSheetLayout("Piles"));

        private const int FirstRow = TableSheetLayout.HeaderRow + 1;

        private static CellValue T(string s) => CellValue.FromText(s);

        private static CellValue N(double d) => CellValue.FromNumber(d);

        /// <summary>The pieces one test works with: the store, the service, the view and its grid.</summary>
        private sealed class Rig
        {
            public InMemoryTableStore Store;
            public GateStore Gate;
            public EditService Edits;
            public TableView View;

            public TableEditor Editor => View.Editor;

            /// <summary>Opens Windows' editor on a cell, types into it, and commits it, as Enter does.</summary>
            public void Type(int row, string column, string text)
            {
                Editor.CurrentCell = Editor.Rows[row].Cells[column];
                Assert.True(Editor.BeginEdit(true));
                Editor.EditingControl.Text = text;
                Editor.NotifyCurrentCellDirty(true);
                Assert.True(Editor.EndEdit());
            }

            /// <summary>Clicks the row menu's first item, "Delete row", on a row.</summary>
            public void Delete(int row)
            {
                Assert.True(Editor.PrepareMenu(row));
                Editor.RowMenu.Items[0].PerformClick();
            }

            /// <summary>The ticket of every wait that ends from now on.</summary>
            public List<EditTicket> Ended()
            {
                var ended = new List<EditTicket>();
                Edits.PendingEnded += (s, t) => ended.Add(t);
                return ended;
            }

            public CellValue Shown(int row, string column) => (CellValue)Editor.Rows[row].Cells[column].Value;

            public TableSnapshot Stored => Store.Read(Piles).Snapshot;
        }

        /// <summary>
        /// Two piles in an in-memory store, read by a service, shown in a window table that is never shown, with the
        /// table attached. The view's handle is made, so a rebind can be posted to the thread's message loop.
        /// </summary>
        private static void With(Action<Rig> act, bool attach = true, bool readOnly = false)
        {
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add(Piles.TableId, Piles.DefaultName, TableSheetLayout.HeaderRow, Piles.Columns.Select(c => c.Header).ToArray(), new[]
            {
                new[] { T("A-01"), N(12) },
                new[] { T("A-02"), N(14) },
            });
            var gate = new GateStore(store);
            var edits = new EditService(new[] { Piles }, gate, TextHasher.Instance);
            edits.Reload();
            edits.ReadOnly = readOnly;
            using (var window = new TestWindow())
            using (var view = new WindowView(window, Light, new DrawnFrameTests.FakeApi(), new FakeControlThemeApi()))
            {
                IntPtr unused = window.Handle;
                window.SetContent(view.Root);
                TableView table = view.CreateTable(Piles);
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(800, 400) })
                {
                    table.Dock = DockStyle.Fill;
                    form.Controls.Add(table);
                    IntPtr made = form.Handle;
                    IntPtr own = table.Handle;
                    table.Bind(edits.Current.Tables[Piles.TableId]);
                    var rig = new Rig { Store = store, Gate = gate, Edits = edits, View = table };
                    if (!attach)
                    {
                        act(rig);
                        return;
                    }
                    using (TableEdits.Attach(table, edits, Piles.TableId))
                    {
                        act(rig);
                    }
                }
            }
        }

        [Fact]
        public void TypedCell_IsOneSet()
        {
            With(rig =>
            {
                rig.Type(0, "Length", "20");

                Assert.Equal(1, rig.Store.Calls);
                Assert.Equal(N(20), rig.Stored.Rows[0]["Length"]);
                Assert.Equal(N(14), rig.Stored.Rows[1]["Length"]);
                Assert.True(rig.Edits.CanUndo);
                Assert.Empty(rig.Edits.Pending);
            });
        }

        [Fact]
        public void Paste_IsOneBatch_OneUndoStep()
        {
            With(rig =>
            {
                rig.Editor.CurrentCell = rig.Editor.Rows[0].Cells["Length"];
                Assert.True(rig.Editor.PasteText("20\r\n30\r\n"));

                Assert.Equal(1, rig.Store.Calls);
                Assert.Equal(N(20), rig.Stored.Rows[0]["Length"]);
                Assert.Equal(N(30), rig.Stored.Rows[1]["Length"]);

                // One undo takes the whole paste back, and nothing is left to undo.
                Assert.Equal(EditStatus.Written, rig.Edits.Undo().Status);
                Assert.False(rig.Edits.CanUndo);
                Assert.Equal(N(12), rig.Stored.Rows[0]["Length"]);
                Assert.Equal(N(14), rig.Stored.Rows[1]["Length"]);
            });
        }

        [Fact]
        public void NewRow_SendsNothingUntilAValue_ThenInsertRow()
        {
            With(rig =>
            {
                rig.View.AddRow();
                Assert.Equal(0, rig.Store.Calls);

                // Enter on the blank cell is no value: nothing is sent.
                rig.Type(2, "Length", string.Empty);
                Assert.Equal(0, rig.Store.Calls);
                Assert.Equal(2, rig.Stored.Rows.Count);

                rig.Type(2, "Pile", "C-01");
                Assert.Equal(1, rig.Store.Calls);
                Assert.Equal(3, rig.Stored.Rows.Count);
                RowSnapshot added = rig.Stored.Rows[2];
                Assert.Equal("C-01", added.Key);
                Assert.Equal(FirstRow + 2, added.SheetRow);

                // The row is the table's now, on its sheet row, and the read that follows shows it once.
                TableEditorRow row = rig.Editor.EditorRows[2];
                Assert.False(row.IsNew);
                Assert.Equal(FirstRow + 2, row.SheetRow);
                Assert.Equal("C-01", row.Key);
                Application.DoEvents();
                Assert.Equal(3, rig.Editor.EditorRows.Count);
                Assert.All(rig.Editor.EditorRows, r => Assert.False(r.IsNew));
            });
        }

        [Fact]
        public void NewRow_LaterValues_SetOnItsNewRow()
        {
            With(rig =>
            {
                rig.View.AddRow();
                rig.Type(2, "Pile", "C-01");
                rig.Type(2, "Length", "9");

                Assert.Equal(2, rig.Store.Calls);
                Assert.Equal(3, rig.Stored.Rows.Count);
                Assert.Equal(N(9), rig.Stored.Rows[2]["Length"]);

                // A new key on the added row follows it through Rekey: a third value still finds the row.
                rig.Type(2, "Pile", "C-02");
                Assert.Equal("C-02", rig.Editor.EditorRows[2].Key);
                rig.Type(2, "Length", "10");
                Assert.Equal(4, rig.Store.Calls);
                Assert.Equal("C-02", rig.Stored.Rows[2].Key);
                Assert.Equal(N(10), rig.Stored.Rows[2]["Length"]);
                Assert.Empty(rig.Editor.Rows[2].Cells["Length"].ErrorText);
            });
        }

        [Fact]
        public void NewRow_KeyTypedWhileInsertWaits_ReachesExcel()
        {
            With(rig =>
            {
                rig.Store.FailNext(WriteOutcome.Busy);
                rig.View.AddRow();
                rig.Type(2, "Pile", "C-01");
                Assert.Single(rig.Edits.Pending);

                // A new key while the insert waits: Excel holds C-01 once it is written, and the window names the row so.
                rig.Type(2, "Pile", "C-02");
                Assert.Equal(0, rig.Edits.RetryPending());
                Application.DoEvents();

                Assert.Equal(3, rig.Stored.Rows.Count);
                Assert.Equal("C-02", rig.Stored.Rows[2].Key);
                Assert.Equal("C-02", rig.Editor.EditorRows[2].Key);
                Assert.Empty(rig.Editor.Rows[2].Cells["Pile"].ErrorText);
            });
        }

        [Fact]
        public void NewRow_DeletedWhileInsertWaits_LeavesExcel()
        {
            With(rig =>
            {
                rig.Store.FailNext(WriteOutcome.Busy);
                rig.View.AddRow();
                rig.Type(2, "Pile", "C-01");
                Assert.Single(rig.Edits.Pending);

                Assert.True(rig.Editor.PrepareMenu(2));
                rig.Editor.RowMenu.Items[0].PerformClick();
                Assert.Equal(0, rig.Edits.RetryPending());
                Application.DoEvents();

                Assert.Equal(2, rig.Stored.Rows.Count);
                Assert.Equal(2, rig.Editor.EditorRows.Count);
                Assert.DoesNotContain(rig.Stored.Rows, r => r.Key == "C-01");
            });
        }

        [Fact]
        public void TwoQueuedInserts_EachOnItsOwnRow()
        {
            With(rig =>
            {
                // Excel is busy for the first insert and when the second one retries it: both wait, then end together.
                rig.Store.FailNext(WriteOutcome.Busy, 2);
                rig.View.AddRow();
                rig.Type(2, "Pile", "C-01");
                rig.View.AddRow();
                rig.Type(3, "Pile", "C-02");
                rig.Type(2, "Length", "5");
                Assert.Equal(2, rig.Edits.Pending.Count);

                Assert.Equal(0, rig.Edits.RetryPending());
                TableEditorRow first = rig.Editor.EditorRows[2], second = rig.Editor.EditorRows[3];
                Assert.Equal(FirstRow + 2, first.SheetRow);
                Assert.Equal("C-01", first.Key);
                Assert.Equal(FirstRow + 3, second.SheetRow);
                Assert.Equal("C-02", second.Key);

                Application.DoEvents();
                Assert.Equal(4, rig.Stored.Rows.Count);
                Assert.Equal("C-01", rig.Stored.Rows[2].Key);
                Assert.Equal(N(5), rig.Stored.Rows[2]["Length"]);
                Assert.Equal("C-02", rig.Stored.Rows[3].Key);
                Assert.True(rig.Stored.Rows[3]["Length"].IsBlank);
            });
        }

        [Fact]
        public void BlankKeyInsert_DeleteAboveInSameRetry_LaterValueReachesExcel()
        {
            With(rig =>
            {
                rig.Store.FailNext(WriteOutcome.Busy, 2);
                rig.View.AddRow();
                rig.Type(2, "Length", "5");
                Assert.Single(rig.Edits.Pending);
                Assert.True(rig.Editor.PrepareMenu(0));
                rig.Editor.RowMenu.Items[0].PerformClick();
                Assert.Equal(2, rig.Edits.Pending.Count);
                rig.Type(2, "Pile", "C-09");

                Assert.Equal(0, rig.Edits.RetryPending());
                Application.DoEvents();
                Application.DoEvents();
                Assert.Equal(2, rig.Stored.Rows.Count);
                Assert.Equal("C-09", rig.Stored.Rows[1].Key);
            });
        }

        [Fact]
        public void InsertThenDeleteAboveInSameRetry_RowTakesItsRealSheetRow()
        {
            With(rig =>
            {
                rig.Store.FailNext(WriteOutcome.Busy, 2);
                rig.View.AddRow();
                rig.Type(2, "Pile", "C-01");
                Assert.True(rig.Editor.PrepareMenu(0));
                rig.Editor.RowMenu.Items[0].PerformClick();
                Assert.Equal(2, rig.Edits.Pending.Count);

                Assert.Equal(0, rig.Edits.RetryPending());
                Assert.Equal(FirstRow + 1, rig.Stored.Rows[1].SheetRow);
                TableEditorRow added = rig.Editor.EditorRows.First(r => r.Key == "C-01");
                Assert.Equal(FirstRow + 1, added.SheetRow);
            });
        }

        [Fact]
        public void LaterSet_IsSentOnTheNextTurn_NotInsidePendingEnded()
        {
            With(rig =>
            {
                rig.Store.FailNext(WriteOutcome.Busy);
                rig.View.AddRow();
                rig.Type(2, "Pile", "C-01");
                rig.Type(2, "Length", "9");

                Assert.Equal(0, rig.Edits.RetryPending());

                // Nothing more is written inside the event: the later Set goes from the next turn of the message loop.
                Assert.True(rig.Stored.Rows[2]["Length"].IsBlank);
                Application.DoEvents();
                Assert.Equal(N(9), rig.Stored.Rows[2]["Length"]);
            });
        }

        [Fact]
        public void DisposedView_Detaches()
        {
            With(rig =>
            {
                IDisposable attached = TableEdits.Attach(rig.View, rig.Edits, Piles.TableId);
                rig.View.Dispose();

                rig.Store.SetCell(Piles.TableId, FirstRow + 1, "Length", N(77));
                rig.Edits.MarkChanged(ChangeOrigin.Manual, Piles.TableId);
                rig.Edits.ReadChanged();
                Application.DoEvents();

                // The service no longer holds the disposed view through its events.
                var field = typeof(EditService).GetField("ModelChanged", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                Assert.Null(field.GetValue(rig.Edits));
                attached.Dispose();
            }, attach: false);
        }

        private const string Refused = "Refused as asked (Conflict).";

        [Fact]
        public void NewRow_InsertWaits_RowShowsAdded_ThenIsTheTables()
        {
            With(rig =>
            {
                rig.Store.FailNext(WriteOutcome.Busy);
                rig.View.AddRow();
                rig.Type(2, "Pile", "C-01");
                TableEditorRow row = rig.Editor.EditorRows[2];
                Assert.Equal(RowPending.Added, row.Pending);

                Assert.Equal(0, rig.Edits.RetryPending());
                Assert.Equal(RowPending.None, row.Pending);
                Assert.False(row.IsNew);
            });
        }

        [Fact]
        public void Delete_Waits_RowShowsDeleted_ThenLeaves()
        {
            With(rig =>
            {
                rig.Store.FailNext(WriteOutcome.Busy);
                rig.Delete(0);
                Assert.Equal(RowPending.Deleted, rig.Editor.EditorRows[0].Pending);
                Assert.Equal(2, rig.Stored.Rows.Count);

                Assert.Equal(0, rig.Edits.RetryPending());
                Assert.Equal("A-02", Assert.Single(rig.Stored.Rows).Key);
                Assert.Equal("A-02", Assert.Single(rig.Editor.EditorRows).Key);
            });
        }

        [Fact]
        public void WaitingInsert_EndsRefused_ShowsTheServiceWords_AndIsSentAgain()
        {
            With(rig =>
            {
                rig.Store.FailNext(WriteOutcome.Busy);
                rig.View.AddRow();
                rig.Type(2, "Pile", "C-01");
                List<EditTicket> ended = rig.Ended();
                rig.Store.FailNext(WriteOutcome.Conflict);
                Assert.Equal(0, rig.Edits.RetryPending());

                Assert.Equal(EditStatus.Refused, Assert.Single(ended).Status);
                Assert.Equal(2, rig.Stored.Rows.Count);
                TableEditorRow row = rig.Editor.EditorRows[2];
                Assert.True(row.IsNew);
                Assert.Equal(RowPending.None, row.Pending);
                Assert.Equal("Error: " + Refused, rig.Editor.Rows[2].Cells["Pile"].ErrorText);
                Assert.Equal("Error: " + Refused, rig.Editor.LastAnnouncement);

                // The row is the window's again: its next value sends its insert once more.
                Application.DoEvents();
                rig.Type(2, "Length", "4");
                Assert.Equal(3, rig.Stored.Rows.Count);
                Assert.Equal("C-01", rig.Stored.Rows[2].Key);
                Assert.Equal(N(4), rig.Stored.Rows[2]["Length"]);
            });
        }

        [Fact]
        public void WaitingInsert_DeletedThenRefused_LeavesTheGrid_AndSendsNoDelete()
        {
            With(rig =>
            {
                rig.Store.FailNext(WriteOutcome.Busy);
                rig.View.AddRow();
                rig.Type(2, "Pile", "C-01");
                rig.Delete(2);
                Assert.Equal(RowPending.Deleted, rig.Editor.EditorRows[2].Pending);
                rig.Store.FailNext(WriteOutcome.Conflict);
                int calls = rig.Store.Calls;
                Assert.Equal(0, rig.Edits.RetryPending());
                Application.DoEvents();

                Assert.Equal(calls + 1, rig.Store.Calls);
                Assert.Equal(2, rig.Editor.EditorRows.Count);
                Assert.Equal(2, rig.Stored.Rows.Count);
            });
        }

        [Fact]
        public void RefusedDelete_ShowsTheServiceWords_OnTheRow()
        {
            With(rig =>
            {
                rig.Store.FailNext(WriteOutcome.Conflict);
                rig.Delete(0);

                Assert.Equal(2, rig.Stored.Rows.Count);
                Assert.Equal(2, rig.Editor.EditorRows.Count);
                Assert.Equal(RowPending.None, rig.Editor.EditorRows[0].Pending);
                Assert.Equal("Error: " + Refused, rig.Editor.Rows[0].ErrorText);
                Assert.Equal("Error: " + Refused, rig.Editor.LastAnnouncement);
            });
        }

        [Fact]
        public void PasteRefusedAfterItsSetWasWritten_SaysPartlyWritten()
        {
            With(rig =>
            {
                rig.Gate.FailInserts = WriteOutcome.Conflict;
                rig.Editor.CurrentCell = rig.Editor.Rows[1].Cells["Pile"];
                int announced = rig.Editor.Announcements;
                Assert.True(rig.Editor.PasteText("A-02\t20\r\nC-05\t30\r\n"));

                Assert.Equal(N(20), rig.Stored.Rows[1]["Length"]);
                Assert.Equal(2, rig.Stored.Rows.Count);
                // The refusal is said, then, last, that the paste was written only in part.
                Assert.True(rig.Editor.Announcements >= announced + 2);
                Assert.StartsWith("Error: ", rig.Editor.LastAnnouncement);
                Assert.DoesNotContain("refused as asked", rig.Editor.LastAnnouncement, StringComparison.OrdinalIgnoreCase);
            });
        }

        [Fact]
        public void PasteAddingRows_InsertsThemAtTheEnd_AndBlankLinesSendNothing()
        {
            With(rig =>
            {
                rig.Editor.CurrentCell = rig.Editor.Rows[1].Cells["Pile"];
                Assert.True(rig.Editor.PasteText("A-02\t20\r\nC-05\t30\r\nC-06\t31\r\n"));

                Assert.Equal(4, rig.Stored.Rows.Count);
                Assert.Equal("C-05", rig.Stored.Rows[2].Key);
                Assert.Equal("C-06", rig.Stored.Rows[3].Key);
                Assert.Equal(FirstRow + 2, rig.Editor.EditorRows[2].SheetRow);
                Assert.Equal(FirstRow + 3, rig.Editor.EditorRows[3].SheetRow);
                Assert.Equal("C-06", rig.Editor.EditorRows[3].Key);

                // A line of blank cells past the end adds a window row and sends nothing for it.
                int calls = rig.Store.Calls;
                rig.Editor.CurrentCell = rig.Editor.Rows[3].Cells["Length"];
                Assert.True(rig.Editor.PasteText("40\r\n \r\n"));
                Assert.Equal(calls + 1, rig.Store.Calls);
                Assert.Equal(4, rig.Stored.Rows.Count);
                Assert.True(rig.Editor.EditorRows[4].IsNew);
            });
        }

        [Fact]
        public void TwoExcelChanges_EachIsBound()
        {
            With(rig =>
            {
                rig.Store.SetCell(Piles.TableId, FirstRow + 1, "Length", N(77));
                rig.Edits.MarkChanged(ChangeOrigin.Manual, Piles.TableId);
                rig.Edits.ReadChanged();
                Application.DoEvents();
                Assert.Equal(N(77), rig.Shown(1, "Length"));

                rig.Store.SetCell(Piles.TableId, FirstRow, "Length", N(55));
                rig.Edits.MarkChanged(ChangeOrigin.Manual, Piles.TableId);
                rig.Edits.ReadChanged();
                Application.DoEvents();
                Assert.Equal(N(55), rig.Shown(0, "Length"));
            });
        }

        [Fact]
        public void TwoWaitingInserts_EndingApart_EachSendsItsLaterValue()
        {
            With(rig =>
            {
                rig.Store.FailNext(WriteOutcome.Busy);
                rig.View.AddRow();
                rig.Type(2, "Pile", "C-01");
                rig.Type(2, "Length", "9");
                Assert.Equal(0, rig.Edits.RetryPending());
                Application.DoEvents();
                Assert.Equal(N(9), rig.Stored.Rows[2]["Length"]);

                rig.Store.FailNext(WriteOutcome.Busy);
                rig.View.AddRow();
                rig.Type(3, "Pile", "C-02");
                rig.Type(3, "Length", "8");
                Assert.Equal(0, rig.Edits.RetryPending());
                Application.DoEvents();
                Assert.Equal(N(8), rig.Stored.Rows[3]["Length"]);
            });
        }

        [Fact]
        public void NeverSentRow_Deleted_LeavesTheGrid_WithNoCall()
        {
            With(rig =>
            {
                rig.View.AddRow();
                rig.Delete(2);

                Assert.Equal(0, rig.Store.Calls);
                Assert.Equal(2, rig.Editor.EditorRows.Count);
                Assert.Equal(2, rig.Stored.Rows.Count);
            });
        }

        [Fact]
        public void WaitingInsert_Ended_SendsNothingMoreWhenNothingChanged()
        {
            With(rig =>
            {
                rig.Store.FailNext(WriteOutcome.Busy);
                rig.View.AddRow();
                rig.Type(2, "Pile", "C-01");
                Assert.Equal(0, rig.Edits.RetryPending());
                Application.DoEvents();

                // The refused try and the written insert; nothing is set again.
                Assert.Equal(2, rig.Store.Calls);
                Assert.Equal(EditStatus.Written, rig.Edits.Undo().Status);
                Assert.False(rig.Edits.CanUndo);
            });
        }

        [Fact]
        public void StoreThrow_TheRowIsTheWindowsAgain()
        {
            With(rig =>
            {
                rig.View.AddRow();
                rig.Gate.ThrowNext = true;
                Assert.ThrowsAny<Exception>(() => rig.Type(2, "Pile", "C-01"));
                Application.DoEvents();

                rig.Type(2, "Length", "4");
                Assert.Equal(3, rig.Stored.Rows.Count);
                Assert.Equal("C-01", rig.Stored.Rows[2].Key);
            });
        }

        [Fact]
        public void Attach_ChecksItsArguments()
        {
            With(rig =>
            {
                Assert.Throws<ArgumentNullException>(() => TableEdits.Attach(null, rig.Edits, Piles.TableId));
                Assert.Throws<ArgumentNullException>(() => TableEdits.Attach(rig.View, null, Piles.TableId));
                Assert.Throws<ArgumentNullException>(() => TableEdits.Attach(rig.View, rig.Edits, null));
                Assert.Throws<ArgumentException>(() => TableEdits.Attach(rig.View, rig.Edits, "zones"));
            }, attach: false);
        }

        [Fact]
        public void Delete_IsDeleteRow()
        {
            With(rig =>
            {
                Assert.True(rig.Editor.PrepareMenu(0));
                rig.Editor.RowMenu.Items[0].PerformClick();

                Assert.Equal(1, rig.Store.Calls);
                RowSnapshot left = Assert.Single(rig.Stored.Rows);
                Assert.Equal("A-02", left.Key);
                TableEditorRow shown = Assert.Single(rig.Editor.EditorRows);
                Assert.Equal("A-02", shown.Key);
                Assert.True(rig.Edits.CanUndo);
            });
        }

        [Fact]
        public void Busy_ShowsPending_ThenClears()
        {
            With(rig =>
            {
                rig.Store.FailNext(WriteOutcome.Busy);
                rig.Type(0, "Length", "20");

                Assert.Single(rig.Edits.Pending);
                Assert.Equal("Waiting for Excel", rig.Editor.Rows[0].Cells["Length"].ToolTipText);
                Assert.Equal(N(12), rig.Stored.Rows[0]["Length"]);

                Assert.Equal(0, rig.Edits.RetryPending());
                Assert.Equal(N(20), rig.Stored.Rows[0]["Length"]);
                Assert.NotEqual("Waiting for Excel", rig.Editor.Rows[0].Cells["Length"].ToolTipText);
                Application.DoEvents();
                Assert.Equal(N(20), rig.Shown(0, "Length"));
                Assert.NotEqual("Waiting for Excel", rig.Editor.Rows[0].Cells["Length"].ToolTipText);
            });
        }

        [Fact]
        public void CellChangedInStore_IsConflict()
        {
            With(rig =>
            {
                // The user changed the cell in Excel, and no signal said so.
                rig.Store.SetCell(Piles.TableId, FirstRow, "Length", N(99));
                rig.Type(0, "Length", "20");

                Assert.Equal(N(99), rig.Stored.Rows[0]["Length"]);
                DataGridViewCell cell = rig.Editor.Rows[0].Cells["Length"];
                Assert.Equal(N(99), (CellValue)cell.Value);
                Assert.StartsWith("Error:", cell.ErrorText);
                Assert.False(rig.Edits.CanUndo);

                // The read that follows keeps Excel's value and the refusal.
                Application.DoEvents();
                Assert.Equal(N(99), rig.Shown(0, "Length"));
                Assert.StartsWith("Error:", rig.Editor.Rows[0].Cells["Length"].ErrorText);
            });
        }

        [Fact]
        public void StoreChange_ReadChanged_RebindsWithoutRecognize()
        {
            With(rig =>
            {
                rig.Store.SetCell(Piles.TableId, FirstRow + 1, "Length", N(77));
                rig.Edits.MarkChanged(ChangeOrigin.Manual, Piles.TableId);
                rig.Edits.ReadChanged();

                // Never inside the event (#979): the read is bound from the next turn of the message loop.
                Assert.Equal(N(14), rig.Shown(1, "Length"));
                Application.DoEvents();
                Assert.Equal(N(77), rig.Shown(1, "Length"));
            });
        }

        [Fact]
        public void ReadOnly_SetsReadOnly()
        {
            With(rig =>
            {
                Assert.NotNull(rig.Editor.ReadOnlyReason);
                Assert.True(rig.Editor.ReadOnly);
            }, readOnly: true);

            With(rig =>
            {
                Assert.Null(rig.Editor.ReadOnlyReason);
                rig.Edits.ReadOnly = true;
                rig.Type(0, "Length", "20");

                Assert.Equal(0, rig.Store.Calls);
                Assert.NotNull(rig.Editor.ReadOnlyReason);
                Assert.Equal(N(12), rig.Stored.Rows[0]["Length"]);
            });
        }

        [Fact]
        public void AddRow_AddsOneWindowRowAtTheEnd()
        {
            With(rig =>
            {
                rig.View.AddRow();

                Assert.Equal(3, rig.Editor.EditorRows.Count);
                TableEditorRow added = rig.Editor.EditorRows[2];
                Assert.True(added.IsNew);
                Assert.All(added.Values.Values, v => Assert.True(v.IsBlank));
                Assert.Equal(2, rig.Editor.CurrentCell.RowIndex);
                Assert.Equal("Pile", rig.Editor.Columns[rig.Editor.CurrentCell.ColumnIndex].Name);
                Assert.Equal(0, rig.Store.Calls);
                Assert.False(rig.View.ShowsEmpty);
            });
        }

        [Fact]
        public void Detach_StopsListening()
        {
            With(rig =>
            {
                IDisposable attached = TableEdits.Attach(rig.View, rig.Edits, Piles.TableId);
                attached.Dispose();

                rig.Type(0, "Length", "20");
                Assert.Equal(0, rig.Store.Calls);

                rig.Store.SetCell(Piles.TableId, FirstRow + 1, "Length", N(77));
                rig.Edits.MarkChanged(ChangeOrigin.Manual, Piles.TableId);
                rig.Edits.ReadChanged();
                Application.DoEvents();
                Assert.Equal(N(14), rig.Shown(1, "Length"));

                // Disposing twice is harmless.
                attached.Dispose();
            }, attach: false);
        }

        private sealed class FakeControlThemeApi : IControlThemeApi
        {
            public void SetDarkParts(IntPtr hwnd, bool dark)
            {
            }

            public void SetDarkField(IntPtr hwnd, bool dark)
            {
            }
        }

        // A real hidden owner, never shown, as TableViewTests' window.
        private sealed class TestWindow : ShellWindow
        {
            private readonly Form _owner;

            public TestWindow() : this(new Form { ShowInTaskbar = false })
            {
            }

            private TestWindow(Form owner) : base(new Platform.Tests.Hosting.FakeShellWindowApi(), owner.Handle, 600, 400)
            {
                _owner = owner;
            }

            protected override void Dispose(bool disposing)
            {
                base.Dispose(disposing);
                if (disposing) _owner.Dispose();
            }

            protected override void ShowCore(IWin32Window owner)
            {
            }
        }
    }
}
