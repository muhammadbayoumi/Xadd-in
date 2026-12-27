using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.window.core;
using Xunit;

namespace RebarX.UI.Tests
{
    public partial class RebarXEditingTests
    {
        private static bool Command(Control target, Keys key)
        {
            Message message = Message.Create(target.Handle, 0x100, (System.IntPtr)(int)(key & Keys.KeyCode), System.IntPtr.Zero);
            return (bool)typeof(Control).GetMethod("ProcessCmdKey", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(target, new object[] { message, Keys.Control | key });
        }

        private static void Step(Rig rig, Control target, Keys key = Keys.Z)
        {
            Assert.True(Command(target, key));
            Application.DoEvents();
            rig.Context.RunPosted();
        }

        private static CellValue Easting(Store store) => store.Tables.Read(RebarXTables.Piles).Snapshot.Rows[0]["Easting"];

        [Fact]
        public void Undo_ReturnsToEasting_AndBothRedoKeysBringItBack()
        {
            var store = new Store();
            With(store, rig =>
            {
                TableEditor grid = Grid(rig.Open(RebarXContent.PilesPage).Single());
                Type(grid, 0, "Easting", "77");
                Application.DoEvents();
                grid.CurrentCell = grid.Rows[3].Cells["Northing"];
                Step(rig, grid);
                Assert.Equal(CellValue.FromNumber(1000), Easting(store));
                Assert.Same(grid.Rows[0].Cells["Easting"], grid.CurrentCell);
                Assert.Equal(Easting(store), grid.CurrentCell.Value);
                Step(rig, grid, Keys.Y);
                Assert.Equal(CellValue.FromNumber(77), Easting(store));
                Step(rig, grid);
                Assert.Equal(CellValue.FromNumber(1000), Easting(store));
                Step(rig, grid, Keys.Shift | Keys.Z);
                Assert.Equal(CellValue.FromNumber(77), Easting(store));
            });
        }

        [Fact]
        public void Undo_FromPileCaps_OpensPiles()
        {
            var store = new Store();
            With(store, rig =>
            {
                Type(Grid(rig.Open(RebarXContent.PilesPage).Single()), 0, "Easting", "77");
                Application.DoEvents();
                Step(rig, Grid(rig.Open(RebarXContent.PileCapsPage).Single()));
                Assert.Equal(CellValue.FromNumber(1000), Easting(store));
                Assert.Equal(RebarXContent.PilesPage, Assert.Single(rig.Context.PagesShown));
            });
        }

        [Fact]
        public void Undo_InAnOpenCell_LeavesTheStoreAlone()
        {
            var store = new Store();
            With(store, rig =>
            {
                TableEditor grid = Grid(rig.Open(RebarXContent.PilesPage).Single());
                Type(grid, 0, "Easting", "77");
                Application.DoEvents();
                Assert.True(grid.BeginEdit(true));
                grid.EditingControl.Text = "88";
                Command(grid.EditingControl, Keys.Z);
                Assert.Equal(1, store.Tables.Calls);
                Assert.Equal(CellValue.FromNumber(77), Easting(store));
            });
        }

        [Fact]
        public void Undo_WhoseWindowClosesMeanwhile_GoesNowhere()
        {
            With(new Store(), rig =>
            {
                TableEditor grid = Grid(rig.Open(RebarXContent.PilesPage).Single());
                Type(grid, 0, "Easting", "77");
                Application.DoEvents();
                Assert.True(Command(grid, Keys.Z));
                rig.Content.Dispose();
                Application.DoEvents();
                rig.Context.RunPosted();
                Assert.Empty(rig.Context.PagesShown);
            });
        }

        [Fact]
        public void Undo_FromCageChoices_ReturnsToTheEditedZone()
        {
            With(TwoTypes(), rig =>
            {
                TableEditor grid = Grid(rig.Open(RebarXContent.CagePage)[0]);
                object before = grid.Rows[1].Cells[LengthHeader].Value;
                Type(grid, 1, LengthHeader, "11000");
                Application.DoEvents();
                rig.Content.ChooseCageType("P2");
                Step(rig, rig.Content.TypeRow);
                Assert.Equal("P1", rig.Content.TypeRow.Chosen);
                Assert.Same(grid.Rows[1].Cells[LengthHeader], grid.CurrentCell);
                Assert.Equal(before, grid.CurrentCell.Value);
            });
        }

        [Fact]
        public void LateUndo_RefusedZoneInsertLeavesTheSheetAndUndoIntact()
        {
            Store store = ThreeZones();
            With(store, rig =>
            {
                TableView view = rig.Open(RebarXContent.CagePage)[0];
                string[] before = Stored(store, PileTables.Longitudinal).ToArray();
                DeleteZone(view, 0);
                Application.DoEvents();
                string[] deleted = Stored(store, PileTables.Longitudinal).ToArray();
                store.Counted.InsertFails = WriteResult.Fail(WriteOutcome.Busy, "editing");
                Step(rig, Grid(view));
                Assert.Equal(deleted, Stored(store, PileTables.Longitudinal));
                Assert.Contains("Nothing was undone", Assert.Single(rig.Content.Content.Page(RebarXContent.CagePage).Banners).Text);
                store.Counted.InsertFails = null;
                Step(rig, Grid(view));
                Assert.Equal(before, Stored(store, PileTables.Longitudinal));
                Step(rig, Grid(view), Keys.Y);
                Assert.Equal(deleted, Stored(store, PileTables.Longitudinal));
            });
        }

        [Fact]
        public void LateUndo_RefusedRenumberRemovesTheRestoredRowOrReportsThePartialWrite()
        {
            Store store = ThreeZones();
            With(store, rig =>
            {
                TableView view = rig.Open(RebarXContent.CagePage)[0];
                DeleteZone(view, 0);
                Application.DoEvents();
                string[] deleted = Stored(store, PileTables.Longitudinal).ToArray();
                void RefuseNextWrite()
                {
                    store.Counted.AfterWrite = null;
                    store.Tables.FailNext(WriteOutcome.Busy);
                }
                store.Counted.AfterWrite = RefuseNextWrite;
                Step(rig, Grid(view));
                Assert.Equal(deleted, Stored(store, PileTables.Longitudinal));
                var page = rig.Content.Content.Page(RebarXContent.CagePage);
                Assert.Contains("Nothing was undone", Assert.Single(page.Banners).Text);

                store.Counted.DeleteFails = WriteResult.Fail(WriteOutcome.Busy, "editing");
                store.Counted.AfterWrite = RefuseNextWrite;
                Step(rig, Grid(view));
                Assert.Equal(new[] { "P1|1", "P1|1", "P1|2" }, Shown(view));
                Assert.Contains("Part of it was changed", Assert.Single(page.Banners).Text);
            });
        }

        [Fact]
        public void LateUndo_ChangingTypeKeepsTheRemovedZoneOff()
        {
            Store store = TwoTypes();
            With(store, rig =>
            {
                TableView view = rig.Open(RebarXContent.CagePage)[0];
                TableEditor grid = Grid(view);
                Type(grid, grid.RowCount - 1, LengthHeader, "2000");
                Application.DoEvents();
                Assert.Equal(3, Shown(view).Count());
                store.Counted.AfterWrite = () => store.Counted.Refused.Add(PileTables.Longitudinal);
                Step(rig, grid);
                Assert.Equal(2, Shown(view).Count());
                rig.Content.ChooseCageType("P2");
                rig.Content.ChooseCageType("P1");
                Assert.Equal(new[] { "P1|1", "P1|2" }, Shown(view));
            });
        }

        [Fact]
        public void LateUndo_FormulaNoticeKeepsTheSecondRefusal()
        {
            var store = new Store();
            store.Counted.Formulas.Add(PileTables.Piles);
            With(store, rig =>
            {
                TableView view = rig.Open(RebarXContent.PilesPage).Single();
                Type(Grid(view), 0, "Easting", "77");
                Application.DoEvents();
                DeleteZone(view, 3);
                Application.DoEvents();
                store.Counted.AfterWrite = () => store.Counted.Refused.Add(PileTables.Piles);
                Step(rig, Grid(view));
                Step(rig, Grid(view));
                var page = rig.Content.Content.Page(RebarXContent.PilesPage);
                string refusal = Assert.Single(page.Banners).Text;
                Assert.Contains("Excel has not let", refusal);
                store.Counted.Refused.Clear();
                store.Changed(PileTables.Piles);
                rig.Context.RunPosted();
                Application.DoEvents();
                string words = string.Join(" ", page.Banners.Select(b => b.Text));
                Assert.Contains("without their formulas", words);
                Assert.Contains(refusal, words);
                Assert.Equal(BannerKind.Warning, Assert.Single(page.Banners).Kind);
            });
        }

        [Fact]
        public void Undo_ZoneDeletion_RestoresTheNumbersInOneStep()
        {
            Store store = ThreeZones();
            With(store, rig =>
            {
                TableView view = rig.Open(RebarXContent.CagePage)[0];
                string[] before = Stored(store, PileTables.Longitudinal).ToArray();
                DeleteZone(view, 0);
                Application.DoEvents();
                Assert.Equal(new[] { "P1|1", "P1|2" }, Shown(view));
                Step(rig, Grid(view));
                Assert.Equal(before, Stored(store, PileTables.Longitudinal));
                Assert.Equal(new[] { "P1|1", "P1|2", "P1|3" }, Shown(view));
            });
        }

        [Fact]
        public void Undo_Settings_ReturnsToTheRecordLine()
        {
            var store = new Store();
            With(store, rig =>
            {
                TableView view = rig.Open(RebarXContent.SettingsPage).Single();
                Type(Grid(view), 0, "Stock length", "11000");
                Application.DoEvents();
                DataGridViewRow line = Descendants(view).OfType<DataGridView>().Where(g => g != Grid(view))
                    .SelectMany(g => g.Rows.Cast<DataGridViewRow>()).Single(r => (string)r.Cells["Column"].Value == "Stock length");
                DataGridView record = line.DataGridView;
                record.CurrentCell = record.Rows[1].Cells["Value"];
                Step(rig, record);
                Assert.Equal(CellValue.FromNumber(12000), store.Tables.Read(RebarXTables.Settings).Snapshot.Rows[0]["Stock length"]);
                Assert.Same(line.Cells["Value"], record.CurrentCell);
            });
        }

        [Fact]
        public void Undo_DeletedPile_ReturnsToItsRow_AndExplainsLostFormulas()
        {
            var store = new Store();
            store.Counted.Formulas.Add(PileTables.Piles);
            With(store, rig =>
            {
                TableView view = rig.Open(RebarXContent.PilesPage).Single();
                DeleteZone(view, 3);
                Application.DoEvents();
                Assert.Equal(23, Grid(view).EditorRows.Count(r => !r.IsNew));
                Step(rig, Grid(view));
                Assert.Equal(24, Grid(view).EditorRows.Count(r => !r.IsNew));
                Assert.Equal("P4", Grid(view).EditorRows[3].Key);
                Assert.Equal(3, Grid(view).CurrentCell.RowIndex);
                PageBanner info = Assert.Single(rig.Content.Content.Page(RebarXContent.PilesPage).Banners);
                Assert.Equal(BannerKind.Info, info.Kind);
                Assert.Contains("without their formulas", info.Text);
                Press(Assert.Single(info.Actions));
                Assert.Empty(rig.Content.Content.Page(RebarXContent.PilesPage).Banners);
                Step(rig, Grid(rig.Open(RebarXContent.PileCapsPage).Single()), Keys.Y);
                Assert.Equal(new[] { RebarXContent.PilesPage, RebarXContent.PilesPage }, rig.Context.PagesShown);
                Assert.Equal(23, Grid(view).EditorRows.Count(r => !r.IsNew));
            });
        }

        [Fact]
        public void Undo_ManualChange_WarnsWithoutMoving_UntilTheNextEdit()
        {
            var store = new Store();
            With(store, rig =>
            {
                TableEditor grid = Grid(rig.Open(RebarXContent.PilesPage).Single());
                Type(grid, 0, "Easting", "77");
                Application.DoEvents();
                store.Tables.SetCell(PileTables.Piles, Sheet.HeaderRow + 1, "Easting", CellValue.FromNumber(99));
                grid.CurrentCell = grid.Rows[3].Cells["Northing"];
                Step(rig, grid);
                Assert.Equal(CellValue.FromNumber(99), Easting(store));
                Assert.Empty(rig.Context.PagesShown);
                Assert.Same(grid.Rows[3].Cells["Northing"], grid.CurrentCell);
                WindowPage page = rig.Content.Content.Page(RebarXContent.PilesPage);
                PageBanner warning = Assert.Single(page.Banners);
                Assert.Equal(BannerKind.Warning, warning.Kind);
                Assert.Contains("changed by hand", warning.Text);
                Assert.Equal("Got it", Assert.Single(warning.Actions).Label);
                Type(Grid(rig.Open(RebarXContent.PileCapsPage).Single()), 0, RebarXTables.PileCaps.Columns[1].Header, "1200");
                Assert.Empty(page.Banners);
            });
        }

        [Fact]
        public void Undo_WarningBesideTheNotice_RecognizeKeepsOnlyOpenBanners()
        {
            var store = new Store();
            With(store, rig =>
            {
                WindowPage page() => rig.Content.Content.Page(RebarXContent.PilesPage);
                TableEditor grid = Grid(rig.Open(RebarXContent.PilesPage).Single());
                Type(grid, 0, "Easting", "77");
                Application.DoEvents();
                store.Tables.SetCell(PileTables.Piles, Sheet.HeaderRow + 1, "Easting", CellValue.FromNumber(99));
                Step(rig, grid);
                string[] both = { "rebarx.undo-notice", "rebarx.undo-said" };
                Assert.Equal(both, page().Banners.Select(b => b.Id));
                Press(RecognizeAgain(rig, RebarXContent.PilesPage));
                Assert.Equal(both, page().Banners.Select(b => b.Id));
                Assert.True(page().Close("rebarx.undo-said"));
                Press(RecognizeAgain(rig, RebarXContent.PilesPage));
                Assert.Equal("rebarx.undo-notice", Assert.Single(page().Banners).Id);
            }, make: context => new RebarXContent(context, store.Counted, hasher: TextHasher.Instance, workbook: Workbook,
                                                  store: store, claimUndoNotice: () => true));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Undo_EmptyHistory_TakenOnlyWhenWritable(bool writable)
        {
            With(new Store(), rig =>
            {
                TableEditor grid = Grid(rig.Open(RebarXContent.PilesPage).Single());
                Assert.Equal(writable, Command(grid, Keys.Z));
                Assert.Empty(rig.Content.Content.Page(RebarXContent.PilesPage).Banners);
            }, withStore: writable);
        }
    }
}
