using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.window.core;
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
        public partial class FirstPile
        {
            internal const int WM_KEYDOWN = 0x0100, WM_KEYUP = 0x0101;

            [DllImport("user32.dll")]
            internal static extern IntPtr GetFocus();

            [DllImport("user32.dll", SetLastError = true)]
            internal static extern bool PostMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

            [Theory]
            [InlineData(true)]
            [InlineData(false)]
            public void Typed_from_an_empty_project_it_loses_no_key(bool byKeys)
            {
                WithEmptyProject((rig, store) =>
                {
                    TableEditor types = AddFirstType(rig);
                    Assert.Equal(PileTables.Types, types.Schema.TableId);
                    Assert.Equal(RebarXContent.PileTypesPage, rig.Context.PagesShown.Last());

                    // Digits alone, as a letter key types what the keyboard layout gives. Each value goes in the cell Tab came to; every column after them is left blank.
                    TypeRow(rig, "101", "1200", "75", "12000", null, null, null, null);
                    // The page stays, for a second type; its banner leads on to the first one's cage.
                    Assert.Same(types, FocusedGrid(rig));

                    if (byKeys) GoToCage(rig);
                    else RebarXEditingTests.Press(Lead(rig).Actions.Single());
                    Pump(rig);
                    Assert.Equal(RebarXContent.CagePage, rig.Context.PagesShown.Last());
                    Assert.Equal(PileTables.Longitudinal, FocusedGrid(rig)?.Schema.TableId);
                    // In sight: the table's empty state stands under its «*» row (#1887).
                    AssertNewRowInSight(FocusedGrid(rig));
                    TypeRow(rig, "12000", "20", "25", null);
                    TabInto(rig, PileTables.Spiral);
                    TypeRow(rig, "12000", "10", "150");
                    TabInto(rig, PileTables.Rings);
                    TypeRow(rig, "12000", "16", "2000");

                    Assert.Equal(new[] { "101|1200|75|12000||||" }, Rows(store, RebarXTables.PileTypes));
                    Assert.Equal(new[] { "101|1|12000|20|25||" }, Rows(store, RebarXTables.LongitudinalZones));
                    Assert.Equal(new[] { "101|1|12000|10|150" }, Rows(store, RebarXTables.SpiralZones));
                    Assert.Equal(new[] { "101|1|12000|16|2000" }, Rows(store, RebarXTables.RingZones));
                    Assert.Null(Lead(rig));
                });
            }

            [Fact]
            public void Cage_with_no_type_says_so_and_offers_one_button()
            {
                WithEmptyProject((rig, store) =>
                {
                    WindowPage cage = rig.Content.Content.Page(RebarXContent.CagePage);
                    Assert.Equal(PageState.Empty, cage.State);
                    Assert.Equal("No pile types yet.", cage.EmptyText);
                    Assert.Equal("Cage holds the bars of a pile type, so a type comes first.", cage.EmptyDetail);
                    Assert.Equal("Add pile type", cage.EmptyAction.Label);
                    Assert.Null(cage.EmptyChoice);
                    Assert.Null(cage.MainAction);

                    AddFirstType(rig);
                    TypeRow(rig, "101");
                    // With a type, and again with none.
                    Assert.Equal(PageState.Content, cage.State);
                    store.Tables.DeleteRows(RebarXTables.PileTypes, new[] { new RowRef("101", Sheet.HeaderRow + 1) });
                    store.Changed(PileTables.Types);
                    Pump(rig);
                    Assert.Equal(PageState.Empty, cage.State);
                    RebarXEditingTests.Press(RecognizeAgain(rig, RebarXContent.CagePage));
                    Assert.Equal(PageState.Empty, rig.Content.Content.Page(RebarXContent.CagePage).State);
                });
            }

            [Fact]
            public void The_way_on_to_Cage_comes_with_the_last_value_the_type_needs()
            {
                WithEmptyProject((rig, store) =>
                {
                    AddFirstType(rig);
                    TypeRow(rig, "101", "1200", "75");
                    Assert.Null(Lead(rig));
                    TypeRow(rig, "12000");
                    Assert.Equal("101 has no bars yet. Type its zones in Cage (Ctrl+Enter).", Lead(rig).Text);
                    // Closed with its x, it stays closed.
                    rig.Content.Content.Page(RebarXContent.PileTypesPage).Close(RebarXWords.CageNextId);
                    TypeRow(rig, null, null, "102", "900");
                    Assert.Null(Lead(rig));
                });
            }

            [Fact]
            public void The_undo_notice_goes_on_to_Cage_when_the_way_there_takes_its_place()
            {
                string[] Shown(Rig rig, string page) => rig.Content.Content.Page(page).Banners.Select(b => b.Id).ToArray();
                WithEmptyProject((rig, store) =>
                {
                    AddFirstType(rig);
                    TypeRow(rig, "101", "1200", "75");
                    Assert.Equal(new[] { RebarXWords.UndoNoticeId }, Shown(rig, RebarXContent.PileTypesPage));
                    TypeRow(rig, "12000");
                    // One banner on each page, a Recognize or not.
                    for (int i = 0; i < 2; i++)
                    {
                        Assert.Equal(new[] { RebarXWords.CageNextId }, Shown(rig, RebarXContent.PileTypesPage));
                        Assert.Equal(new[] { RebarXWords.UndoNoticeId }, Shown(rig, RebarXContent.CagePage));
                        if (i == 0) RebarXEditingTests.Press(RecognizeAgain(rig, RebarXContent.PileTypesPage));
                    }
                });
            }

            [Fact]
            public void The_key_commits_the_value_being_typed_and_opens_Cage_on_its_row()
            {
                WithEmptyProject((rig, store) =>
                {
                    AddFirstType(rig);
                    TypeRow(rig, "101", "1200", "75", "12000", null, null, null, null);
                    TypeRow(rig, "102", "900", "75");
                    Keyed(rig, "9000");
                    GoToCage(rig);
                    Assert.Equal(new[] { "101|1200|75|12000||||", "102|900|75|9000||||" }, Rows(store, RebarXTables.PileTypes));
                    Assert.Equal("102", rig.Content.CageType);
                    Assert.Equal(PileTables.Longitudinal, FocusedGrid(rig)?.Schema.TableId);
                });
            }

            [Theory]
            [InlineData(null)]
            [InlineData("900")]
            public void The_key_opens_Cage_on_a_type_not_whole_yet(string diameter)
            {
                WithEmptyProject((rig, store) =>
                {
                    AddFirstType(rig);
                    TypeRow(rig, "101", "1200", "75", "12000", null, null, null, null);
                    if (diameter != null) TypeRow(rig, "102");
                    Keyed(rig, diameter ?? "102");
                    GoToCage(rig);
                    Assert.Equal(RebarXContent.CagePage, rig.Context.PagesShown.Last());
                    Assert.Equal("102", rig.Content.CageType);
                });
            }

            [Theory]
            [InlineData(true)]
            [InlineData(false)]
            public void The_key_stays_on_a_name_another_type_has(bool renamed)
            {
                WithEmptyProject((rig, store) =>
                {
                    AddFirstType(rig);
                    TypeRow(rig, "101", "1200", "75", "12000", null, null, null, null);
                    if (renamed)
                    {
                        TypeRow(rig, "102", "900");
                        TableEditor grid = FocusedGrid(rig);
                        grid.CurrentCell = grid.Rows[1].Cells[0];
                    }
                    Keyed(rig, "101");
                    GoToCage(rig);
                    // On to Cage, the zones typed next would be the other 101's.
                    Assert.Equal(RebarXContent.PileTypesPage, rig.Context.PagesShown.Last());
                });
            }

            [Theory]
            [InlineData("01200", RebarXContent.CagePage)]
            [InlineData("1200", RebarXContent.CagePage)]
            [InlineData("-", RebarXContent.PileTypesPage)]
            public void The_key_goes_on_from_a_value_typed_again_as_it_was(string diameter, string page)
            {
                WithEmptyProject((rig, store) =>
                {
                    AddFirstType(rig);
                    TypeRow(rig, "101", "1200", "75", "12000", null, null, null, null);
                    TableEditor grid = FocusedGrid(rig);
                    grid.CurrentCell = grid.Rows[0].Cells[RebarXTables.HeaderOf(PileTables.Types, PileTables.Diameter)];
                    if (diameter == "-") Press(rig, Keys.OemMinus);
                    else Keyed(rig, diameter);
                    GoToCage(rig);
                    Assert.Equal(page, rig.Context.PagesShown.Last());
                });
            }

            [Fact]
            public void The_key_stays_on_a_row_with_a_value_and_no_name()
            {
                WithEmptyProject((rig, store) =>
                {
                    AddFirstType(rig);
                    TypeRow(rig, "101", "1200", "75", "12000", null, null, null, null);
                    TypeRow(rig, null, "900");
                    GoToCage(rig);
                    Assert.Equal(RebarXContent.PileTypesPage, rig.Context.PagesShown.Last());
                });
            }

            [Fact]
            public void The_undo_notice_closed_with_its_x_does_not_come_back_on_Cage()
            {
                WithEmptyProject((rig, store) =>
                {
                    AddFirstType(rig);
                    TypeRow(rig, "101", "1200");
                    Assert.True(rig.Content.Content.Page(RebarXContent.PileTypesPage).Close(RebarXWords.UndoNoticeId));
                    TypeRow(rig, "75", "12000");
                    Assert.NotNull(Lead(rig));
                    Assert.Empty(rig.Content.Content.Page(RebarXContent.CagePage).Banners);
                });
            }

            [Theory]
            [InlineData(true)]
            [InlineData(false)]
            public void The_undo_notice_takes_the_place_of_the_way_to_Cage_until_the_next_change_or_Got_it(bool gotIt)
            {
                var store = new Store(PileTables.Longitudinal, PileTables.Spiral, PileTables.Rings);
                string[] Shown(Rig rig, string page) => rig.Content.Content.Page(page).Banners.Select(b => b.Id).ToArray();
                With(store, rig =>
                {
                    TableEditor grid = Grid(rig.Open(RebarXContent.PileTypesPage).Single());
                    string diameter = RebarXTables.HeaderOf(PileTables.Types, PileTables.Diameter);
                    Assert.Equal(new[] { RebarXWords.CageNextId }, Shown(rig, RebarXContent.PileTypesPage));
                    Type(grid, 0, diameter, "1300");
                    Assert.Equal(new[] { RebarXWords.UndoNoticeId }, Shown(rig, RebarXContent.PileTypesPage));
                    if (gotIt) RebarXEditingTests.Press(rig.Content.Content.Page(RebarXContent.PileTypesPage).Banners[0].Actions[0]);
                    else Type(grid, 0, diameter, "1400");
                    Assert.Equal(new[] { RebarXWords.CageNextId }, Shown(rig, RebarXContent.PileTypesPage));
                    Assert.Equal(gotIt ? new string[0] : new[] { RebarXWords.UndoNoticeId }, Shown(rig, RebarXContent.CagePage));
                }, make: context => new RebarXContent(context, store.Counted, hasher: TextHasher.Instance, workbook: Workbook, store: store,
                                                      claimUndoNotice: () => true));
            }

            [Fact]
            public void The_key_stays_where_a_value_is_refused_or_there_is_no_type()
            {
                WithEmptyProject((rig, store) =>
                {
                    AddFirstType(rig);
                    GoToCage(rig);
                    Assert.Equal(RebarXContent.PileTypesPage, rig.Context.PagesShown.Last());
                    TypeRow(rig, "101");
                    // A minus sign alone is no diameter.
                    Press(rig, Keys.OemMinus);
                    GoToCage(rig);
                    Assert.Equal(RebarXContent.PileTypesPage, rig.Context.PagesShown.Last());
                });
            }

            // #1916: the row being typed is not red for what is not typed yet, and is judged once it is left.
            [Fact]
            public void A_new_row_is_judged_when_it_is_left()
            {
                var clock = new FakeScheduler();
                WithEmptyProject((rig, store) =>
                {
                    TableEditor types = AddFirstType(rig);
                    TypeRow(rig, "101", "1200");
                    Checked(rig, clock);
                    Assert.Equal((0, 0), Counts(rig));
                    Assert.Empty(Marks(types));
                    Assert.Equal(RebarXResults.NoCageYet, ChecksOf(types, 0));

                    // Tab past Cage length, left blank, and the others, to the next new row.
                    TabToTheNextRow(rig, types);
                    Assert.Empty(Marks(types));
                    Checked(rig, clock);
                    Assert.Equal((1, 0), Counts(rig));
                    Assert.Equal(new[] { "Cage length: Error: Cage length is empty, so 101 isn't drawn." }, Marks(types));
                    Assert.Equal("1 error", ChecksOf(types, 0));

                    // Come back to, it stays judged.
                    types.CurrentCell = types.Rows[0].Cells[0];
                    Checked(rig, clock);
                    Assert.Equal((1, 0), Counts(rig));
                }, clock);
            }

            [Fact]
            public void A_wrong_value_in_a_new_row_is_marked_while_it_is_typed()
            {
                var clock = new FakeScheduler();
                WithEmptyProject((rig, store) =>
                {
                    TableEditor types = AddFirstType(rig);
                    TypeRow(rig, "101", "0");
                    Checked(rig, clock);
                    Assert.Equal(new[] { "Diameter: Warning: Diameter is 0 mm; it must be more than 0 and at most 10,000 mm." }, Marks(types));
                }, clock);
            }

            [Fact]
            public void A_pile_is_not_marked_for_its_Type_until_it_is_left()
            {
                var clock = new FakeScheduler();
                WithEmptyProject((rig, store) =>
                {
                    TableEditor piles = Grid(rig.Open(RebarXContent.PilesPage).Single());
                    RebarXEditingTests.Press(Descendants(rig.Form).OfType<Button>().Single(b => b.Name == "table.add" && b.Text == "Add pile"));
                    Pump(rig);
                    TypeRow(rig, "11");
                    Checked(rig, clock);
                    Assert.Empty(Marks(piles));
                    Assert.Equal((0, 0), Counts(rig));

                    rig.Content.EndTypedRow();
                    Checked(rig, clock);
                    Assert.Equal(new[] { "Type: Error: Type is empty, so the pile is left out." }, Marks(piles));
                }, clock);
            }

            // Excel is not given the second of two equal names, so the row itself says why (#1897).
            [Fact]
            public void A_name_typed_again_is_told_in_the_table_s_words()
            {
                WithEmptyProject((rig, store) =>
                {
                    TableEditor types = AddFirstType(rig);
                    TypeRow(rig, "101");
                    TabToTheNextRow(rig, types);
                    TypeRow(rig, "101");
                    Assert.Contains("Type 101 is already on row 5 of Pile types. Type another name.", types.Rows[1].Cells[0].ErrorText);
                    Assert.DoesNotContain("key", types.Rows[1].Cells[0].ErrorText);
                });
            }

            [Fact]
            public void The_row_being_typed_once_ended_stays_judged()
            {
                var clock = new FakeScheduler();
                WithEmptyProject((rig, store) =>
                {
                    TableEditor types = AddFirstType(rig);
                    TypeRow(rig, "101", "1200");
                    Checked(rig, clock);
                    Assert.Equal((0, 0), Counts(rig));

                    rig.Content.EndTypedRow();
                    Pump(rig);
                    Assert.Equal((1, 0), Counts(rig));
                    Assert.Equal("1 error", ChecksOf(types, 0));

                    // The value typed next in the same row leaves it judged.
                    TypeRow(rig, "75");
                    Checked(rig, clock);
                    Assert.Equal((1, 0), Counts(rig));
                }, clock);
            }

            // Calculate pressed with the cursor in the blank «*» row, as after a whole type: the next type is a new row still.
            [Fact]
            public void A_row_begun_after_Calculate_is_not_judged_while_it_is_typed()
            {
                var clock = new FakeScheduler();
                WithEmptyProject((rig, store) =>
                {
                    TableEditor types = AddFirstType(rig);
                    TypeRow(rig, "101", "1200", "75", "12000");
                    TabToTheNextRow(rig, types);
                    Checked(rig, clock);

                    rig.Content.EndTypedRow();
                    Pump(rig);
                    TypeRow(rig, "102");
                    Checked(rig, clock);
                    Assert.Empty(Marks(types));
                    Assert.Equal(0, Counts(rig).Errors);
                }, clock);
            }

            [Fact]
            public void A_new_row_is_judged_when_its_page_is_left()
            {
                var clock = new FakeScheduler();
                WithEmptyProject((rig, store) =>
                {
                    AddFirstType(rig);
                    TypeRow(rig, "101", "1200");
                    Checked(rig, clock);
                    Assert.Equal((0, 0), Counts(rig));
                    GoToCage(rig);
                    Assert.Equal(RebarXContent.CagePage, rig.Context.PagesShown.Last());
                    Checked(rig, clock);
                    Assert.Equal((1, 0), Counts(rig));
                }, clock);
            }

            [Fact]
            public void A_new_zone_row_is_judged_when_its_table_is_left()
            {
                var clock = new FakeScheduler();
                WithEmptyProject((rig, store) =>
                {
                    AddFirstType(rig);
                    TypeRow(rig, "101", "1200", "75", "12000", null, null);
                    GoToCage(rig);
                    TableEditor zones = FocusedGrid(rig);
                    TypeRow(rig, "12000", "20");
                    Checked(rig, clock);
                    Assert.Equal(0, Counts(rig).Errors);
                    Assert.Empty(Marks(zones));

                    TableEditor spiral = Descendants(rig.Form).OfType<TableEditor>().Single(g => g.Schema.TableId == PileTables.Spiral);
                    spiral.Focus();
                    Pump(rig);
                    Checked(rig, clock);
                    Assert.Equal(1, Counts(rig).Errors);
                    Assert.Equal(new[] { "Bar: Error: Bar is empty, so 101's main bars and rings are left out." }, Marks(zones));
                }, clock);
            }

            // The checks' wait ends, and what they found is shown.
            private static void Checked(Rig rig, FakeScheduler clock)
            {
                Pump(rig);
                clock.Elapse();
                Pump(rig);
            }

            private static (int Errors, int Warnings) Counts(Rig rig)
            {
                IReadOnlyList<Finding> all = rig.Content.Findings.Current.Findings;
                return (all.Count(f => f.Severity == Severity.Error), all.Count(f => f.Severity == Severity.Warning));
            }

            // The marks of the cells themselves, less the row's, which its first cell carries.
            private static string[] Marks(TableEditor grid) =>
                grid.Rows.Cast<DataGridViewRow>().SelectMany(r => r.Cells.Cast<DataGridViewCell>()).Where(c => c.ErrorText.Length > 0 && !c.ErrorText.StartsWith("Row error", StringComparison.Ordinal))
                    .Select(c => c.OwningColumn.Name + ": " + c.ErrorText).ToArray();

            private static string ChecksOf(TableEditor grid, int row) =>
                grid.Rows[row].Cells.Cast<DataGridViewCell>().Single(c => c.OwningColumn.HeaderText.StartsWith(RebarXResults.Checks, StringComparison.Ordinal))
                    .FormattedValue.ToString();

            private static PageBanner Lead(Rig rig) =>
                rig.Content.Content.Page(RebarXContent.PileTypesPage).Banners.SingleOrDefault(b => b.Id == RebarXWords.CageNextId);

            // Ctrl+Enter, as the window's message loop gives it to the focused control first.
            private static void GoToCage(Rig rig)
            {
                var message = new Message { HWnd = GetFocus(), Msg = WM_KEYDOWN, WParam = (IntPtr)(int)Keys.Enter };
                Control focused = Control.FromHandle(message.HWnd);
                Assert.True((bool)typeof(Control).GetMethod("ProcessCmdKey", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                                                .Invoke(focused, new object[] { message, Keys.Control | Keys.Enter }));
                Pump(rig);
            }

            private static void WithEmptyProject(Action<Rig, Store> act, FakeScheduler clock = null)
            {
                var store = new Store(PileTables.Types, PileTables.Longitudinal, PileTables.Spiral, PileTables.Rings, PileTables.Piles);
                int claims = 0;
                Sta(() => With(store, rig =>
                {
                    // One page in the form at a time, as the window has it.
                    var bodies = new Dictionary<string, Control>();
                    rig.Context.OpenPage = page =>
                    {
                        Control body;
                        if (!bodies.TryGetValue(page, out body)) bodies.Add(page, body = rig.Content.CreatePageBody(page));
                        if (body.Parent != null) return;
                        rig.Form.Controls.Clear();
                        rig.Form.Controls.Add(body);
                    };
                    rig.Form.Show();
                    Pump(rig);
                    act(rig, store);
                }, make: context =>
                {
                    ((EditingContext)context).Scheduler = clock;
                    return new RebarXContent(context, store.Counted, hasher: TextHasher.Instance, workbook: Workbook, store: store,
                                             claimUndoNotice: () => claims++ == 0);
                }));
            }

            // Presses Cage's "Add pile type", as the user does first.
            private static TableEditor AddFirstType(Rig rig)
            {
                RebarXEditingTests.Press(rig.Content.Content.Page(RebarXContent.CagePage).EmptyAction);
                Pump(rig);
                TableEditor grid = FocusedGrid(rig);
                // The row being typed in shows, with Pile types' own words under it.
                AssertNewRowInSight(grid);
                return grid;
            }

            // The cursor is in the «*» row of a table with no other, and the table's words stand under that row (#1887).
            private static void AssertNewRowInSight(TableEditor grid)
            {
                Assert.Equal(1, grid.RowCount);
                Assert.Equal(0, grid.CurrentCell.RowIndex);
                Control empty = grid.Parent.Controls.Cast<Control>().Single(c => c.GetType().Name == "EmptyState");
                Assert.True(empty.Top >= grid.Top + grid.ColumnHeadersHeight + grid.Rows[0].Height, "the empty state covers the row typed in");
            }

            // Tab, over however many columns the table has, to the first cell of the row below.
            private static void TabToTheNextRow(Rig rig, TableEditor grid)
            {
                int row = grid.CurrentCellAddress.Y;
                for (int i = 0; i < grid.Columns.Count && grid.CurrentCellAddress.Y == row; i++) Press(rig, Keys.Tab);
                Assert.Equal(new System.Drawing.Point(0, row + 1), grid.CurrentCellAddress);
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

            internal static void Sta(Action act)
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
