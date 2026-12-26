using System.Collections.Generic;
using System.Linq;

namespace mbi.platform.editing
{
    // Where the rows of an edit went when the user moved rows in the sheet (#1001). A row whose key is its own is found by it
    // (Find). One with a blank key, or with a key another row has too, is known by its place alone, and a row inserted, deleted or
    // sorted above it puts another one there: an edit that waited was written into that row, or deleted it.
    public sealed partial class EditService
    {
        /// <summary>A read of changes made by hand: the rows of the batches that wait go where their contents went.</summary>
        private void FollowMoves(string tableId, TableSnapshot before, TableSnapshot now)
        {
            foreach (PlannedRow planned in Following(null, tableId, Enumerable.Empty<PlannedRow>()).Distinct().ToList())
            {
                RowRef at = MovedTo(before, now, planned.Row);
                if (at == null) planned.Gone = true;
                else planned.Row = at;
            }
        }

        /// <summary>Whether a batch sets cells in, or deletes, a row of the table that its own key does not find.</summary>
        private bool KnownByPlace(Work work, string tableId) =>
            _tables.TryGetValue(tableId, out TableSnapshot table)
            && work.Rows.Any(r => r.TableId == tableId && !r.Gone && (r.Row.Key.Length == 0 || Shared(table, r.Row.Key)));

        /// <summary>
        /// Where a row of <paramref name="before"/> stands in <paramref name="now"/>, by all it holds; of rows that hold the same,
        /// by its turn among them. The row as given where its own key finds it, or where it was only changed in its place; null
        /// where it is not found: no row at all is better than another one.
        /// </summary>
        private static RowRef MovedTo(TableSnapshot before, TableSnapshot now, RowRef row)
        {
            if (row.Key.Length > 0 && !Shared(before, row.Key)) return row;
            RowSnapshot held;
            if (!RowIndex.Of(before).BySheetRow.TryGetValue(row.SheetRow, out held) || !TableReading.KeyComparer.Equals(held.Key, row.Key)) return row;
            // Another set of columns cannot be compared cell by cell; the store still proves the cells a batch sets.
            if (!before.Headers.SequenceEqual(now.Headers, TableHeaders.Comparer)) return row;

            List<RowSnapshot> were = Alike(before, held, before.Headers.Count), are = Alike(now, held, before.Headers.Count);
            if (are.Count == were.Count) return Ref(are[were.IndexOf(held)]);
            // As many rows as there were, and none that holds this: the user changed a cell of it where it stands.
            return are.Count == 0 && now.BodyRowCount == before.BodyRowCount ? row : null;
        }

        /// <summary>The rows of a table that hold what this one holds, in every column, from the top.</summary>
        private static List<RowSnapshot> Alike(TableSnapshot table, RowSnapshot held, int columns) =>
            table.Rows.Where(r => Enumerable.Range(0, columns).All(c => r.At(c) == held.At(c))).OrderBy(r => r.SheetRow).ToList();
    }
}
