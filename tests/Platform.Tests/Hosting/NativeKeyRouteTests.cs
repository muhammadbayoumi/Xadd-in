using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.window.core;
using mbiXaddin.PlatformBridge;
using Oxygen.Tokens;
using Platform.Tests.Editing;
using Platform.Tests.Window;
using Xunit;

namespace Platform.Tests.Hosting
{
    /// <summary>
    /// #1332: the shell window is modeless on Excel's thread, and Excel's loop keeps every keystroke it pumps for itself,
    /// so a digit typed into a focused cell went to the worksheet cell behind the window. <see cref="PumpLikeExcel"/> is
    /// that loop: it dispatches every message but the keys, which it keeps. A window on it gets its keys only through
    /// <see cref="NativeKeyRoute"/>, which the shell window holds while it is active. Keys are posted to the thread's
    /// focused window, as Windows posts a typed key, and a typed key is WM_KEYDOWN: its WM_CHAR is TranslateMessage's.
    /// They run alone (<see cref="ActiveWindowTests"/>): a key sent after another test's window took the activation goes to
    /// Excel's loop, by design (#1632).
    /// </summary>
    [Collection(ActiveWindowTests.Name)]
    public class NativeKeyRouteTests
    {
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_KEYUP = 0x0101;
        private const int WM_CHAR = 0x0102;
        private const int WM_KEYFIRST = 0x0100;
        private const int WM_KEYLAST = 0x0109;
        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_LBUTTONUP = 0x0202;
        private const int MK_LBUTTON = 0x0001;
        private const int PM_NOREMOVE = 0;
        private const int PM_REMOVE = 1;

        private static readonly TableSchema Piles = new TableSchema("piles", "Piles", new[] { "Pile" }, new[]
        {
            new ColumnSpec("Pile", ColumnType.Text, true),
            new ColumnSpec("Length", ColumnType.Number, false),
        }, new TableSheetLayout("Piles"));

        // A cell's editor: its text, the keys WinForms' pre-processing showed it (ProcessCmdKey runs only there), the keys
        // dispatched to it, and F2, which its ProcessCmdKey handles, so F2 must never be dispatched too.
        private sealed class Cell : TextBox
        {
            public readonly List<Keys> Commands = new List<Keys>();
            public readonly List<Keys> Dispatched = new List<Keys>();
            public bool ThrowOnF3;

            protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
            {
                Commands.Add(keyData);
                if (keyData == Keys.F3 && ThrowOnF3) throw new InvalidOperationException("F3 failed");
                if (keyData == Keys.F2) return true;
                return base.ProcessCmdKey(ref msg, keyData);
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                Dispatched.Add(e.KeyCode);
                base.OnKeyDown(e);
            }
        }

        /// <summary>A shell window on the real route, owned by a form standing in for Excel, with a cell two panels deep.</summary>
        private static void WithShell(Action<Form, ShellWindow, Cell> act)
        {
            Sta.Run(() =>
            {
                using (var owner = new Form { ShowInTaskbar = false })
                using (var window = new ShellWindow(NativeShellWindowApi.Instance, owner.Handle, 300, 200))
                {
                    var cell = new Cell { Dock = DockStyle.Top };
                    var inner = new Panel { Dock = DockStyle.Fill };
                    inner.Controls.Add(cell);
                    var outer = new Panel();
                    outer.Controls.Add(inner);
                    window.SetContent(outer);
                    owner.Show();
                    window.ShowOwned();
                    PumpLikeExcel();
                    cell.Focus();
                    Assert.Equal(cell.Handle, GetFocus());
                    act(owner, window, cell);
                }
            });
        }

        [Fact]
        public void Without_a_route_the_host_loop_takes_the_keys_typed_into_a_modeless_window()
        {
            // The symptom as it was: the keys never reach the focused box, the host's loop has them.
            Sta.Run(() =>
            {
                using (var owner = new Form { ShowInTaskbar = false })
                using (var window = new Form { ShowInTaskbar = false })
                {
                    var cell = new Cell();
                    window.Controls.Add(cell);
                    window.Show(owner);
                    cell.Focus();

                    List<int> taken = Type("15");

                    Assert.Equal(string.Empty, cell.Text);
                    Assert.Contains(WM_KEYDOWN, taken);
                }
            });
        }

        [Fact]
        public void A_shell_window_gets_the_keys_typed_into_a_cell_nested_in_it()
        {
            WithShell((owner, window, cell) =>
            {
                List<int> taken = Type("15");
                taken.AddRange(Press(Keys.Enter));

                Assert.Equal("15", cell.Text);
                Assert.Contains(Keys.Enter, cell.Commands);
                Assert.Empty(taken);
            });
        }

        [Fact]
        public void A_key_its_ProcessCmdKey_handled_is_not_dispatched_too()
        {
            WithShell((owner, window, cell) =>
            {
                Assert.Empty(Press(Keys.F2));
                Assert.Empty(Press(Keys.F4));

                Assert.Contains(Keys.F2, cell.Commands);
                Assert.DoesNotContain(Keys.F2, cell.Dispatched);
                Assert.Contains(Keys.F4, cell.Dispatched);
            });
        }

        [Fact]
        public void Keys_aimed_at_the_owner_stay_with_the_host_loop()
        {
            // Excel's own keys still work while Excel is active: a key to the owner is left to its loop untouched.
            WithShell((owner, window, cell) =>
            {
                Post(owner.Handle, WM_KEYDOWN, '7');
                Post(owner.Handle, WM_CHAR, '7');
                List<int> taken = PumpLikeExcel();

                Assert.Equal(new[] { WM_KEYDOWN, WM_CHAR }, taken);
            });
        }

        [Fact]
        public void A_deactivated_shell_window_leaves_its_keys_to_the_loop_until_it_is_active_again()
        {
            WithShell((owner, window, cell) =>
            {
                Assert.True(window.ContainsFocus);
                owner.Activate();
                PumpLikeExcel();
                Assert.False(window.ContainsFocus);

                // Typed at the window's own cell while Excel is active: Excel's loop keeps it, as before #1332.
                Post(cell.Handle, WM_KEYDOWN, (int)Keys.D3);
                List<int> taken = PumpLikeExcel();
                Assert.Equal(string.Empty, cell.Text);
                Assert.Contains(WM_KEYDOWN, taken);

                window.Activate();
                PumpLikeExcel();
                cell.Focus();
                Assert.Empty(Type("4"));
                Assert.Equal("4", cell.Text);
            });
        }

        [Fact]
        public void A_disposed_route_hands_the_same_window_back_to_the_loop()
        {
            Sta.Run(() =>
            {
                using (var window = new Form { ShowInTaskbar = false })
                {
                    var cell = new Cell();
                    window.Controls.Add(cell);
                    window.Show();
                    cell.Focus();
                    var route = new NativeKeyRoute(window);
                    Assert.True(route.IsRouting);
                    Assert.Empty(Type("1"));
                    Assert.Equal("1", cell.Text);

                    route.Dispose();
                    Assert.False(route.IsRouting);
                    route.Dispose();

                    List<int> taken = Type("2");
                    Assert.Equal("1", cell.Text);
                    Assert.Contains(WM_KEYDOWN, taken);
                }
            });
            Assert.Throws<ArgumentNullException>(() => new NativeKeyRoute(null));
        }

        [Fact]
        public void A_key_that_throws_is_reported_and_never_reaches_Windows()
        {
            var reports = new List<string>();
            Action<string, Exception> before = NativeKeyRoute.Failed;
            try
            {
                NativeKeyRoute.Failed = (message, ex) => reports.Add(ex.Message);
                WithShell((owner, window, cell) =>
                {
                    cell.ThrowOnF3 = true;
                    Assert.Empty(Press(Keys.F3));
                    Assert.Equal(new[] { "F3 failed" }, reports);

                    // A reporter that throws is itself caught: the loop goes on, and the next key arrives.
                    NativeKeyRoute.Failed = (message, ex) => { throw new InvalidOperationException("reporter"); };
                    Assert.Empty(Press(Keys.F3));
                    Assert.Empty(Type("5"));
                    Assert.Equal("5", cell.Text);
                });
            }
            finally
            {
                NativeKeyRoute.Failed = before;
            }
        }

        [Fact]
        public void A_route_left_live_in_an_unloaded_domain_is_unhooked_with_it()
        {
            // Before the fix the test host crashed here with AppDomainUnloadedException (#1337, risk SHOULD-2).
            Sta.Run(() =>
            {
                AppDomain child = AppDomain.CreateDomain("route-unload", null, AppDomain.CurrentDomain.SetupInformation);
                child.DoCallBack(LeakARoute);
                AppDomain.Unload(child);

                using (var window = new Form { ShowInTaskbar = false })
                {
                    var cell = new Cell();
                    window.Controls.Add(cell);
                    window.Show();
                    cell.Focus();
                    Assert.Contains(WM_KEYDOWN, Type("9"));
                }
            });
        }

        private static void LeakARoute()
        {
            var window = new Form { ShowInTaskbar = false };
            IntPtr unused = window.Handle;
            GC.KeepAlive(new NativeKeyRoute(window));
        }

        [Fact]
        public void Digits_typed_into_a_clicked_table_cell_reach_the_table_on_Enter()
        {
            // The owner's case (#1332): click a cell of a table in the shell window, type 1500, press Enter.
            Sta.Run(() =>
            {
                var store = new InMemoryTableStore(TextHasher.Instance);
                store.Add(Piles.TableId, Piles.DefaultName, TableSheetLayout.HeaderRow, Piles.Columns.Select(c => c.Header).ToArray(), new[]
                {
                    new[] { CellValue.FromText("A-01"), CellValue.FromNumber(12) },
                    new[] { CellValue.FromText("A-02"), CellValue.FromNumber(14) },
                });
                var edits = new EditService(new[] { Piles }, new GateStore(store), TextHasher.Instance);
                edits.Reload();

                using (var owner = new Form { ShowInTaskbar = false })
                using (var viewWindow = new ShellWindow(new FakeShellWindowApi(), owner.Handle, 600, 400))
                using (var view = new WindowView(viewWindow, WindowTheme.From(PackRegistry.ClayLight), new DrawnFrameTests.FakeApi(), new ControlThemes()))
                using (var window = new ShellWindow(NativeShellWindowApi.Instance, owner.Handle, 600, 400) { Size = new Size(900, 500) })
                {
                    IntPtr unused = viewWindow.Handle;
                    TableView table = view.CreateTable(Piles);
                    table.Dock = DockStyle.Fill;
                    var page = new Panel();
                    page.Controls.Add(table);
                    window.SetContent(page);
                    table.Bind(edits.Current.Tables[Piles.TableId]);
                    using (TableEdits.Attach(table, edits, Piles.TableId))
                    {
                        owner.Show();
                        window.ShowOwned();
                        PumpLikeExcel();

                        TableEditor grid = table.Editor;
                        Rectangle length = grid.GetCellDisplayRectangle(grid.Columns["Length"].Index, 0, false);
                        Assert.False(length.IsEmpty);
                        IntPtr at = (IntPtr)(((length.Y + length.Height / 2) << 16) | (length.X + length.Width / 2));
                        PostMessage(grid.Handle, WM_LBUTTONDOWN, (IntPtr)MK_LBUTTON, at);
                        PostMessage(grid.Handle, WM_LBUTTONUP, IntPtr.Zero, at);
                        PumpLikeExcel();
                        Assert.Equal(0, grid.CurrentCell.RowIndex);
                        Assert.Equal("Length", grid.Columns[grid.CurrentCell.ColumnIndex].Name);
                        Assert.True(grid.ContainsFocus);

                        List<int> taken = Type("1500");
                        Assert.True(grid.IsCurrentCellInEditMode);
                        Assert.Equal("1500", grid.EditingControl.Text);
                        taken.AddRange(Press(Keys.Enter));

                        Assert.Empty(taken);
                        Assert.False(grid.IsCurrentCellInEditMode);
                        Assert.Equal(CellValue.FromNumber(1500), store.Read(Piles).Snapshot.Rows[0]["Length"]);
                        Assert.Equal(CellValue.FromNumber(14), store.Read(Piles).Snapshot.Rows[1]["Length"]);
                    }
                }
            });
        }

        [Fact]
        public void Keys_typed_after_Add_go_to_the_new_row()
        {
            // #1357 fault 2: the new row's first cell showed selected after Add, but the keys went to the Add button. The pile
            // typed was lost, Tab moved into the grid's first cell, and Enter pressed Add again (fault 3's second row).
            WithTableInShell(TwoPiles(), (owner, window, table, store) =>
            {
                table.SetAdd("Add pile");
                table.ShowNewRowLine = true;
                PumpLikeExcel();
                Assert.Equal(3, table.Editor.RowCount);

                Click(table.AddButton);
                Assert.Equal(4, table.Editor.RowCount);
                Assert.True(table.Editor.ContainsFocus);

                List<int> taken = Type("7");
                taken.AddRange(Press(Keys.Enter));

                Assert.Empty(taken);
                IReadOnlyList<RowSnapshot> rows = store.Read(Piles).Snapshot.Rows;
                Assert.Equal(3, rows.Count);
                Assert.Equal(CellValue.FromText("7"), rows[2]["Pile"]);
                // The written row, and one «*» row after it: Enter added none.
                Assert.Equal(4, table.Editor.RowCount);
            });
        }

        [Fact]
        public void The_only_Add_above_an_empty_table_adds_one_row_and_Enter_after_it_adds_none()
        {
            // #1887: the caption now owns the only Add on an empty RebarX table. Click it through the host's loop.
            WithTableInShell(new CellValue[0][], (owner, window, table, store) =>
            {
                table.SetAdd("Add pile");
                table.ShowNewRowLine = true;
                table.SetEmpty("No piles yet.", null, null);
                PumpLikeExcel();
                Assert.True(table.ShowsEmpty);
                Assert.Equal(1, table.Editor.RowCount);
                Button add = Descendants(table).OfType<Button>().Single(b => b.Visible && b.Text == "Add pile");
                Assert.Same(table.AddButton, add);
                Click(add);
                AssertAddedOnce(table, store);
            });
        }

        [Fact]
        public void Space_on_an_empty_state_action_adds_one_row_and_Enter_after_it_adds_none()
        {
            // Other pages can still put an action inside the empty state. When that button hides, the
            // next key must go to the grid, even if the button itself held the keyboard (#1357).
            WithTableInShell(new CellValue[0][], (owner, window, table, store) =>
            {
                table.ShowNewRowLine = true;
                table.SetEmpty("No piles yet.", null, new PageAction("piles.add", "Add pile", null, new ButtonAction(table.AddRow, () => table.CanAddRow)));
                PumpLikeExcel();
                Assert.True(table.ShowsEmpty);
                Button add = Descendants(table.EmptyStateControl).OfType<Button>().Single(b => b.Text == "Add pile");

                Assert.True(add.Focus());
                Assert.Empty(Press(Keys.Space));
                AssertAddedOnce(table, store);
            });
        }

        private static void AssertAddedOnce(TableView table, InMemoryTableStore store)
        {
            Assert.False(table.ShowsEmpty);
            Assert.Equal(2, table.Editor.RowCount);
            Assert.True(table.Editor.ContainsFocus);
            Assert.Empty(Press(Keys.Enter));
            Assert.Equal(2, table.Editor.RowCount);
            Assert.Empty(store.Read(Piles).Snapshot.Rows);
        }

        [Fact]
        public void An_Add_made_while_Excel_is_active_takes_no_focus_from_it()
        {
            // AddRow selects the grid and never focuses it: Windows' SetFocus would activate the window, and take the focus
            // from Excel. The grid takes the keys once the window is active again.
            WithTableInShell(TwoPiles(), (owner, window, table, store) =>
            {
                owner.Activate();
                PumpLikeExcel();
                Assert.False(window.ContainsFocus);

                table.AddRow();
                PumpLikeExcel();
                Assert.Equal(3, table.Editor.RowCount);
                Assert.False(window.ContainsFocus);

                window.Activate();
                PumpLikeExcel();
                Assert.True(table.Editor.ContainsFocus);
            });
        }

        [Fact]
        public void Each_value_typed_after_Tab_lands_in_its_own_cell()
        {
            // #1389 (#1357 fault c): Windows' Tab stopped on the × after the key and on derived columns, so the value typed
            // next was lost there. Tab now moves only between cells that take input.
            WithTableInShell(TwoPiles(), (owner, window, table, store) =>
            {
                table.SetAdd("Add pile");
                table.ShowNewRowLine = true;
                PumpLikeExcel();
                Click(table.AddButton);
                TableEditor grid = table.Editor;

                List<int> taken = Type("7");
                taken.AddRange(Press(Keys.Tab));
                Assert.Equal("Length", grid.Columns[grid.CurrentCell.ColumnIndex].Name);
                taken.AddRange(Type("1500"));
                taken.AddRange(Press(Keys.Tab));
                // Past the derived column, onto the next row's first cell that takes input: the «*» row's Pile.
                Assert.Equal("Pile", grid.Columns[grid.CurrentCell.ColumnIndex].Name);
                Assert.Equal(3, grid.CurrentCell.RowIndex);

                Assert.Empty(taken);
                IReadOnlyList<RowSnapshot> rows = store.Read(Piles).Snapshot.Rows;
                Assert.Equal(3, rows.Count);
                Assert.Equal(CellValue.FromText("7"), rows[2]["Pile"]);
                Assert.Equal(CellValue.FromNumber(1500), rows[2]["Length"]);
            }, table => table.AddDerived(Twice()));
        }

        [Fact]
        public void Shift_Tab_goes_back_the_same_way()
        {
            WithTableInShell(TwoPiles(), (owner, window, table, store) =>
            {
                TableEditor grid = table.Editor;
                ClickCell(grid, 1, "Pile");
                // The click pumps the owner's messages too. The native route belongs to the active shell.
                window.Activate();
                Assert.True(grid.ContainsFocus);
                Assert.Empty(PressWithShift(Keys.Tab));
                // Back past the derived column and the row's end, onto the row above's Length.
                Assert.Equal(0, grid.CurrentCell.RowIndex);
                Assert.Equal("Length", grid.Columns[grid.CurrentCell.ColumnIndex].Name);
                window.Activate();
                Assert.True(grid.ContainsFocus);
                Assert.Empty(PressWithShift(Keys.Tab));
                // Back past the × after the key.
                Assert.Equal("Pile", grid.Columns[grid.CurrentCell.ColumnIndex].Name);
            }, table => table.AddDerived(Twice()));
        }

        [Fact]
        public void Tab_moves_on_when_no_cell_is_edited()
        {
            // After Add the new row's first cell is current and not edited: Tab goes past the × to Length.
            WithTableInShell(TwoPiles(), (owner, window, table, store) =>
            {
                table.SetAdd("Add pile");
                PumpLikeExcel();
                Click(table.AddButton);
                TableEditor grid = table.Editor;
                Assert.False(grid.IsCurrentCellInEditMode);
                Assert.Empty(Press(Keys.Tab));
                Assert.Equal("Length", grid.Columns[grid.CurrentCell.ColumnIndex].Name);
            }, table => table.AddDerived(Twice()));
        }

        /// <summary>
        /// Every keyboard layout this computer has loaded, by its handle: the letter a key types depends on it. No test
        /// loads another, which would add it to the user's own list.
        /// </summary>
        public static IEnumerable<object[]> LoadedLayouts() =>
            InputLanguage.InstalledInputLanguages.Cast<InputLanguage>().Select(l => new object[] { l.Handle.ToString("X8") });

        [Theory]
        [MemberData(nameof(LoadedLayouts))]
        public void A_refused_value_keeps_the_cell_on_Tab(string layout)
        {
            // #1401's gate, MUST-1: Tab runs the check the grid's own Tab runs, so a value it refuses stays in its cell.
            WithTableInShell(TwoPiles(), (owner, window, table, store) =>
            {
                // On this test's own thread alone, which ends with the test (#1736, #1865).
                InputLanguage.CurrentInputLanguage = InputLanguage.InstalledInputLanguages.Cast<InputLanguage>().Single(l => l.Handle.ToString("X8") == layout);
                table.SetAdd("Add pile");
                PumpLikeExcel();
                Click(table.AddButton);
                TableEditor grid = table.Editor;
                List<int> taken = Type("7");
                taken.AddRange(Press(Keys.Tab));
                taken.AddRange(Type("1A"));
                // The letter on that key depends on the keyboard layout. Tab must keep exactly what was typed.
                string refused = grid.EditingControl.Text;
                Assert.Matches(@"^1\p{L}$", refused);
                taken.AddRange(Press(Keys.Tab));
                Assert.Empty(taken);
                Assert.Equal("Length", grid.Columns[grid.CurrentCell.ColumnIndex].Name);
                Assert.True(grid.IsCurrentCellInEditMode);
                Assert.Equal(refused, grid.EditingControl.Text);
            }, table => table.AddDerived(Twice()));
        }

        [Fact]
        public void Tab_from_the_last_cell_that_takes_input_leaves_the_grid()
        {
            // #1401's gate, SHOULD-1: past the last row's Length lies only the derived column; Tab goes on to the window's
            // next control, the Add button, never onto the derived cell.
            WithTableInShell(TwoPiles(), (owner, window, table, store) =>
            {
                table.SetAdd("Add pile");
                PumpLikeExcel();
                TableEditor grid = table.Editor;
                ClickCell(grid, 1, "Length");
                Assert.Empty(Press(Keys.Tab));
                Assert.False(grid.ContainsFocus);
                Assert.NotEqual("Twice", grid.Columns[grid.CurrentCell.ColumnIndex].Name);
            }, table => table.AddDerived(Twice()));
        }

        [Fact]
        public void A_read_only_grid_keeps_todays_Tab()
        {
            // #1401's gate (requirements, SHOULD-2): with no cell that takes input, Windows' Tab moves as it did, to the next
            // cell on screen.
            WithTableInShell(TwoPiles(), (owner, window, table, store) =>
            {
                TableEditor grid = table.Editor;
                grid.SetReadOnly("The workbook is read-only.");
                ClickCell(grid, 0, "Pile");
                Assert.Empty(Press(Keys.Tab));
                Assert.Equal(grid.Columns["Pile"].DisplayIndex + 1, grid.Columns[grid.CurrentCell.ColumnIndex].DisplayIndex);
            });
        }

        [Theory]
        [InlineData("16", 0, 16)]
        [InlineData("25", 0, 25)]
        [InlineData("25", 1200, 25)]
        [InlineData("12", 1200, 12)]
        [InlineData("14", 0, 14)]
        [InlineData("28", 0, 28)]
        public void A_value_typed_in_a_list_cell_is_stored_as_typed_at_any_speed(string typed, int pause, int stored)
        {
            // #1718: Windows' fixed list took the nearest item: 14 stored 10, 28 stored 20, and 25 with a second between its
            // digits stored 20, all without a word. 14 and 28 are on no list: they are kept, with the list's warning.
            WithTableInShell(TwoPiles(), (owner, window, table, store) =>
            {
                TableEditor grid = table.Editor;
                ClickCell(grid, 0, "Length");
                foreach (char digit in typed)
                {
                    Assert.Empty(Type(digit.ToString()));
                    if (pause > 0) System.Threading.Thread.Sleep(pause);
                }
                Assert.Empty(Press(Keys.Enter));

                Assert.Equal(CellValue.FromNumber(stored), grid.Rows[0].Cells["Length"].Value);
                Assert.Equal(CellValue.FromNumber(14), grid.Rows[1].Cells["Length"].Value);
                bool listed = Bars.Contains(typed);
                Assert.Equal(listed ? string.Empty : "Warning: " + typed + " is not a bar size.", grid.Rows[0].Cells["Length"].ErrorText);
            }, table => table.SetList("Length", Bars, v => v + " is not a bar size."));
        }

        [Fact]
        public void A_value_typed_in_a_list_cell_is_kept_on_Tab_and_when_another_cell_is_clicked()
        {
            WithTableInShell(TwoPiles(), (owner, window, table, store) =>
            {
                TableEditor grid = table.Editor;
                ClickCell(grid, 0, "Length");
                Assert.Empty(Type("28"));
                Assert.Empty(Press(Keys.Tab));
                Assert.Equal(CellValue.FromNumber(28), grid.Rows[0].Cells["Length"].Value);

                ClickCell(grid, 1, "Length");
                Assert.Empty(Type("18"));
                ClickCell(grid, 0, "Pile");
                Assert.Equal(CellValue.FromNumber(18), grid.Rows[1].Cells["Length"].Value);
            }, table => table.SetList("Length", Bars, v => v + " is not a bar size."));
        }

        [Fact]
        public void A_list_cell_still_opens_its_list_by_key_and_takes_the_item_picked()
        {
            WithTableInShell(TwoPiles(), (owner, window, table, store) =>
            {
                TableEditor grid = table.Editor;
                ClickCell(grid, 0, "Length");
                Assert.Empty(Press(Keys.F4));
                var box = Assert.IsAssignableFrom<ComboBox>(grid.EditingControl);
                Assert.True(box.DroppedDown);
                Assert.Empty(Press(Keys.Down)); // from 12, the value held, to 16
                Press(Keys.Enter); // its character goes to the closed box, as Escape's does
                Assert.False(grid.IsCurrentCellInEditMode);
                Assert.Equal(1, grid.CurrentCell.RowIndex);
                Assert.Equal(CellValue.FromNumber(16), grid.Rows[0].Cells["Length"].Value);
            }, table => table.SetList("Length", Bars, v => v + " is not a bar size."));
        }

        [Fact]
        public void Escape_takes_back_what_was_typed_in_a_list_cell()
        {
            WithTableInShell(TwoPiles(), (owner, window, table, store) =>
            {
                TableEditor grid = table.Editor;
                ClickCell(grid, 0, "Length");
                Assert.Empty(Type("28"));
                Press(Keys.Escape); // the character Escape makes goes on to Excel once the box is closed, as for a text cell
                Assert.False(grid.IsCurrentCellInEditMode);
                Assert.Equal(CellValue.FromNumber(12), grid.Rows[0].Cells["Length"].Value);
            }, table => table.SetList("Length", Bars, v => v + " is not a bar size."));
        }

        [Theory]
        [InlineData("2", 2)] // Windows completed it to 20
        [InlineData("1", 1)]
        public void The_start_of_an_item_typed_in_a_list_cell_is_not_completed_to_it(string typed, int stored)
        {
            WithTableInShell(TwoPiles(), (owner, window, table, store) =>
            {
                TableEditor grid = table.Editor;
                ClickCell(grid, 0, "Length");
                Type(typed);
                Assert.Equal(typed, grid.EditingControl.Text);
                Press(Keys.Enter);
                Assert.Equal(CellValue.FromNumber(stored), grid.Rows[0].Cells["Length"].Value);
            }, table => table.SetList("Length", Bars, v => v + " is not a bar size."));
        }

        [Theory]
        [InlineData(Keys.Enter)]
        [InlineData(Keys.Tab)]
        [InlineData(Keys.F4)]
        [InlineData(Keys.None)] // another cell clicked
        public void A_value_off_the_list_outlives_the_list_opened_over_it(Keys close)
        {
            // With Windows' completion on, Enter on the open list emptied the box. Either half of the fix alone stops it.
            WithTableInShell(TwoPiles(), (owner, window, table, store) =>
            {
                TableEditor grid = table.Editor;
                ClickCell(grid, 0, "Length");
                Type("28");
                Press(Keys.F4);
                Assert.True(((ComboBox)grid.EditingControl).DroppedDown);
                if (close != Keys.None) Press(close);
                if (grid.IsCurrentCellInEditMode) ClickCell(grid, 1, "Pile");
                Assert.Equal(CellValue.FromNumber(28), grid.Rows[0].Cells["Length"].Value);
                Assert.Equal("Warning: 28 is not a bar size.", grid.Rows[0].Cells["Length"].ErrorText);
            }, table => table.SetList("Length", Bars, v => v + " is not a bar size."));
        }

        // #1788: Windows selects the text that equals an item as the list closes, so the next digit took its place: 1, then 2,
        // stored 2 and not 12.
        [Theory]
        [InlineData(Keys.F4)]
        [InlineData(Keys.Escape)]
        public void Typing_goes_on_after_the_list_was_opened_and_closed(Keys close)
        {
            WithTableInShell(TwoPiles(), (owner, window, table, store) =>
            {
                TableEditor grid = table.Editor;
                ClickCell(grid, 0, "Length");
                Type("1");
                Press(Keys.F4);
                Assert.True(((ComboBox)grid.EditingControl).DroppedDown);
                Press(close);
                Assert.False(((ComboBox)grid.EditingControl).DroppedDown);
                Type("2");
                Assert.Equal("12", grid.EditingControl.Text);
                Press(Keys.Enter);
                Assert.Equal(CellValue.FromNumber(12), grid.Rows[0].Cells["Length"].Value);
            }, table => table.SetList("Length", new[] { "1", "12", "20" }, v => v + " is not a bar size."));
        }

        // #1788: after a pick with the arrows the pointer moved the list's highlight, and Enter stored another item than it showed.
        [Fact]
        public void Enter_takes_the_item_the_open_list_shows_after_an_arrow_and_the_pointer()
        {
            WithTableInShell(TwoPiles(), (owner, window, table, store) =>
            {
                TableEditor grid = table.Editor;
                ClickCell(grid, 0, "Length");
                Type("28");
                Press(Keys.F4);
                Press(Keys.Down);
                var box = (ComboBox)grid.EditingControl;
                Assert.Equal("1", box.Text);
                // The pointer resting on an item highlights it, and leaves the box's text as it is.
                var info = new ComboInfo { Size = Marshal.SizeOf(typeof(ComboInfo)) };
                Assert.True(GetComboBoxInfo(box.Handle, ref info));
                SendMessage(info.List, 0x0186, (IntPtr)2, IntPtr.Zero); // LB_SETCURSEL
                Press(Keys.Enter);
                Assert.Equal(CellValue.FromNumber(20), grid.Rows[0].Cells["Length"].Value);
            }, table => table.SetList("Length", new[] { "1", "12", "20" }, v => v + " is not a bar size."));
        }

        [DllImport("user32.dll", EntryPoint = "SendMessageW")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr w, IntPtr l);

        [Fact]
        public void The_caret_keys_move_inside_the_text_of_a_list_cell_as_in_a_text_cell()
        {
            WithTableInShell(TwoPiles(), (owner, window, table, store) =>
            {
                TableEditor grid = table.Editor;
                ClickCell(grid, 0, "Length");
                Type("26");
                Press(Keys.Left);
                Press(Keys.Delete);
                Type("5");
                Assert.Equal("25", grid.EditingControl.Text);

                Press(Keys.Home);
                Type("1");
                Assert.Equal("125", grid.EditingControl.Text);
                Press(Keys.Right);
                Type("3");
                Assert.Equal("1235", grid.EditingControl.Text);
                Press(Keys.End);
                Type("4");
                Press(Keys.Enter);
                Assert.Equal(CellValue.FromNumber(12354), grid.Rows[0].Cells["Length"].Value);
            }, table => table.SetList("Length", Bars, v => v + " is not a bar size."));
        }

        [Fact]
        public void Clearing_a_list_cell_leaves_it_blank()
        {
            WithTableInShell(TwoPiles(), (owner, window, table, store) =>
            {
                TableEditor grid = table.Editor;
                ClickCell(grid, 0, "Length");
                Press(Keys.F2);
                Press(Keys.Back);
                Press(Keys.Back);
                Press(Keys.Enter);
                Assert.Equal(CellValue.Empty, grid.Rows[0].Cells["Length"].Value);
            }, table => table.SetList("Length", Bars, v => v + " is not a bar size."));
        }

        [Theory]
        [InlineData(new[] { Keys.D1, Keys.F4, Keys.Enter }, 1)]
        [InlineData(new[] { Keys.D1, Keys.F4, Keys.F4, Keys.Enter }, 1)]
        [InlineData(new[] { Keys.D1, Keys.F4, Keys.Tab }, 1)]
        [InlineData(new[] { Keys.D1, Keys.F4 }, 1)] // another cell clicked
        [InlineData(new[] { Keys.F4, Keys.D2, Keys.Enter }, 2)] // typed over the open list
        [InlineData(new[] { Keys.F4, Keys.D1, Keys.D6, Keys.Enter }, 16)]
        [InlineData(new[] { Keys.D1, Keys.F4, Keys.Down, Keys.Enter }, 10)] // picked: the list's first
        [InlineData(new[] { Keys.D1, Keys.F4, Keys.Down, Keys.Down, Keys.Enter }, 12)]
        [InlineData(new[] { Keys.D2, Keys.D8, Keys.Down, Keys.Enter }, 10)]
        [InlineData(new[] { Keys.F4, Keys.Down, Keys.D2, Keys.D5, Keys.Enter }, 25)] // picked, then typed over
        public void The_open_list_never_puts_its_nearest_item_over_the_text_typed(Keys[] keys, int stored)
        {
            // Windows selects the first item that starts with the text as the list opens and as it closes: 1 became 10.
            WithTableInShell(TwoPiles(), (owner, window, table, store) =>
            {
                TableEditor grid = table.Editor;
                ClickCell(grid, 0, "Length");
                foreach (Keys key in keys)
                {
                    Press(key);
                    if (key == Keys.F4) Assert.Equal(keys[0] == Keys.F4 ? "12" : "1", grid.EditingControl.Text);
                }
                if (grid.IsCurrentCellInEditMode) ClickCell(grid, 1, "Pile");
                Assert.Equal(CellValue.FromNumber(stored), grid.Rows[0].Cells["Length"].Value);
            }, table => table.SetList("Length", Bars, v => v + " is not a bar size."));
        }

        [Theory]
        [InlineData(2, false)]
        [InlineData(40, false)]
        [InlineData(40, true)]
        public void Wheel_after_Escape_scrolls_the_table_without_picking_an_item(int count, bool fixedChoices)
        {
            TableSchema schema = fixedChoices ? Plans : Piles;
            string column = fixedChoices ? "On key plan" : "Length";
            CellValue before = fixedChoices ? CellValue.FromText("No") : CellValue.FromNumber(12);
            var rows = Enumerable.Range(1, count).Select(i => new[] { CellValue.FromText("P" + i), before }).ToArray();
            WithTableInShell(rows, (owner, window, table, store) =>
            {
                TableEditor grid = table.Editor;
                ClickCell(grid, 0, column);
                Press(Keys.F4);
                var box = Assert.IsType<TableChoiceBox>(grid.EditingControl);
                Assert.True(box.DroppedDown);
                Press(Keys.Escape);
                Assert.False(box.DroppedDown);
                string text = box.Text;

                WheelDown(box);
                Assert.Equal(text, box.Text);
                if (count > 2 && SystemInformation.MouseWheelScrollLines != 0)
                    Assert.True(grid.FirstDisplayedScrollingRowIndex > 0);
                Press(Keys.Tab);
                Assert.Equal(before, grid.Rows[0].Cells[column].Value);
                Assert.Equal(before, store.Read(schema).Snapshot.Rows[0][column]);
            }, table =>
            {
                if (!fixedChoices) table.SetList(column, Bars, v => v + " is not a bar size.");
            }, schema);
        }

        [Fact]
        public void Wheel_keeps_the_bar_size_being_typed_and_Tab_stores_it()
        {
            WithTableInShell(TwoPiles(), (owner, window, table, store) =>
            {
                TableEditor grid = table.Editor;
                ClickCell(grid, 0, "Length");
                Type("28");
                var box = Assert.IsType<TableChoiceBox>(grid.EditingControl);
                Assert.False(box.DroppedDown);
                WheelDown(box);
                Assert.Equal("28", box.Text);
                Press(Keys.Tab);
                Assert.Equal(CellValue.FromNumber(28), store.Read(Piles).Snapshot.Rows[0]["Length"]);
            }, table => table.SetList("Length", Bars, v => v + " is not a bar size."));
        }

        private static void WheelDown(ComboBox box)
        {
            const int WM_MOUSEWHEEL = 0x020A;
            Point p = box.PointToScreen(new Point(5, 5));
            Assert.True(PostMessage(box.Handle, WM_MOUSEWHEEL, (IntPtr)(-120 << 16), (IntPtr)((p.Y << 16) | (p.X & 0xffff))));
            PumpLikeExcel();
        }

        [Theory]
        [InlineData(new[] { Keys.F4, Keys.Down }, "12")] // an item chosen in the list, then cancelled
        [InlineData(new[] { Keys.F4 }, "12")]
        [InlineData(new[] { Keys.F4, Keys.D2, Keys.D5 }, "12")] // typed over the open list
        [InlineData(new[] { Keys.D2, Keys.D8, Keys.F4 }, "28")]
        [InlineData(new[] { Keys.D1, Keys.F4, Keys.Down, Keys.Down }, "1")]
        public void Escape_closes_the_open_list_and_takes_back_what_was_chosen_in_it(Keys[] keys, string before)
        {
            foreach (bool second in new[] { true, false })
            {
                WithTableInShell(TwoPiles(), (owner, window, table, store) =>
                {
                    TableEditor grid = table.Editor;
                    ClickCell(grid, 0, "Length");
                    foreach (Keys key in keys) Press(key);
                    var box = (ComboBox)grid.EditingControl;
                    Assert.True(box.DroppedDown);

                    Press(Keys.Escape);
                    Assert.False(box.DroppedDown);
                    Assert.True(grid.IsCurrentCellInEditMode);
                    Assert.Equal(before, box.Text);

                    if (second) Press(Keys.Escape); // the cell's own value comes back
                    else ClickCell(grid, 1, "Pile");
                    Assert.False(grid.IsCurrentCellInEditMode);
                    Assert.Equal(CellValue.FromNumber(second ? 12 : int.Parse(before)), grid.Rows[0].Cells["Length"].Value);
                }, table => table.SetList("Length", Bars, v => v + " is not a bar size."));
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_refused_value_corrected_and_left_by_Tab_loses_its_mark(bool list)
        {
            // #1732: the right value was stored, and the words about the wrong one stayed.
            WithTableInShell(TwoPiles(), (owner, window, table, store) =>
            {
                TableEditor grid = table.Editor;
                ClickCell(grid, 0, "Length");
                Type("9");
                Assert.True(PostMessage(GetFocus(), WM_CHAR, (IntPtr)'x', (IntPtr)1)); // a letter key's own depends on the keyboard's language
                PumpLikeExcel();
                Assert.Equal("9x", grid.EditingControl.Text);
                Press(Keys.Tab);
                Assert.True(grid.IsCurrentCellInEditMode);
                Assert.StartsWith("Error: ", grid.CurrentCell.ErrorText);

                Press(Keys.Back);
                Press(Keys.Back);
                Type("16");
                Press(Keys.Tab);
                Assert.Equal(CellValue.FromNumber(16), grid.Rows[0].Cells["Length"].Value);
                Assert.Equal(string.Empty, grid.Rows[0].Cells["Length"].ErrorText);
            }, table =>
            {
                if (list) table.SetList("Length", Bars, v => v + " is not a bar size.");
            });
        }

        [Theory]
        [InlineData(new[] { Keys.F2, Keys.Enter })]
        [InlineData(new[] { Keys.F4, Keys.Enter })]
        [InlineData(new[] { Keys.F4, Keys.Down, Keys.Escape })] // then another cell clicked
        [InlineData(new[] { Keys.F2, Keys.F4, Keys.F4, Keys.Tab })]
        public void A_value_that_begins_an_item_is_not_taken_for_the_item(Keys[] keys)
        {
            // 2 is off the list, as one typed in Excel; 20 begins with it.
            CellValue[][] rows = TwoPiles();
            rows[0][1] = CellValue.FromNumber(2);
            WithTableInShell(rows, (owner, window, table, store) =>
            {
                TableEditor grid = table.Editor;
                ClickCell(grid, 0, "Length");
                Press(keys[0]);
                Assert.Equal("2", grid.EditingControl.Text);
                foreach (Keys key in keys.Skip(1)) Press(key);
                if (grid.IsCurrentCellInEditMode) ClickCell(grid, 1, "Pile");
                Assert.Equal(CellValue.FromNumber(2), grid.Rows[0].Cells["Length"].Value);
            }, table => table.SetList("Length", Bars, v => v + " is not a bar size."));
        }

        [Theory]
        [InlineData(false, false)] // a text cell, to compare
        [InlineData(true, false)]
        [InlineData(true, true)]
        public void A_read_or_a_resize_between_two_digits_changes_neither_the_text_nor_the_caret(bool list, bool resize)
        {
            WithTableInShell(TwoPiles(), (owner, window, table, store) =>
            {
                TableEditor grid = table.Editor;
                ClickCell(grid, 0, "Length");
                Type("2");
                if (resize) window.Width += 200;
                else table.Bind(store.Read(Piles).Snapshot);
                PumpLikeExcel();
                Assert.Equal("2", grid.EditingControl.Text);
                Type("5");
                Press(Keys.Enter);
                Assert.Equal(CellValue.FromNumber(25), grid.Rows[0].Cells["Length"].Value);
            }, table =>
            {
                if (list) table.SetList("Length", Bars, v => v + " is not a bar size.");
            });
        }

        [Theory]
        [InlineData(false)] // a text cell, to compare
        [InlineData(true)]
        public void F2_puts_the_caret_after_the_value(bool list)
        {
            WithTableInShell(TwoPiles(), (owner, window, table, store) =>
            {
                TableEditor grid = table.Editor;
                ClickCell(grid, 0, "Length");
                Press(Keys.F2);
                Type("5");
                Press(Keys.Enter);
                Assert.Equal(CellValue.FromNumber(125), grid.Rows[0].Cells["Length"].Value);
            }, table =>
            {
                if (list) table.SetList("Length", Bars, v => v + " is not a bar size.");
            });
        }

        // A table with a choice column of its own.
        private static readonly TableSchema Plans = new TableSchema("plans", "Plans", new[] { "Pile" }, new[]
        {
            new ColumnSpec("Pile", ColumnType.Text, true),
            new ColumnSpec("On key plan", ColumnType.Choice, false, choices: new[] { "No", "Yes" }),
        }, new TableSheetLayout("Plans"));

        [Fact]
        public void A_choice_begun_and_refused_stays_as_typed_and_is_taken_once_it_is_whole()
        {
            // The refusal's mark takes room and narrows the box, and Windows then showed Yes over the y it refused.
            var rows = new[] { new[] { CellValue.FromText("A-01"), CellValue.FromText("No") }, new[] { CellValue.FromText("A-02"), CellValue.FromText("No") } };
            WithTableInShell(rows, (owner, window, table, store) =>
            {
                TableEditor grid = table.Editor;
                ClickCell(grid, 0, "On key plan");
                TypeText("Y");
                Press(Keys.Tab);
                Assert.True(grid.IsCurrentCellInEditMode);
                Assert.StartsWith("Error: ", grid.CurrentCell.ErrorText);
                Assert.Equal("Y", grid.EditingControl.Text);

                TypeText("es");
                Press(Keys.Tab);
                Assert.Equal(CellValue.FromText("Yes"), grid.Rows[0].Cells["On key plan"].Value);
                Assert.Equal(string.Empty, grid.Rows[0].Cells["On key plan"].ErrorText);
            }, schema: Plans);
        }

        // Characters as such: a letter key's own depends on the keyboard's language. The first opens the cell by F2 and clears it.
        private static void TypeText(string text)
        {
            if (!(Control.FromChildHandle(GetFocus()) is ComboBox))
            {
                Press(Keys.F2);
                ((ComboBox)Control.FromChildHandle(GetFocus())).SelectAll();
            }
            foreach (char c in text)
            {
                Assert.True(PostMessage(GetFocus(), WM_CHAR, (IntPtr)c, (IntPtr)1));
                PumpLikeExcel();
            }
        }

        [Fact]
        public void The_next_list_cell_opens_on_its_own_value_not_on_the_text_typed_before_it()
        {
            // Windows reuses one box for every list cell.
            WithTableInShell(TwoPiles(), (owner, window, table, store) =>
            {
                TableEditor grid = table.Editor;
                ClickCell(grid, 0, "Length");
                Type("28");
                Press(Keys.Enter);
                Assert.Equal(1, grid.CurrentCell.RowIndex);
                Press(Keys.F4);
                Assert.Equal("14", grid.EditingControl.Text);
                Press(Keys.Enter);
                Assert.Equal(CellValue.FromNumber(28), grid.Rows[0].Cells["Length"].Value);
                Assert.Equal(CellValue.FromNumber(14), grid.Rows[1].Cells["Length"].Value);
            }, table => table.SetList("Length", Bars, v => v + " is not a bar size."));
        }

        [Theory]
        [InlineData("")]
        [InlineData("1")]
        public void An_item_clicked_in_the_open_list_is_taken_whatever_was_typed(string typed)
        {
            WithTableInShell(TwoPiles(), (owner, window, table, store) =>
            {
                TableEditor grid = table.Editor;
                ClickCell(grid, 0, "Length");
                Type(typed);
                Press(Keys.F4);
                var box = (ComboBox)grid.EditingControl;
                var info = new ComboInfo { Size = Marshal.SizeOf(typeof(ComboInfo)) };
                Assert.True(GetComboBoxInfo(box.Handle, ref info));
                IntPtr at = (IntPtr)(((box.ItemHeight * 3 + box.ItemHeight / 2) << 16) | 10); // the fourth: 20
                Assert.True(PostMessage(info.List, WM_LBUTTONDOWN, (IntPtr)MK_LBUTTON, at));
                Assert.True(PostMessage(info.List, WM_LBUTTONUP, IntPtr.Zero, at));
                PumpLikeExcel();
                Assert.False(box.DroppedDown);
                Assert.Equal("20", box.Text);
                Press(Keys.Enter);
                Assert.Equal(CellValue.FromNumber(20), grid.Rows[0].Cells["Length"].Value);
                Assert.Equal(CellValue.FromNumber(20), store.Read(Piles).Snapshot.Rows[0]["Length"]);
            }, table => table.SetList("Length", Bars, v => v + " is not a bar size."));
        }

        [Theory]
        [InlineData(new Keys[0], new[] { Keys.Enter }, 20)] // the item the pointer is on is the one shown chosen
        [InlineData(new Keys[0], new[] { Keys.Escape, Keys.Enter }, 12)]
        [InlineData(new[] { Keys.D2, Keys.D8 }, new[] { Keys.Enter }, 28)] // typed: a pointer resting on the list picks nothing
        [InlineData(new[] { Keys.D2, Keys.D8 }, new[] { Keys.Enter }, 28, true)] // nor after a read opened the box again
        public void Enter_takes_the_item_the_pointer_is_on_unless_text_was_typed(Keys[] typed, Keys[] then, int stored, bool read = false)
        {
            WithTableInShell(TwoPiles(), (owner, window, table, store) =>
            {
                TableEditor grid = table.Editor;
                ClickCell(grid, 0, "Length");
                foreach (Keys key in typed) Press(key);
                if (read) table.Bind(store.Read(Piles).Snapshot);
                Press(Keys.F4);
                var box = (ComboBox)grid.EditingControl;
                var info = new ComboInfo { Size = Marshal.SizeOf(typeof(ComboInfo)) };
                Assert.True(GetComboBoxInfo(box.Handle, ref info));
                const int WM_MOUSEMOVE = 0x0200;
                PostMessage(info.List, WM_MOUSEMOVE, IntPtr.Zero, (IntPtr)((box.ItemHeight / 2 << 16) | 9));
                PostMessage(info.List, WM_MOUSEMOVE, IntPtr.Zero, (IntPtr)(((box.ItemHeight * 3 + box.ItemHeight / 2) << 16) | 10)); // 20
                PumpLikeExcel();
                Assert.Equal(3, box.SelectedIndex);
                foreach (Keys key in then) Press(key);
                Assert.False(grid.IsCurrentCellInEditMode);
                Assert.Equal(CellValue.FromNumber(stored), grid.Rows[0].Cells["Length"].Value);
            }, table => table.SetList("Length", Bars, v => v + " is not a bar size."));
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ComboInfo
        {
            public int Size;
            public int ItemLeft, ItemTop, ItemRight, ItemBottom;
            public int ButtonLeft, ButtonTop, ButtonRight, ButtonBottom;
            public int ButtonState;
            public IntPtr Combo;
            public IntPtr Item;
            public IntPtr List;
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetComboBoxInfo(IntPtr combo, ref ComboInfo info);

        private static readonly string[] Bars = { "10", "12", "16", "20", "25" };

        // The Issues tab's list (#1438): its keys come through Excel's loop too, and a row's press goes to its cell (D10 A).
        [Fact]
        public void The_arrows_Home_and_End_move_in_a_list_of_findings_and_Enter_and_Space_choose_its_row()
        {
            Sta.Run(() =>
            {
                using (var owner = new Form { ShowInTaskbar = false })
                using (var window = new ShellWindow(NativeShellWindowApi.Instance, owner.Handle, 600, 400))
                using (var list = new FindingsList(new ThreeFindings(), null, null, WindowTheme.From(PackRegistry.ClayLight), 96) { Dock = DockStyle.Fill })
                {
                    var chosen = new List<string>();
                    list.Chosen += (s, e) => chosen.Add(e.Finding.Title);
                    var pane = new Panel();
                    pane.Controls.Add(list);
                    window.SetContent(pane);
                    owner.Show();
                    window.ShowOwned();
                    PumpLikeExcel();
                    list.Grid.Focus();
                    Assert.Equal(list.Grid.Handle, GetFocus());

                    List<int> taken = Press(Keys.End);
                    taken.AddRange(Press(Keys.Enter));
                    taken.AddRange(Press(Keys.Up));
                    taken.AddRange(Press(Keys.Space));
                    taken.AddRange(Press(Keys.Home));
                    taken.AddRange(Press(Keys.Enter));
                    taken.AddRange(Press(Keys.Down));
                    taken.AddRange(Press(Keys.Enter));

                    Assert.Equal(new[] { "C", "B", "A", "B" }, chosen);
                    Assert.Empty(taken);
                }
            });
        }

        // One Tab leaves the list, whatever row it stands on: a keyboard user never walks every issue to get out.
        [Fact]
        public void Tab_leaves_a_list_of_findings_from_its_first_row()
        {
            Sta.Run(() =>
            {
                using (var owner = new Form { ShowInTaskbar = false })
                using (var window = new ShellWindow(NativeShellWindowApi.Instance, owner.Handle, 600, 400))
                using (var list = new FindingsList(new ThreeFindings(), null, null, WindowTheme.From(PackRegistry.ClayLight), 96) { Dock = DockStyle.Fill, TabIndex = 0 })
                {
                    var next = new TextBox { Dock = DockStyle.Bottom, TabIndex = 1 };
                    var pane = new Panel();
                    pane.Controls.Add(list);
                    pane.Controls.Add(next);
                    window.SetContent(pane);
                    owner.Show();
                    window.ShowOwned();
                    PumpLikeExcel();
                    list.Grid.Focus();
                    Assert.Equal(list.Grid.Handle, GetFocus());

                    Assert.Empty(Press(Keys.Tab));
                    Assert.True(next.Focused, "the list's row " + list.Grid.CurrentCellAddress.Y + ", focused: " + list.Grid.Focused);
                }
            });
        }

        // The window acts on the list's ask (FindingsList.FocusLeft): the focus goes to the Issues tab, not to nowhere.
        [Fact]
        public void When_the_last_issue_goes_from_under_the_focus_the_window_gives_it_to_the_Issues_tab()
        {
            Sta.Run(() =>
            {
                using (var owner = new Form { ShowInTaskbar = false })
                using (var window = new ShellWindow(NativeShellWindowApi.Instance, owner.Handle, 1100, 600))
                using (var view = new WindowView(window, WindowTheme.From(PackRegistry.ClayLight), new DrawnFrameTests.FakeApi(), new ControlThemes()))
                {
                    window.SetContent(view.Root);
                    var issues = new IssuesContent(view);
                    view.Show(issues.Content, issues, new ShellViewInfo("RebarX", null, "Book1"));
                    owner.Show();
                    window.ShowOwned();
                    view.OpenTab("rebarx.issues");
                    PumpLikeExcel();
                    Assert.True(issues.List.Grid.Focus());
                    Assert.Equal(issues.List.Grid.Handle, GetFocus());

                    issues.Findings.Clear();
                    PumpLikeExcel();

                    Assert.True(issues.List.ShowsEmpty);
                    Assert.Equal(view.SidePane.Tabs.Handle, GetFocus());
                    Assert.True(view.SidePane.Tabs.Items["rebarx.issues"].Selected);
                }
            });
        }

        // One issue, until it is cleared.
        private sealed class OneFinding : IFindingsView
        {
            public FindingSet Current { get; private set; } = new FindingSet(new[] { new Finding("Z-02", Severity.Error, "A", null, "piles",
                new[] { TableEntities.Row("piles", "A") }, null, null) }, 0, "run", false);

            public event EventHandler<FindingsChanged> Changed;

            public void Clear()
            {
                var next = new FindingSet(new Finding[0], 0, "next", false);
                FindingsChanged change = FindingsDiff.Compare(Current, next, null);
                Current = next;
                Changed?.Invoke(this, change);
            }
        }

        // A content whose side pane holds an Issues tab, its body the window's own list, beside another tab.
        private sealed class IssuesContent : IShellContent
        {
            private readonly WindowView _view;

            public IssuesContent(WindowView view)
            {
                _view = view;
            }

            public OneFinding Findings { get; } = new OneFinding();

            public FindingsList List { get; private set; }

            public WindowContent Content { get; } = new WindowContent(
                new[] { new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[] { new PageElement("rebarx.piles", "Piles", new[] { new WindowPage("rebarx.inputs", "Inputs") }) }) },
                new[] { new SideTab("rebarx.issues", "Issues"), new SideTab("rebarx.drawing", "Drawing") });

            public Control CreateTabBody(string tabId) =>
                tabId == "rebarx.issues" ? (Control)(List = _view.CreateFindingsList(Findings, null, null)) : new Panel();

            public Control CreatePageBody(string pageId) => new Panel();

            public System.Threading.Tasks.Task<FindingSet> ValidateAsync(WorkbookSnapshot snapshot, System.Threading.CancellationToken cancellation) =>
                System.Threading.Tasks.Task.FromResult(FindingSet.Empty);

            public void Dispose()
            {
            }
        }

        private sealed class ThreeFindings : IFindingsView
        {
            public FindingSet Current { get; } = new FindingSet(new[] { "A", "B", "C" }.Select(t => new Finding("Z-02", Severity.Error, t, null, "piles",
                new[] { TableEntities.Row("piles", t) }, null, null)).ToList(), 0, "run", false);

            public event EventHandler<FindingsChanged> Changed
            {
                add { }
                remove { }
            }
        }

        // A column the window works out from Length, read-only as every derived column is.
        private static DerivedColumn Twice() =>
            new DerivedColumn("Twice", "Length", rows => rows.Select(r => CellValue.Empty).ToList());

        // A left click in the middle of a cell, posted as Windows posts it.
        private static void ClickCell(TableEditor grid, int row, string column)
        {
            Rectangle cell = grid.GetCellDisplayRectangle(grid.Columns[column].Index, row, false);
            Assert.False(cell.IsEmpty);
            var point = new Point(cell.X + cell.Width / 2, cell.Y + cell.Height / 2);
            IntPtr at = (IntPtr)((point.Y << 16) | point.X);
            string before = Layout(grid, point);
            Assert.True(PostMessage(grid.Handle, WM_LBUTTONDOWN, (IntPtr)MK_LBUTTON, at));
            Assert.True(PostMessage(grid.Handle, WM_LBUTTONUP, IntPtr.Zero, at));
            PumpLikeExcel();
            // A click that lands beside its cell shows here, with where the columns stood, and not later as a key that did nothing.
            Assert.True(grid.CurrentCell?.RowIndex == row && grid.CurrentCell.OwningColumn.Name == column,
                        "The click on " + column + ", row " + row + ", chose " + grid.CurrentCellAddress + ".\nBefore: " + before + "\nAfter: " + Layout(grid, point));
        }

        private static string Layout(TableEditor grid, Point point)
        {
            DataGridView.HitTestInfo hit = grid.HitTest(point.X, point.Y);
            return point + " hits column " + hit.ColumnIndex + ", row " + hit.RowIndex + "; scrolled " + grid.HorizontalScrollingOffset + "; client " + grid.ClientSize + "; columns "
                 + string.Join(" ", grid.Columns.Cast<DataGridViewColumn>().Select(c => { Rectangle r = grid.GetColumnDisplayRectangle(c.Index, false); return c.Name + "=" + r.Left + ".." + r.Right; }));
        }

        // A key pressed while Shift is held: the thread's key state says Shift is down, as Windows' own would.
        private static List<int> PressWithShift(Keys key)
        {
            var state = new byte[256];
            Assert.True(GetKeyboardState(state));
            byte shift = state[(int)Keys.ShiftKey];
            state[(int)Keys.ShiftKey] = 0x80;
            Assert.True(SetKeyboardState(state));
            try
            {
                return Press(key);
            }
            finally
            {
                state[(int)Keys.ShiftKey] = shift;
                SetKeyboardState(state);
            }
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetKeyboardState(byte[] state);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetKeyboardState(byte[] state);

        private static CellValue[][] TwoPiles() => new[]
        {
            new[] { CellValue.FromText("A-01"), CellValue.FromNumber(12) },
            new[] { CellValue.FromText("A-02"), CellValue.FromNumber(14) },
        };

        /// <summary>
        /// A table of <paramref name="rows"/> piles, attached to an in-memory store, in a shell window on the real route,
        /// owned by a form standing in for Excel, both shown: the window is active and holds the focus.
        /// </summary>
        private static void WithTableInShell(CellValue[][] rows, Action<Form, ShellWindow, TableView, InMemoryTableStore> act, Action<TableView> before = null, TableSchema schema = null)
        {
            schema = schema ?? Piles;
            Sta.Run(() =>
            {
                // A new thread starts with the keys held on the PC at that moment: a Ctrl held in another window loses the
                // digits typed here, and a Shift turns them into signs.
                Assert.True(SetKeyboardState(new byte[256]));
                var store = new InMemoryTableStore(TextHasher.Instance);
                store.Add(schema.TableId, schema.DefaultName, TableSheetLayout.HeaderRow, schema.Columns.Select(c => c.Header).ToArray(), rows);
                var edits = new EditService(new[] { schema }, store, TextHasher.Instance);
                edits.Reload();

                using (var owner = new Form { ShowInTaskbar = false })
                using (var viewWindow = new ShellWindow(new FakeShellWindowApi(), owner.Handle, 600, 400))
                using (var view = new WindowView(viewWindow, WindowTheme.From(PackRegistry.ClayLight), new DrawnFrameTests.FakeApi(), new ControlThemes()))
                using (var window = new ShellWindow(NativeShellWindowApi.Instance, owner.Handle, 600, 400) { Size = new Size(900, 500) })
                {
                    IntPtr unused = viewWindow.Handle;
                    TableView table = view.CreateTable(schema);
                    table.Dock = DockStyle.Fill;
                    var page = new Panel();
                    page.Controls.Add(table);
                    window.SetContent(page);
                    before?.Invoke(table);
                    table.Bind(edits.Current.Tables[schema.TableId]);
                    using (TableEdits.Attach(table, edits, schema.TableId))
                    {
                        owner.Show();
                        window.ShowOwned();
                        PumpLikeExcel();
                        act(owner, window, table, store);
                    }
                }
            });
        }

        private static readonly TableSchema Rounding = new TableSchema("rounding", "Rounding", new string[0], new[]
        {
            new ColumnSpec("Stock length", ColumnType.Number, true, unit: "mm"),
            new ColumnSpec("Round", ColumnType.Boolean, false),
        }, new TableSheetLayout("Rounding"));

        [Fact]
        public void Space_and_a_click_set_a_records_box_through_Excels_loop_and_the_box_keeps_the_focus()
        {
            // A TRUE or FALSE value in a record (#1556), on the model of Excel's loop (the review of #1626): a posted click and
            // posted keys, with another control on the page that the focus could move on to, as the Settings page's other
            // parts are. Each press is one Set, and the box keeps the focus.
            Sta.Run(() =>
            {
                var store = new InMemoryTableStore(TextHasher.Instance);
                store.Add(Rounding.TableId, Rounding.DefaultName, TableSheetLayout.HeaderRow, Rounding.Columns.Select(c => c.Header).ToArray(),
                          new[] { new[] { CellValue.FromNumber(12000), CellValue.FromBoolean(true) } });
                var edits = new EditService(new[] { Rounding }, store, TextHasher.Instance);
                edits.Reload();

                using (var owner = new Form { ShowInTaskbar = false })
                using (var viewWindow = new ShellWindow(new FakeShellWindowApi(), owner.Handle, 600, 400))
                using (var view = new WindowView(viewWindow, WindowTheme.From(PackRegistry.ClayLight), new DrawnFrameTests.FakeApi(), new ControlThemes()))
                using (var window = new ShellWindow(NativeShellWindowApi.Instance, owner.Handle, 600, 400) { Size = new Size(900, 500) })
                {
                    IntPtr unused = viewWindow.Handle;
                    TableView table = view.CreateTable(Rounding);
                    table.Dock = DockStyle.Fill;
                    var page = new Panel { Dock = DockStyle.Fill };
                    page.Controls.Add(table);
                    page.Controls.Add(new TextBox { Dock = DockStyle.Bottom });
                    window.SetContent(page);
                    table.ShowAsRecord(new[]
                    {
                        new RecordSection("Code", null, new[] { RecordRow.Column("Stock length", null), RecordRow.Column("Round", "As the code says") }),
                    });
                    table.Bind(edits.Current.Tables[Rounding.TableId]);
                    using (TableEdits.Attach(table, edits, Rounding.TableId))
                    {
                        owner.Show();
                        window.ShowOwned();
                        PumpLikeExcel();
                        DataGridView grid = table.Record.Grids[0];
                        Func<CellValue> held = () => store.Read(Rounding).Snapshot.Rows[0]["Round"];

                        ClickBox(grid);
                        int calls = store.Calls;
                        CellValue before = held();
                        Press(Keys.Space);
                        Assert.Equal(calls + 1, store.Calls);
                        Assert.NotEqual(before, held());
                        Press(Keys.Space);
                        Assert.Equal(calls + 2, store.Calls);
                        Assert.Equal(before, held());
                        Assert.True(grid.ContainsFocus);

                        // Enter on the last row ends the box's edit and leaves it current: Space sets it again, and so does a click.
                        Press(Keys.Enter);
                        Press(Keys.Space);
                        Assert.Equal(calls + 3, store.Calls);
                        Press(Keys.Enter);
                        ClickBox(grid);
                        Assert.Equal(calls + 4, store.Calls);
                        Assert.Equal(before, held());
                        Assert.True(grid.ContainsFocus);
                    }
                }
            });
        }

        // A left click in the middle of a record's box (#1556), which sits in the middle of its cell, posted as Windows posts it.
        private static void ClickBox(DataGridView grid)
        {
            Rectangle cell = grid.GetCellDisplayRectangle(grid.Columns[TableRecord.ValueName].Index, 1, false);
            Assert.False(cell.IsEmpty);
            IntPtr at = (IntPtr)(((cell.Y + cell.Height / 2) << 16) | (cell.X + cell.Width / 2));
            Assert.True(PostMessage(grid.Handle, WM_LBUTTONDOWN, (IntPtr)MK_LBUTTON, at));
            Assert.True(PostMessage(grid.Handle, WM_LBUTTONUP, IntPtr.Zero, at));
            PumpLikeExcel();
        }

        // A posted mouse message alone does not change Control.MouseButtons. Keep the left button down
        // while WinForms handles the press and takes focus, then deliver the release through the same loop.
        private static void Click(Control control)
        {
            Assert.True(control.Visible && control.Enabled);
            IntPtr at = (IntPtr)(((control.Height / 2) << 16) | (control.Width / 2));
            var state = new byte[256];
            Assert.True(GetKeyboardState(state));
            byte original = state[(int)Keys.LButton];
            state[(int)Keys.LButton] = 0x80;
            Assert.True(SetKeyboardState(state));
            try
            {
                Assert.True(PostMessage(control.Handle, WM_LBUTTONDOWN, (IntPtr)MK_LBUTTON, at));
                PumpLikeExcel();
                Assert.True(control.Capture, "The button did not capture the press at " + control.PointToScreen(Point.Empty));
            }
            finally
            {
                state[(int)Keys.LButton] = original;
                Assert.True(SetKeyboardState(state));
            }
            Assert.True(PostMessage(control.Handle, WM_LBUTTONUP, IntPtr.Zero, at));
            PumpLikeExcel();
        }

        private static IEnumerable<Control> Descendants(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                yield return child;
                foreach (Control grandchild in Descendants(child)) yield return grandchild;
            }
        }

        private sealed class ControlThemes : IControlThemeApi
        {
            public void SetDarkParts(IntPtr hwnd, bool dark)
            {
            }

            public void SetDarkField(IntPtr hwnd, bool dark)
            {
            }
        }

        // Each digit as a typed key, WM_KEYDOWN then WM_KEYUP to the focused window: its WM_CHAR is TranslateMessage's.
        private static List<int> Type(string digits)
        {
            var taken = new List<int>();
            foreach (char c in digits) taken.AddRange(Press((Keys)c));
            return taken;
        }

        private static List<int> Press(Keys key)
        {
            // The release goes where the focus is once the press is handled, as Windows sends it: Enter can close the editor.
            Post(GetFocus(), WM_KEYDOWN, (int)key);
            List<int> taken = PumpLikeExcel();
            Post(GetFocus(), WM_KEYUP, (int)key);
            taken.AddRange(PumpLikeExcel());
            return taken;
        }

        // lParam as Windows sets it for a typed key: a repeat count of 1, and for a release the previous-state and
        // transition bits, without which TranslateMessage reads a release as a second press.
        private static void Post(IntPtr hwnd, int message, int wParam)
        {
            IntPtr lParam = message == WM_KEYUP ? new IntPtr(unchecked((int)0xC0000001)) : new IntPtr(1);
            Assert.True(PostMessage(hwnd, message, new IntPtr(wParam), lParam));
        }

        /// <summary>
        /// Excel's loop, as far as keys go: every message but a key is dispatched; the keys it keeps. Each pass first only
        /// looks at the next message (PM_NOREMOVE), as Excel's loop does, so a route that handled a peeked key would type
        /// it twice.
        /// </summary>
        private static List<int> PumpLikeExcel()
        {
            var taken = new List<int>();
            Msg msg;
            while (PeekMessage(out msg, IntPtr.Zero, 0, 0, PM_NOREMOVE) && PeekMessage(out msg, IntPtr.Zero, 0, 0, PM_REMOVE))
            {
                if (msg.message >= WM_KEYFIRST && msg.message <= WM_KEYLAST)
                {
                    taken.Add(msg.message);
                    continue;
                }

                TranslateMessage(ref msg);
                DispatchMessage(ref msg);
            }

            return taken;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Msg
        {
            public IntPtr hwnd;
            public int message;
            public IntPtr wParam;
            public IntPtr lParam;
            public int time;
            public int ptX;
            public int ptY;
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PeekMessage(out Msg msg, IntPtr hwnd, uint filterMin, uint filterMax, uint remove);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool TranslateMessage(ref Msg msg);

        [DllImport("user32.dll")]
        private static extern IntPtr DispatchMessage(ref Msg msg);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PostMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern IntPtr GetFocus();
    }
}
