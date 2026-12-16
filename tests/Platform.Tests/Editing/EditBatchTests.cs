using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using Xunit;

namespace Platform.Tests.Editing
{
    /// <summary>SH-2 t4 (#550): the batch a module builds, and the snapshot fields it is addressed by (design 3.6.4).</summary>
    public class EditBatchTests
    {
        private static CellValue N(double value) => CellValue.FromNumber(value);

        [Fact]
        public void A_batch_merges_two_sets_of_one_cell_and_refuses_a_set_on_a_deleted_row()
        {
            var row = new RowRef("1", 4);
            EditBatch batch = new EditBatch("x").Set("items", row, "Length", N(1)).Set("items", row, " length ", N(2));

            Assert.Equal(N(2), Assert.Single(batch.Sets).Value);
            Assert.Throws<InvalidOperationException>(() => batch.DeleteRow("items", row));
            Assert.Throws<InvalidOperationException>(() => new EditBatch("y").DeleteRow("items", row).Set("items", row, "Length", N(1)));
        }

        [Fact]
        public void Twenty_thousand_sets_are_built_quickly_and_a_repeat_replaces_its_cell()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var batch = new EditBatch("paste");
            for (int r = 1; r <= 1000; r++)
            {
                for (int c = 1; c <= 20; c++) batch.Set("big", new RowRef(r.ToString(), r + 1), "C" + c, N(-c));
            }
            batch.Set("big", new RowRef("1", 2), "c1", N(7));
            watch.Stop();

            Assert.Equal(20000, batch.Sets.Count);
            Assert.Equal(N(7), batch.Sets.First().Value);
            Assert.True(watch.ElapsedMilliseconds < 1000, "20,000 sets took " + watch.ElapsedMilliseconds + " ms.");
        }

        [Fact]
        public void A_snapshot_names_its_header_row_and_its_body_rows_blank_ones_included()
        {
            var schema = new TableSchema("items", "Demo_Items", new[] { "No" }, new[]
            {
                new ColumnSpec("No", ColumnType.Integer, required: true),
            }, new TableSheetLayout("Items"));
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add("items", "Demo_Items", 3, new[] { "No" },
                      new[] { new[] { N(1) }, new[] { CellValue.Empty }, new[] { N(2) } });

            TableSnapshot table = store.Read(schema).Snapshot;

            Assert.Equal(3, table.HeaderRow);
            Assert.Equal(3, table.BodyRowCount);
            Assert.Equal(2, table.Rows.Count);
        }
    }
}
