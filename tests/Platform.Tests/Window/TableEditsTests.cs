using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.window;
using mbi.window.pages;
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

            /// <summary>What a screen reader hears of a cell besides its value: its refusal, its wait; <c>null</c> when nothing.</summary>
            public string Described(int row, string column) => Editor.DescribeCell(Editor.Columns[column].Index, row);

            /// <summary>The cell shows what Excel wrote, with no refusal on it and no wait.</summary>
            public void Written(int row, string column, CellValue value)
            {
                Assert.Equal(value, Shown(row, column));
                Assert.Empty(Editor.Rows[row].Cells[column].ErrorText);
                Assert.Null(Described(row, column));
            }

            /// <summary>The cell still waits for Excel, with no refusal on it.</summary>
            public void Waits(int row, string column)
            {
                Assert.Empty(Editor.Rows[row].Cells[column].ErrorText);
                Assert.Contains(Editor.Words.Waiting, Described(row, column) ?? string.Empty);
            }

            /// <summary>Where a row sits in the grid now.</summary>
            public int IndexOf(TableEditorRow row) => Editor.EditorRows.ToList().IndexOf(row);
        }

        /// <summary>
        /// Two piles in an in-memory store, read by a service, shown in a window table that is never shown, with the
        /// table attached, with <paramref name="fill"/> as the page's fill. The view's handle is made, so a rebind can be
        /// posted to the thread's message loop.
        /// </summary>
        private static void With(Action<Rig> act, bool attach = true, bool readOnly = false, Func<NewRowRead, NewRowFill> fill = null)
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
                    using (TableEdits.Attach(table, edits, Piles.TableId, fill))
                    {
                        act(rig);
                    }
                }
            }
        }

        [Fact]
        public void ACellTypedAgain_IsNotLeftWaiting_WhenItsPasteIsEmptiedByNewerEdits()
        {
            With(rig =>
            {
                // Excel is busy for an added row's insert, and for it again when the paste behind it is sent: the paste sets
                // both piles' lengths.
                rig.Store.FailNext(WriteOutcome.Busy, 2);
                rig.View.AddRow();
                rig.Type(2, "Pile", "C-01");
                rig.Editor.CurrentCell = rig.Editor.Rows[0].Cells["Length"];
                Assert.True(rig.Editor.PasteText("20\r\n30\r\n"));
                Assert.Equal(2, rig.Edits.Pending.Count);

                // A-02's length is typed again, and the store throws on the insert ahead: it and the typed edit are dropped,
                // and the paste, which sets A-02's length no more, still waits.
                rig.Gate.ThrowNext = true;
                Assert.ThrowsAny<Exception>(() => rig.Type(1, "Length", "25"));
                Application.DoEvents();
                Assert.Single(rig.Edits.Pending);

                // A-01's length is typed again too: the paste is left with nothing to set and ends with nothing written (#1443).
                rig.Type(0, "Length", "50");
                Application.DoEvents();
                Assert.Empty(rig.Edits.Pending);
                Assert.Equal(N(50), rig.Stored.Rows[0]["Length"]);
                Assert.Equal(N(14), rig.Stored.Rows[1]["Length"]);
                rig.Written(0, "Length", N(50));

                // Nothing is left to set A-02's length, and Excel holds 14 in it.
                Assert.DoesNotContain(rig.Editor.Words.Waiting, rig.Described(1, "Length") ?? string.Empty);
                Assert.Equal(N(14), rig.Shown(1, "Length"));
            });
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
        public void BlankKeyInsert_ValueTypedMeanwhile_StaysOnItsRowWhileItWaits()
        {
            With(rig =>
            {
                rig.Store.FailNext(WriteOutcome.Busy);
                rig.View.AddRow();
                rig.Type(2, "Length", "1");
                TableEditorRow row = rig.Editor.EditorRows[2];
                rig.Type(2, "Length", "77");
                Assert.Equal(0, rig.Edits.RetryPending());
                // The row is written with 1. The 77 typed since finds Excel busy, and waits when the read comes.
                rig.Store.FailNext(WriteOutcome.Busy);
                Application.DoEvents();

                Assert.Equal(N(1), rig.Stored.Rows[2]["Length"]);
                Assert.Same(row, rig.Editor.EditorRows[2]);
                Assert.Equal(N(77), row["Length"]);
                Assert.Equal("Waiting for Excel", rig.Editor.Rows[2].Cells["Length"].ToolTipText);

                Assert.Equal(0, rig.Edits.RetryPending());
                Application.DoEvents();
                Assert.Equal(N(77), rig.Stored.Rows[2]["Length"]);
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
        public void LaterSet_IsNotSentOnceTheTableIsDetached()
        {
            With(rig =>
            {
                IDisposable attached = TableEdits.Attach(rig.View, rig.Edits, Piles.TableId);
                rig.Store.FailNext(WriteOutcome.Busy);
                rig.View.AddRow();
                rig.Type(2, "Pile", "C-01");
                rig.Type(2, "Length", "9");
                Assert.Equal(0, rig.Edits.RetryPending());

                // The view stays open, so its next turn comes with the later Set posted.
                attached.Dispose();
                Application.DoEvents();
                Assert.True(rig.Stored.Rows[2]["Length"].IsBlank);
            }, attach: false);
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
                Assert.Equal("Row error: " + Refused, rig.Editor.Rows[0].Cells[0].ErrorText);
                Assert.Equal("Row error: " + Refused, rig.Editor.LastAnnouncement);
            });
        }

        private const string InsertRefused = "Error: Insert refused as asked (Conflict).";

        [Fact]
        public void PasteRefusedAfterItsSetWasWritten_MarksOnlyTheRefusedRow_ThenSaysPartlyWritten()
        {
            With(rig =>
            {
                rig.Gate.FailInserts = WriteOutcome.Conflict;
                rig.Editor.CurrentCell = rig.Editor.Rows[1].Cells["Pile"];
                int announced = rig.Editor.Announcements;
                Assert.True(rig.Editor.PasteText("A-02\t20\r\nC-05\t30\r\n"));

                Assert.Equal(N(20), rig.Stored.Rows[1]["Length"]);
                Assert.Equal(2, rig.Stored.Rows.Count);
                // The cell Excel wrote shows it, with no refusal on it (#1310); the row Excel refused shows the refusal.
                rig.Written(1, "Length", N(20));
                TableEditorRow added = rig.Editor.EditorRows[2];
                Assert.True(added.IsNew);
                Assert.Equal(RowPending.None, added.Pending);
                Assert.Equal(InsertRefused, rig.Editor.Rows[2].Cells["Pile"].ErrorText);
                // The refusal is said, then, last, that the paste was written only in part; nothing of the written cell.
                Assert.Equal(announced + 2, rig.Editor.Announcements);
                Assert.Equal("Error: " + rig.Editor.Words.PartlyWritten, rig.Editor.LastAnnouncement);

                // The read bound next keeps it so.
                Application.DoEvents();
                rig.Written(1, "Length", N(20));
                Assert.True(rig.Editor.EditorRows[2].IsNew);
            });
        }

        [Fact]
        public void PasteWaitingAfterItsSetWasWritten_ThenRefused_MarksOnlyTheRefusedRow()
        {
            With(rig =>
            {
                rig.Gate.FailInserts = WriteOutcome.Busy;
                rig.Editor.CurrentCell = rig.Editor.Rows[1].Cells["Pile"];
                Assert.True(rig.Editor.PasteText("A-02\t20\r\nC-05\t30\r\n"));
                Assert.Equal(N(20), rig.Stored.Rows[1]["Length"]);
                Assert.Equal(RowPending.Added, rig.Editor.EditorRows[2].Pending);
                // The read after the written set is bound while the insert waits.
                Application.DoEvents();

                List<EditTicket> ended = rig.Ended();
                rig.Gate.FailInserts = WriteOutcome.Conflict;
                Assert.Equal(0, rig.Edits.RetryPending());

                Assert.Equal(EditStatus.Refused, Assert.Single(ended).Status);
                rig.Written(1, "Length", N(20));
                TableEditorRow added = rig.Editor.EditorRows[2];
                Assert.True(added.IsNew);
                Assert.Equal(RowPending.None, added.Pending);
                Assert.Equal(InsertRefused, rig.Editor.Rows[2].Cells["Pile"].ErrorText);
                Assert.Equal("Error: " + rig.Editor.Words.PartlyWritten, rig.Editor.LastAnnouncement);

                Application.DoEvents();
                rig.Written(1, "Length", N(20));
            });
        }

        [Fact]
        public void CellTypedAgainWhileAPasteWaits_ThePasteRefused_TheCellShowsTheTypedEditsAnswer()
        {
            With(rig =>
            {
                // Excel is busy for the paste's set, and for its insert when the typed edit retries it.
                rig.Store.FailNext(WriteOutcome.Busy, 2);
                rig.Editor.CurrentCell = rig.Editor.Rows[1].Cells["Pile"];
                Assert.True(rig.Editor.PasteText("A-02\t20\r\nC-05\t30\r\n"));
                rig.Type(1, "Length", "25");
                Assert.Equal(2, rig.Edits.Pending.Count);

                List<EditTicket> ended = rig.Ended();
                rig.Gate.FailInserts = WriteOutcome.Conflict;
                Assert.Equal(0, rig.Edits.RetryPending());

                Assert.Equal(new[] { EditStatus.Refused, EditStatus.Written }, ended.Select(t => t.Status));
                Assert.Equal(N(25), rig.Stored.Rows[1]["Length"]);
                // The paste's refusal is its row's alone: the cell typed again was the typed edit's to answer, and it was written.
                rig.Written(1, "Length", N(25));
                Assert.Equal(InsertRefused, rig.Editor.Rows[2].Cells["Pile"].ErrorText);

                Application.DoEvents();
                rig.Written(1, "Length", N(25));
            });
        }

        [Fact]
        public void CellTypedAgainWhileAPasteWaits_ThePasteWritten_TheCellWaitsForTheTypedEdit()
        {
            With(rig =>
            {
                // Excel is busy for the paste, and again when the typed edit retries it.
                rig.Store.FailNext(WriteOutcome.Busy, 2);
                rig.Editor.CurrentCell = rig.Editor.Rows[0].Cells["Length"];
                Assert.True(rig.Editor.PasteText("20\r\n30\r\n"));
                rig.Type(0, "Length", "25");

                // The paste is written; the typed edit behind it finds Excel busy and waits.
                rig.Gate.WritesBeforeFail = 1;
                Assert.Equal(1, rig.Edits.RetryPending());
                Application.DoEvents();

                Assert.Equal(N(12), rig.Stored.Rows[0]["Length"]);
                Assert.Equal(N(30), rig.Stored.Rows[1]["Length"]);
                // The cell the paste's set was replaced in still waits, and keeps what was typed (#1310).
                rig.Waits(0, "Length");
                Assert.Equal(N(25), rig.Shown(0, "Length"));
                rig.Written(1, "Length", N(30));

                Assert.Equal(0, rig.Edits.RetryPending());
                Application.DoEvents();
                Assert.Equal(N(25), rig.Stored.Rows[0]["Length"]);
                rig.Written(0, "Length", N(25));
            });
        }

        [Fact]
        public void CellTypedAgainWhileAPasteWaits_ThePasteWrittenAsTheTypedEditIsSent_TheCellWaitsOn_NotSaidAgain()
        {
            With(rig =>
            {
                // Excel is busy for the paste, so it waits.
                rig.Store.FailNext(WriteOutcome.Busy);
                rig.Editor.CurrentCell = rig.Editor.Rows[0].Cells["Length"];
                Assert.True(rig.Editor.PasteText("20\r\n30\r\n"));
                int announced = rig.Editor.Announcements;

                // The cell is typed again: the paste, run first, is written, and Excel is busy again for the typed edit.
                rig.Gate.WritesBeforeFail = 1;
                rig.Type(0, "Length", "25");
                Application.DoEvents();
                Assert.Single(rig.Edits.Pending);
                Assert.Equal(N(30), rig.Stored.Rows[1]["Length"]);
                // The cell waits on for the typed edit, and its wait is not ended and said again (#1310).
                rig.Waits(0, "Length");
                Assert.Equal(N(25), rig.Shown(0, "Length"));
                Assert.Equal(announced, rig.Editor.Announcements);

                Assert.Equal(0, rig.Edits.RetryPending());
                Application.DoEvents();
                rig.Written(0, "Length", N(25));
            });
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void CellTypedAgainWhileAnEditWaits_TheStoreThrows_TheCellWaitsNoMore(bool paste)
        {
            With(rig =>
            {
                // Excel is busy for the first edit, a paste of two cells or one typed cell, so it waits.
                rig.Store.FailNext(WriteOutcome.Busy);
                rig.Editor.CurrentCell = rig.Editor.Rows[0].Cells["Length"];
                if (paste) Assert.True(rig.Editor.PasteText("20\r\n30\r\n"));
                else rig.Type(0, "Length", "20");
                Assert.Single(rig.Edits.Pending);
                rig.Waits(0, "Length");

                // The cell is typed again, and the store throws on that run's first write: both edits are dropped, and nothing
                // is left to set the cell, so it waits no more (#1310 gate, code quality SHOULD-1).
                rig.Gate.ThrowNext = true;
                Assert.ThrowsAny<Exception>(() => rig.Type(0, "Length", "25"));
                Application.DoEvents();
                Assert.Empty(rig.Edits.Pending);
                Assert.Equal(N(12), rig.Stored.Rows[0]["Length"]);
                Assert.DoesNotContain(rig.Editor.Words.Waiting, rig.Described(0, "Length") ?? string.Empty);

                // A later edit reads the table again, and the cell shows what Excel holds.
                rig.Type(1, "Length", "40");
                Application.DoEvents();
                Assert.Equal(N(40), rig.Stored.Rows[1]["Length"]);
                Assert.Empty(rig.Edits.Pending);
                Assert.DoesNotContain(rig.Editor.Words.Waiting, rig.Described(0, "Length") ?? string.Empty);
                Assert.Equal(N(12), rig.Shown(0, "Length"));
            });
        }

        [Fact]
        public void CellTypedAgainWhileAPasteWaits_TheStoreThrowsOnAnEditAhead_TheCellWaitsNoMoreOnceThePasteEnds()
        {
            With(rig =>
            {
                // Excel is busy for a typed edit, and for it again when the paste behind it is sent: the paste sets a cell and
                // adds a row.
                rig.Store.FailNext(WriteOutcome.Busy, 2);
                rig.Type(0, "Length", "40");
                rig.Editor.CurrentCell = rig.Editor.Rows[1].Cells["Length"];
                Assert.True(rig.Editor.PasteText("20\r\n30\r\n"));
                Assert.Equal(2, rig.Edits.Pending.Count);

                // The paste's cell is typed again, and the store throws on the edit ahead: it and the typed edit are dropped,
                // and the paste, which sets the cell no more, still waits.
                rig.Gate.ThrowNext = true;
                Assert.ThrowsAny<Exception>(() => rig.Type(1, "Length", "25"));
                Application.DoEvents();
                Assert.Single(rig.Edits.Pending);

                // The paste is written: nothing is left to set the cell, so it waits no more, and shows what Excel holds.
                Assert.Equal(0, rig.Edits.RetryPending());
                Application.DoEvents();
                Assert.Equal(3, rig.Stored.Rows.Count);
                Assert.Equal(N(14), rig.Stored.Rows[1]["Length"]);
                Assert.DoesNotContain(rig.Editor.Words.Waiting, rig.Described(1, "Length") ?? string.Empty);
                Assert.Equal(N(14), rig.Shown(1, "Length"));
            });
        }

        /// <summary>A page's fill that places a paste's first new row at the table's end, and each one after it at the top.</summary>
        private static NewRowFill EndThenTop(NewRowRead read) =>
            new NewRowFill(new Dictionary<string, CellValue>(), read.Placed.Count == 0 ? read.Table.BodyRowCount : 0);

        [Fact]
        public void PasteOfTwoRowsApart_TheFirstWritten_TheSecondRefused_OnlyTheSecondIsMarked()
        {
            With(rig =>
            {
                // Two inserts: the end's is written, then the top's is refused.
                rig.Gate.InsertsBeforeFail = 1;
                rig.Gate.FailWith = WriteOutcome.Conflict;
                rig.Editor.CurrentCell = rig.Editor.Rows[1].Cells["Pile"];
                Assert.True(rig.Editor.PasteText("A-02\t14\r\nC-05\t30\r\nC-06\t31\r\n"));

                Assert.Equal(new[] { "A-01", "A-02", "C-05" }, rig.Stored.Rows.Select(r => r.Key));
                TableEditorRow written = rig.Editor.EditorRows[2], refused = rig.Editor.EditorRows[3];
                Assert.False(written.IsNew);
                Assert.Equal("C-05", written.Key);
                Assert.Equal(FirstRow + 2, written.SheetRow);
                Assert.Equal(RowPending.None, written.Pending);
                Assert.Empty(rig.Editor.Rows[2].Cells["Pile"].ErrorText);
                Assert.True(refused.IsNew);
                Assert.Equal(InsertRefused, rig.Editor.Rows[3].Cells["Pile"].ErrorText);
                Assert.Equal("Error: " + rig.Editor.Words.PartlyWritten, rig.Editor.LastAnnouncement);

                // The read bound next holds the written row once, as the table's; the refused one stays the window's.
                Application.DoEvents();
                Assert.Single(rig.Editor.EditorRows, r => r.Key == "C-05");
                Assert.False(written.IsNew);
                Assert.True(refused.IsNew);
            }, fill: EndThenTop);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void PasteOfTwoRowsApart_TheWrittenRowBoundByARead_ThenThePasteEnds(bool refused)
        {
            With(rig =>
            {
                // The end's insert is written; Excel is busy for the top's, so the paste waits.
                rig.Gate.InsertsBeforeFail = 1;
                rig.Editor.CurrentCell = rig.Editor.Rows[1].Cells["Pile"];
                Assert.True(rig.Editor.PasteText("A-02\t14\r\nC-05\t30\r\nC-06\t31\r\n"));
                Assert.Single(rig.Edits.Pending);
                TableEditorRow first = rig.Editor.EditorRows[2], second = rig.Editor.EditorRows[3];

                // The read after the first insert is bound while the paste waits: it holds C-05 already, as the table's.
                Application.DoEvents();
                Assert.False(first.IsNew);
                Assert.True(second.IsNew);

                // Typed into the table's row, the value goes as its own edit, queued behind the paste.
                rig.Gate.FailInserts = WriteOutcome.Busy;
                rig.Type(rig.IndexOf(first), "Length", "9");
                Assert.Equal(2, rig.Edits.Pending.Count);

                List<EditTicket> ended = rig.Ended();
                rig.Gate.FailInserts = refused ? WriteOutcome.Conflict : (WriteOutcome?)null;
                Assert.Equal(0, rig.Edits.RetryPending());
                int calls = rig.Store.Calls;
                Application.DoEvents();

                Assert.Equal(new[] { refused ? EditStatus.Refused : EditStatus.Written, EditStatus.Written }, ended.Select(t => t.Status));
                // The paste's end does not end the row a read already made the table's, nor send what was typed into it again.
                Assert.Equal(calls, rig.Store.Calls);
                Assert.Equal(N(9), rig.Stored.Rows.Single(r => r.Key == "C-05")["Length"]);
                Assert.Single(rig.Editor.EditorRows, r => r == first);
                Assert.False(first.IsNew);
                Assert.Equal(RowPending.None, first.Pending);
                rig.Written(rig.IndexOf(first), "Pile", T("C-05"));
                rig.Written(rig.IndexOf(first), "Length", N(9));
                if (refused)
                {
                    Assert.Equal(new[] { "A-01", "A-02", "C-05" }, rig.Stored.Rows.Select(r => r.Key));
                    Assert.True(second.IsNew);
                    Assert.Equal(InsertRefused, rig.Editor.Rows[rig.IndexOf(second)].Cells["Pile"].ErrorText);
                }
                else
                {
                    Assert.Equal(new[] { "C-06", "A-01", "A-02", "C-05" }, rig.Stored.Rows.Select(r => r.Key));
                    Assert.False(second.IsNew);
                    Assert.Equal("C-06", second.Key);
                }
            }, fill: EndThenTop);
        }

        // The paste of #1441: Excel takes C-05 and is busy for C-06, and the window has not taken the read of C-05 yet.
        private static TableEditorRow PasteHalfWritten(Rig rig)
        {
            rig.Gate.InsertsBeforeFail = 1;
            rig.Editor.CurrentCell = rig.Editor.Rows[1].Cells["Pile"];
            Assert.True(rig.Editor.PasteText("A-02\t14\r\nC-05\t30\r\nC-06\t31\r\n"));
            Assert.Single(rig.Edits.Pending);
            return rig.Editor.EditorRows[2];
        }

        private static void PasteEnds(Rig rig, bool refused = false)
        {
            rig.Gate.FailInserts = refused ? WriteOutcome.Conflict : (WriteOutcome?)null;
            Assert.Equal(0, rig.Edits.RetryPending());
            Application.DoEvents();
            Application.DoEvents();
        }

        private static CellValue StoredLength(Rig rig) => rig.Stored.Rows.Single(r => r.Key == "C-05")["Length"];

        private static string Tip(Rig rig, TableEditorRow row, string header) => rig.Editor.Rows[rig.IndexOf(row)].Cells[header].ToolTipText;

        [Theory]
        [InlineData(null, false, 9)]
        [InlineData("7", false, 7)]
        [InlineData(null, true, 9)]
        public void ValueTypedInAPastedRowBeforeItsRead_IsKeptAndSent(string typedAfter, bool refused, double stored)
        {
            With(rig =>
            {
                TableEditorRow row = PasteHalfWritten(rig);
                rig.Type(2, "Length", "9");
                rig.Gate.FailInserts = WriteOutcome.Busy;
                Application.DoEvents();
                Assert.False(row.IsNew);
                Assert.Equal(N(9), row["Length"]);
                Assert.Equal("Waiting for Excel", Tip(rig, row, "Length"));
                if (typedAfter != null) rig.Type(rig.IndexOf(row), "Length", typedAfter);

                PasteEnds(rig, refused);
                Assert.Equal(N(stored), StoredLength(rig));
                Assert.Equal(N(stored), row["Length"]);
                Assert.NotEqual("Waiting for Excel", Tip(rig, row, "Length"));
                Assert.Empty(rig.Edits.Pending);

                Assert.Equal(EditStatus.Written, rig.Edits.Undo().Status);
                Assert.Equal(N(30), StoredLength(rig));
            }, fill: EndThenTop);
        }

        [Fact]
        public void ValueTypedBackInAPastedRow_SendsNothingMore()
        {
            With(rig =>
            {
                TableEditorRow row = PasteHalfWritten(rig);
                rig.Type(2, "Length", "9");
                rig.Type(2, "Length", "30");
                rig.Gate.FailInserts = WriteOutcome.Busy;
                Application.DoEvents();
                rig.Gate.FailInserts = null;
                Assert.Equal(0, rig.Edits.RetryPending());
                int calls = rig.Store.Calls;
                Application.DoEvents();
                Application.DoEvents();
                Assert.Equal(calls, rig.Store.Calls);
                Assert.Equal(N(30), StoredLength(rig));
                Assert.NotEqual("Waiting for Excel", Tip(rig, row, "Length"));
                // The last step is still the paste.
                Assert.Equal("Paste", rig.Edits.UndoDescription);
            }, fill: EndThenTop);
        }

        [Fact]
        public void PastedRowTypedInAndThenDeleted_LeavesExcel()
        {
            With(rig =>
            {
                TableEditorRow row = PasteHalfWritten(rig);
                rig.Type(2, "Length", "9");
                rig.Gate.FailInserts = WriteOutcome.Busy;
                Application.DoEvents();
                Assert.True(rig.Editor.PrepareMenu(rig.IndexOf(row)));
                rig.Editor.RowMenu.Items[0].PerformClick();
                PasteEnds(rig);
                Assert.DoesNotContain(rig.Stored.Rows, r => r.Key == "C-05");
                Assert.DoesNotContain(row, rig.Editor.EditorRows);
                Assert.Empty(rig.Edits.Pending);
            }, fill: EndThenTop);
        }

        [Fact]
        public void PastedRowTypedInAndDeletedBeforeItsRead_WaitsNoMoreWhenTheDeleteIsRefused()
        {
            With(rig =>
            {
                TableEditorRow row = PasteHalfWritten(rig);
                rig.Type(2, "Length", "9");
                Assert.True(rig.Editor.PrepareMenu(2));
                rig.Editor.RowMenu.Items[0].PerformClick();
                rig.Gate.FailInserts = WriteOutcome.Busy;
                Application.DoEvents();
                rig.Gate.FailInserts = null;
                Assert.Equal(0, rig.Edits.RetryPending());
                rig.Store.FailNext(WriteOutcome.Conflict);
                Application.DoEvents();
                Application.DoEvents();
                Assert.Contains(row, rig.Editor.EditorRows);
                Assert.Equal(N(30), StoredLength(rig));
                Assert.Equal(N(30), row["Length"]);
                Assert.NotEqual("Waiting for Excel", Tip(rig, row, "Length"));
            }, fill: EndThenTop);
        }

        [Fact]
        public void ValueTypedAgainBeforeTheKeptOneGoes_KeepsItsOwnWait()
        {
            With(rig =>
            {
                TableEditorRow row = PasteHalfWritten(rig);
                rig.Type(2, "Length", "9");
                rig.Gate.FailInserts = WriteOutcome.Busy;
                Application.DoEvents();
                rig.Gate.FailInserts = null;
                Assert.Equal(0, rig.Edits.RetryPending());
                rig.Store.FailNext(WriteOutcome.Busy);
                rig.Type(rig.IndexOf(row), "Length", "7");
                Application.DoEvents();
                Assert.Equal(N(7), row["Length"]);
                Assert.Equal("Waiting for Excel", Tip(rig, row, "Length"));
                Assert.Equal(0, rig.Edits.RetryPending());
                Application.DoEvents();
                Assert.Equal(N(7), StoredLength(rig));
            }, fill: EndThenTop);
        }

        // Excel's user adds a row at the table's end, and the window reads it.
        private static void AddedInExcel(Rig rig, string pile, double length)
        {
            var values = new Dictionary<string, CellValue>(TableHeaders.Comparer) { ["Length"] = N(length) };
            if (pile != null) values["Pile"] = T(pile);
            rig.Store.InsertRows(Piles, rig.Stored.BodyRowCount, new[] { (IReadOnlyDictionary<string, CellValue>)values });
            ReadAgain(rig);
        }

        private static void ReadAgain(Rig rig)
        {
            rig.Edits.MarkChanged(ChangeOrigin.Manual, Piles.TableId);
            rig.Edits.ReadChanged();
            Application.DoEvents();
        }

        private static string Lengths(Rig rig) => string.Join(" ", rig.Stored.Rows.Select(r => r.Key + ":" + r["Length"]));

        // Pastes lengths from a row on, without names: the first added row is written, and the second waits.
        private static TableEditorRow PasteLengths(Rig rig, int from, string lengths)
        {
            rig.Gate.InsertsBeforeFail = 1;
            rig.Editor.CurrentCell = rig.Editor.Rows[from].Cells["Length"];
            Assert.True(rig.Editor.PasteText(lengths));
            rig.Gate.FailInserts = WriteOutcome.Busy;
            return rig.Editor.EditorRows[from + 1];
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void PastedRowWithoutAName_BesideOneAlike_KeepsItsOwnValue(bool typedBeforeItsRead)
        {
            With(rig =>
            {
                AddedInExcel(rig, null, 30);
                TableEditorRow alike = rig.Editor.EditorRows[2], row = PasteLengths(rig, 2, "30\r\n30\r\n31\r\n");
                if (typedBeforeItsRead) rig.Type(3, "Length", "9");
                Application.DoEvents();
                if (!typedBeforeItsRead) rig.Type(rig.IndexOf(row), "Length", "9");
                PasteEnds(rig);
                Assert.Equal(":31 A-01:12 A-02:14 :30 :9", Lengths(rig));
                Assert.Same(alike, rig.Editor.EditorRows[3]);
                Assert.Same(row, rig.Editor.EditorRows[4]);
            }, fill: EndThenTop);
        }

        [Theory]
        [InlineData("Length")]
        [InlineData("Pile")]
        public void PastedRowChangedInExcel_ItsKeptValueReachesNoRow(string changed)
        {
            With(rig =>
            {
                AddedInExcel(rig, null, 50);
                TableEditorRow row = PasteLengths(rig, 2, "50\r\n30\r\n31\r\n");
                rig.Type(3, "Length", "9");
                Application.DoEvents();
                rig.Store.SetCell(Piles.TableId, row.SheetRow, changed, changed == "Pile" ? T("K") : N(40));
                PasteEnds(rig);
                Assert.Equal(":31 A-01:12 A-02:14 :50 " + (changed == "Pile" ? "K:30" : ":40"), Lengths(rig));
                Assert.Empty(rig.Edits.Pending);
            }, fill: EndThenTop);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void PastedRowReplacedOrRenamedInExcel_ItsKeptValueIsRefusedInWords(bool replaced)
        {
            With(rig =>
            {
                TableEditorRow row = PasteHalfWritten(rig);
                rig.Type(2, "Length", "9");
                rig.Gate.FailInserts = WriteOutcome.Busy;
                Application.DoEvents();
                rig.Store.SetCell(Piles.TableId, row.SheetRow, "Pile", T("Z"));
                if (replaced) rig.Store.SetCell(Piles.TableId, row.SheetRow, "Length", N(60));
                ReadAgain(rig);
                PasteEnds(rig);
                double held = replaced ? 60 : 30;
                Assert.Equal("C-06:31 A-01:12 A-02:14 Z:" + held, Lengths(rig));
                DataGridViewCell cell = rig.Editor.Rows[3].Cells["Length"];
                Assert.Equal(N(held), cell.Value);
                Assert.Equal("Error: This row changed in Excel before your value reached it, so the value was not saved. Look at the row and type it again.", cell.ErrorText);
                Assert.NotEqual("Waiting for Excel", cell.ToolTipText);
            }, fill: EndThenTop);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void PastedRowDeletedInExcel_ThePasteStillEnds(bool anotherFollows)
        {
            With(rig =>
            {
                TableEditorRow row = PasteHalfWritten(rig);
                rig.Type(2, "Length", "9");
                rig.Gate.FailInserts = WriteOutcome.Busy;
                Application.DoEvents();
                rig.Store.DeleteRows(Piles, new[] { new RowRef(row.Key, row.SheetRow) });
                ReadAgain(rig);
                if (anotherFollows) AddedInExcel(rig, "Z", 60);
                PasteEnds(rig);
                Assert.Equal("C-06:31 A-01:12 A-02:14" + (anotherFollows ? " Z:60" : string.Empty), Lengths(rig));
                Assert.DoesNotContain(row, rig.Editor.EditorRows);
            }, fill: EndThenTop);
        }

        [Fact]
        public void PastedRowNamedAgainAfterItsRead_KeepsItsKeptValue()
        {
            With(rig =>
            {
                TableEditorRow row = PasteHalfWritten(rig);
                rig.Type(2, "Length", "9");
                rig.Type(2, "Pile", "C-09");
                rig.Gate.FailInserts = WriteOutcome.Busy;
                Application.DoEvents();
                rig.Type(rig.IndexOf(row), "Pile", "C-10");
                PasteEnds(rig);
                Assert.Equal("C-06:31 A-01:12 A-02:14 C-10:9", Lengths(rig));
            }, fill: EndThenTop);
        }

        [Fact]
        public void PastedRowMovedDownInExcel_KeepsItsKeptValue()
        {
            With(rig =>
            {
                TableEditorRow row = PasteHalfWritten(rig);
                rig.Type(2, "Length", "9");
                rig.Gate.FailInserts = WriteOutcome.Busy;
                Application.DoEvents();
                rig.Store.InsertRows(Piles, 0, new[] { (IReadOnlyDictionary<string, CellValue>)new Dictionary<string, CellValue>(TableHeaders.Comparer) { ["Pile"] = T("N"), ["Length"] = N(8) } });
                ReadAgain(rig);
                PasteEnds(rig);
                Assert.Contains("C-05:9", Lengths(rig).Split(' '));
                Assert.Same(row, rig.Editor.EditorRows.Single(r => r.Key == "C-05"));
            }, fill: EndThenTop);
        }

        // The owner's calls, in the order they come.
        private sealed class Told : ITableStepsOwner
        {
            public readonly List<string> All = new List<string>();

            public void CellWaits(TableEditorRow row, string header) => All.Add("cell waits");

            public void CellEnded(TableEditorRow row, string header) => All.Add("cell ended");

            public void CellRefused(TableEditorRow row, string header, CellValue held, string words) => All.Add("cell refused");

            public bool Has(TableEditorRow row) => false;

            public void FillRow(TableEditorRow row, IReadOnlyDictionary<string, CellValue> values) { }

            public void RowWaits(TableEditorRow row, RowPending pending) { }

            public bool RowAdded(TableEditorRow row, RowRef at) => false;

            public void RowLeft(TableEditorRow row) { }

            public void InsertRefused(TableEditorRow row, string words) { }

            public void DeleteRefused(TableEditorRow row, string words) { }

            public void StepRefused(EditTicket ticket) => All.Add("step refused");

            public void StepAnswered(EditTicket ticket, TableStep step, string words) => All.Add("step answered");

            public void StepDropped(TableStep step) => All.Add("step dropped");
        }

        [Theory]
        [InlineData("written", "cell ended, step answered")]
        [InlineData("waits", "cell waits, step answered")]
        [InlineData("refused", "step refused, cell refused, step answered")]
        [InlineData("throws", "step dropped, cell ended")]
        public void TableSteps_TellsTheStepAndItsCellsInOrder(string how, string told)
        {
            With(rig =>
            {
                var owner = new Told();
                using (var steps = new TableSteps(rig.Edits, Piles, owner, null, action => { }))
                {
                    var step = new TableStep("Edit");
                    steps.Set(step, new CellEdit(rig.Editor.EditorRows[0], "Length", N(12), N(20)));
                    if (how == "waits") rig.Store.FailNext(WriteOutcome.Busy);
                    if (how == "refused") rig.Edits.ReadOnly = true;
                    rig.Gate.ThrowNext = how == "throws";
                    if (how == "throws") Assert.Throws<InvalidOperationException>(() => steps.Send(step));
                    else steps.Send(step);
                    Assert.Equal(told, string.Join(", ", owner.All));
                }
            }, attach: false);
        }

        [Fact]
        public void RowWithoutANameStillToWrite_TakesNoRowExcelsUserTyped()
        {
            With(rig =>
            {
                rig.Store.FailNext(WriteOutcome.Busy);
                rig.View.AddRow();
                rig.Type(2, "Length", "30");
                rig.Type(2, "Pile", "K");
                AddedInExcel(rig, null, 30);
                Assert.Equal(0, rig.Edits.RetryPending());
                Application.DoEvents();
                Application.DoEvents();
                Assert.Equal(new[] { "", "K" }, rig.Stored.Rows.Skip(2).Select(r => r.Key));
            });
        }

        [Fact]
        public void KeptValueOfARowDeletedMeanwhile_ReachesNoOther()
        {
            With(rig =>
            {
                rig.Store.FailNext(WriteOutcome.Busy);
                rig.View.AddRow();
                rig.Type(2, "Length", "1");
                rig.Type(2, "Length", "77");
                AddedInExcel(rig, null, 60);
                TableEditorRow row = rig.Editor.EditorRows.Single(r => r["Length"] == N(77));
                Assert.Equal(0, rig.Edits.RetryPending());
                Assert.True(rig.Editor.PrepareMenu(rig.IndexOf(row)));
                rig.Editor.RowMenu.Items[0].PerformClick();
                Application.DoEvents();
                Application.DoEvents();
                Assert.Equal(new[] { N(60) }, rig.Stored.Rows.Skip(2).Select(r => r["Length"]));
            });
        }

        [Fact]
        public void TwoKeptValues_TheStoreThrowsOnTheFirst_TheSecondStillGoes()
        {
            With(rig =>
            {
                rig.Store.FailNext(WriteOutcome.Busy, 2);
                rig.View.AddRow();
                rig.Type(2, "Pile", "C-01");
                rig.View.AddRow();
                rig.Type(3, "Pile", "C-02");
                rig.Type(2, "Length", "5");
                rig.Type(3, "Length", "6");
                Assert.Equal(0, rig.Edits.RetryPending());
                rig.Gate.ThrowNext = true;
                var thrown = 0;
                System.Threading.ThreadExceptionEventHandler count = (s, e) => thrown++;
                Application.ThreadException += count;
                try
                {
                    Application.DoEvents();
                    Application.DoEvents();
                }
                finally
                {
                    Application.ThreadException -= count;
                }
                Assert.Equal(1, thrown);
                Assert.True(rig.Stored.Rows[2]["Length"].IsBlank);
                Assert.Equal(N(6), rig.Stored.Rows[3]["Length"]);
                Assert.NotEqual("Waiting for Excel", rig.Editor.Rows[2].Cells["Length"].ToolTipText);
                Assert.NotEqual("Waiting for Excel", rig.Editor.Rows[3].Cells["Length"].ToolTipText);
            });
        }

        [Fact]
        public void PastedRowWithoutAName_NamedBeforeItsRead_StandsOnce()
        {
            With(rig =>
            {
                rig.Gate.InsertsBeforeFail = 1;
                rig.Editor.CurrentCell = rig.Editor.Rows[1].Cells["Pile"];
                Assert.True(rig.Editor.PasteText("A-02\t14\r\n\t30\r\nC-06\t31\r\n"));
                Assert.Single(rig.Edits.Pending);
                TableEditorRow row = rig.Editor.EditorRows[2];
                rig.Type(2, "Pile", "C-09");
                rig.Gate.FailInserts = WriteOutcome.Busy;
                Application.DoEvents();
                Assert.Equal(4, rig.Editor.EditorRows.Count);
                Assert.Same(row, rig.Editor.EditorRows[2]);
                PasteEnds(rig);
                Assert.Equal(new[] { "C-06", "A-01", "A-02", "C-09" }, rig.Stored.Rows.Select(r => r.Key));
            }, fill: EndThenTop);
        }

        [Fact]
        public void NameTypedInAPastedRowBeforeItsRead_LeavesTheRowOnce()
        {
            With(rig =>
            {
                TableEditorRow row = PasteHalfWritten(rig);
                rig.Type(2, "Pile", "C-09");
                rig.Gate.FailInserts = WriteOutcome.Busy;
                Application.DoEvents();
                Assert.Equal(new[] { "A-01", "A-02", "C-09", "C-06" }, rig.Editor.EditorRows.Select(r => r["Pile"].ToString()));
                Assert.Same(row, rig.Editor.EditorRows[2]);

                PasteEnds(rig);
                Assert.Equal(new[] { "C-06", "A-01", "A-02", "C-09" }, rig.Stored.Rows.Select(r => r.Key));
                Assert.Equal(new[] { "C-06", "A-01", "A-02", "C-09" }, rig.Editor.EditorRows.Select(r => r.Key));
            }, fill: EndThenTop);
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
