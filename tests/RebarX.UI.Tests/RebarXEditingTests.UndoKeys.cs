using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using Xunit;

namespace RebarX.UI.Tests
{
    public partial class RebarXEditingTests
    {
        /// <summary>#2224: Ctrl+Z and Ctrl+Y in the whole window, shown, each key posted to the control that holds the focus.</summary>
        [Collection(TypesIntoTheWindow.Name)]
        public class UndoKeys
        {
            [DllImport("user32.dll")]
            private static extern bool SetKeyboardState(byte[] keys);

            [Theory]
            [InlineData(WriteOutcome.Busy)]
            [InlineData(WriteOutcome.Locked)]
            public void An_undo_that_cannot_be_written_now_is_refused_and_never_moves_the_cursor_later(WriteOutcome why) => Shown((window, store) =>
            {
                TableEditor grid = window.TypeEasting();
                window.Click("Got it");
                grid.CurrentCell = grid.Rows[9].Cells["Easting"];
                object northing = grid.Rows[0].Cells["Northing"].Value;
                store.Tables.FailNext(why);
                Press(Keys.Z, true);
                Assert.Equal("Excel is busy, or the sheet is protected. Nothing was undone. Press Ctrl+Z again.", window.Said());
                Assert.Same(grid.Rows[9].Cells["Easting"], grid.CurrentCell);

                store.Changed(PileTables.Piles);
                Pump();
                Assert.Equal("77", Held(store, 0, "Easting"));
                Press(Keys.Z, true);
                Assert.Equal("1000", Held(store, 0, "Easting"));
                Press(Keys.Y, true);
                Assert.Equal("77", Held(store, 0, "Easting"));

                grid.CurrentCell = grid.Rows[9].Cells["Easting"];
                Keyed("9");
                Press(Keys.Tab);
                Keyed("2222");
                Press(Keys.Enter);
                Assert.Equal(("9", "2222"), (Held(store, 9, "Easting"), Held(store, 9, "Northing")));
                Assert.Equal(("77", Convert.ToString(northing)), (Held(store, 0, "Easting"), Held(store, 0, "Northing")));
            });

            [Fact]
            public void A_place_known_only_later_does_not_take_the_cursor_from_a_cell_typed_in() => Shown((window, store) =>
            {
                TableEditor grid = window.TypeEasting();
                store.Counted.AfterWrite = () => store.Counted.Refused.Add(PileTables.Piles);
                Press(Keys.Z, true);
                Assert.Equal("The change is saved. The table shows it once Excel is free.", window.Said());
                store.Counted.AfterWrite = null;
                store.Counted.Refused.Clear();
                grid.CurrentCell = grid.Rows[9].Cells["Easting"];
                store.Changed(PileTables.Piles);
                Pump();
                Assert.Null(window.Said());
                Keyed("9");
                Press(Keys.Tab);
                Assert.Equal(("9", "1000"), (Held(store, 9, "Easting"), Held(store, 0, "Easting")));
            });

            [Fact]
            public void A_place_known_as_the_next_undo_is_refused_moves_nothing_and_leaves_the_refusal() => Shown((window, store) =>
            {
                TableEditor grid = window.TypeEasting();
                Type(grid, 1, "Easting", "78");
                Pump();
                store.Counted.AfterWrite = () => store.Counted.Refused.Add(PileTables.Piles);
                Press(Keys.Z, true);
                store.Counted.AfterWrite = null;
                store.Counted.Refused.Clear();
                grid.CurrentCell = grid.Rows[9].Cells["Easting"];
                store.Tables.FailNext(WriteOutcome.Busy);
                Press(Keys.Z, true);
                Assert.Equal(new Point(grid.Columns["Easting"].Index, 9), grid.CurrentCellAddress);
                Assert.StartsWith("Excel is busy", window.Said());
            });

            [Fact]
            public void A_refusal_stays_as_an_earlier_change_is_read_and_goes_with_the_next_one() => Shown((window, store) =>
            {
                TableEditor grid = window.TypeEasting();
                Type(grid, 1, "Easting", "78");
                Pump();
                store.Counted.AfterWrite = () => store.Counted.Refused.Add(PileTables.Piles);
                Press(Keys.Z, true);
                Press(Keys.Z, true);
                Assert.Contains("Excel has not let the window read", window.Said());
                store.Counted.AfterWrite = null;
                store.Counted.Refused.Clear();
                store.Changed(PileTables.Piles);
                Pump();
                Assert.Equal("1003.6", Convert.ToString(grid.Rows[1].Cells["Easting"].Value));
                Assert.Contains("Excel has not let the window read", window.Said());
                Type(grid, 2, "Easting", "79");
                Pump();
                Assert.Null(window.Said());
            });

            [Fact]
            public void A_new_pile_taken_out_takes_no_typing_before_Excel_lets_the_table_be_read() => Shown((window, store) =>
            {
                TableEditor grid = window.Table(PileTables.Piles);
                Type(grid, grid.RowCount - 1, "Pile", "P99");
                Pump();
                grid.CurrentCell = grid.Rows[24].Cells["Easting"];
                store.Counted.AfterWrite = () => store.Counted.Refused.Add(PileTables.Piles);
                Press(Keys.Z, true);
                Assert.Equal(25, grid.RowCount);
                Keyed("1");
                store.Counted.AfterWrite = null;
                store.Counted.Refused.Clear();
                store.Changed(PileTables.Piles);
                Pump();
                Keyed("23");
                Press(Keys.Tab);
                // In the blank row, which came in the place of the one taken out, and in no other pile.
                Assert.Equal(("1018", "123"), (Held(store, 23, "Easting"), Held(store, 24, "Easting")));
            });

            [Theory]
            [InlineData(0, RebarXWords.UndoNoticeId)]
            [InlineData(1, RebarXWords.UndoSaidId)]
            public void The_x_of_one_banner_gives_the_keys_to_the_table_not_to_the_other_banner(int place, string id) => Shown((window, store) =>
            {
                TableEditor grid = window.TypeEasting();
                store.Tables.FailNext(WriteOutcome.Busy);
                Press(Keys.Z, true);
                // By the keyboard: the × takes no focus from the mouse.
                Descendants(window.Form).Where(c => c.Name == "C1.close").OrderBy(c => c.Parent.Top).ElementAt(place).Focus();
                Press(Keys.Enter);
                Assert.DoesNotContain(id, window.Content.Content.Page(RebarXContent.PilesPage).Banners.Select(b => b.Id));
                Assert.True(grid.Focused);
                Press(Keys.Z, true);
                Assert.Equal("1000", Held(store, 0, "Easting"));
            });

            [Fact]
            public void The_first_edit_still_waiting_is_the_reason_that_nothing_is_undone() => Shown((window, store) =>
            {
                store.Tables.FailNext(WriteOutcome.Busy);
                window.TypeEasting();
                Press(Keys.Z, true);
                Assert.Equal("An edit is still waiting for Excel; undo waits until it is written or discarded.", window.Said());
            });

            [Fact]
            public void Got_it_on_either_banner_leaves_the_keys_in_the_table() => Shown((window, store) =>
            {
                TableEditor grid = window.TypeEasting();
                Point cursor = grid.CurrentCellAddress;
                window.Click("Got it");
                store.Tables.FailNext(WriteOutcome.Busy);
                Press(Keys.Z, true);
                Assert.StartsWith("Excel is busy", window.Said());
                window.Click("Got it");
                Assert.Null(window.Said());
                Assert.Equal(cursor, grid.CurrentCellAddress);
                Press(Keys.Z, true);
                Assert.Equal("1000", Held(store, 0, "Easting"));
            });

            [Fact]
            public void Got_it_goes_back_to_the_table_of_the_page_that_had_the_keys() => Shown((window, store) =>
            {
                window.Context.ShowPage(RebarXContent.CagePage);
                Pump();
                TableEditor rings = window.Table(PileTables.Rings);
                rings.Focus();
                Type(rings, 0, rings.Schema.Columns.Last().Header, "1500");
                Pump();
                window.Click("Got it");
                Assert.True(rings.ContainsFocus);
            });

            [Theory]
            [InlineData(false)]
            [InlineData(true)]
            public void Got_it_in_Settings_goes_back_to_the_line_that_had_the_keys_or_to_none(bool away) => Shown((window, store) =>
            {
                window.Context.ShowPage(RebarXContent.SettingsPage);
                Pump();
                DataGridViewCell value = Descendants(window.Form).OfType<DataGridView>().Where(g => !(g is TableEditor)).SelectMany(g => g.Rows.Cast<DataGridViewRow>())
                    .Single(r => r.Cells["Column"].Value as string == "Stock length").Cells["Value"];
                value.DataGridView.Focus();
                value.DataGridView.CurrentCell = value;
                Keyed("11000");
                Press(Keys.Enter);
                value.DataGridView.CurrentCell = value;
                if (away)
                {
                    window.Context.ShowPage(RebarXContent.PilesPage);
                    Pump();
                    window.Table(PileTables.Piles).Focus();
                    window.Context.ShowPage(RebarXContent.SettingsPage);
                    Pump();
                }
                window.Click("Got it");
                var focused = Assert.IsAssignableFrom<DataGridView>(Control.FromHandle(FirstPile.GetFocus()));
                Assert.Same(away ? null : value, focused.CurrentCell);
            });

            [Theory]
            [InlineData(3)]
            [InlineData(24)]   // the row that goes: the table then takes the nearest, as after a Delete
            public void Rows_taken_out_from_another_page_leave_the_keys_in_their_table(int cursor) => Shown((window, store) =>
            {
                TableEditor grid = window.TypeEasting();
                Type(grid, grid.RowCount - 1, "Pile", "P99");
                Pump();
                grid.CurrentCell = grid.Rows[cursor].Cells["Northing"];
                window.Context.ShowPage(RebarXContent.PileCapsPage);
                Pump();
                window.Table(PileTables.Caps).Focus();
                Press(Keys.Z, true);
                Assert.Equal(24, store.Tables.Read(RebarXTables.Piles).Snapshot.Rows.Count);
                Assert.True(grid.Focused);
                if (cursor == 3) Assert.Same(grid.Rows[3].Cells["Northing"], grid.CurrentCell);
                Press(Keys.Z, true);
                Assert.Equal("1000", Held(store, 0, "Easting"));
                Press(Keys.Y, true);
                Assert.Equal("77", Held(store, 0, "Easting"));
            });

            [Fact]
            public void A_unit_picked_from_its_list_is_taken_back_at_once_and_an_open_list_keeps_the_key() => Shown((window, store) =>
            {
                window.Context.ShowPage(RebarXContent.SettingsPage);
                Pump();
                DataGridViewCell unit = Descendants(window.Form).OfType<DataGridView>().Where(g => !(g is TableEditor) && g.Visible)
                    .SelectMany(g => g.Rows.Cast<DataGridViewRow>()).SelectMany(r => r.Cells.Cast<DataGridViewCell>()).First(c => c is DataGridViewComboBoxCell && !c.ReadOnly);
                object before = unit.Value;
                DataGridView grid = unit.DataGridView;
                grid.Focus();
                grid.CurrentCell = unit;
                Assert.True(grid.BeginEdit(true));
                var list = (ComboBox)grid.EditingControl;
                list.Focus();
                list.DroppedDown = true;
                list.SelectedIndex = 1;
                Pump();
                Assert.Equal((1, true), (store.Tables.Calls, list.DroppedDown));
                Assert.NotEqual(before, unit.Value);
                Press(Keys.Z, true);
                Assert.Equal(1, store.Tables.Calls);
                list.DroppedDown = false;
                Pump();
                Press(Keys.Z, true);
                Assert.Equal((2, before), (store.Tables.Calls, unit.Value));
            });

            [Fact]
            public void A_list_that_takes_text_keeps_the_key() => Shown((window, store) =>
            {
                TableEditor grid = window.TypeEasting();
                grid.CurrentCell = grid.Rows[0].Cells["Type"];
                Assert.True(grid.BeginEdit(true));
                Assert.IsAssignableFrom<ComboBox>(grid.EditingControl);
                Press(Keys.Z, true);
                Assert.Equal((1, "77"), (store.Tables.Calls, Held(store, 0, "Easting")));
            });

            [Fact]
            public void The_cursor_goes_to_the_very_pile_of_several_with_no_name() => Shown((window, store) =>
            {
                TableEditor grid = window.Table(PileTables.Piles);
                for (int i = 0; i < 3; i++)
                {
                    Type(grid, grid.RowCount - 1, "Easting", (10 + i).ToString());
                    Pump();
                }
                Type(grid, 26, "Northing", "9");
                Pump();
                grid.CurrentCell = grid.Rows[3].Cells["Easting"];
                Press(Keys.Z, true);
                Assert.Same(grid.Rows[26].Cells["Northing"], grid.CurrentCell);
                Keyed("5");
                Press(Keys.Tab);
                Assert.Equal(new[] { "10|", "11|", "12|5" }, Enumerable.Range(24, 3).Select(row => Held(store, row, "Easting") + "|" + Held(store, row, "Northing")));
            });

            [Fact]
            public void LateUndo_IdenticalUnnamedPileKeepsTheDigitsBeingTyped() => Shown((window, store) =>
            {
                TableEditor grid = window.Table(PileTables.Piles);
                for (int i = 0; i < 2; i++)
                {
                    Type(grid, grid.RowCount - 1, "Easting", "10");
                    Pump();
                }
                DeleteZone((TableView)grid.Parent, 24);
                Pump();
                store.Counted.AfterWrite = () => store.Counted.Refused.Add(PileTables.Piles);
                Press(Keys.Z, true);
                grid.CurrentCell = grid.Rows[24].Cells["Northing"];
                Keyed("1");
                store.Counted.AfterWrite = null;
                store.Counted.Refused.Clear();
                store.Changed(PileTables.Piles);
                Pump();
                Keyed("23");
                Press(Keys.Tab);
                Assert.Equal(("", "123"), (Held(store, 24, "Northing"), Held(store, 25, "Northing")));
            });

            [Fact]
            public void The_cursor_waits_for_the_row_that_comes_back_to_be_shown() => Shown((window, store) =>
            {
                TableEditor grid = window.Table(PileTables.Piles);
                for (int i = 0; i < 2; i++)
                {
                    Type(grid, grid.RowCount - 1, "Easting", (10 + i).ToString());
                    Pump();
                }
                DeleteZone((TableView)grid.Parent, 24);
                Pump();
                // Something the window has to do already, such as counting the row typed last.
                store.Counted.AfterWrite = () => window.Context.Dispatcher.Post(() => { });
                grid.CurrentCell = grid.Rows[3].Cells["Easting"];
                Press(Keys.Z, true);
                Keyed("5");
                Press(Keys.Tab);
                Assert.Equal(new[] { "5|10", "|11" }, Enumerable.Range(24, 2).Select(row => Held(store, row, "Pile") + "|" + Held(store, row, "Easting")));
            });

            // ---- The window ----

            private sealed class Window
            {
                public EditingContext Context;
                public RebarXContent Content;
                public ShellWindow Form;

                public TableEditor Table(string id) => Descendants(Form).OfType<TableEditor>().First(g => g.Schema.TableId == id);

                /// <summary>P1's Easting typed as 77 with the keys: the first change, whose notice then shows.</summary>
                public TableEditor TypeEasting()
                {
                    TableEditor grid = Table(PileTables.Piles);
                    grid.CurrentCell = grid.Rows[0].Cells["Easting"];
                    Keyed("77");
                    Press(Keys.Tab);
                    return grid;
                }

                /// <summary>What the banner of the last undo or redo says, or null.</summary>
                public string Said() => Content.Content.Groups.SelectMany(g => g.Elements).SelectMany(e => e.Pages).SelectMany(p => p.Banners)
                                               .SingleOrDefault(b => b.Id == RebarXWords.UndoSaidId)?.Text;

                // As the mouse does it: the press gives the button the focus. No mouse message, which Windows Forms takes as a click
                // only where no other window lies over the button, and on GitHub's runner one can.
                public void Click(string text)
                {
                    Button button = Descendants(Form).OfType<Button>().Single(b => b.Text == text && b.Visible);
                    Assert.True(button.Focus());
                    button.PerformClick();
                    Pump();
                }
            }

            // RebarX's window with the example's tables, open on Piles, the keys in its table.
            private static void Shown(Action<Window, Store> act) => FirstPile.Sta(() =>
            {
                var store = new Store();
                int claims = 0;
                var info = new ShellViewInfo("RebarX", null, "Piles.xlsx");
                using (var owner = new Form { ShowInTaskbar = false })
                using (var form = new ShellWindow(new EditingWindowApi(), owner.Handle, 600, 400))
                using (var view = new WindowView(form, WindowTheme.Contrast(), new EditingFrameApi()))
                {
                    var context = new EditingContext(view) { Window = form, OpenPage = view.ShowPage };
                    IntPtr made = form.Handle;
                    form.SetContent(view.Root);
                    using (var content = new RebarXContent(context, store.Counted, hasher: TextHasher.Instance, workbook: Workbook, store: store, claimUndoNotice: () => claims++ == 0))
                    {
                        view.Show(content.Content, content, info);
                        context.Redrawn = () => view.Redraw(info);
                        form.StartPosition = FormStartPosition.Manual;
                        form.ClientSize = new Size(1100, 500);
                        form.Show();
                        form.Activate();
                        context.ShowPage(RebarXContent.PilesPage);
                        Pump();
                        var window = new Window { Context = context, Content = content, Form = form };
                        window.Table(PileTables.Piles).Focus();
                        act(window, store);
                    }
                }
            });

            private static string Held(Store store, int row, string column) => store.Tables.Read(RebarXTables.Piles).Snapshot.Rows[row][column].ToString();

            private static void Keyed(string text)
            {
                foreach (char c in text) Press((Keys)c);
            }

            private static void Press(Keys key, bool control = false)
            {
                var keys = new byte[256];
                if (control) keys[(int)Keys.ControlKey] = keys[(int)Keys.LControlKey] = 0x80;
                SetKeyboardState(keys);
                // A control the page took out can leave the focus nowhere: the key is then lost, as the user's is.
                FirstPile.PostMessage(FirstPile.GetFocus(), FirstPile.WM_KEYDOWN, (IntPtr)(int)key, (IntPtr)1);
                Pump();
                SetKeyboardState(new byte[256]);
            }

            private static void Pump()
            {
                for (int i = 0; i < 6; i++) Application.DoEvents();
            }
        }
    }
}
