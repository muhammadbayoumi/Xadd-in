using System.Linq;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using Xunit;

namespace RebarX.UI.Tests
{
    // The window's lists (#1301 part c): Piles' Type offers Pile types' marks, its Cap Pile caps' marks, and a zone's Bar the
    // project's bar sizes from Settings; each list follows its table with no Recognize, and a value typed in Excel that the list
    // does not hold is marked as a warning in the owner-approved words.
    public partial class RebarXEditingTests
    {
        private static readonly string PileType = RebarXTables.HeaderOf(PileTables.Piles, PileTables.Type);
        private static readonly string PileCap = RebarXTables.HeaderOf(PileTables.Piles, PileTables.Cap);
        private static readonly string ZoneBar = RebarXTables.HeaderOf(PileTables.Longitudinal, PileTables.Bar);
        private static readonly string BarSizesHeader = RebarXTables.HeaderOf(PileTables.Settings, RebarXTables.BarSizes);

        private static string[] ListOf(TableView view, string header) =>
            Assert.IsType<DataGridViewComboBoxColumn>(Grid(view).Columns[header]).Items.Cast<string>().ToArray();

        [Fact]
        public void Excel_signs_reach_a_fractional_size_supplied_to_the_Bar_picker() => DrawingTabTests.OnSta(() =>
        {
            With(new Store(), rig =>
            {
                TableView zone = rig.Open(RebarXContent.CagePage)[0];
                TableEditor editor = Grid(zone);
                zone.NumberFormat = System.Globalization.CultureInfo.GetCultureInfo("de-DE").NumberFormat;
                RebarXContent.SetBarSizes(zone, editor.Schema, new[] { 12.7, 25.0 });
                Assert.Equal(new[] { "12,7", "25" }, ListOf(zone, ZoneBar));
                editor.DataError += (s, e) => e.ThrowException = true;
                editor.CurrentCell = editor.Rows[0].Cells[ZoneBar];
                Assert.True(editor.BeginEdit(false));
                var picker = Assert.IsAssignableFrom<ComboBox>(editor.EditingControl);
                Assert.Equal("25", picker.Text);
                picker.SelectedIndex = 0;
                editor.NotifyCurrentCellDirty(true);
                Assert.True(editor.EndEdit());
                Assert.Equal(CellValue.FromNumber(12.7), editor.Rows[0].Cells[ZoneBar].Value);
                Assert.DoesNotContain("not one of", Grid(zone).Rows[0].Cells[ZoneBar].ErrorText);
            });
        });

        [Fact]
        public void TypeCell_OffersPileTypeKeys()
        {
            With(TwoTypes(), rig =>
            {
                TableView piles = rig.Open(RebarXContent.PilesPage).Single();
                Assert.Equal(new[] { "P1", "P2" }, ListOf(piles, PileType));
                Assert.Equal(string.Empty, Grid(piles).Rows[0].Cells[PileType].ErrorText);
                // Cage fills its zones' Type itself: no list there.
                TableView longitudinal = rig.Open(RebarXContent.CagePage)[0];
                Assert.IsNotType<DataGridViewComboBoxColumn>(Grid(longitudinal).Columns[TypeHeader]);
            });
        }

        [Fact]
        public void CapCell_OffersCapKeys()
        {
            With(new Store(), rig =>
            {
                TableView piles = rig.Open(RebarXContent.PilesPage).Single();
                Assert.Equal(new[] { "PC1" }, ListOf(piles, PileCap));
                Assert.Equal(string.Empty, Grid(piles).Rows[0].Cells[PileCap].ErrorText);
            });
        }

        [Fact]
        public void BarCell_OffersSettingsBarSizes()
        {
            // The example's Bar sizes is blank: the default list.
            With(new Store(), rig =>
            {
                TableView[] zones = rig.Open(RebarXContent.CagePage);
                foreach (TableView zone in zones)
                {
                    Assert.Equal(new[] { "8", "10", "12", "16", "20", "25", "32", "40" },
                                 ListOf(zone, RebarXTables.HeaderOf(Grid(zone).Schema.TableId, PileTables.Bar)));
                }
            });

            var store = new Store();
            store.Tables.SetCell(PileTables.Settings, Sheet.HeaderRow + 1, BarSizesHeader, CellValue.FromText("16, 20, 16, 25"));
            With(store, rig =>
            {
                TableView longitudinal = rig.Open(RebarXContent.CagePage)[0];
                Assert.Equal(new[] { "16", "20", "25" }, ListOf(longitudinal, ZoneBar));
            });
        }

        [Fact]
        public void BarList_FollowsSettings()
        {
            var store = new Store();
            With(store, rig =>
            {
                TableView longitudinal = rig.Open(RebarXContent.CagePage)[0];
                Assert.Equal(string.Empty, Grid(longitudinal).Rows[0].Cells[ZoneBar].ErrorText);

                // Settings' Bar sizes changed in the sheet: the list follows with no Recognize, and the zone's 25 is marked.
                store.Tables.SetCell(PileTables.Settings, Sheet.HeaderRow + 1, BarSizesHeader, CellValue.FromText("16, 20"));
                store.Changed(PileTables.Settings);
                rig.Context.RunPosted();
                Application.DoEvents();

                Assert.Equal(new[] { "16", "20" }, ListOf(longitudinal, ZoneBar));
                Assert.Equal("Warning: 25 is not one of Settings' Bar sizes.", Grid(longitudinal).Rows[0].Cells[ZoneBar].ErrorText);
            });
        }

        [Fact]
        public void TypeList_FollowsANewType()
        {
            var store = new Store();
            With(store, rig =>
            {
                TableView piles = rig.Open(RebarXContent.PilesPage).Single();
                Assert.Equal(new[] { "P1" }, ListOf(piles, PileType));

                store.Tables.SetCell(PileTables.Types, Sheet.HeaderRow + 1, RebarXTables.HeaderOf(PileTables.Types, PileTables.Type),
                                     CellValue.FromText("P7"));
                store.Changed(PileTables.Types);
                rig.Context.RunPosted();
                Application.DoEvents();

                // The renamed type is offered; Piles' P1, which Pile types no longer holds, is marked.
                Assert.Equal(new[] { "P7" }, ListOf(piles, PileType));
                Assert.Equal("Warning: P1 is not a pile type in Pile types.", Grid(piles).Rows[0].Cells[PileType].ErrorText);
            });
        }

        [Fact]
        public void CapList_FollowsPileCaps()
        {
            var store = new Store();
            With(store, rig =>
            {
                TableView piles = rig.Open(RebarXContent.PilesPage).Single();
                Assert.Equal(new[] { "PC1" }, ListOf(piles, PileCap));

                store.Tables.SetCell(PileTables.Caps, Sheet.HeaderRow + 1, RebarXTables.HeaderOf(PileTables.Caps, PileTables.Cap),
                                     CellValue.FromText("PC2"));
                store.Changed(PileTables.Caps);
                rig.Context.RunPosted();
                Application.DoEvents();

                Assert.Equal(new[] { "PC2" }, ListOf(piles, PileCap));
                Assert.Equal("Warning: PC1 is not a pile cap in Pile caps.", Grid(piles).Rows[0].Cells[PileCap].ErrorText);
            });
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)] // the normal path down the pages: Piles stands before Pile caps
        public void CapTyped_BeforePileCapsHoldsIt_IsKept(bool noCaps) => DrawingTabTests.OnSta(() =>
        {
            Store store = noCaps ? new Store(PileTables.Caps) : new Store();
            With(store, rig =>
            {
                TableEditor grid = Grid(rig.Open(RebarXContent.PilesPage).Single());
                grid.CurrentCell = grid.Rows[0].Cells[PileCap];
                Assert.True(grid.BeginEdit(true));
                grid.EditingControl.Text = "PC5";
                grid.NotifyCurrentCellDirty(true);
                Assert.True(grid.EndEdit());

                Assert.Equal("PC5", grid.Rows[0].Cells[PileCap].FormattedValue);
                Assert.Equal(noCaps ? string.Empty : "Warning: PC5 is not a pile cap in Pile caps.", grid.Rows[0].Cells[PileCap].ErrorText);
            });
        });

        [Fact]
        public void SourceNotRead_GivesAnEmptyList_AndMarksNothing()
        {
            var store = new Store();
            store.Tables.Remove(PileTables.Caps);
            store.Tables.Remove(PileTables.Settings);
            With(store, rig =>
            {
                TableView piles = rig.Open(RebarXContent.PilesPage).Single();
                Assert.Empty(ListOf(piles, PileCap));
                Assert.Equal(string.Empty, Grid(piles).Rows[0].Cells[PileCap].ErrorText);
                TableView longitudinal = rig.Open(RebarXContent.CagePage)[0];
                Assert.Empty(ListOf(longitudinal, ZoneBar));
                Assert.Equal(string.Empty, Grid(longitudinal).Rows[0].Cells[ZoneBar].ErrorText);
            });
        }

        [Fact]
        public void MarkWithSpaces_TypedInExcel_IsNotMarked()
        {
            // RebarX's checks trim a mark before matching it (PileMarks.Normalize): the window does not mark what they accept.
            var store = new Store();
            With(store, rig =>
            {
                TableView piles = rig.Open(RebarXContent.PilesPage).Single();
                store.Tables.SetCell(PileTables.Piles, Sheet.HeaderRow + 1, PileType, CellValue.FromText(" p1 "));
                store.Changed(PileTables.Piles);
                rig.Context.RunPosted();
                Application.DoEvents();

                Assert.Equal(string.Empty, Grid(piles).Rows[0].Cells[PileType].ErrorText);
            });
        }

        [Fact]
        public void OffListType_TypedInExcel_IsMarked()
        {
            var store = new Store();
            With(store, rig =>
            {
                TableView piles = rig.Open(RebarXContent.PilesPage).Single();

                store.Tables.SetCell(PileTables.Piles, Sheet.HeaderRow + 1, PileType, CellValue.FromText("P9"));
                store.Tables.SetCell(PileTables.Piles, Sheet.HeaderRow + 2, PileCap, CellValue.FromText("PC9"));
                store.Changed(PileTables.Piles);
                rig.Context.RunPosted();
                Application.DoEvents();

                TableEditor grid = Grid(piles);
                // Shown as typed, and marked; the row's other cells and the other rows are not.
                Assert.Equal("P9", grid.Rows[0].Cells[PileType].FormattedValue);
                Assert.Equal("Warning: P9 is not a pile type in Pile types.", grid.Rows[0].Cells[PileType].ErrorText);
                Assert.Equal("Warning: PC9 is not a pile cap in Pile caps.", grid.Rows[1].Cells[PileCap].ErrorText);
                Assert.Equal(string.Empty, grid.Rows[0].Cells[PileCap].ErrorText);
                Assert.Equal(string.Empty, grid.Rows[2].Cells[PileType].ErrorText);
                // A warning is no table problem: the table still takes data.
                Assert.Empty(grid.TableProblems);
            });
        }
    }
}
