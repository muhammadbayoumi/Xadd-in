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
                if (at == null) planned.Gone = planned.Lost = true;
                else planned.Row = at;
            }
        }

        /// <summary>
        /// Whether a batch that runs or waits sets cells in, or deletes, a row of the table that its own key does not find. Any of
        /// them: the read after the first one's write holds the rows the user moved too, so they are followed before it.
        /// </summary>
        private bool KnownByPlace(Work running, string tableId) =>
            _tables.TryGetValue(tableId, out TableSnapshot table)
            && running.Rows.Where(r => r.TableId == tableId && !r.Gone).Concat(Following(running, tableId, Enumerable.Empty<PlannedRow>()))
                      .Any(r => r.Row.Key.Length == 0 || Shared(table, r.Row.Key));

        /// <summary>What a user reads of an edit whose row was not found again.</summary>
        private static string LostText(RowRef row) =>
            "Row " + Number(row.SheetRow) + " has no name of its own, and it moved or changed in the sheet, so this edit did not reach it. Look at the table and try again.";

        /// <summary>
        /// Where a row of <paramref name="before"/> stands in <paramref name="now"/>, by all it holds; of rows that hold the same,
        /// by its turn among them. The row as given where its own key finds it, in both; null where no row holds the same. A cell changed in
        /// the row cannot be told from another row in its place, and no row at all is better than another one.
        /// </summary>
        private static RowRef MovedTo(TableSnapshot before, TableSnapshot now, RowRef row)
        {
            if (row.Key.Length > 0 && !Shared(before, row.Key) && !Shared(now, row.Key)) return row;
            RowSnapshot held;
            // A fully blank row is in no read: a row that stands there now is another one.
            if (!At(before, row, out held)) return At(now, row, out held) ? null : row;
            // Another set of columns cannot be compared cell by cell.
            if (!before.Headers.SequenceEqual(now.Headers, TableHeaders.Comparer)) return null;

            List<RowSnapshot> were = Alike(before, held, before.Headers.Count), are = Alike(now, held, before.Headers.Count);
            return are.Count == were.Count ? Ref(are[were.IndexOf(held)]) : null;
        }

        private static bool At(TableSnapshot table, RowRef row, out RowSnapshot held) =>
            RowIndex.Of(table).BySheetRow.TryGetValue(row.SheetRow, out held) && TableReading.KeyComparer.Equals(held.Key, row.Key);

        /// <summary>The rows of a table that hold what this one holds, in every column, from the top.</summary>
        private static List<RowSnapshot> Alike(TableSnapshot table, RowSnapshot held, int columns) =>
            table.Rows.Where(r => Enumerable.Range(0, columns).All(c => r.At(c) == held.At(c))).OrderBy(r => r.SheetRow).ToList();
    }
}
