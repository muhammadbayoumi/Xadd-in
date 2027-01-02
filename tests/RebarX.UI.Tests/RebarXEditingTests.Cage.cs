using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using Xunit;

namespace RebarX.UI.Tests
{
    // Cage shows one pile type's zones (#1299 part b, #1364): the chosen type's rows alone in each of the three zone tables; a
    // row the window adds taking that type and its next No., after the type's last row; the first type chosen at the open and
    // another chosen since; the Pile types table in Cage's body while there is no type. The workbook holds P1 and P2, each with
    // zones, in the order the sheet holds them.
    public partial class RebarXEditingTests
    {
        // The headers the three zone tables share.
        private static readonly string TypeHeader = RebarXTables.HeaderOf(PileTables.Longitudinal, PileTables.Type);
        private static readonly string NoHeader = RebarXTables.HeaderOf(PileTables.Longitudinal, RebarXTables.Zone);
        private static readonly string LengthHeader = RebarXTables.HeaderOf(PileTables.Longitudinal, RebarXTables.Length);

        [Fact]
        public void Cage_ShowsTheChosenTypesRowsOnly()
        {
            With(TwoTypes(), rig =>
            {
                Assert.Equal("P1", rig.Content.CageType);
                TableView[] views = rig.Open(RebarXContent.CagePage);
                Assert.Equal(new[] { PileTables.Longitudinal, PileTables.Spiral, PileTables.Rings }, views.Select(v => Grid(v).Schema.TableId));

                // P1's zones, each as the sheet holds it, then the «*» row.
                Assert.Equal(new[] { "P1|1", "P1|2" }, Shown(views[0]));
                Assert.Equal(3, Grid(views[0]).RowCount);
                Assert.Equal("*", Grid(views[0]).Rows[2].HeaderCell.Value);
                Assert.Equal(new[] { "P1|1" }, Shown(views[1]));
                Assert.Equal(new[] { "P1|1" }, Shown(views[2]));
            });
        }

        [Fact]
        public void Cage_ChangeType_ShowsItsRows()
        {
            With(TwoTypes(), rig =>
            {
                TableView[] views = rig.Open(RebarXContent.CagePage);

                rig.Content.ChooseCageType("p2");

                // Kept as Pile types spells it. The same views show P2's zones; Rings, which holds none of P2, shows its empty state.
                Assert.Equal("P2", rig.Content.CageType);
                Assert.Equal(new[] { "P2|1", "P2|2" }, Shown(views[0]));
                Assert.Equal(new[] { "P2|1" }, Shown(views[1]));
                Assert.Empty(Shown(views[2]));
                Assert.Equal(1, Grid(views[2]).RowCount);
                Assert.True(views[2].ShowsEmpty);
            });
        }

        [Fact]
        public void Cage_PressOnAChoice_ShowsThatTypesZonesAndLine()
        {
            // The press itself, through the row's own button: every other test here chooses through ChooseCageType.
            With(TwoTypes(), rig =>
            {
                TableView[] views = rig.Open(RebarXContent.CagePage);
                ChoiceRow row = rig.Content.TypeRow;

                Descendants(row).OfType<RadioButton>().Single(b => b.Text == "P2").Checked = true;

                Assert.Equal("P2", rig.Content.CageType);
                Assert.Equal("P2", row.Chosen);
                Assert.Equal("P2", row.Line[0].Words);
                Assert.Equal(new[] { "P2|1", "P2|2" }, Shown(views[0]));
                Assert.Equal(new[] { "P2|1" }, Shown(views[1]));
                Assert.Empty(Shown(views[2]));
            });
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [Fact]
        public void Cage_PressOnAChoice_WithACellOpen_KeepsWhatWasTypedInItsOwnType()
        {
            // A length typed into P1's first zone and not yet entered, then a press on P2: the length is P1's, written to its
            // row, and P2's zones show as the workbook holds them.
            var store = TwoTypes();
            With(store, rig =>
            {
                TableView[] views = rig.Open(RebarXContent.CagePage);
                rig.Form.Show();
                Application.DoEvents();
                TableEditor grid = Grid(views[0]);
                grid.Focus();
                grid.CurrentCell = grid.Rows[0].Cells[LengthHeader];
                Assert.True(grid.BeginEdit(true));
                grid.EditingControl.Text = "11000";
                grid.NotifyCurrentCellDirty(true);

                RadioButton second = Descendants(rig.Content.TypeRow).OfType<RadioButton>().Single(b => b.Text == "P2");
                // The button's down, as Windows sends it: the choice takes the focus, which enters the open cell's value. The
                // click follows on the same choice, which kept the focus and its place (ChoiceRowKeyTests).
                System.Drawing.Rectangle at = second.Bounds;
                SendMessage(second.Handle, 0x0201, (IntPtr)1, (IntPtr)((5 << 16) | 5));
                Assert.Same(second, rig.Form.ActiveControl);
                Assert.False(grid.IsCurrentCellInEditMode);
                rig.Context.RunPosted();
                Assert.Equal(at, second.Bounds);
                second.PerformClick();
                second.Capture = false;
                rig.Context.RunPosted();
                Application.DoEvents();

                Assert.Equal("P2", rig.Content.CageType);
                Assert.Equal(new[] { "P1|1|11000", "P2|1|6000", "P1|2|8000", "P2|2|6000" }, Stored(store, PileTables.Longitudinal));
                Assert.Equal(new[] { "P2|1", "P2|2" }, Shown(views[0]));
            });
        }

        [Fact]
        public void Cage_ValueRefusedAsAnotherTypeIsPressed_KeepsItsMarkForTheTypesReturn_UntilItTakesAValidOne()
        {
            // «12O00», a letter O in it, typed in P1's first zone and left open, then a press on P2. The cell takes 10000 back
            // and says why, as it does when a page is left; the mark was lost with P1's rows, so back on P1 nothing said that
            // the new length never went in (#1299 stage 8, reviewer 1 and the UI lane).
            var store = TwoTypes();
            With(store, rig =>
            {
                TableEditor grid = Grid(rig.Open(RebarXContent.CagePage)[0]);
                rig.Form.Show();
                LeaveOpen(rig, grid, 0, "12O00");
                PressType(rig, "P2");
                Assert.Equal(new[] { "", "" }, LengthMarks(grid));

                PressType(rig, "P1");
                Assert.Equal(CellValue.FromNumber(10000), grid.Rows[0].Cells[LengthHeader].Value);
                Assert.Contains("'Length' needs a number, not the text '12O00'", LengthMarks(grid)[0]);
                Assert.Equal("", LengthMarks(grid)[1]);

                // A second one, on P2, while P1's stands: each type finds its own.
                PressType(rig, "P2");
                LeaveOpen(rig, grid, 1, "6x");
                PressType(rig, "P1");
                Assert.Contains("'12O00'", LengthMarks(grid)[0]);
                PressType(rig, "P2");
                Assert.Equal("", LengthMarks(grid)[0]);
                Assert.Contains("'6x'", LengthMarks(grid)[1]);

                // A valid value takes the mark away for good, entered by moving to another cell, as Enter does, or by a press on
                // another type.
                PressType(rig, "P1");
                LeaveOpen(rig, grid, 0, "12000");
                grid.CurrentCell = grid.Rows[1].Cells[LengthHeader];
                rig.Context.RunPosted();
                Assert.Equal(new[] { "", "" }, LengthMarks(grid));
                PressType(rig, "P2");
                Assert.Contains("'6x'", LengthMarks(grid)[1]);
                LeaveOpen(rig, grid, 1, "5000");
                PressType(rig, "P1");
                Assert.Equal(new[] { "", "" }, LengthMarks(grid));
                PressType(rig, "P2");
                Assert.Equal(new[] { "", "" }, LengthMarks(grid));
                Assert.Equal(new[] { "P1|1|12000", "P2|1|6000", "P1|2|8000", "P2|2|5000" }, Stored(store, PileTables.Longitudinal));
            });
        }

        [Theory]
        [InlineData("sorted", "P1|2")]
        [InlineData("added", "P1|2")]
        [InlineData("deleted above", "P1|2")]
        [InlineData("deleted", null)]
        public void Cage_ValueRefusedOnAHiddenRow_NeverMarksAnotherRow(string change, string marked)
        {
            // P1's second zone refused a value and P2 is shown; the sheet's rows then change under it.
            var store = TwoTypes();
            With(store, rig =>
            {
                TableEditor grid = Grid(rig.Open(RebarXContent.CagePage)[0]);
                rig.Form.Show();
                LeaveOpen(rig, grid, 1, "8x");
                PressType(rig, "P2");

                List<object[]> rows = TwoTypesRows()[PileTables.Longitudinal].ToList();
                int refused = rows.FindIndex(r => Equals(r[0], "P1") && Convert.ToInt32(r[1]) == 2);
                int first = rows.FindIndex(r => Equals(r[0], "P1") && Convert.ToInt32(r[1]) == 1);
                if (change == "sorted") rows.Reverse();
                else if (change == "added") rows.Insert(0, new object[] { "P1", 3 }.Concat(rows[refused].Skip(2)).ToArray());
                else rows.RemoveAt(change == "deleted" ? refused : first);
                store.Tables.Remove(PileTables.Longitudinal);
                store.Put(PileTables.Longitudinal, rows.ToArray());
                store.Changed(PileTables.Longitudinal);
                rig.Context.RunPosted();
                Application.DoEvents();

                PressType(rig, "P1");
                string[] keys = Shown(Descendants(rig.Form).OfType<TableView>().First()), marks = LengthMarks(grid);
                Assert.Equal(marked == null ? new string[0] : new[] { marked }, keys.Where((k, i) => marks[i].Length > 0));
            });
        }

        [Fact]
        public void Cage_OpenAsAnIssueGoesToAnotherTypesZone_TheRowMarksThatType()
        {
            // The Issues tab chooses a type without a press on the row (#1438): the row's choice and its line follow.
            var store = TwoTypes();
            With(store, rig =>
            {
                TableEditor grid = Grid(rig.Open(RebarXContent.CagePage)[0]);
                rig.Form.Show();
                Assert.Equal("P1", rig.Content.TypeRow.Chosen);

                Assert.Equal(TableGoTo.Shown, rig.Content.GoTo(mbi.platform.TableEntities.Row(PileTables.Longitudinal, KeyOf(store, PileTables.Longitudinal, 4))));

                Assert.Equal("P2", rig.Content.TypeRow.Chosen);
                Assert.Equal("P2", rig.Content.TypeRow.Line[0].Words);
                Assert.Equal(1, grid.CurrentCell.RowIndex);
            });
        }

        // Text typed into a row's Length and left open, as before a press elsewhere.
        private static void LeaveOpen(Rig rig, TableEditor grid, int row, string text)
        {
            Application.DoEvents();
            grid.Focus();
            grid.CurrentCell = grid.Rows[row].Cells[LengthHeader];
            Assert.True(grid.BeginEdit(true));
            grid.EditingControl.Text = text;
            grid.NotifyCurrentCellDirty(true);
        }

        // A press on a type of the row: it takes the focus, which closes a cell left open, then the click.
        private static void PressType(Rig rig, string type)
        {
            RadioButton choice = Descendants(rig.Content.TypeRow).OfType<RadioButton>().Single(b => b.Text == type);
            choice.Focus();
            choice.PerformClick();
            rig.Context.RunPosted();
            Application.DoEvents();
            Assert.Equal(type, rig.Content.CageType);
        }

        // Each shown zone's words on its Length's error glyph, the «*» row left out.
        private static string[] LengthMarks(TableEditor grid) =>
            Enumerable.Range(0, grid.RowCount - 1).Select(i => grid.Rows[i].Cells[LengthHeader].ErrorText ?? string.Empty).ToArray();

        [Fact]
        public void Cage_TypeChosen_IsChosenAgainAfterPileTypesIsRefusedAndReadAgain()
        {
            // Excel refuses a table while a cell in it is being edited, and gives it again a moment later. Cage came back on P1,
            // so the next zone typed would have gone to P1, not the P2 the user was on.
            var store = TwoTypes();
            With(store, rig =>
            {
                rig.Open(RebarXContent.CagePage);
                rig.Content.ChooseCageType("P2");

                store.Counted.Refused.Add(PileTables.Types);
                Press(RecognizeAgain(rig, RebarXContent.CagePage));
                rig.Context.RunPosted();
                Application.DoEvents();
                Assert.Null(rig.Content.CageType);

                store.Counted.Refused.Clear();
                Press(RecognizeAgain(rig, RebarXContent.CagePage));
                rig.Context.RunPosted();
                Application.DoEvents();

                Assert.Equal("P2", rig.Content.CageType);
                Assert.Equal("P2", rig.Content.TypeRow.Chosen);
                Assert.Equal(new[] { "P2|1", "P2|2" }, Shown(Descendants(rig.Form).OfType<TableView>().First()));
            });
        }

        [Fact]
        public void Cage_No_StandsOnTheLeftInEachZoneTable_AsANameNotAQuantity()
        {
            // Concept v26's No. column is on the left; a Number column stands on the right by default (#1694). A
            // header's own side is the left.
            With(TwoTypes(), rig =>
            {
                TableView[] views = rig.Open(RebarXContent.CagePage);
                Assert.Equal(3, views.Length);
                Assert.All(views, view =>
                {
                    TableEditor grid = Grid(view);
                    Assert.Equal(ColumnSide.Left, grid.Schema.FindColumn(NoHeader).Side);
                    Assert.Equal(DataGridViewContentAlignment.NotSet, grid.Columns[NoHeader].HeaderCell.Style.Alignment);
                    // The quantities beside it stay on the right.
                    Assert.Equal(ColumnSide.ByKind, grid.Schema.FindColumn(LengthHeader).Side);
                    Assert.Equal(DataGridViewContentAlignment.MiddleRight, grid.Columns[LengthHeader].HeaderCell.Style.Alignment);
                });
            });
        }

        [Fact]
        public void Cage_ChangeType_UnknownType_Throws()
        {
            With(TwoTypes(), rig =>
            {
                TableView[] views = rig.Open(RebarXContent.CagePage);

                Assert.Throws<ArgumentException>(() => rig.Content.ChooseCageType("P9"));
                Assert.Throws<ArgumentNullException>(() => rig.Content.ChooseCageType(null));

                // The chosen type is as it was, and the rows with it.
                Assert.Equal("P1", rig.Content.CageType);
                Assert.Equal(new[] { "P1|1", "P1|2" }, Shown(views[0]));
            });
        }

        [Fact]
        public void Cage_AddZone_FillsTypeAndNextNo()
        {
            var store = TwoTypes();
            Recorded(store, (rig, written) =>
            {
                TableView[] views = rig.Open(RebarXContent.CagePage);
                rig.Content.ChooseCageType("P1");
                TableEditor longitudinal = Grid(views[0]);
                Press(Descendants(views[0]).OfType<Button>().Single(b => b.Name == "table.add"));
                // Add inserts the copy after P1's last row. Typing over its Length is a separate edit.
                var call = Assert.Single(written.Inserts);
                Assert.Equal(PileTables.Longitudinal, call.Table);
                Assert.Equal(new[] { "P1|3|8000" }, call.Rows.Select(Zone));
                Assert.Equal(3, call.Position);

                Type(longitudinal, longitudinal.RowCount - 2, LengthHeader, "2000");
                Application.DoEvents();
                Assert.Equal(new[] { "P1|1|10000", "P2|1|6000", "P1|2|8000", "P1|3|2000", "P2|2|6000" }, Stored(store, PileTables.Longitudinal));
                // The view shows it after P1's zones, the «*» row still last.
                Assert.Equal(new[] { "P1|1", "P1|2", "P1|3" }, Shown(views[0]));
                Assert.Equal("*", longitudinal.Rows[3].HeaderCell.Value);
                // No Set came after the insert that blanks Type or No.
                Assert.DoesNotContain(written.Sets, set => set.Cells.Any(c => (c.Header == TypeHeader || c.Header == NoHeader) && c.Value.IsBlank));
            });
        }

        // P1's three zones between P2's two, as a user leaves them in the sheet.
        private static Store ThreeZones(params object[] numbers)
        {
            object[] no = numbers.Length == 3 ? numbers : new object[] { 1, 2, 3 };
            return new Store(new Dictionary<string, object[][]>
            {
                [PileTables.Types] = new[] { Example.Rows()[PileTables.Types][0], Sheet.Row("P2", 900, 75, 12000, 4) },
                [PileTables.Longitudinal] = new[]
                {
                    Sheet.Row("P1", no[0], 10200, 20, 25), Sheet.Row("P2", 1, 6000, 8, 20), Sheet.Row("P1", no[1], 10300, 10, 25),
                    Sheet.Row("P1", no[2], 11500, 10, 25), Sheet.Row("P2", 3, 6000, 8, 20),
                },
            });
        }

        private static void DeleteZone(TableView view, int row)
        {
            TableEditor grid = Grid(view);
            typeof(DataGridView).GetMethod("OnCellContentClick", BindingFlags.Instance | BindingFlags.NonPublic)
                                .Invoke(grid, new object[] { new DataGridViewCellEventArgs(grid.DeleteColumn.Index, row) });
        }

        [Fact]
        public void Cage_DeleteZone_NumbersTheTypesOtherZonesInOrder_InOneStep()
        {
            Store store = ThreeZones();
            With(store, rig =>
            {
                TableView view = rig.Open(RebarXContent.CagePage)[0];
                DeleteZone(view, 0);
                Application.DoEvents();

                // P2's zones, whose numbers hold a gap of their own, are not touched.
                Assert.Equal(new[] { "P2|1|6000", "P1|1|10300", "P1|2|11500", "P2|3|6000" }, Stored(store, PileTables.Longitudinal));
                Assert.Equal(new[] { "P1|1", "P1|2" }, Shown(view));
                Assert.Empty(Marked(Grid(view)));

                Service(rig).Undo();
                Application.DoEvents();
                Assert.Equal(new[] { "P1|1|10200", "P2|1|6000", "P1|2|10300", "P1|3|11500", "P2|3|6000" }, Stored(store, PileTables.Longitudinal));
            });
        }

        [Fact]
        public void Cage_DeleteZone_KeepsTheNumbersOrder_WhereTheSheetsRowsAreInAnother()
        {
            Store store = ThreeZones(3, 1, 2);
            With(store, rig =>
            {
                // The zone of 10300, No. 1, goes: 11500 stays above 10200 in the cage, as 2 was before 3.
                DeleteZone(rig.Open(RebarXContent.CagePage)[0], 1);
                Application.DoEvents();
                Assert.Equal(new[] { "P1|2|10200", "P2|1|6000", "P1|1|11500", "P2|3|6000" }, Stored(store, PileTables.Longitudinal));
            });
        }

        [Theory]
        [InlineData(1, PileTables.Spiral)]
        [InlineData(2, PileTables.Rings)]
        public void Cage_DeleteZone_NumbersTheSpiralAndTheRingsToo(int view, string table)
        {
            var store = new Store(new Dictionary<string, object[][]>
            {
                [table] = new[] { Sheet.Row("P1", 1, 5000, 12, 100), Sheet.Row("P1", 2, 6000, 12, 150), Sheet.Row("P1", 3, 7000, 12, 200) },
            });
            With(store, rig =>
            {
                DeleteZone(rig.Open(RebarXContent.CagePage)[view], 0);
                Application.DoEvents();
                Assert.Equal(new[] { "P1|1|6000", "P1|2|7000" }, Stored(store, table));
            });
        }

        [Theory]
        [InlineData(0, 1, "P1|1|11500")]
        [InlineData(0, 2, "P1|1|10300")]
        [InlineData(1, 2, "P1|1|10200")]
        public void Cage_DeleteZones_TwoAtOnce_NumbersTheOneLeft(int first, int second, string left)
        {
            Store store = ThreeZones();
            With(store, rig =>
            {
                TableEditor grid = Grid(rig.Open(RebarXContent.CagePage)[0]);
                // The rows as the grid's own delete of the rows selected hands them on.
                List<TableEditorRow> rows = new[] { first, second }.Select(i => grid.EditorRows[i]).ToList();
                typeof(TableEditor).GetMethod("RequestDelete", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(grid, new object[] { rows });
                Application.DoEvents();
                Assert.Equal(new[] { left }, Stored(store, PileTables.Longitudinal).Where(zone => zone.StartsWith("P1")));
                Assert.Empty(Marked(grid));

                Service(rig).Undo();
                Assert.Equal(new[] { "P1|1|10200", "P2|1|6000", "P1|2|10300", "P1|3|11500", "P2|3|6000" }, Stored(store, PileTables.Longitudinal));
            });
        }

        [Fact]
        public void Cage_DeleteZone_ClosesAGapAnOlderDeleteLeft()
        {
            // Numbers 1, 3 and 7, as deletes before #1769 left them.
            Store store = ThreeZones(1, 3, 7);
            With(store, rig =>
            {
                TableView view = rig.Open(RebarXContent.CagePage)[0];
                DeleteZone(view, 0);
                Application.DoEvents();
                Assert.Equal(new[] { "P2|1|6000", "P1|1|10300", "P1|2|11500", "P2|3|6000" }, Stored(store, PileTables.Longitudinal));
            });
        }

        [Fact]
        public void Cage_DeleteTheLastZone_SetsNothing()
        {
            Store store = ThreeZones();
            Recorded(store, (rig, written) =>
            {
                DeleteZone(rig.Open(RebarXContent.CagePage)[0], 2);
                Application.DoEvents();
                Assert.Equal(new[] { "P1|1|10200", "P2|1|6000", "P1|2|10300", "P2|3|6000" }, Stored(store, PileTables.Longitudinal));
                Assert.Empty(written.Sets);
            });
        }

        [Theory]
        [InlineData(1, 2, 2)]
        [InlineData(1, null, 3)]
        public void Cage_DeleteZone_WhereTheNumbersGiveNoOrder_LeavesThem(object first, object second, object third)
        {
            // Numbered again, two zones of one No. would be put in an order the user never gave.
            Store store = ThreeZones(first, second, third);
            Recorded(store, (rig, written) =>
            {
                DeleteZone(rig.Open(RebarXContent.CagePage)[0], 0);
                Application.DoEvents();
                Assert.Equal(4, Stored(store, PileTables.Longitudinal).Length);
                Assert.Empty(written.Sets);
            });
        }

        [Fact]
        public void Cage_DeleteZone_WhereTheTableHoldsAFormula_LeavesTheNumbers()
        {
            Store store = ThreeZones();
            store.Counted.Formulas.Add(PileTables.Longitudinal);
            With(store, rig =>
            {
                DeleteZone(rig.Open(RebarXContent.CagePage)[0], 0);
                Application.DoEvents();
                Assert.Equal(new[] { "P2|1|6000", "P1|2|10300", "P1|3|11500", "P2|3|6000" }, Stored(store, PileTables.Longitudinal));
            });
        }

        [Theory]
        [InlineData(0, 1)]
        [InlineData(1, 0)]
        public void Cage_DeleteZones_WhileExcelIsBusy_DeletesBoth_AndTheNextDeleteClosesTheGap(int first, int second)
        {
            Store store = ThreeZones();
            With(store, rig =>
            {
                TableView view = rig.Open(RebarXContent.CagePage)[0];
                store.Tables.FailNext(WriteOutcome.Busy);
                DeleteZone(view, first);
                store.Tables.FailNext(WriteOutcome.Busy);
                DeleteZone(view, second);
                Application.DoEvents();
                Assert.Equal(5, Stored(store, PileTables.Longitudinal).Length);
                while (Service(rig).Pending.Count > 0) Service(rig).RetryPending();
                Application.DoEvents();

                // The second goes alone, so nothing refuses it: its gap in the numbers stays until the next delete.
                Assert.Equal(new[] { "P2|1|6000", "P1|2|11500", "P2|3|6000" }, Stored(store, PileTables.Longitudinal));
                Assert.Equal(new[] { "P1|2" }, Shown(view));
                Assert.Empty(Marked(Grid(view)));
            });
        }

        [Theory]
        [InlineData(WriteOutcome.Locked)]
        [InlineData(WriteOutcome.Failed)]
        public void Cage_DeleteZone_ExcelDoesNotTake_LeavesTheNumbersAsTheyWere(WriteOutcome outcome)
        {
            // Written before the delete, the new numbers would give two zones one No., and the cage another order.
            Store store = ThreeZones();
            With(store, rig =>
            {
                string[] before = Stored(store, PileTables.Longitudinal);
                store.Counted.DeleteFails = WriteResult.Fail(outcome, "The sheet is protected.");
                DeleteZone(rig.Open(RebarXContent.CagePage)[0], 0);
                Application.DoEvents();
                Assert.Equal(before, Stored(store, PileTables.Longitudinal));

                // Once Excel takes it, a delete that waited goes with its numbers.
                if (outcome != WriteOutcome.Locked) return;
                store.Counted.DeleteFails = null;
                while (Service(rig).Pending.Count > 0) Service(rig).RetryPending();
                Assert.Equal(new[] { "P2|1|6000", "P1|1|10300", "P1|2|11500", "P2|3|6000" }, Stored(store, PileTables.Longitudinal));
                Service(rig).Undo();
                Assert.Equal(before, Stored(store, PileTables.Longitudinal));
            });
        }

        [Fact]
        public void Cage_PasteTwoRows_NumbersBothFromPlaced()
        {
            var store = TwoTypes();
            Recorded(store, (rig, written) =>
            {
                TableView[] views = rig.Open(RebarXContent.CagePage);
                rig.Content.ChooseCageType("P1");
                TableEditor longitudinal = Grid(views[0]);
                longitudinal.CurrentCell = longitudinal.Rows[longitudinal.RowCount - 1].Cells[LengthHeader];
                Assert.True(longitudinal.PasteText(string.Join(Environment.NewLine, new[] { "2000", "3000" }) + Environment.NewLine));

                // Two InsertRows in one batch, which reach the store as one call: the second is numbered after the first, which the
                // read does not hold yet, and takes the same place.
                var call = Assert.Single(written.Inserts);
                Assert.Equal(new[] { "P1|3|2000", "P1|4|3000" }, call.Rows.Select(Zone));
                Assert.Equal(3, call.Position);

                Application.DoEvents();
                Assert.Equal(new[] { "P1|1|10000", "P2|1|6000", "P1|2|8000", "P1|3|2000", "P1|4|3000", "P2|2|6000" },
                             Stored(store, PileTables.Longitudinal));
                // A Length alone leaves Count and Bar blank, which the read reports on the two new rows: those are the only
                // marks, so nothing of the paste, of its keys or of Excel's answer was refused.
                Assert.Equal(new[] { "row 2 Count", "row 2 Bar", "row 3 Count", "row 3 Bar" }, Marked(longitudinal));
                Assert.Empty(longitudinal.TableProblems);
            });
        }

        [Fact]
        public void Cage_StarLine_FillsTypeAndNextNo()
        {
            var store = TwoTypes();
            Recorded(store, (rig, written) =>
            {
                TableView[] views = rig.Open(RebarXContent.CagePage);
                rig.Content.ChooseCageType("P2");
                Type(Grid(views[1]), Grid(views[1]).RowCount - 1, LengthHeader, "500");

                // One InsertRow: No. 2 after P2's one spiral zone, at the table's end, where P2's row is last.
                var call = Assert.Single(written.Inserts);
                Assert.Equal(PileTables.Spiral, call.Table);
                Assert.Equal(new[] { "P2|2|500" }, call.Rows.Select(Zone));
                Assert.Equal(2, call.Position);

                Application.DoEvents();
                Assert.Equal(new[] { "P1|1|18000", "P2|1|12000", "P2|2|500" }, Stored(store, PileTables.Spiral));
            });
        }

        [Fact]
        public void Cage_AddZone_TypeWithNoZones_GoesAtTheEndWithNo1()
        {
            var store = TwoTypes();
            Recorded(store, (rig, written) =>
            {
                TableView[] views = rig.Open(RebarXContent.CagePage);
                rig.Content.ChooseCageType("P2");
                TableEditor rings = Grid(views[2]);
                Assert.True(views[2].ShowsEmpty);
                Type(rings, rings.RowCount - 1, LengthHeader, "2500");

                // P2 has no ring zone: No. 1, at the table's end.
                var call = Assert.Single(written.Inserts);
                Assert.Equal(PileTables.Rings, call.Table);
                Assert.Equal(new[] { "P2|1|2500" }, call.Rows.Select(Zone));
                Assert.Equal(1, call.Position);

                Application.DoEvents();
                Assert.Equal(new[] { "P1|1|18000", "P2|1|2500" }, Stored(store, PileTables.Rings));
                Assert.False(views[2].ShowsEmpty);
            });
        }

        [Fact]
        public void Cage_TypeAndNo_AreReadOnly()
        {
            With(TwoTypes(), rig =>
            {
                foreach (TableView view in rig.Open(RebarXContent.CagePage))
                {
                    TableEditor grid = Grid(view);
                    Assert.True(grid.Columns[TypeHeader].ReadOnly, grid.Schema.TableId);
                    Assert.True(grid.Columns[NoHeader].ReadOnly, grid.Schema.TableId);
                    // The typed columns take input as before.
                    Assert.False(grid.Columns[LengthHeader].ReadOnly, grid.Schema.TableId);
                }
            });
        }

        [Fact]
        public void Cage_NoTypes_ShowsItsOwnEmptyState()
        {
            With(new Store(PileTables.Types), rig =>
            {
                // Never Pile types' table: a page shows its own content (#1885).
                Assert.DoesNotContain(rig.Open(RebarXContent.CagePage), v => Grid(v).Schema.TableId == PileTables.Types);
                Assert.Equal(mbi.window.core.PageState.Empty, rig.Content.Content.Page(RebarXContent.CagePage).State);
                Assert.Null(rig.Content.CageType);
                // No row of pile types, and no banner repeats the table's empty state (#1299 part c, ruling 6).
                Assert.Empty(Descendants(rig.Form).OfType<ChoiceRow>());
                Assert.Empty(rig.Content.Content.Page(RebarXContent.CagePage).Banners);

                // Pile types' own page says the same, as it did before #1299.
                TableView page = Assert.Single(rig.Open(RebarXContent.PileTypesPage));
                Assert.True(page.ShowsEmpty);
                Assert.Contains("No pile types yet.", Descendants(page).OfType<Label>().Select(l => l.Text));
                Assert.Single(Descendants(page).OfType<Button>(), b => b.Text == "Add pile type");
                Assert.Equal(1, Grid(page).RowCount);
                Assert.Equal("*", Grid(page).Rows[0].HeaderCell.Value);
            });
        }

        // #1754: the user was on P2, renamed it in the window or in Excel, and Cage showed P1's cage.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Cage_ChosenTypeRenamed_StaysChosenUnderItsNewName(bool inTheWindow)
        {
            var store = TwoTypes();
            With(store, rig =>
            {
                rig.Open(RebarXContent.CagePage);
                rig.Content.ChooseCageType("P2");
                if (inTheWindow) Type(Grid(rig.Open(RebarXContent.PileTypesPage).Single()), 1, "Type", "P9");
                else
                {
                    store.Tables.SetCell(PileTables.Types, Sheet.HeaderRow + 2, "Type", CellValue.FromText("P9"));
                    store.Changed(PileTables.Types);
                }
                rig.Context.RunPosted();
                Assert.Equal("P9", rig.Content.CageType);
            });
        }

        [Fact]
        public void Cage_TypeRemoved_ChoosesTheFirst()
        {
            var store = TwoTypes();
            With(store, rig =>
            {
                TableView[] views = rig.Open(RebarXContent.CagePage);
                rig.Content.ChooseCageType("P2");

                // P2's row goes from the sheet, and the store signals its table.
                store.Tables.DeleteRows(RebarXTables.PileTypes, new[] { new RowRef("P2", Sheet.HeaderRow + 2) });
                store.Changed(PileTables.Types);
                rig.Context.RunPosted();

                Assert.Equal("P1", rig.Content.CageType);
                // The views kept show P1's zones now.
                Assert.Equal(new[] { "P1|1", "P1|2" }, Shown(views[0]));
                Assert.Equal(new[] { "P1|1" }, Shown(views[2]));
                Assert.False(views[2].ShowsEmpty);
            });
        }

        [Fact]
        public void Cage_PendingEdit_SurvivesAChange()
        {
            var store = TwoTypes();
            With(store, rig =>
            {
                TableView[] views = rig.Open(RebarXContent.CagePage);
                EditService edits = Service(rig);

                // Excel is busy for the next write: the edit waits for it.
                store.Tables.FailNext(WriteOutcome.Busy);
                Type(Grid(views[0]), 0, LengthHeader, "11000");
                Assert.Single(edits.Pending);

                rig.Content.ChooseCageType("P2");
                Assert.Equal(new[] { "P2|1", "P2|2" }, Shown(views[0]));

                // The wait ends as the window ends it, and the write goes through.
                edits.RetryPending();
                Application.DoEvents();

                Assert.Equal(new[] { "P1|1|11000", "P2|1|6000", "P1|2|8000", "P2|2|6000" }, Stored(store, PileTables.Longitudinal));
                Assert.Empty(edits.Pending);
            });
        }

        [Fact]
        public void Cage_FirstTypeAdded_CageShowsItsZoneTables()
        {
            // The project's first type, typed on Pile types: Cage's body is made again with the type's row and its zones, from the
            // next turn of the message loop.
            var store = new Store(PileTables.Types);
            With(store, rig =>
            {
                rig.Open(RebarXContent.CagePage);
                Panel body = rig.Form.Controls.OfType<Panel>().Single();
                TableEditor grid = Grid(Assert.Single(rig.Open(RebarXContent.PileTypesPage)));
                Type(grid, grid.RowCount - 1, TypeHeader, "P1");
                rig.Context.RunPosted();
                Application.DoEvents();
                Assert.Equal("P1", rig.Content.CageType);

                TableView[] views = Descendants(body).OfType<TableView>().Where(v => !v.IsDisposed).ToArray();
                Assert.Equal(new[] { PileTables.Longitudinal, PileTables.Spiral, PileTables.Rings }, views.Select(v => Grid(v).Schema.TableId));
                // The other tables hold the example's P1 zones, and Type and No. are the page's to fill now.
                Assert.Equal(new[] { "P1|1", "P1|2" }, Shown(views[0]));
                Assert.True(Grid(views[0]).Columns[TypeHeader].ReadOnly);
            });
        }

        [Fact]
        public void Cage_LastTypeGoes_CageShowsItsEmptyState()
        {
            var store = TwoTypes();
            With(store, rig =>
            {
                TableView[] views = rig.Open(RebarXContent.CagePage);
                Panel body = rig.Form.Controls.OfType<Panel>().Single();

                store.Tables.DeleteRows(RebarXTables.PileTypes, new[] { new RowRef("P1", Sheet.HeaderRow + 1), new RowRef("P2", Sheet.HeaderRow + 2) });
                store.Changed(PileTables.Types);
                rig.Context.RunPosted();
                Application.DoEvents();

                Assert.Null(rig.Content.CageType);
                Assert.All(views, view => Assert.True(view.IsDisposed));
                Assert.DoesNotContain(Descendants(body).OfType<TableView>(), v => Grid(v).Schema.TableId == PileTables.Types);
                Assert.Equal(mbi.window.core.PageState.Empty, rig.Content.Content.Page(RebarXContent.CagePage).State);
            });
        }

        [Fact]
        public void Cage_PileTypesNotRead_ShowsTheZoneTablesAsToday()
        {
            // Pile types is gone from the workbook: there is no type to choose, and Cage's three zone tables are as before #1299,
            // every row shown and Type and No. the user's to type.
            var store = TwoTypes();
            store.Tables.Remove(PileTables.Types);
            With(store, rig =>
            {
                Assert.Null(rig.Content.CageType);
                TableView[] views = rig.Open(RebarXContent.CagePage);
                Assert.Equal(new[] { PileTables.Longitudinal, PileTables.Spiral, PileTables.Rings }, views.Select(v => Grid(v).Schema.TableId));
                Assert.Equal(new[] { "P1|1", "P2|1", "P1|2", "P2|2" }, Shown(views[0]));
                Assert.False(Grid(views[0]).Columns[TypeHeader].ReadOnly);
                Assert.False(Grid(views[0]).Columns[NoHeader].ReadOnly);
            });
        }

        [Fact]
        public void Cage_BlankType_IsLeftOut()
        {
            // #1376's gate, tests SHOULD-1: a Pile types row with no Type is no type; the first type is the first with a mark.
            Dictionary<string, object[][]> rows = TwoTypesRows();
            rows[PileTables.Types] = new[] { Sheet.Row(null, 900, 75, 12000, 4) }.Concat(rows[PileTables.Types]).ToArray();
            With(new Store(rows), rig =>
            {
                Assert.Equal("P1", rig.Content.CageType);
                TableView[] views = rig.Open(RebarXContent.CagePage);
                Assert.Equal(new[] { PileTables.Longitudinal, PileTables.Spiral, PileTables.Rings }, views.Select(v => Grid(v).Schema.TableId));
                Assert.Equal(new[] { "P1|1", "P1|2" }, Shown(views[0]));
            });
        }

        [Fact]
        public void Cage_TypesChangeKeepingTheChosen_KeepsIt()
        {
            // #1376's gate, tests SHOULD-2: P2's Type is typed again as "p2", which the reading matches to P2: the chosen type
            // stays, and the same views show its zones. It is kept as the table now spells it, which Cage's row shows chosen:
            // the old spelling kept threw in the row at this change and at each one after (#1299 stage 5 round 2, must fix 1).
            var store = TwoTypes();
            With(store, rig =>
            {
                TableView[] views = rig.Open(RebarXContent.CagePage);
                rig.Content.ChooseCageType("P2");

                store.Tables.SetCell(PileTables.Types, Sheet.HeaderRow + 2, RebarXTables.HeaderOf(PileTables.Types, PileTables.Type), CellValue.FromText("p2"));
                store.Changed(PileTables.Types);
                rig.Context.RunPosted();
                Application.DoEvents();

                Assert.Equal("p2", rig.Content.CageType);
                Assert.False(views[0].IsDisposed);
                Assert.Equal(new[] { "P2|1", "P2|2" }, Shown(views[0]));
                ChoiceRow row = Descendants(rig.Form).OfType<ChoiceRow>().Single();
                Assert.Equal(new[] { "P1", "p2" }, row.Items.Select(i => i.Text));
                Assert.Equal("p2", row.Chosen);
                Assert.Equal("p2", row.Line[0].Words);

                // A change after it goes through as well, as the row follows every change in place.
                store.Tables.SetCell(PileTables.Longitudinal, Sheet.HeaderRow + 2, LengthHeader, CellValue.FromNumber(5000));
                store.Changed(PileTables.Longitudinal);
                rig.Context.RunPosted();
                Application.DoEvents();

                Assert.Equal("p2", row.Chosen);
                Assert.Equal("p2", rig.Content.CageType);
            });
        }

        [Fact]
        public void Cage_PileTypesGoesFromTheWorkbook_ShowsTheZoneTablesAsToday()
        {
            // #1376's gate, tests SHOULD-3: Pile types is not read any more while it held types: Cage's body is made again, its
            // zone tables showing every row with Type and No. the user's to type.
            var store = TwoTypes();
            With(store, rig =>
            {
                TableView[] views = rig.Open(RebarXContent.CagePage);
                Panel body = rig.Form.Controls.OfType<Panel>().Single();

                store.Tables.Remove(PileTables.Types);
                store.Changed(PileTables.Types);
                rig.Context.RunPosted();
                Application.DoEvents();

                Assert.Null(rig.Content.CageType);
                Assert.All(views, view => Assert.True(view.IsDisposed));
                TableView[] now = Descendants(body).OfType<TableView>().Where(v => !v.IsDisposed).ToArray();
                Assert.Equal(new[] { PileTables.Longitudinal, PileTables.Spiral, PileTables.Rings }, now.Select(v => Grid(v).Schema.TableId));
                Assert.Equal(new[] { "P1|1", "P2|1", "P1|2", "P2|2" }, Shown(now[0]));
                Assert.False(Grid(now[0]).Columns[TypeHeader].ReadOnly);
                Assert.False(Grid(now[0]).Columns[NoHeader].ReadOnly);
            });
        }

        [Fact]
        public void Cage_Recognize_ChosenTypeFollowsTheNewReads()
        {
            // #1376's gate, tests SHOULD-4: P2's row goes with no signal; Recognize reads it gone, chooses the first, and Cage's
            // body made again shows P1's zones.
            var store = TwoTypes();
            With(store, rig =>
            {
                rig.Open(RebarXContent.CagePage);
                Panel body = rig.Form.Controls.OfType<Panel>().Single();
                rig.Content.ChooseCageType("P2");

                store.Tables.DeleteRows(RebarXTables.PileTypes, new[] { new RowRef("P2", Sheet.HeaderRow + 2) });
                Press(RecognizeAgain(rig, RebarXContent.CagePage));
                Application.DoEvents();

                Assert.Equal("P1", rig.Content.CageType);
                TableView[] now = Descendants(body).OfType<TableView>().Where(v => !v.IsDisposed).ToArray();
                Assert.Equal(PileTables.Longitudinal, Grid(now[0]).Schema.TableId);
                Assert.Equal(new[] { "P1|1", "P1|2" }, Shown(now[0]));
            });
        }

        [Fact]
        public void Cage_AddZone_PlacedRowOfAnotherType_IsNotCounted()
        {
            // #1376's gate, tests SHOULD-5: a P2 zone waits for Excel as No. 3; a P1 zone added after it is P1's No. 3 still.
            var store = TwoTypes();
            Recorded(store, (rig, written) =>
            {
                TableView[] views = rig.Open(RebarXContent.CagePage);
                EditService edits = Service(rig);
                Button add = Descendants(views[0]).OfType<Button>().Single(b => b.Name == "table.add");

                store.Tables.FailNext(WriteOutcome.Busy);
                rig.Content.ChooseCageType("P2");
                Press(add);
                Assert.Single(edits.Pending);

                rig.Content.ChooseCageType("P1");
                Press(add);
                edits.RetryPending();
                Application.DoEvents();

                string[] sent = written.Inserts.Where(c => c.Table == PileTables.Longitudinal).SelectMany(c => c.Rows.Select(Zone)).ToArray();
                Assert.Contains("P2|3|6000", sent);
                Assert.Contains("P1|3|8000", sent);
                Assert.DoesNotContain(sent, row => row.StartsWith("P1|4|", StringComparison.Ordinal));
                Assert.Empty(edits.Pending);
            });
        }

        [Fact]
        public void Cage_ZoneType_MatchedTrimmedIgnoringCase()
        {
            // #1376's gate, tests SHOULD-6: a zone whose Type reads " p1 " is P1's, as the reading matches marks: shown under
            // P1, and counted in P1's next No. and place.
            Dictionary<string, object[][]> rows = TwoTypesRows();
            rows[PileTables.Longitudinal][2] = Sheet.Row(" p1 ", 2, 8000, 10, 25);
            var store = new Store(rows);
            Recorded(store, (rig, written) =>
            {
                TableView[] views = rig.Open(RebarXContent.CagePage);
                Assert.Equal(2, Shown(views[0]).Length);
                Assert.Equal("P1|1", Shown(views[0])[0]);
                Assert.EndsWith("|2", Shown(views[0])[1]);

                Press(Descendants(views[0]).OfType<Button>().Single(b => b.Name == "table.add"));

                var call = Assert.Single(written.Inserts);
                Assert.Equal(new[] { "P1|3|8000" }, call.Rows.Select(Zone));
                Assert.Equal(3, call.Position);
            });
        }

        // ---- The rows, and what the window wrote ----

        // Two pile types, P1 and P2, each with zones, in the order the sheet holds them. P1's row and zones are the example's.
        private static Store TwoTypes() => new Store(TwoTypesRows());

        [Theory]
        [InlineData("write")]
        [InlineData("duplicate")]
        [InlineData("missing")]
        [InlineData("locked")]
        [InlineData("Piles")]
        [InlineData("SpiralZones")]
        public void Window_rename_keeps_the_tables_together(string how)
        {
            var store = TwoTypes();
            if (how == "duplicate") store.Tables.SetCell(PileTables.Types, Sheet.HeaderRow + 2, "Type", CellValue.FromText(" p1 "));
            if (how == "missing") store.Tables.Remove(PileTables.Rings);
            if (how == "locked") store.Counted.LockedTable = PileTables.Spiral;
            if (how == "Piles" || how == "SpiralZones") store.Counted.FormulaTable = how;
            With(store, rig =>
            {
                var grid = Grid(rig.Open(RebarXContent.PileTypesPage).Single());
                Type(grid, 0, "Type", "P9");
                string why = how == "missing" ? "Ring zones could not be read, so the new name cannot be written there. Close the project and open it again, then rename the type."
                    : how == "Piles" || how == "SpiralZones" ? (how == "Piles" ? "Piles" : "Spiral zones") + " has a formula in Type on row " : null;
                if (why != null) Assert.Contains(why, grid.Rows[0].Cells["Type"].ErrorText);
                string First(TableSchema schema) => store.Tables.Read(schema).Snapshot.Rows.First()["Type"].Text;
                Assert.Equal(how == "write" || how == "duplicate" ? "P9" : "P1", First(RebarXTables.PileTypes));
                Assert.Equal(how == "write" ? "P9" : "P1", First(RebarXTables.LongitudinalZones));
                Assert.Equal(how == "write" ? "P9" : "P1", First(RebarXTables.Piles));
                if (how != "locked") return;
                store.Counted.LockedTable = null;
                Service(rig).RetryPending();
                Assert.Equal("P9", First(RebarXTables.SpiralZones));
                Assert.Equal("P9", First(RebarXTables.PileTypes));
            });
        }

        // TwoTypes' rows, for a test that changes one table's before the store is made.
        private static Dictionary<string, object[][]> TwoTypesRows() => new Dictionary<string, object[][]>
        {
            [PileTables.Types] = new[] { Example.Rows()[PileTables.Types][0], Sheet.Row("P2", 900, 75, 12000, 4) },
            [PileTables.Longitudinal] = new[]
            {
                Sheet.Row("P1", 1, 10000, 20, 25), Sheet.Row("P2", 1, 6000, 8, 20), Sheet.Row("P1", 2, 8000, 10, 25), Sheet.Row("P2", 2, 6000, 8, 20),
            },
            [PileTables.Spiral] = new[] { Sheet.Row("P1", 1, 18000, 12, 100), Sheet.Row("P2", 1, 12000, 10, 150) },
            [PileTables.Rings] = new[] { Sheet.Row("P1", 1, 18000, 20, 2000) },
        };

        // The content over the store, as With makes it, with what the window's service wrote kept by the recorder.
        private static void Recorded(Store store, Action<Rig, Recorder> act)
        {
            var recorder = new Recorder(store);
            With(store, rig => act(rig, recorder),
                 make: context => new RebarXContent(context, store.Counted, hasher: TextHasher.Instance, workbook: Workbook, store: recorder));
        }

        // The content's edit service (RebarXContent._edits), to end a wait as the window does.
        private static EditService Service(Rig rig) =>
            (EditService)typeof(RebarXContent).GetField("_edits", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(rig.Content);

        // A zone row's Type, No. and Length, each as the cell holds it, for a row as sent, as the grid shows it, or as the store holds it.
        private static string Zone(IReadOnlyDictionary<string, CellValue> row) => Text(row[TypeHeader], row[NoHeader], row[LengthHeader]);
        private static string Zone(TableEditorRow row) => Text(row[TypeHeader], row[NoHeader], row[LengthHeader]);
        private static string Zone(RowSnapshot row) => Text(row[TypeHeader], row[NoHeader], row[LengthHeader]);

        // A zone view's rows of the sheet table as the grid shows them, by Type and No.: a row the window added and Excel does not
        // hold yet is left out.
        private static string[] Shown(TableView view) =>
            Grid(view).EditorRows.Where(row => !row.IsNew).Select(row => Text(row[TypeHeader], row[NoHeader])).ToArray();

        // A table's rows as the store holds them, in sheet order.
        private static string[] Stored(Store store, string table) =>
            store.Tables.Read(RebarXTables.Find(table)).Snapshot.Rows.Select(Zone).ToArray();

        private static string Text(params CellValue[] cells) => string.Join("|", cells.Select(cell => cell.ToString()));

        [Theory]
        [InlineData(RebarXContent.PilesPage, true, "New pile")]
        [InlineData(RebarXContent.PileTypesPage, false, "New pile type")]
        [InlineData(RebarXContent.PileCapsPage, false, "New pile cap")]
        [InlineData(RebarXContent.CagePage, false, "New zone")]
        public void Piles_alone_has_a_column_at_its_left_and_each_new_row_says_what_it_adds(string page, bool left, string words)
        {
            // The owner's answers 1 to 3 on #1698 (-7980693728), as concept v26.
            With(TwoTypes(), rig =>
            {
                foreach (TableView view in rig.Open(page))
                {
                    Assert.Equal(left, view.ShowRowMarks);
                    Assert.Equal(words, view.NewRowText);
                    TableEditor grid = Grid(view);
                    Assert.Equal(grid.Columns.Count - 1, grid.DeleteColumn.DisplayIndex);
                }
            });
        }

        // Where a table shows an error mark: on a cell ("row 2 Count"), where a row's own stands on its first, or on a column's
        // header ("header Length").
        private static IEnumerable<string> Marked(TableEditor grid)
        {
            foreach (DataGridViewRow row in grid.Rows)
            {
                foreach (DataGridViewCell cell in row.Cells)
                {
                    if (!string.IsNullOrEmpty(cell.ErrorText)) yield return "row " + row.Index + " " + grid.Columns[cell.ColumnIndex].Name;
                }
            }
            foreach (DataGridViewColumn column in grid.Columns)
            {
                if (!string.IsNullOrEmpty(column.HeaderCell.ErrorText)) yield return "header " + column.Name;
            }
        }

        /// <summary>
        /// The host's store as the content sees it, keeping each call the window's service made to change a table: those that
        /// inserted rows, with the rows as sent and their body position, and those that set cells. The rows a batch inserts at
        /// one place reach the store in one call.
        /// </summary>
        private sealed class Recorder : IWorkbookTableStore
        {
            private readonly Store _store;

            public Recorder(Store store)
            {
                _store = store;
            }

            public List<(string Table, int Position, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> Rows)> Inserts { get; } =
                new List<(string, int, IReadOnlyList<IReadOnlyDictionary<string, CellValue>>)>();

            public List<(string Table, IReadOnlyList<CellWrite> Cells)> Sets { get; } = new List<(string, IReadOnlyList<CellWrite>)>();

            public ITableStore StoreFor(WorkbookRef workbook) => new Recording(_store.StoreFor(workbook), this);

            public IDisposable WatchChanges(WorkbookRef workbook, IReadOnlyList<TableSchema> schemas, Action<string> changed) =>
                _store.WatchChanges(workbook, schemas, changed);

            // The store the service reads and writes, keeping the calls that changed a table.
            private sealed class Recording : ITableStore
            {
                private readonly ITableStore _store;
                private readonly Recorder _recorder;

                public Recording(ITableStore store, Recorder recorder)
                {
                    _store = store;
                    _recorder = recorder;
                }

                public ReadResult Read(TableSchema schema) => _store.Read(schema);

                public WriteResult Write(TableSchema schema, IReadOnlyList<CellWrite> writes)
                {
                    WriteResult result = _store.Write(schema, writes);
                    _recorder.Sets.Add((schema.TableId, writes));
                    return result;
                }

                public WriteResult InsertRows(TableSchema schema, int position, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows)
                {
                    WriteResult result = _store.InsertRows(schema, position, rows);
                    _recorder.Inserts.Add((schema.TableId, position, rows));
                    return result;
                }

                public WriteResult DeleteRows(TableSchema schema, IReadOnlyList<RowRef> rows) => _store.DeleteRows(schema, rows);
            }
        }
    }
}
