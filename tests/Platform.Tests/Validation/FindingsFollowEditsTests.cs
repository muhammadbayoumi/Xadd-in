using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
using Platform.Tests.Editing;
using Xunit;

namespace Platform.Tests.Validation
{
    /// <summary>EditService and FindingsDiff together: a finding follows its row through rekeys of several comparisons in one change (#843 architecture r2).</summary>
    public class FindingsFollowEditsTests
    {
        private static CellValue N(double v) => CellValue.FromNumber(v);
        private static CellValue T(string v) => CellValue.FromText(v);

        private static TableSchema Zones() => new TableSchema("zones", "Demo_Zones", new[] { "Pile", "Zone" }, new[]
        {
            new ColumnSpec("Pile", ColumnType.Text, required: true),
            new ColumnSpec("Zone", ColumnType.Number, required: true),
            new ColumnSpec("Length", ColumnType.Number, required: false),
        }, new TableSheetLayout("Zones"));

        private static Finding F(params EntityRef[] s) => new Finding("S-01", Severity.Warning, "t", null, null, s, null, null);

        // Queued batches: A changes one key column of a row, B inserts a row above it, C changes the other key column of
        // the same row. All three run in one RetryPending, so one ModelChange holds A's rekey, then C's, at different sheet rows.
        [Fact]
        public void A_rekey_then_an_insert_above_then_a_rekey_of_the_same_row_keep_its_finding()
        {
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add("zones", "Demo_Zones", 1, new[] { "Pile", "Zone", "Length" },
                new[] { new[] { T("P1"), N(1), N(10) }, new[] { T("P1"), N(2), N(20) } });
            var service = new EditService(new[] { Zones() }, store, TextHasher.Instance);
            service.Reload();
            var changes = new List<ModelChange>();
            service.ModelChanged += (s, e) => changes.Add(e);

            RowSnapshot row = service.Current.Tables["zones"].Rows.Single(r => r.SheetRow == 3);
            string oldKey = row.Key;
            var at = new RowRef(row.Key, row.SheetRow);
            store.FailNext(WriteOutcome.Busy, 3);
            service.Submit(new EditBatch("A").Set("zones", at, "Zone", N(5)));
            service.Submit(new EditBatch("B").InsertRow("zones", 0, new Dictionary<string, CellValue> { { "Pile", T("P0") }, { "Zone", N(1) } }));
            service.Submit(new EditBatch("C").Set("zones", at, "Pile", T("P9")));
            service.RetryPending();

            string dump = string.Join(" | ", changes.Select(c => string.Join(",", c.Rekeyed.Select(k => k.OldKey.Replace('\u001F', '+') + ">" + k.NewKey.Replace('\u001F', '+') + "@" + k.SheetRow))));
            RowSnapshot now = service.Current.Tables["zones"].Rows.Single(r => r.SheetRow == 4);
            Assert.True(service.Pending.Count == 0, dump);

            FindingSet before = new FindingSet(new[] { F(TableEntities.Row("zones", oldKey)) }, 0, "a");
            FindingSet after = new FindingSet(new[] { F(TableEntities.Row("zones", now.Key)) }, 0, "b");
            FindingsChanged diff = FindingsDiff.Compare(before, after, changes);
            Assert.True(diff.Removed.Count == 0, "changes: " + dump + " ; row now " + now.Key.Replace('\u001F', '+') + " ; followed to "
                + string.Join(",", changes.Aggregate((IEnumerable<EntityRef>)new[] { TableEntities.Row("zones", oldKey) }, (acc, c) => acc.Select(r => TableEntities.Repoint(r, c)).ToList()).Select(r => r.Key.Replace('\u001F', '+'))));
        }
    }
}
