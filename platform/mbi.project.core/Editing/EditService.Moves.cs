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
        /// The first read after a write of the window's that could not be read back: it holds that write and what the user moved
        /// since. A batch that waits keeps its row where that row stands as the window left it (<see cref="AsLeft"/>), or loses it.
        /// </summary>
        private void FollowUnread(string tableId, TableSnapshot before, TableSnapshot now, Unread written)
        {
            foreach (PlannedRow planned in Following(null, tableId, Enumerable.Empty<PlannedRow>()).Distinct().ToList())
                if (!KeyTells(before, now, planned.Row, written) && !AsLeft(before, now, planned.Row.SheetRow, written)) planned.Gone = planned.Lost = true;
        }

        /// <summary>
        /// Whether a row's key tells it after such a write: its own now, and either new with the write, or its own before it too,
        /// on a row the write neither deleted nor gave another key, with the rows not numbered again since. A key two rows
        /// shared, of which the write deleted one, is its own only by that.
        /// </summary>
        private bool KeyTells(TableSnapshot before, TableSnapshot now, RowRef row, Unread written)
        {
            if (!OwnKey(now, row)) return false;
            List<RowSnapshot> were;
            if (before == null || !RowIndex.Of(before).ByKey.TryGetValue(row.Key, out were)) return true;
            int place = were.Count > 1 ? -1 : written.From.IndexOf(were[0].SheetRow - before.HeaderRow - 1);
            return place >= 0 && !_schemaOf[before.TableId].KeyHeaders.Any(key => written.Cells.ContainsKey(Unread.Cell(now.HeaderRow + 1 + place, key)))
                   && !NumberedAgain(before, now, row.Key);
        }

        /// <summary>
        /// Where a row an edit names stands after such a write: the window still shows the table as it was before it. Null where
        /// that cannot be told: a row of no key of its own once the write inserted rows, or one that is not as the window left it.
        /// </summary>
        private RowRef AfterUnread(TableSnapshot before, TableSnapshot now, RowRef named, Unread written)
        {
            if (KeyTells(before, now, named, written)) return named;
            if (before == null || written.From.Contains(-1)) return null;
            int place = written.From.IndexOf(named.SheetRow - before.HeaderRow - 1);
            if (place < 0 || !AsLeft(before, now, now.HeaderRow + 1 + place, written)) return null;
            return Ref(RowIndex.Of(now).BySheetRow[now.HeaderRow + 1 + place]);
        }

        /// <summary>Whether a row of the read holds what the window left there: every cell as it was, but those the window wrote.</summary>
        private static bool AsLeft(TableSnapshot before, TableSnapshot now, int sheetRow, Unread written)
        {
            if (before == null || !before.Headers.SequenceEqual(now.Headers, TableHeaders.Comparer)) return false;
            int place = sheetRow - now.HeaderRow - 1;
            RowSnapshot was, held;
            return place >= 0 && place < written.From.Count && written.From[place] >= 0
                   && RowIndex.Of(before).BySheetRow.TryGetValue(before.HeaderRow + 1 + written.From[place], out was)
                   && RowIndex.Of(now).BySheetRow.TryGetValue(sheetRow, out held)
                   && Enumerable.Range(0, before.Headers.Count).All(c => held.At(c) == (written.Cells.TryGetValue(Unread.Cell(sheetRow, before.Headers[c]), out CellValue set) ? set : was.At(c)));
        }

        /// <summary>Whether a row has a key, and no other row of the table has it too.</summary>
        private static bool OwnKey(TableSnapshot table, RowRef row) => row.Key.Length > 0 && !Shared(table, row.Key);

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
            "Row " + Number(row.SheetRow) + " moved or changed in the sheet, so this edit did not reach it. Look at the table and try again.";

        /// <summary>
        /// Where a row of <paramref name="before"/> stands in <paramref name="now"/>, by all it holds; of rows that hold the same,
        /// by its turn among them; null where no row holds the same. A cell changed in the row cannot be told from another row in
        /// its place, and no row at all is better than another one. A row with a key of its own, in both, is the one that key
        /// finds, but where the rows were numbered again (<see cref="NumberedAgain"/>): then null.
        /// </summary>
        private RowRef MovedTo(TableSnapshot before, TableSnapshot now, RowRef row)
        {
            if (OwnKey(before, row) && OwnKey(now, row)) return NumberedAgain(before, now, row.Key) ? null : row;
            RowSnapshot held;
            // A fully blank row is in no read: a row that stands there now is another one.
            if (!At(before, row, out held)) return At(now, row, out held) ? null : row;
            // Another set of columns cannot be compared cell by cell.
            if (!before.Headers.SequenceEqual(now.Headers, TableHeaders.Comparer)) return null;

            if (_paired.Before != before || _paired.Now != now) _paired = (before, now, RowPairs.ByContents(RowPairs.Of(before), RowPairs.Of(now)));
            int at = _paired.At[Enumerable.Range(0, before.Rows.Count).First(i => before.Rows[i] == held)];
            return at >= 0 ? Ref(now.Rows[at]) : null;
        }

        // The rows of the two reads last compared, so that a batch of many cells compares them once.
        private (TableSnapshot Before, TableSnapshot Now, int[] At) _paired;

        /// <summary>
        /// Whether a key that names one row in each read names another one now: the row under it no longer holds what it held, and
        /// a row of another key holds that now, in every column but the keys. So it is when the user inserts a zone and fills the
        /// numbers down. Rows that held the same before too are no sign of it.
        /// </summary>
        private bool NumberedAgain(TableSnapshot before, TableSnapshot now, string key)
        {
            List<RowSnapshot> were, are;
            if (!RowIndex.Of(before).ByKey.TryGetValue(key, out were) || !RowIndex.Of(now).ByKey.TryGetValue(key, out are)) return false;
            if (!before.Headers.SequenceEqual(now.Headers, TableHeaders.Comparer)) return false;
            IReadOnlyList<string> keys = _schemaOf[before.TableId].KeyHeaders;
            int[] others = Enumerable.Range(0, before.Headers.Count).Where(c => !keys.Contains(TableHeaders.Normalize(before.Headers[c]), TableHeaders.Comparer)).ToArray();
            RowSnapshot held = were[0];
            bool Same(RowSnapshot row) => others.All(c => row.At(c) == held.At(c));
            if (!now.HasFormulas)
                return !Same(are[0]) && now.Rows.Count(Same) > before.Rows.Count(r => r != held && Same(r));

            // At the old place a changed name can be the very sign of renumbering. Comparing by key
            // would make every name look calculated. Only allow for recalculation across a move.
            bool Matches(RowSnapshot row) => row.SheetRow == held.SheetRow ? Same(row) :
                others.All(c => row.At(c) == held.At(c) || IsWorkedOut(before, now, c, held, row));
            if (Same(are[0])) return false;
            // A sort keeps the keys. With new or missing keys even the replacement may have moved.
            if (are[0].SheetRow != held.SheetRow && before.Rows.Count == now.Rows.Count && Matches(are[0]) &&
                RowIndex.Of(before).ByKey.All(pair => RowIndex.Of(now).ByKey.TryGetValue(pair.Key, out var rows) && rows.Count == pair.Value.Count))
                return false;
            int twins = before.Rows.Count(r => r != held && Same(r));
            return now.Rows.Where(r => r != are[0] && Matches(r)).Skip(twins).Any();
        }

        private static bool At(TableSnapshot table, RowRef row, out RowSnapshot held) =>
            RowIndex.Of(table).BySheetRow.TryGetValue(row.SheetRow, out held) && TableReading.KeyComparer.Equals(held.Key, row.Key);
    }
}
