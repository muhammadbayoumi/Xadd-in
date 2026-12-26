using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using Xunit;

namespace Platform.Tests.Editing
{
    /// <summary>
    /// #2010: a deleted row comes back whole. A column under a blank header, or under one an earlier column already has, is one no
    /// header leads to, so its value is told apart by its place.
    /// </summary>
    public class UndoKeepsEveryColumnTests
    {
        private static CellValue T(string text) => CellValue.FromText(text);

        private static CellValue N(double number) => CellValue.FromNumber(number);

        private static (EditService Service, ProjectTables Store) Rig(string[] headers, params CellValue[][] rows)
        {
            var store = new ProjectTables(TextHasher.Instance);
            store.Put(new TableContent("piles", "RebarX_Piles", 4, headers, rows));
            var service = new EditService(new[] { Piles.Schema() }, store, TextHasher.Instance);
            service.Reload();
            return (service, store);
        }

        private static string Picture(ProjectTables store) =>
            string.Join("; ", store.ContentOf("piles").Rows.Select(r => string.Join("|", r.Select(c => c.Kind + ":" + c))));

        private static string[] Headers(string last) => new[] { "Mark", "Length", "Note", last };

        [Theory]
        [InlineData("note ")]    // one header, once trimmed and without letter case
        [InlineData("Length")]   // one of the product's own, twice
        [InlineData("")]         // no header
        [InlineData("  ")]
        public void A_deleted_row_comes_back_with_every_cell_through_undo_redo_and_undo(string last)
        {
            var rig = Rig(Headers(last), new[] { T("P1"), N(10), T("first"), T("second") }, new[] { T("P2"), N(12), T("a"), T("b") });
            string before = Picture(rig.Store);

            Assert.Equal(EditStatus.Written, rig.Service.Submit(new EditBatch("Delete").DeleteRow("piles", new RowRef("P1", 5))).Status);
            string after = Picture(rig.Store);
            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);
            Assert.Equal(before, Picture(rig.Store));
            Assert.Equal(EditStatus.Written, rig.Service.Redo().Status);
            Assert.Equal(after, Picture(rig.Store));
            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);
            Assert.Equal(before, Picture(rig.Store));
        }

        [Fact]
        public void Rows_deleted_together_each_come_back_with_their_own_cells()
        {
            var rig = Rig(new[] { "Mark", "", "Length", "" },
                          new[] { T("P1"), T("a1"), N(10), T("b1") }, new[] { T("P2"), CellValue.Empty, N(12), T("b2") }, new[] { T("P3"), T("a3"), N(14), CellValue.Empty });
            string before = Picture(rig.Store);

            rig.Service.Submit(new EditBatch("Delete").DeleteRow("piles", new RowRef("P1", 5)).DeleteRow("piles", new RowRef("P2", 6)).DeleteRow("piles", new RowRef("P3", 7)));
            Assert.Empty(rig.Store.ContentOf("piles").Rows);

            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);
            Assert.Equal(before, Picture(rig.Store));
        }

        [Theory]
        [InlineData("second")]
        [InlineData(null)]
        public void A_redo_never_deletes_what_the_user_typed_in_such_a_column_since(string held)
        {
            CellValue was = held == null ? CellValue.Empty : T(held);
            var rig = Rig(Headers("note "), new[] { T("P1"), N(10), T("first"), was });
            rig.Service.Submit(new EditBatch("Delete").DeleteRow("piles", new RowRef("P1", 5)));
            rig.Service.Undo();

            rig.Store.Put(new TableContent("piles", "RebarX_Piles", 4, Headers("note "), new[] { new[] { T("P1"), N(10), T("first"), T("typed by hand") } }));
            rig.Service.Reload();

            Assert.Equal(EditRefusal.Conflict, rig.Service.Redo().Refusal);
            Assert.Equal(T("typed by hand"), rig.Store.ContentOf("piles").Rows.Single()[3]);
        }

        [Fact]
        public void A_cell_whose_column_is_another_now_is_not_put_under_it()
        {
            var store = new ProjectTables(TextHasher.Instance);
            store.Put(new TableContent("piles", "RebarX_Piles", 4, new[] { "Mark", "Length", "Grout" }, new CellValue[0][]));
            var row = new RowCells(new Dictionary<string, CellValue> { ["Mark"] = T("P1") },
                                   new[] { new NamelessCell(2, "note ", T("x")), new NamelessCell(3, "", T("y")) });

            Assert.Equal(WriteOutcome.Written, store.InsertRows(Piles.Schema(), 0, new[] { row }).Outcome);

            Assert.Equal(new[] { T("P1"), CellValue.Empty, CellValue.Empty }, store.ContentOf("piles").Rows.Single());
        }

        [Fact]
        public void A_whole_row_needs_both_its_halves()
        {
            Assert.Throws<ArgumentNullException>(() => new RowCells(null, new NamelessCell[0]));
            Assert.Throws<ArgumentNullException>(() => new RowCells(new Dictionary<string, CellValue>(), null));
        }
    }
}
