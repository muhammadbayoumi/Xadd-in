using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using Xunit;

namespace Platform.Tests.Editing
{
    /// <summary>
    /// A project's tables in memory (#1956, task 2): whole tables in and out, and what the product does not know kept through
    /// every write. What each write proves and refuses is <see cref="InMemoryTableStoreTests"/>', through the same store.
    /// </summary>
    public class ProjectTablesTests
    {
        private static CellValue T(string text) => CellValue.FromText(text);

        private static CellValue N(double number) => CellValue.FromNumber(number);

        // A pile table with a column a newer build added, in the middle.
        private static TableContent PilesWith(params CellValue[][] rows)
            => new TableContent("piles", "RebarX_Piles", 4, new[] { "Mark", " Grout ", "Length", "Count", "Active", "Support" }, rows);

        private static CellValue[] Pile(string mark, string grout, double length)
            => new[] { T(mark), T(grout), N(length), CellValue.Empty, CellValue.Empty, CellValue.Empty };

        private static ProjectTables Tables(params TableContent[] tables)
        {
            var store = new ProjectTables(TextHasher.Instance);
            store.Put(tables);
            return store;
        }

        [Fact]
        public void A_column_the_product_does_not_know_keeps_its_place_its_header_and_its_values_through_every_write()
        {
            ProjectTables store = Tables(PilesWith(Pile("P1", "C40", 10), Pile("P2", "C45", 12), Pile("P3", "C50", 14)));
            TableSchema schema = Piles.Schema();

            Assert.Equal(WriteOutcome.Written, store.Write(schema, new[] { new CellWrite(new RowRef("P1", 5), "Length", N(10), N(11)) }).Outcome);
            Assert.Equal(WriteOutcome.Written, store.DeleteRows(schema, new[] { new RowRef("P2", 6) }).Outcome);
            Assert.Equal(WriteOutcome.Written, store.InsertRows(schema, 1, new[] { new Dictionary<string, CellValue> { ["Mark"] = T("P4"), ["Length"] = N(9) } }).Outcome);

            TableContent piles = store.ContentOf("piles");
            Assert.Equal(new[] { "Mark", " Grout ", "Length", "Count", "Active", "Support" }, piles.Headers);
            Assert.Equal(new[] { T("C40"), CellValue.Empty, T("C50") }, piles.Rows.Select(r => r[1]));
            Assert.Equal(new[] { N(11), N(9), N(14) }, piles.Rows.Select(r => r[2]));
        }

        [Fact]
        public void A_table_put_in_takes_the_place_of_the_one_with_its_id_whole()
        {
            ProjectTables store = Tables(PilesWith(Pile("P1", "C40", 10)));
            store.Put(new TableContent("piles", "RebarX_Piles", 1, new[] { "Mark", "Length" }, new[] { new[] { T("P9"), N(3) } }));

            TableContent piles = store.ContentOf("piles");
            Assert.Equal((1, 2, 1), (piles.HeaderRow, piles.Headers.Count, piles.Rows.Count));
            Assert.Equal(new[] { "piles" }, store.TableIds);
        }

        [Fact]
        public void Tables_put_in_together_are_all_there_in_the_order_they_came()
        {
            TableContent Named(string id, string mark) => new TableContent(id, "Table_" + id, 4, new[] { "Mark" }, new[] { new[] { T(mark) } });
            ProjectTables store = Tables(Named("a", "A1"), Named("b", "B1"), Named("c", "C1"));
            store.Drop("a");
            store.Put(Named("d", "D1"), Named("b", "B2"));

            Assert.Equal(new[] { "b", "c", "d" }, store.TableIds);
            Assert.Equal(new[] { T("B2"), T("C1"), T("D1") }, store.TableIds.Select(id => store.ContentOf(id).Rows.Single()[0]));
        }

        [Fact]
        public void Tables_are_put_in_all_or_none()
        {
            ProjectTables store = Tables(PilesWith(Pile("P1", "C40", 10)));
            TableContent other = PilesWith(Pile("P2", "C45", 12));

            Assert.Throws<ArgumentException>(() => store.Put(other, null));
            Assert.Throws<ArgumentException>(() => store.Put(other, other));
            Assert.Equal(T("P1"), store.ContentOf("piles").Rows.Single()[0]);
        }

        [Fact]
        public void What_was_taken_out_is_a_copy_that_no_later_write_changes()
        {
            ProjectTables store = Tables(PilesWith(Pile("P1", "C40", 10)));
            TableContent before = store.ContentOf("piles");

            store.Write(Piles.Schema(), new[] { new CellWrite(new RowRef("P1", 5), "Length", N(10), N(11)) });

            Assert.Equal(N(10), before.Rows.Single()[2]);
            Assert.Equal(N(11), store.ContentOf("piles").Rows.Single()[2]);
        }

        [Fact]
        public void The_service_tells_its_views_of_a_table_put_in_once_the_project_marks_it()
        {
            ProjectTables store = Tables(PilesWith(Pile("P1", "C40", 10)));
            var service = new EditService(new[] { Piles.Schema() }, store, TextHasher.Instance);
            service.Reload();
            var told = new List<string>();
            service.ModelChanged += (s, e) => told.AddRange(e.Tables);

            store.Put(PilesWith(Pile("P1", "C40", 25)));
            Assert.Empty(told);
            service.MarkChanged(ChangeOrigin.Manual, "piles");
            service.ReadChanged();

            Assert.Equal(new[] { "piles" }, told);
            Assert.Equal(N(25), service.Current.Tables["piles"].Rows.Single()["Length"]);
        }

        [Fact]
        public void A_table_that_is_not_there_is_missing_and_not_an_error()
        {
            ProjectTables store = Tables();
            Assert.Null(store.ContentOf("piles"));
            Assert.Null(store.ContentOf(null));
            Assert.Equal(WriteOutcome.Missing, store.Read(Piles.Schema()).Outcome);
            store.Drop("piles");
            store.Put(PilesWith());
            store.Drop("piles");
            Assert.Empty(store.TableIds);
        }

        [Fact]
        public void A_table_that_could_not_stand_in_a_sheet_is_refused()
        {
            Assert.Throws<ArgumentException>(() => new TableContent("piles", "Piles", 4, new string[0], new CellValue[0][]));
            Assert.Throws<ArgumentException>(() => PilesWith(new[] { T("P1") }));
            Assert.Throws<ArgumentException>(() => PilesWith(null, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => new TableContent("piles", "Piles", 0, new[] { "Mark" }, new CellValue[0][]));
            Assert.Throws<ArgumentNullException>(() => new TableContent(null, "Piles", 4, new[] { "Mark" }, new CellValue[0][]));
            Assert.Throws<ArgumentNullException>(() => new ProjectTables(null));
            Assert.Throws<ArgumentException>(() => new TableContent("piles", " ", 4, new[] { "Mark" }, new CellValue[0][]));
            Assert.Throws<ArgumentException>(() => new TableContent("piles", "Piles", 4, new[] { "Mark", null }, new CellValue[0][]));
            Assert.Throws<ArgumentException>(() => new TableContent("piles", "Piles", RawTable.LastSheetRow - 1, new[] { "Mark" }, new[] { new CellValue[1], new CellValue[1] }));
            Assert.Single(new TableContent("piles", "Piles", RawTable.LastSheetRow - 1, new[] { "Mark" }, new[] { new CellValue[1] }).Rows);
        }
    }
}
