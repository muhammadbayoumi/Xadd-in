using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.window.core;
using Xunit;
// The canvas alone: the drawing namespace has a scene's Label too.
using DrawingCanvas = mbi.platform.drawing.DrawingCanvas;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// RebarX's window takes data (#1277 part 3, #1285): each table found is connected to one EditService over the host's
    /// table store, a keyed table has its Add, its «*» row and its empty state's words, Settings takes its values as Sets,
    /// the window's first write shows the undo notice once per workbook, and the store's change signal brings the sheet's
    /// changes in with no Recognize. No window is shown: the bodies sit in a form whose handle is made and which is never
    /// shown, and the store is in memory.
    /// </summary>
    public partial class RebarXEditingTests
    {
        private static readonly WorkbookRef Workbook = new WorkbookRef("wb-1", "Piles.xlsx");

        // The tables rule 4 gives words to, by page.
        private static readonly (string Page, string Table, string Empty, string Add)[] Keyed =
        {
            (RebarXContent.PileTypesPage, PileTables.Types, "No pile types yet.", "Add pile type"),
            (RebarXContent.CagePage, PileTables.Longitudinal, "No longitudinal zones yet.", "Add zone"),
            (RebarXContent.CagePage, PileTables.Spiral, "No spiral zones yet.", "Add zone"),
            (RebarXContent.CagePage, PileTables.Rings, "No ring zones yet.", "Add zone"),
            (RebarXContent.PilesPage, PileTables.Piles, "No piles yet. Add one, or leave the table empty: the schedule then uses each type's typed count.", "Add pile"),
            (RebarXContent.PileCapsPage, PileTables.Caps, "No pile caps yet.", "Add pile cap"),
        };

        [Fact]
        public void EmptyTable_ShowsItsWords_AndAdd()
        {
            // Every keyed table is in the workbook with no row, but Pile types, which keeps the example's row: with no type,
            // Cage shows its own empty state and not its zone tables (#1885). Pile types' own empty state is
            // Cage_NoTypes_ShowsItsOwnEmptyState's (RebarXEditingTests.Cage.cs). Settings keeps its row.
            var store = new Store(Keyed.Where(k => k.Table != PileTables.Types).Select(k => k.Table).ToArray());
            // Cage shows the example's first type, P1, and a zone table that shows one type's zones names the type, as the table
            // may hold other types' zones (#1299 stage 5).
            var forP1 = new Dictionary<string, string>
            {
                [PileTables.Longitudinal] = "No longitudinal zones for P1 yet.",
                [PileTables.Spiral] = "No spiral zones for P1 yet.",
                [PileTables.Rings] = "No ring zones for P1 yet.",
            };
            With(store, rig =>
            {
                foreach ((string page, string table, string empty, string add) in Keyed.Where(k => k.Table != PileTables.Types))
                {
                    TableView view = rig.Open(page).Single(v => Grid(v).Schema.TableId == table);
                    Assert.True(view.ShowsEmpty, table);
                    Assert.Contains(forP1.TryGetValue(table, out string named) ? named : empty, Descendants(view).OfType<Label>().Select(l => l.Text));
                    // One Add, above the grid (#1887), in the table's words.
                    Button button = Assert.Single(Descendants(view).OfType<Button>(), b => b.Text == add);
                    Assert.Equal("table.add", button.Name);
                    // The «*» row is there, over the words.
                    Assert.Equal(1, Grid(view).RowCount);
                    Assert.Equal("*", Grid(view).Rows[0].HeaderCell.Value);

                    // Add makes a row: the empty state goes, and nothing is sent yet.
                    Press(button);
                    Assert.False(view.ShowsEmpty, table);
                    Assert.Equal(2, Grid(view).RowCount);
                    Assert.True(Grid(view).EditorRows[0].IsNew);
                }
                Assert.Equal(0, store.Tables.Calls);
            });
        }

        [Fact]
        public void Add_ThenType_InsertsOneRow()
        {
            var store = new Store();
            With(store, rig =>
            {
                TableView piles = rig.Open(RebarXContent.PilesPage).Single();
                TableEditor grid = Grid(piles);
                int rows = Example.Rows()[PileTables.Piles].Length;
                Assert.Equal(rows + 1, grid.RowCount);

                Press(Descendants(piles).OfType<Button>().Single(b => b.Name == "table.add" && b.Text == "Add pile"));
                Assert.Equal(rows + 2, grid.RowCount);
                Assert.Equal(rows, grid.CurrentCell.RowIndex);
                Assert.Equal(0, store.Tables.Calls);

                Type(grid, rows, RebarXTables.Piles.Columns[0].Header, "P99");

                Assert.Equal(1, store.Tables.Calls);
                TableSnapshot stored = store.Tables.Read(RebarXTables.Piles).Snapshot;
                Assert.Equal(rows + 1, stored.Rows.Count);
                Assert.Equal("P99", stored.Rows[rows].Key);
                Application.DoEvents();
                // The row is the table's now; the «*» row still ends the table, and the window's reads hold the new pile.
                Assert.Equal(rows + 2, grid.RowCount);
                Assert.False(grid.EditorRows[rows].IsNew);
                Assert.Equal("*", grid.Rows[rows + 1].HeaderCell.Value);
                Assert.Equal(rows + 1, rig.Content.Reads[RebarXTables.Piles].Snapshot.Rows.Count);
                Assert.Equal(rows + 1, rig.Content.Content.Page(RebarXContent.PilesPage).Count);
            });
        }

        [Fact]
        public void StarLine_FirstValue_InsertsRow_AndANewStarFollows()
        {
            var store = new Store();
            With(store, rig =>
            {
                TableEditor grid = Grid(rig.Open(RebarXContent.PileCapsPage).Single());
                Assert.Equal(2, grid.RowCount);
                Assert.Null(grid.Rows[0].HeaderCell.Value);
                Assert.Equal("*", grid.Rows[1].HeaderCell.Value);

                Type(grid, 1, RebarXTables.PileCaps.Columns[0].Header, "PC2");

                Assert.Equal(1, store.Tables.Calls);
                Assert.Equal(new[] { "PC1", "PC2" }, store.Tables.Read(RebarXTables.PileCaps).Snapshot.Rows.Select(r => r.Key));
                Application.DoEvents();
                Assert.Equal(3, grid.RowCount);
                Assert.Equal("PC2", grid.EditorRows[1].Key);
                Assert.Null(grid.Rows[1].HeaderCell.Value);
                Assert.Equal("*", grid.Rows[2].HeaderCell.Value);
                Assert.True(grid.EditorRows[2].IsNew);
            });
        }

        [Fact]
        public void Settings_TypedValue_IsOneSet_NoAddNoStar()
        {
            var store = new Store();
            With(store, rig =>
            {
                TableView settings = rig.Open(RebarXContent.SettingsPage).Single();
                TableEditor grid = Grid(settings);
                Assert.DoesNotContain(Descendants(settings).OfType<Button>(), b => b.Name == "table.add");
                Assert.Equal(1, grid.RowCount);
                Assert.Null(grid.Rows[0].HeaderCell.Value);

                string stock = RebarXTables.Settings.Columns[0].Header;
                Type(grid, 0, stock, "11000");

                Assert.Equal(1, store.Tables.Calls);
                TableSnapshot stored = store.Tables.Read(RebarXTables.Settings).Snapshot;
                Assert.Single(stored.Rows);
                Assert.Equal(CellValue.FromNumber(11000), stored.Rows[0][stock]);
                Application.DoEvents();
                Assert.Equal(1, grid.RowCount);
                Assert.Equal(CellValue.FromNumber(11000), rig.Content.Reads[RebarXTables.Settings].Snapshot.Rows[0][stock]);
            });
        }

        [Fact]
        public void Typing_a_projection_with_its_unit_warns_and_leaves_the_stored_number_unchanged()
        {
            var store = new Store();
            store.Tables.SetCell(PileTables.Settings, Sheet.HeaderRow + 1, "Bar projection", CellValue.FromNumber(40));
            With(store, rig =>
            {
                TableView settings = rig.Open(RebarXContent.SettingsPage).Single();
                DataGridViewRow row = Descendants(settings).OfType<DataGridView>().Where(g => g != Grid(settings))
                    .SelectMany(g => g.Rows.Cast<DataGridViewRow>()).Single(r => (string)r.Cells["Column"].Value == "Bar projection");
                DataGridView grid = row.DataGridView;
                grid.CurrentCell = row.Cells["Value"];
                Assert.True(grid.BeginEdit(true));
                grid.EditingControl.Text = "40d";
                grid.NotifyCurrentCellDirty(true);
                grid.CurrentCell = row.Cells["Unit"];
                Assert.Same(row.Cells["Unit"], grid.CurrentCell);
                Assert.Contains("Choose d or mm", row.Cells["Value"].ToolTipText);
                Assert.Equal("40", row.Cells["Value"].Value);
                Assert.Equal(CellValue.FromNumber(40), store.Tables.Read(RebarXTables.Settings).Snapshot.Rows[0]["Bar projection"]);
                Assert.Equal(0, store.Tables.Calls);
            });
        }

        [Fact]
        public void FirstWrite_ShowsTheUndoNotice_Once()
        {
            var store = new Store();
            var shell = new Shell();
            var module = new RebarXModule();
            module.Initialize(new Host(shell, store));
            Assert.True(module.RunEntryAsync(new EntryContext(RebarXModule.OpenCommand, Workbook, IntPtr.Zero), CancellationToken.None).IsCompleted);
            Assert.True(module.RunEntryAsync(new EntryContext(RebarXModule.OpenCommand, Workbook, IntPtr.Zero), CancellationToken.None).IsCompleted);
            Assert.Equal(2, shell.Opens.Count);

            With(store, rig =>
            {
                WindowPage caps() => rig.Content.Content.Page(RebarXContent.PileCapsPage);
                TableEditor grid = Grid(rig.Open(RebarXContent.PileCapsPage).Single());
                Assert.Empty(caps().Banners);

                // A change typed in the sheet is not the window's write: no notice, and the workbook's one is kept (rule 9,
                // #1318's gate, tests SHOULD-3).
                store.Tables.SetCell(PileTables.Caps, Sheet.HeaderRow + 1, RebarXTables.PileCaps.Columns[1].Header, CellValue.FromNumber(1100));
                store.Changed(PileTables.Caps);
                rig.Context.RunPosted();
                Application.DoEvents();
                Assert.Equal(CellValue.FromNumber(1100), rig.Content.Reads[RebarXTables.PileCaps].Snapshot.Rows[0][RebarXTables.PileCaps.Columns[1].Header]);
                Assert.Empty(caps().Banners);

                Type(grid, 1, RebarXTables.PileCaps.Columns[0].Header, "PC2");
                PageBanner notice = Assert.Single(caps().Banners);
                Assert.Equal("rebarx.undo-notice", notice.Id);
                Assert.Equal("Changes made here are undone with Ctrl+Z in this window; Excel's own undo list is cleared.", notice.Text);
                Assert.Equal(BannerKind.Info, notice.Kind);
                PageAction gotIt = Assert.Single(notice.Actions);
                Assert.Equal("Got it", gotIt.Label);

                // A second write shows no second notice; Got it closes it, and a third write brings nothing back.
                Application.DoEvents();
                Type(grid, 1, RebarXTables.PileCaps.Columns[1].Header, "1200");
                Assert.Single(caps().Banners);
                Press(gotIt);
                Assert.Empty(caps().Banners);
                Application.DoEvents();
                Type(grid, 1, RebarXTables.PileCaps.Columns[1].Header, "1300");
                Assert.Empty(caps().Banners);
                Assert.Equal(3, store.Tables.Calls);
            }, make: context => (RebarXContent)shell.Opens[0].Factory.Create(context));

            // A second window on the same workbook writes, and shows nothing.
            With(store, rig =>
            {
                TableEditor grid = Grid(rig.Open(RebarXContent.PileCapsPage).Single());
                Type(grid, 2, RebarXTables.PileCaps.Columns[0].Header, "PC3");
                Assert.Equal(4, store.Tables.Calls);
                Assert.Empty(rig.Content.Content.Page(RebarXContent.PileCapsPage).Banners);
            }, make: context => (RebarXContent)shell.Opens[1].Factory.Create(context));

            // Another workbook has its own.
            Assert.True(module.ClaimUndoNotice(new WorkbookRef("wb-2", "Other.xlsx")));
            Assert.False(module.ClaimUndoNotice(Workbook));
        }

        [Fact]
        public void ExcelSideChange_FollowedWithoutRecognize()
        {
            var store = new Store();
            With(store, rig =>
            {
                TableEditor grid = Grid(rig.Open(RebarXContent.PilesPage).Single());
                Control drawing = rig.Content.CreateTabBody(RebarXDrawingTab.TabId);
                string drawn = drawing.Controls.OfType<DrawingCanvas>().First().Scene.Version;
                WindowContent content = rig.Content.Content;
                string x = RebarXTables.Piles.Columns[2].Header;
                Assert.Single(store.Watchers);

                // The user types in the sheet; the store signals it, and nothing is read inside the signal.
                store.Tables.SetCell(PileTables.Piles, Sheet.HeaderRow + 1, x, CellValue.FromNumber(1234));
                int redraws = rig.Context.Redraws;
                store.Changed(PileTables.Piles);
                Assert.Equal(1, rig.Context.Posted);
                Assert.Equal(redraws, rig.Context.Redraws);
                Assert.NotEqual(CellValue.FromNumber(1234), rig.Content.Reads[RebarXTables.Piles].Snapshot.Rows[0][x]);

                rig.Context.RunPosted();
                Assert.Equal(CellValue.FromNumber(1234), rig.Content.Reads[RebarXTables.Piles].Snapshot.Rows[0][x]);
                // The drawing shows the new reads and the window is redrawn, with no Recognize: the content is the same.
                Assert.True(rig.Context.Redraws > redraws);
                Assert.NotEqual(drawn, drawing.Controls.OfType<DrawingCanvas>().First().Scene.Version);
                Assert.Same(content, rig.Content.Content);
                Application.DoEvents();
                Assert.Equal(CellValue.FromNumber(1234), grid.Rows[0].Cells[x].Value);

                // A signal that names no table reads them all.
                store.Tables.SetCell(PileTables.Piles, Sheet.HeaderRow + 1, x, CellValue.FromNumber(4321));
                store.Changed(null);
                rig.Context.RunPosted();
                Application.DoEvents();
                Assert.Equal(CellValue.FromNumber(4321), grid.Rows[0].Cells[x].Value);
                Assert.Equal(0, store.Tables.Calls);

                // The signal stops with the content; one that comes after reads nothing.
                rig.Content.Dispose();
                Assert.Equal(1, store.WatchesDisposed);
                store.Changed(PileTables.Piles);
                rig.Context.RunPosted();
                drawing.Dispose();
            });
        }

        [Fact]
        public void NoStore_OpensReadOnly_AsToday()
        {
            var store = new Store(PileTables.Caps);
            With(store, rig => AssertOnlyShows(store, rig), withStore: false);
        }

        [Fact]
        public void NoWorkbookOrNoHasher_OpensReadOnly_AsToday()
        {
            // Rule 1, #1318's gate, tests SHOULD-6: a store with no workbook, or with no hasher, only shows, as with no store.
            var noWorkbook = new Store(PileTables.Caps);
            With(noWorkbook, rig => AssertOnlyShows(noWorkbook, rig),
                 make: context => new RebarXContent(context, noWorkbook.Counted, hasher: TextHasher.Instance, workbook: null, store: noWorkbook));
            var noHasher = new Store(PileTables.Caps);
            With(noHasher, rig => AssertOnlyShows(noHasher, rig),
                 make: context => new RebarXContent(context, noHasher.Counted, hasher: null, workbook: Workbook, store: noHasher));
        }

        // The window as it opens with no way to write: the tables show, with no Add, no «*» row, no write and no watch.
        private static void AssertOnlyShows(Store store, Rig rig)
        {
            TableView piles = rig.Open(RebarXContent.PilesPage).Single();
            TableEditor grid = Grid(piles);
            int rows = Example.Rows()[PileTables.Piles].Length;
            Assert.Equal(rows, grid.RowCount);
            Assert.All(grid.Rows.Cast<DataGridViewRow>(), r => Assert.Null(r.HeaderCell.Value));
            Assert.DoesNotContain(Descendants(piles).OfType<Button>(), b => b.Name == "table.add");

            // Typed in the window, nothing reaches the workbook.
            Type(grid, 0, RebarXTables.Piles.Columns[2].Header, "77");
            Application.DoEvents();
            Assert.Equal(0, store.Tables.Calls);

            // An empty table says so, with no Add to press.
            TableView caps = rig.Open(RebarXContent.PileCapsPage).Single();
            Assert.True(caps.ShowsEmpty);
            Assert.Contains("No pile caps yet.", Descendants(caps).OfType<Label>().Select(l => l.Text));
            Assert.Empty(Descendants(caps).OfType<Button>());
            Assert.Equal(0, Grid(caps).RowCount);
            Assert.Empty(store.Watchers);
        }

        [Fact]
        public void OpenAndRecognize_ReadEachTableOnce()
        {
            // #1318's gate, performance S1: the service's reload is the one read of each table, at the open and at a Recognize.
            var store = new Store();
            With(store, rig =>
            {
                Assert.All(RebarXTables.All, schema => Assert.Equal(1, store.Counted.ReadsOf(schema.TableId)));
                Assert.True(rig.Content.Reads[RebarXTables.Piles].Found);

                rig.Open(RebarXContent.PilesPage);
                Press(RecognizeAgain(rig, RebarXContent.PilesPage));
                Assert.All(RebarXTables.All, schema => Assert.Equal(2, store.Counted.ReadsOf(schema.TableId)));
                Assert.Equal(Example.Rows()[PileTables.Piles].Length, rig.Content.Reads[RebarXTables.Piles].Snapshot.Rows.Count);
            });
        }

        [Fact]
        public void Cage_SectionHeadings_Paint()
        {
            // #1357 fault 4, on the owner's page: each heading's font was made again for its Add zone and the one it held was
            // disposed, so Longitudinal, Spiral and Rings painted as red X boxes.
            var store = new Store();
            With(store, rig =>
            {
                TableView[] views = rig.Open(RebarXContent.CagePage);
                Assert.Equal(new[] { "Longitudinal", "Spiral", "Rings" }, views.Select(v => v.Caption));
                foreach (TableView view in views)
                {
                    Label heading = Descendants(view).OfType<Label>().Single(l => l.Text == view.Caption);
                    Assert.True(DeleteObject(heading.Font.ToHfont()), view.Caption);
                    using (var bitmap = new Bitmap(Math.Max(1, heading.Width), Math.Max(1, heading.Height)))
                    using (Graphics graphics = Graphics.FromImage(bitmap))
                    {
                        typeof(Control).GetMethod("OnPaint", BindingFlags.Instance | BindingFlags.NonPublic)
                                       .Invoke(heading, new object[] { new PaintEventArgs(graphics, new Rectangle(Point.Empty, bitmap.Size)) });
                    }
                }
            });
        }

        [DllImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DeleteObject(IntPtr handle);

        [Fact]
        public void StarLine_ShowsNoDerivedOrFallbackValue()
        {
            // #1318's gate, quality S1: the zone tables' italic From–to, and Pile types' Cover from Settings, stay off the «*» row.
            var store = new Store();
            With(store, rig =>
            {
                foreach (TableView view in rig.Open(RebarXContent.CagePage))
                {
                    TableEditor zones = Grid(view);
                    DataGridViewRow star = zones.Rows[zones.RowCount - 1];
                    Assert.Equal("*", star.HeaderCell.Value);
                    object span = star.Cells[RebarXDerived.SpanHeader].Value;
                    Assert.True(span == null || ((CellValue)span).IsBlank, Grid(view).Schema.TableId);
                    // A row above still has its From–to.
                    Assert.False(((CellValue)zones.Rows[0].Cells[RebarXDerived.SpanHeader].Value).IsBlank);
                }

                TableEditor types = Grid(rig.Open(RebarXContent.PileTypesPage).Single());
                string cover = RebarXTables.HeaderOf(PileTables.Types, PileTables.Cover);
                DataGridViewRow typeStar = types.Rows[types.RowCount - 1];
                Assert.Equal("*", typeStar.HeaderCell.Value);
                Assert.True(string.IsNullOrEmpty(typeStar.Cells[cover].FormattedValue as string));
            });
        }

        [Fact]
        public void TypeFallbacks_FollowSettingsAndPiles_WithoutRecognize()
        {
            // #1318's gate, quality S2: the italic Cover and Pile count follow a change in the sheet.
            var store = new Store();
            string cover = RebarXTables.HeaderOf(PileTables.Types, PileTables.Cover);
            string count = RebarXTables.HeaderOf(PileTables.Types, PileTables.PileCount);
            store.Tables.SetCell(PileTables.Types, Sheet.HeaderRow + 1, cover, CellValue.Empty);
            store.Tables.SetCell(PileTables.Types, Sheet.HeaderRow + 1, count, CellValue.Empty);
            With(store, rig =>
            {
                TableEditor types = Grid(rig.Open(RebarXContent.PileTypesPage).Single());
                Assert.Equal("75", types.Rows[0].Cells[cover].FormattedValue);
                Assert.Equal("24", types.Rows[0].Cells[count].FormattedValue);

                store.Tables.SetCell(PileTables.Settings, Sheet.HeaderRow + 1, RebarXTables.HeaderOf(PileTables.Settings, PileTables.Cover),
                                     CellValue.FromNumber(80));
                store.Tables.SetCell(PileTables.Piles, Sheet.HeaderRow + 1, RebarXTables.HeaderOf(PileTables.Piles, PileTables.Type),
                                     CellValue.FromText("P2"));
                store.Changed(null);
                rig.Context.RunPosted();
                Application.DoEvents();

                Assert.Equal("80", types.Rows[0].Cells[cover].FormattedValue);
                Assert.Equal("23", types.Rows[0].Cells[count].FormattedValue);
            });
        }

        [Fact]
        public void UndoNotice_ClosedByItsX_DoesNotComeBackAtRecognize()
        {
            // #1318's gate, requirements S1: the window's × counts as seen, as Got it does (rule 9).
            var store = new Store();
            int claims = 0;
            With(store, rig =>
            {
                WindowPage caps() => rig.Content.Content.Page(RebarXContent.PileCapsPage);
                TableEditor grid = Grid(rig.Open(RebarXContent.PileCapsPage).Single());
                Type(grid, 1, RebarXTables.PileCaps.Columns[0].Header, "PC2");
                Assert.Single(caps().Banners);

                // Open, it stays on its page across a Recognize.
                Press(RecognizeAgain(rig, RebarXContent.PileCapsPage));
                Assert.Single(caps().Banners, b => b.Id == "rebarx.undo-notice");

                // The ×, as PageArea.CloseBanner closes it: on the page, with nothing said to the content.
                Assert.True(caps().Close("rebarx.undo-notice"));
                Press(RecognizeAgain(rig, RebarXContent.PileCapsPage));
                Assert.Empty(caps().Banners);
                Assert.Equal(1, claims);
            }, make: context => new RebarXContent(context, store.Counted, hasher: TextHasher.Instance, workbook: Workbook, store: store,
                                                  claimUndoNotice: () => claims++ == 0));
        }

        [Fact]
        public void Recognize_WithAStore_ReloadsOnce_AndOnlyTheNewViewsTakeData()
        {
            // Rules 3 and 11, #1318's gate, tests SHOULD-1: a Recognize reloads the service, which is not followed as a change
            // of its own; the old views are detached and the new ones attached, one connection each.
            var store = new Store();
            With(store, rig =>
            {
                string key = RebarXTables.PileCaps.Columns[0].Header;
                string depth = RebarXTables.PileCaps.Columns[1].Header;
                TableEditor old = Grid(rig.Open(RebarXContent.PileCapsPage).Single());
                Assert.Single(Attached(rig));
                Type(old, 1, key, "PC2");
                Assert.Equal(1, store.Tables.Calls);
                Application.DoEvents();

                // Changed in the sheet with no signal: only the Recognize's reload brings it.
                store.Tables.SetCell(PileTables.Caps, Sheet.HeaderRow + 1, depth, CellValue.FromNumber(1700));
                int redraws = rig.Context.Redraws;
                Press(RecognizeAgain(rig, RebarXContent.PileCapsPage));
                Assert.Equal(redraws + 1, rig.Context.Redraws);
                Assert.True(old.IsDisposed);

                TableEditor fresh = Grid(Descendants(rig.Form).OfType<TableView>().Single(v => !v.IsDisposed));
                Assert.Single(Attached(rig));
                Assert.Equal(CellValue.FromNumber(1700), fresh.Rows[0].Cells[depth].Value);
                Assert.Equal("PC2", fresh.EditorRows[1].Key);
                Assert.Equal("*", fresh.Rows[2].HeaderCell.Value);

                // A write from the new view is one call, as before the Recognize.
                Type(fresh, 2, key, "PC3");
                Assert.Equal(2, store.Tables.Calls);
                Assert.Equal(new[] { "PC1", "PC2", "PC3" }, store.Tables.Read(RebarXTables.PileCaps).Snapshot.Rows.Select(r => r.Key));
            });
        }

        [Fact]
        public void Dispose_DetachesTheTablesAndTheService()
        {
            // Rule 2, #1318's gate, tests SHOULD-2: with the content go its tables' connections, its handler on the service,
            // and a read already posted.
            var store = new Store();
            With(store, rig =>
            {
                TableEditor grid = Grid(rig.Open(RebarXContent.PileCapsPage).Single());
                Control drawing = rig.Content.CreateTabBody(RebarXDrawingTab.TabId);
                string depth = RebarXTables.PileCaps.Columns[1].Header;
                Assert.Single(Attached(rig));
                Assert.Contains(rig.Content, ServiceHandlers(rig));

                // A change in the sheet whose read is posted, then the content goes before the post runs.
                store.Tables.SetCell(PileTables.Piles, Sheet.HeaderRow + 1, RebarXTables.Piles.Columns[2].Header, CellValue.FromNumber(1900));
                store.Changed(PileTables.Piles);
                Assert.Equal(1, rig.Context.Posted);
                int reads = store.Counted.ReadsOf(PileTables.Piles);
                IReadOnlyDictionary<TableSchema, ReadResult> before = rig.Content.Reads;
                rig.Content.Dispose();
                Assert.Empty(Attached(rig));
                Assert.DoesNotContain(rig.Content, ServiceHandlers(rig));

                int redraws = rig.Context.Redraws;
                string drawn = drawing.Controls.OfType<DrawingCanvas>().First().Scene.Version;
                rig.Context.RunPosted();
                Application.DoEvents();
                Assert.Equal(reads, store.Counted.ReadsOf(PileTables.Piles));
                Assert.Same(before, rig.Content.Reads);
                Assert.Equal(redraws, rig.Context.Redraws);
                Assert.Equal(drawn, drawing.Controls.OfType<DrawingCanvas>().First().Scene.Version);

                // A value typed in the view after the content went reaches nothing.
                Type(grid, 0, depth, "1650");
                Application.DoEvents();
                Assert.Equal(0, store.Tables.Calls);
                drawing.Dispose();
            });
        }

        [Fact]
        public void ReadOnlyTable_ItsAdd_AddsNothing()
        {
            // #1318's gate, tests SHOULD-4: a table's Add asks the view whether a row can be added now.
            var store = new Store(PileTables.Caps);
            With(store, rig =>
            {
                TableView caps = rig.Open(RebarXContent.PileCapsPage).Single();
                Button add = Descendants(caps).OfType<Button>().Single(b => b.Text == "Add pile cap");
                Grid(caps).SetReadOnly("The workbook is read-only.");
                Assert.Equal(0, Grid(caps).RowCount);

                Press(add);
                Assert.Equal(0, Grid(caps).RowCount);
                Assert.True(caps.ShowsEmpty);
                Assert.Equal(0, store.Tables.Calls);
            });
        }

        // The content's connections to the service now (RebarXContent._attached).
        private static List<IDisposable> Attached(Rig rig) =>
            (List<IDisposable>)typeof(RebarXContent).GetField("_attached", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(rig.Content);

        // Whose handlers the content's service holds on its ModelChanged.
        private static object[] ServiceHandlers(Rig rig)
        {
            var edits = (EditService)typeof(RebarXContent).GetField("_edits", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(rig.Content);
            var handlers = (Delegate)typeof(EditService).GetField("ModelChanged", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(edits);
            return handlers == null ? new object[0] : handlers.GetInvocationList().Select(d => d.Target).ToArray();
        }

        private static PageAction RecognizeAgain(Rig rig, string pageId) =>
            rig.Content.Content.Page(pageId).OtherActions.Single(a => a.Id == RebarXContent.RecognizeAgainAction);

        // ---- The rig ----

        private static TableEditor Grid(TableView view) => view.Controls.OfType<TableEditor>().Single();

        /// <summary>Opens Windows' editor on a cell, types into it, and commits it, as Enter does.</summary>
        internal static void Type(TableEditor grid, int row, string column, string text)
        {
            grid.CurrentCell = grid.Rows[row].Cells[column];
            Assert.True(grid.BeginEdit(true));
            grid.EditingControl.Text = text;
            grid.NotifyCurrentCellDirty(true);
            Assert.True(grid.EndEdit());
        }

        // A click on a button of a form never shown: Windows' PerformClick asks for a button that can be selected.
        private static void Press(Button button) =>
            typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(button, new object[] { EventArgs.Empty });

        // Presses a banner's action as the window does.
        private static void Press(PageAction action) =>
            Assert.True(new ButtonSlot(ButtonScope.Fixed, action.Id, null, action.Action).Press());

        internal static IEnumerable<Control> Descendants(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                yield return child;
                foreach (Control grandchild in Descendants(child)) yield return grandchild;
            }
        }

        /// <summary>The pieces one test works with: the content, the window's side, and the form the bodies sit in.</summary>
        private sealed class Rig
        {
            public RebarXContent Content;
            public EditingContext Context;
            public Form Form;

            /// <summary>A page's body as the window gets it, in the form, with every handle made; its tables in order.</summary>
            public TableView[] Open(string pageId)
            {
                Control body = Content.CreatePageBody(pageId);
                Form.Controls.Add(body);
                IntPtr made = Form.Handle;
                TableView[] views = Descendants(body).OfType<TableView>().ToArray();
                foreach (TableView view in views)
                {
                    IntPtr own = view.Handle;
                }
                return views;
            }
        }

        /// <summary>
        /// RebarX's content over a window's view whose handle is never made, the example's seven tables in an in-memory
        /// store, and a form, never shown, for the pages' bodies. <paramref name="make"/> makes the content another way (the
        /// module's); without the store the content only reads, as a host without one.
        /// </summary>
        private static void With(Store store, Action<Rig> act, bool withStore = true, Func<IShellContext, RebarXContent> make = null)
        {
            using (var owner = new Form { ShowInTaskbar = false })
            using (var window = new ShellWindow(new EditingWindowApi(), owner.Handle, 600, 400))
            using (var view = new WindowView(window, WindowTheme.Contrast(), new EditingFrameApi()))
            {
                var context = new EditingContext(view);
                RebarXContent made = make != null ? make(context)
                    : new RebarXContent(context, store.Counted, hasher: TextHasher.Instance, workbook: Workbook, store: withStore ? store : null);
                using (RebarXContent content = made)
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(800, 600) })
                    act(new Rig { Content = content, Context = context, Form = form });
            }
        }

        /// <summary>The host's table store over the example's tables in memory, less those given empty.</summary>
        internal sealed class Store : IWorkbookTableStore, IWorkbookTables
        {
            public Store(params string[] empty)
            {
                Tables = new InMemoryTableStore(TextHasher.Instance);
                foreach (TableSchema schema in RebarXTables.All)
                {
                    object[][] rows = empty.Contains(schema.TableId) ? new object[0][] : Example.Rows()[schema.TableId];
                    Tables.Add(schema.TableId, schema.DefaultName, Sheet.HeaderRow, schema.Columns.Select(c => c.Header).ToArray(),
                               rows.Select(r => (IReadOnlyList<CellValue>)Enumerable.Range(0, schema.Columns.Count)
                                                                                     .Select(i => Cell(i < r.Length ? r[i] : null)).ToArray()));
                }
                Counted = new CountingStore(Tables);
            }

            /// <summary>
            /// The same store, each table the dictionary names holding its rows, as typed into the sheet, and every other table
            /// the example's (#1299 part b: two pile types and their zones).
            /// </summary>
            public Store(Dictionary<string, object[][]> rows)
            {
                Tables = new InMemoryTableStore(TextHasher.Instance);
                foreach (TableSchema schema in RebarXTables.All)
                {
                    object[][] table;
                    object[][] held = rows.TryGetValue(schema.TableId, out table) ? table : Example.Rows()[schema.TableId];
                    Tables.Add(schema.TableId, schema.DefaultName, Sheet.HeaderRow, schema.Columns.Select(c => c.Header).ToArray(),
                               held.Select(r => (IReadOnlyList<CellValue>)Enumerable.Range(0, schema.Columns.Count)
                                                                                    .Select(i => Cell(i < r.Length ? r[i] : null)).ToArray()));
                }
                Counted = new CountingStore(Tables);
            }

            public InMemoryTableStore Tables { get; }

            /// <summary>The tables as the window reads and writes them, counting each table's reads.</summary>
            public CountingStore Counted { get; private set; }

            public List<Action<string>> Watchers { get; } = new List<Action<string>>();

            public int WatchesDisposed { get; private set; }

            public ITableStore StoreFor(WorkbookRef workbook) => Counted;

            public ITableReader ReaderFor(WorkbookRef workbook) => Counted;

            public IDisposable WatchChanges(WorkbookRef workbook, IReadOnlyList<TableSchema> schemas, Action<string> changed)
            {
                Watchers.Add(changed);
                return new Watch(this, changed);
            }

            /// <summary>Puts a table back in, holding these rows as typed into the sheet, as the user adds its sheet again.</summary>
            public void Put(string tableId, object[][] rows)
            {
                TableSchema schema = RebarXTables.All.Single(s => s.TableId == tableId);
                Tables.Add(schema.TableId, schema.DefaultName, Sheet.HeaderRow, schema.Columns.Select(c => c.Header).ToArray(),
                           rows.Select(r => (IReadOnlyList<CellValue>)Enumerable.Range(0, schema.Columns.Count)
                                                                                .Select(i => Cell(i < r.Length ? r[i] : null)).ToArray()));
            }

            /// <summary>The host's signal after a burst of changes, as Excel's thread gives it.</summary>
            public void Changed(string tableId)
            {
                foreach (Action<string> watcher in Watchers.ToList()) watcher(tableId);
            }

            // A bool is Excel's TRUE or FALSE, as the box beside the code holds it (#1556): read as a number, 1, the core refuses
            // it as a box that is neither (the review of #1626).
            private static CellValue Cell(object cell) =>
                cell == null ? CellValue.Empty : cell is string text ? CellValue.FromText(text)
                : cell is bool flag ? CellValue.FromBoolean(flag) : CellValue.FromNumber(Convert.ToDouble(cell));

            private sealed class Watch : IDisposable
            {
                private readonly Store _store;
                private readonly Action<string> _changed;

                public Watch(Store store, Action<string> changed)
                {
                    _store = store;
                    _changed = changed;
                }

                public void Dispose()
                {
                    if (!_store.Watchers.Remove(_changed)) return;
                    _store.WatchesDisposed++;
                }
            }
        }

        /// <summary>A store that counts the reads of each table and passes everything on.</summary>
        internal sealed class CountingStore : ITableStore
        {
            private readonly ITableStore _store;
            private readonly Dictionary<string, int> _reads = new Dictionary<string, int>(StringComparer.Ordinal);

            public CountingStore(ITableStore store)
            {
                _store = store;
            }

            public int ReadsOf(string tableId)
            {
                int reads;
                return _reads.TryGetValue(tableId, out reads) ? reads : 0;
            }

            /// <summary>The tables every read of which is refused, as Excel refuses a table while a cell in it is being edited.</summary>
            public HashSet<string> Refused { get; } = new HashSet<string>(StringComparer.Ordinal);

            public ReadResult Read(TableSchema schema)
            {
                _reads[schema.TableId] = ReadsOf(schema.TableId) + 1;
                if (Refused.Contains(schema.TableId)) return ReadResult.Fail(WriteOutcome.Busy, "editing");
                ReadResult read = _store.Read(schema);
                return Formulas.Contains(schema.TableId) || FormulaTable == schema.TableId
                    ? WithFormulas(schema, read.Snapshot, FormulaTable == schema.TableId) : read;
            }

            /// <summary>The tables every read of which says the body holds a formula, as Excel's <c>HasFormula</c> does.</summary>
            public HashSet<string> Formulas { get; } = new HashSet<string>(StringComparer.Ordinal);

            public string FormulaTable { get; set; }

            private static ReadResult WithFormulas(TableSchema schema, TableSnapshot table, bool typeFormula)
            {
                int columns = table.Headers.Count, rows = table.Rows.Count;
                var header = (object[,])Array.CreateInstance(typeof(object), new[] { 1, columns }, new[] { 1, 1 });
                var body = (object[,])Array.CreateInstance(typeof(object), new[] { rows, columns }, new[] { 1, 1 });
                for (int c = 0; c < columns; c++)
                {
                    header[1, c + 1] = table.Headers[c];
                    for (int r = 0; r < rows; r++) body[r + 1, c + 1] = ExcelValues.ToValue2(table.Rows[r][table.Headers[c]]);
                }
                var formulas = (object[,])body.Clone();
                if (typeFormula) formulas[1, table.Headers.ToList().IndexOf("Type") + 1] = "=A1";
                return ReadResult.Of(TableReading.Read(schema, new RawTable(table.ExcelName, table.HeaderRow, columns, header, rows, body, true,
                    typeFormula ? formulas : null), TextHasher.Instance));
            }

            /// <summary>What Excel does right after it wrote, such as turning busy before the table is read back.</summary>
            public Action AfterWrite { get; set; }

            public string LockedTable { get; set; }

            public WriteResult Write(TableSchema schema, IReadOnlyList<CellWrite> writes)
            {
                if (schema.TableId == LockedTable) return WriteResult.Fail(WriteOutcome.Locked, "Locked");
                WriteResult result = _store.Write(schema, writes);
                AfterWrite?.Invoke();
                return result;
            }

            public WriteResult InsertFails { get; set; }

            public WriteResult InsertRows(TableSchema schema, int position, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows)
            {
                WriteResult result = InsertFails ?? _store.InsertRows(schema, position, rows);
                AfterWrite?.Invoke();
                return result;
            }

            /// <summary>What every delete ends in where it is set, as Excel refuses one on a protected sheet whose cells are unlocked.</summary>
            public WriteResult DeleteFails { get; set; }

            public WriteResult DeleteRows(TableSchema schema, IReadOnlyList<RowRef> rows) 
            {
                WriteResult result = DeleteFails ?? _store.DeleteRows(schema, rows);
                AfterWrite?.Invoke();
                return result;
            }
        }

        private sealed class Shell : IShell
        {
            public List<(IShellContentFactory Factory, WorkbookRef Workbook)> Opens { get; } = new List<(IShellContentFactory, WorkbookRef)>();

            public void OpenOrActivate(IShellContentFactory factory, WorkbookRef workbook) => Opens.Add((factory, workbook));
        }

        /// <summary>A host with the store, its reader and a hasher; no result sheets and no table creation.</summary>
        private sealed class Host : IModuleHost
        {
            private readonly object[] _services;

            public Host(IShell shell, Store store)
            {
                Shell = shell;
                _services = new object[] { store, TextHasher.Instance };
            }

            public IModuleLog Log => null;
            public IDialogs Dialogs => null;
            public IUiDispatcher Ui => null;
            public CancellationToken ShutdownToken => CancellationToken.None;
            public Version HostVersion { get; } = new Version(1, 0, 1, 0);
            public IShell Shell { get; }

            public bool TryGetService<T>(out T service) where T : class
            {
                service = _services.OfType<T>().FirstOrDefault();
                return service != null;
            }
        }
    }

    /// <summary>
    /// The window's side of RebarX's content for these tests: its tables are the view's; its dispatcher keeps each post
    /// until the test runs them (<see cref="RunPosted"/>); it counts redraws and canvases, and keeps the tabs asked for.
    /// </summary>
    internal sealed class EditingContext : IShellContext, IShellTabs, IShellPages, IShellFindings, IShellLinks, IShellDispatcher, IModuleLog, IShellValidation
    {
        private readonly WindowView _view;
        private readonly List<Action> _posted = new List<Action>();

        public EditingContext(WindowView view)
        {
            _view = view;
        }

        public int Redraws { get; private set; }

        public List<string> TabsShown { get; } = new List<string>();

        public List<string> Warnings { get; } = new List<string>();

        public List<Exception> Errors { get; } = new List<Exception>();

        /// <summary>The host's validation scheduler (#870): none unless a test sets one, as in the gallery.</summary>
        public IValidationScheduler Scheduler { get; set; }

        public int Posted => _posted.Count;

        public IWorkbookInfo Workbook => null;
        /// <summary>A context with no dispatcher, as a host may give (#870 part 3's gate, SHOULD-1).</summary>
        public bool WithoutDispatcher { get; set; }

        /// <summary>The dispatcher of a window that is shown, in the place of the test's own.</summary>
        public IShellDispatcher Window { get; set; }

        /// <summary>What a redraw does in a window that is shown.</summary>
        public Action Redrawn { get; set; }

        public IShellDispatcher Dispatcher => WithoutDispatcher ? null : Window ?? this;
        public IDialogs Dialogs { get; set; }
        /// <summary>A context with no log, as the test host's is (#870 part 3's gate, SHOULD-1).</summary>
        public bool WithoutLog { get; set; }

        public IModuleLog Log => WithoutLog ? null : this;
        public void Redraw()
        {
            Redraws++;
            Redrawn?.Invoke();
        }

        public TableView CreateTable(TableSchema schema) =>
            _view != null ? _view.CreateTable(schema) : throw new InvalidOperationException("No window here.");

        public ChoiceRow CreateChoiceRow(string label) =>
            _view != null ? _view.CreateChoiceRow(label) : throw new InvalidOperationException("No window here.");

        public LinkLine CreateLink(string text) => _view.CreateLink(text);

        public mbi.platform.drawing.DrawingCanvas CreateCanvas(string caption)
        {
            return new mbi.platform.drawing.DrawingCanvas { AccessibleName = caption };
        }

        public void ShowTab(string tabId) => TabsShown.Add(tabId);

        /// <summary>The pages asked for, each opened by <see cref="OpenPage"/> where a test sets it, as the window opens it.</summary>
        public List<string> PagesShown { get; } = new List<string>();

        public Action<string> OpenPage { get; set; }

        public void ShowPage(string pageId)
        {
            PagesShown.Add(pageId);
            OpenPage?.Invoke(pageId);
        }

        public FindingsList CreateFindingsList(mbi.platform.validation.IFindingsView findings, Func<mbi.platform.validation.Finding, string> place,
                                               FindingsListOptions options) => _view.CreateFindingsList(findings, place, options);

        public bool IsUiThread => true;
        public void Post(Action action) => _posted.Add(action);

        /// <summary>Runs the first action posted, as one turn of the window's message loop does.</summary>
        public void RunOnePosted()
        {
            Action next = _posted[0];
            _posted.RemoveAt(0);
            next();
        }

        /// <summary>Runs what was posted, as the window's message loop does, until nothing is left.</summary>
        public void RunPosted()
        {
            while (_posted.Count > 0)
            {
                Action next = _posted[0];
                _posted.RemoveAt(0);
                next();
            }
        }

        public void Info(string message) { }
        public void Warning(string message) => Warnings.Add(message);
        public void Error(string message, Exception exception) => Errors.Add(exception);
    }

    /// <summary>The window's native calls, none of which a window never shown makes.</summary>
    internal sealed class EditingWindowApi : IShellWindowApi
    {
        private static readonly MonitorInfo Screen = new MonitorInfo(new Rectangle(0, 0, 1920, 1080), new Rectangle(0, 0, 1920, 1040), 96, true);

        public int DpiOf(IntPtr hwnd) => 96;
        public bool TryGetPlacement(IntPtr hwnd, out Rectangle normal, out bool maximized)
        {
            normal = Rectangle.Empty;
            maximized = false;
            return false;
        }
        public bool SetPlacement(IntPtr hwnd, Rectangle normal) => true;
        public void SetBounds(IntPtr hwnd, Rectangle bounds) { }
        public IReadOnlyList<MonitorInfo> Monitors() => new[] { Screen };
        public MonitorInfo MonitorOf(IntPtr hwnd) => Screen;
        public Point PrimaryWorkAreaOrigin() => Point.Empty;
        public bool IsWindow(IntPtr hwnd) => true;
        public void Restore(IntPtr hwnd) { }
        public IntPtr Foreground() => IntPtr.Zero;
        public void Activate(IntPtr hwnd) { }

        public IDisposable RouteKeys(Control window) => new NoRoute();

        private sealed class NoRoute : IDisposable
        {
            public void Dispose() { }
        }
    }

    internal sealed class EditingFrameApi : IWindowFrameApi
    {
        public IntPtr DefWindowProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam) => IntPtr.Zero;
        public int ResizeFrameHeight(IntPtr hwnd) => 8;
        public int ResizeFrameWidth(IntPtr hwnd) => 8;
        public int ResizeCornerWidth(IntPtr hwnd) => 20;
        public bool IsMaximized(IntPtr hwnd) => false;
        public void FrameChanged(IntPtr hwnd) { }
        public bool SetEdgeColour(IntPtr hwnd, Color colour) => true;
        public bool SetCorner(IntPtr hwnd) => true;
        public void SystemCommand(IntPtr hwnd, int command) { }
        public void TrackNonClientLeave(IntPtr hwnd) { }
        public void SetExplorerLook(IntPtr hwnd, bool on, bool dark) { }
        public bool AnimatesClientArea() => false;
        public bool SetTaskbarIdentity(IntPtr hwnd, string id) => true;
    }
}
