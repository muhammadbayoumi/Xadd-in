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

        [Theory]
        [InlineData("note ")]
        [InlineData("Length")]
        [InlineData("")]
        public void A_value_typed_by_hand_in_such_a_column_is_the_one_a_deleted_row_comes_back_with(string last)
        {
            var rig = Rig(Headers(last), new[] { T("P1"), N(10), T("first"), N(1) });
            rig.Store.Put(new TableContent("piles", "RebarX_Piles", 4, Headers(last), new[] { new[] { T("P1"), N(10), T("first"), N(2) } }));
            rig.Service.MarkChanged(ChangeOrigin.Manual, "piles");
            rig.Service.ReadChanged();

            rig.Service.Submit(new EditBatch("Delete").DeleteRow("piles", new RowRef("P1", 5)));

            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);
            Assert.Equal(N(2), rig.Store.ContentOf("piles").Rows.Single()[3]);
        }

        [Theory]
        [InlineData("Length ")]
        [InlineData("")]
        public void A_cell_follows_its_column_when_the_user_puts_another_in_to_its_left(string last)
        {
            var rig = Rig(new[] { "Mark", "Length", last }, new[] { T("P1"), N(10), N(99) });
            rig.Service.Submit(new EditBatch("Delete").DeleteRow("piles", new RowRef("P1", 5)));
            rig.Store.Put(new TableContent("piles", "RebarX_Piles", 4, new[] { "Mark", "New", "Length", last }, new CellValue[0][]));

            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);
            Assert.Equal(new[] { T("P1"), CellValue.Empty, N(10), N(99) }, rig.Store.ContentOf("piles").Rows.Single());
        }

        [Fact]
        public void A_cell_whose_column_is_gone_is_not_put_under_another()
        {
            var rig = Rig(new[] { "Mark", "Length", "Length ", "" }, new[] { T("P1"), N(10), N(99), T("x") });
            rig.Service.Submit(new EditBatch("Delete").DeleteRow("piles", new RowRef("P1", 5)));
            rig.Store.Put(new TableContent("piles", "RebarX_Piles", 4, new[] { "Mark", "Length", "Grout" }, new CellValue[0][]));

            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);
            Assert.Equal(new[] { T("P1"), N(10), CellValue.Empty }, rig.Store.ContentOf("piles").Rows.Single());
        }

        [Fact]
        public void A_cell_the_header_leads_to_is_not_a_nameless_one()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new NamelessCell("Length", 0, N(1)));
            Assert.Throws<ArgumentOutOfRangeException>(() => new NamelessCell(" ", -1, N(1)));
            Assert.Equal(0, new NamelessCell(null, 0, N(1)).Nth);
        }

        [Fact]
        public void A_redo_never_deletes_a_value_the_user_moved_from_one_such_column_to_another()
        {
            string[] headers = { "Mark", "Length", "", "" };
            var rig = Rig(headers, new[] { T("P1"), N(10), T("x"), CellValue.Empty });
            rig.Service.Submit(new EditBatch("Delete").DeleteRow("piles", new RowRef("P1", 5)));
            rig.Service.Undo();
            rig.Store.Put(new TableContent("piles", "RebarX_Piles", 4, headers, new[] { new[] { T("P1"), N(10), CellValue.Empty, T("x") } }));

            Assert.Equal(EditRefusal.Conflict, rig.Service.Redo().Refusal);
        }

        [Fact]
        public void An_undo_never_deletes_an_added_row_once_the_user_typed_in_such_a_column()
        {
            var rig = Rig(Headers(""));
            rig.Service.Submit(new EditBatch("Add").InsertRow("piles", 0, new Dictionary<string, CellValue> { ["Mark"] = T("P1"), ["Length"] = N(10) }));
            rig.Store.Put(new TableContent("piles", "RebarX_Piles", 4, Headers(""), new[] { new[] { T("P1"), N(10), CellValue.Empty, T("typed by hand") } }));

            Assert.Equal(EditRefusal.Conflict, rig.Service.Undo().Refusal);
            Assert.Single(rig.Store.ContentOf("piles").Rows);
        }

        [Fact]
        public void An_added_row_is_undone_though_a_formula_filled_such_a_column()
        {
            var tables = new ProjectTables(TextHasher.Instance);
            tables.Put(new TableContent("piles", "RebarX_Piles", 4, Headers(""), new CellValue[0][]));
            var service = new EditService(new[] { Piles.Schema() }, new FillsLastColumn(tables), TextHasher.Instance);
            service.Reload();
            service.Submit(new EditBatch("Add").InsertRow("piles", 0, new Dictionary<string, CellValue> { ["Mark"] = T("P1"), ["Length"] = N(10) }));
            Assert.Equal(N(7), tables.ContentOf("piles").Rows.Single()[3]);

            Assert.Equal(EditStatus.Written, service.Undo().Status);
            Assert.Empty(tables.ContentOf("piles").Rows);
        }

        [Fact]
        public void A_blank_new_row_is_undone_and_redone_beside_such_a_column()
        {
            var rig = Rig(Headers(""), new[] { T("P1"), N(10), T("a"), T("b") });
            rig.Service.Submit(new EditBatch("New row").InsertRow("piles", 1, new Dictionary<string, CellValue>()));

            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);
            Assert.Single(rig.Store.ContentOf("piles").Rows);
            Assert.Equal(EditStatus.Written, rig.Service.Redo().Status);
            Assert.Equal(new CellValue[4], rig.Store.ContentOf("piles").Rows[1]);
        }

        // Excel with a calculated column: a row put in has its last cell filled.
        private sealed class FillsLastColumn : ITableStore
        {
            private readonly ProjectTables _tables;

            public FillsLastColumn(ProjectTables tables) => _tables = tables;

            public ReadResult Read(TableSchema schema) => _tables.Read(schema);

            public WriteResult Write(TableSchema schema, IReadOnlyList<CellWrite> writes) => _tables.Write(schema, writes);

            public WriteResult DeleteRows(TableSchema schema, IReadOnlyList<RowRef> rows) => _tables.DeleteRows(schema, rows);

            public WriteResult InsertRows(TableSchema schema, int position, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows)
            {
                WriteResult result = _tables.InsertRows(schema, position, rows);
                TableContent now = _tables.ContentOf(schema.TableId);
                _tables.Put(new TableContent(now.TableId, now.ExcelName, now.HeaderRow, now.Headers,
                                             now.Rows.Select(r => r.Take(r.Count - 1).Concat(new[] { N(7) }).ToList())));
                return result;
            }
        }

        [Fact]
        public void A_whole_row_needs_both_its_halves()
        {
            Assert.Throws<ArgumentNullException>(() => new RowCells(null, new NamelessCell[0]));
            Assert.Throws<ArgumentNullException>(() => new RowCells(new Dictionary<string, CellValue>(), null));
        }
    }
}
