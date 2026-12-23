using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// Tests that type real keys into a shown window, which must keep the focus: another test's window, shown at the same time,
    /// takes it (#1804). xunit runs this collection by itself, after the others.
    /// </summary>
    [CollectionDefinition(Name, DisableParallelization = true)]
    public class TypesIntoTheWindow
    {
        public const string Name = "Types into the shown window";
    }

    public partial class RebarXEditingTests
    {
        /// <summary>#1722: the first pile of an empty project, typed with the keys alone, loses none of them.</summary>
        [Collection(TypesIntoTheWindow.Name)]
        public class FirstPile
        {
            private const int WM_KEYDOWN = 0x0100, WM_KEYUP = 0x0101, WM_LBUTTONDOWN = 0x0201, WM_LBUTTONUP = 0x0202, MK_LBUTTON = 1;

            [DllImport("user32.dll")]
            private static extern IntPtr GetFocus();

            [DllImport("user32.dll", SetLastError = true)]
            private static extern bool PostMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

            [Fact]
            public void Typed_from_an_empty_project_it_loses_no_key()
            {
                WithEmptyProject((rig, store) =>
                {
                    TableEditor types = AddFirstType(rig);
                    Assert.Equal(PileTables.Types, types.Schema.TableId);

                    // Digits alone, as a letter key types what the keyboard layout gives. Each value goes in the cell Tab came to; every column after them is left blank.
                    TypeRow(rig, "101", "1200", "75", "12000", null, null, null, null);

                    // The type is finished, so Cage shows its zones, with the cursor where the first is typed.
                    Assert.Equal(PileTables.Longitudinal, FocusedGrid(rig)?.Schema.TableId);
                    // In sight: the table's empty state covers the «*» row of a table with no other.
                    Assert.False(((TableView)FocusedGrid(rig).Parent).ShowsEmpty);
                    TypeRow(rig, "12000", "20", "25", null);
                    TabInto(rig, PileTables.Spiral);
                    TypeRow(rig, "12000", "10", "150");
                    TabInto(rig, PileTables.Rings);
                    TypeRow(rig, "12000", "16", "2000");

                    Assert.Equal(new[] { "101|1200|75|12000||||" }, Rows(store, RebarXTables.PileTypes));
                    Assert.Equal(new[] { "101|1|12000|20|25|" }, Rows(store, RebarXTables.LongitudinalZones));
                    Assert.Equal(new[] { "101|1|12000|10|150" }, Rows(store, RebarXTables.SpiralZones));
                    Assert.Equal(new[] { "101|1|12000|16|2000" }, Rows(store, RebarXTables.RingZones));
                });
            }

            [Theory]
            [InlineData(Keys.Tab)]
            [InlineData(Keys.Enter)]
            public void The_types_table_stays_until_the_type_has_what_it_needs(Keys after)
            {
                WithEmptyProject((rig, store) =>
                {
                    TableEditor types = AddFirstType(rig);
                    Keyed(rig, "101");
                    Press(rig, after);
                    Assert.False(types.IsDisposed);
                    Assert.Same(types, FocusedGrid(rig));
                });
            }

            [Fact]
            public void Cage_left_with_the_type_unfinished_shows_its_zones_when_it_comes_back()
            {
                WithEmptyProject((rig, store) =>
                {
                    TableEditor types = AddFirstType(rig);
                    Keyed(rig, "101");
                    Press(rig, Keys.Tab);
                    Panel body = rig.Form.Controls.OfType<Panel>().Single();
                    rig.Form.Controls.Remove(body);
                    Pump(rig);
                    rig.Form.Controls.Add(body);
                    Pump(rig);
                    Assert.True(types.IsDisposed);
                    Assert.Equal(new[] { PileTables.Longitudinal, PileTables.Spiral, PileTables.Rings },
                                 Descendants(body).OfType<TableEditor>().Select(g => g.Schema.TableId).OrderBy(id => Array.IndexOf(new[] { PileTables.Longitudinal, PileTables.Spiral, PileTables.Rings }, id)));
                });
            }

            [Fact]
            public void A_first_type_deleted_unfinished_keeps_the_table_for_the_next()
            {
                WithEmptyProject((rig, store) =>
                {
                    TableEditor types = AddFirstType(rig);
                    Keyed(rig, "101");
                    Press(rig, Keys.Tab);
                    store.Tables.DeleteRows(RebarXTables.PileTypes, new[] { new RowRef("101", Sheet.HeaderRow + 1) });
                    store.Changed(PileTables.Types);
                    Pump(rig);
                    Assert.False(types.IsDisposed);
                    Assert.Same(types, FocusedGrid(rig));
                    Assert.Null(rig.Content.CageType);
                    ((TableView)types.Parent).GoToNewRowLine();
                    Keyed(rig, "102");
                    Press(rig, Keys.Tab);
                    Assert.Same(types, FocusedGrid(rig));
                    Assert.Equal("102", rig.Content.CageType);
                });
            }

            [Fact]
            public void Add_pile_type_pressed_after_a_whole_type_adds_a_second()
            {
                WithEmptyProject((rig, store) =>
                {
                    TableEditor types = AddFirstType(rig);
                    TypeRow(rig, "101", "1200", "75", "12000");
                    Button add = Descendants(types.Parent).OfType<Button>().Single(b => b.Name == "table.add" && b.Visible);
                    IntPtr at = (IntPtr)(((add.Height / 2) << 16) | (add.Width / 2));
                    Assert.True(PostMessage(add.Handle, WM_LBUTTONDOWN, (IntPtr)MK_LBUTTON, at));
                    Pump(rig);
                    Assert.False(add.IsDisposed);
                    Assert.True(PostMessage(add.Handle, WM_LBUTTONUP, IntPtr.Zero, at));
                    Pump(rig);
                    Assert.Same(types, FocusedGrid(rig));
                    TypeRow(rig, "102", "900", "75", "9000");
                    Assert.Equal(new[] { "101|1200|75|12000||||", "102|900|75|9000||||" }, Rows(store, RebarXTables.PileTypes));
                });
            }

            [Fact]
            public void A_whole_type_left_for_another_control_shows_its_zones_and_leaves_the_cursor_there()
            {
                WithEmptyProject((rig, store) =>
                {
                    var other = new TextBox { Dock = DockStyle.Bottom };
                    rig.Form.Controls.Add(other);
                    TableEditor types = AddFirstType(rig);
                    TypeRow(rig, "101", "1200", "75");
                    Keyed(rig, "12000");
                    Press(rig, Keys.Tab);
                    Assert.False(types.IsDisposed);
                    other.Focus();
                    Pump(rig);
                    Assert.True(types.IsDisposed);
                    Assert.True(other.Focused);
                });
            }

            private static void WithEmptyProject(Action<Rig, Store> act)
            {
                var store = new Store(PileTables.Types, PileTables.Longitudinal, PileTables.Spiral, PileTables.Rings, PileTables.Piles);
                Sta(() => With(store, rig =>
                {
                    rig.Open(RebarXContent.CagePage);
                    rig.Form.Show();
                    Pump(rig);
                    act(rig, store);
                }));
            }

            // Presses "Add pile type", as the user does first.
            private static TableEditor AddFirstType(Rig rig)
            {
                Button add = Descendants(rig.Form).OfType<Button>().Single(b => b.Name == "table.add");
                add.Focus();
                add.PerformClick();
                Pump(rig);
                return FocusedGrid(rig);
            }

            // Types a row's values from the cell the cursor is in, each followed by Tab; null leaves a cell blank.
            private static void TypeRow(Rig rig, params string[] values)
            {
                foreach (string value in values)
                {
                    if (value != null) Keyed(rig, value);
                    Press(rig, Keys.Tab);
                }
            }

            // Tab until the cursor is in a cell of the table that takes input.
            private static void TabInto(Rig rig, string tableId)
            {
                for (int i = 0; i < 20; i++)
                {
                    TableEditor grid = FocusedGrid(rig);
                    if (grid != null && grid.Schema.TableId == tableId && grid.CurrentCell != null && !grid.CurrentCell.ReadOnly) return;
                    Press(rig, Keys.Tab);
                }
                Assert.Fail("Tab never came to " + tableId + "; it is in " + (FocusedGrid(rig)?.Schema.TableId ?? "no table"));
            }

            private static void Keyed(Rig rig, string text)
            {
                foreach (char c in text) Press(rig, (Keys)char.ToUpperInvariant(c));
            }

            private static void Press(Rig rig, Keys key)
            {
                IntPtr focused = GetFocus();
                Assert.True(focused != IntPtr.Zero, "nothing holds the focus, so " + key + " is lost");
                Assert.True(PostMessage(focused, WM_KEYDOWN, (IntPtr)(int)key, (IntPtr)1));
                Pump(rig);
                PostMessage(GetFocus(), WM_KEYUP, (IntPtr)(int)key, new IntPtr(unchecked((int)0xC0000001)));
                Pump(rig);
            }

            // The window's message loop, which runs what the content posts too.
            private static void Pump(Rig rig)
            {
                do
                {
                    Application.DoEvents();
                    rig.Context.RunPosted();
                    Application.DoEvents();
                }
                while (rig.Context.Posted > 0);
            }

            // The table the keys go to: the focused grid, or the one whose cell is being edited.
            private static TableEditor FocusedGrid(Rig rig) =>
                Descendants(rig.Form).OfType<TableEditor>().FirstOrDefault(g => g.ContainsFocus);

            private static string[] Rows(Store store, TableSchema schema) =>
                store.Tables.Read(schema).Snapshot.Rows.Select(r => string.Join("|", schema.Columns.Select(c => r[c.Header].ToString()))).ToArray();

            private static void Sta(Action act)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo error = null;
                var thread = new System.Threading.Thread(() =>
                {
                    try { act(); }
                    catch (Exception ex) { error = System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex); }
                }) { IsBackground = true };
                thread.SetApartmentState(System.Threading.ApartmentState.STA);
                thread.Start();
                Assert.True(thread.Join(TimeSpan.FromSeconds(60)), "the keys were not typed within 60 s");
                error?.Throw();
            }
        }
    }
}
