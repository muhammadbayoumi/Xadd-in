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
                   && !IsAnother(before, LeftBy(before, now, written), now, row.Key);
        }

        /// <summary>
        /// Whether a key names another row by now than the window left under it (#2688). That table is known to the last cell, so no rows are counted: as many can be
        /// alike as before, with one out and one in.
        /// <para>
        /// A row that stands under its own key as it was left is that row, or a twin that nobody can tell from it, and it says nothing of the others. Of the rest, the
        /// one under the key is another one as soon as what was left there stands in some row now, or what stands there now was left in some row. What was left blank
        /// can be filled by then, and is no difference; nor is one in a column that the write brought, as long as something tells the two rows apart.
        /// Only where neither is so did the user change the row where it stands, or type a new one in its very place, which cannot be told apart (#2430).
        /// </para>
        /// </summary>
        private bool IsAnother(TableSnapshot before, (TableSnapshot Table, int[] Written) left, TableSnapshot now, string key)
        {
            List<RowSnapshot> were, are;
            if (!RowIndex.Of(left.Table).ByKey.TryGetValue(key, out were) || !RowIndex.Of(now).ByKey.TryGetValue(key, out are) || !HasColumnsOf(before, now)) return false;
            if (_rest.Left != left.Table || _rest.Now != now)
            {
                IEnumerable<int[]> proofs = Proofs(before, now, before.Headers.Count);

                // What a formula gives since the write is in no table of the window's, and no text is a sum of what it wrote.
                if (now.HasFormulas) proofs = proofs.Where(columns => columns.Length > 0).Concat(new[] { Texts(before, now) });
                _rest = (left.Table, now, proofs.Select(columns => Rest(before, left, now, columns)).ToArray());
            }
            RowSnapshot held = were[0], here = are[0];
            return _rest.By.Any(rest =>
            {
                // Whether a row of now holds what one was left with, and in some column where the row that it is told from does not.
                bool Is(RowSnapshot isNow, RowSnapshot was, System.Func<int, bool> isTold) => rest.Columns.All(c => isNow.At(c) == was.At(c) || was.At(c).IsBlank) &&
                    rest.Columns.Concat(left.Written).Any(c => isNow.At(c) == was.At(c) && isTold(c));
                return rest.Now.Any(row => Is(row, held, c => here.At(c) != held.At(c))) || rest.Left.Any(row => Is(here, row, c => held.At(c) != here.At(c)));
            });
        }

        // The rows of the two tables that do not stand as they were left, by some of their columns, the keys and those that the write gave values.
        private (int[] Columns, RowSnapshot[] Left, RowSnapshot[] Now) Rest(TableSnapshot before, (TableSnapshot Table, int[] Written) left, TableSnapshot now, int[] columns)
        {
            IReadOnlyList<string> keys = _schemaOf[before.TableId].KeyHeaders;
            int[] keyColumns = Enumerable.Range(0, before.Headers.Count).Where(c => keys.Contains(TableHeaders.Normalize(now.Headers[c]), TableHeaders.Comparer)).ToArray();
            int[] all = keyColumns.Concat(columns).Concat(left.Written).ToArray();

            // By the number that the row has now, which the write can have changed.
            ILookup<CellValue, RowSnapshot> leftBy = left.Table.Rows.ToLookup(r => r.At(keyColumns[0])), nowBy = now.Rows.ToLookup(r => r.At(keyColumns[0]));
            RowSnapshot[] Moved(TableSnapshot table, ILookup<CellValue, RowSnapshot> others) =>
                table.Rows.Where(row => !others[row.At(keyColumns[0])].Any(other => all.All(c => row.At(c) == other.At(c)))).ToArray();
            return (columns, Moved(left.Table, nowBy), Moved(now, leftBy));
        }

        // The columns that hold texts and nothing else in both reads, but the keys.
        private int[] Texts(TableSnapshot before, TableSnapshot now)
        {
            IReadOnlyList<string> keys = _schemaOf[before.TableId].KeyHeaders;
            return Enumerable.Range(0, before.Headers.Count).Where(c => !keys.Contains(TableHeaders.Normalize(now.Headers[c]), TableHeaders.Comparer) &&
                before.Rows.Concat(now.Rows).All(r => r.At(c).IsBlank || r.At(c).Kind == CellKind.Text)).ToArray();
        }

        // Those rows by each set of columns, so that they are looked for once for all the edits that wait.
        private (TableSnapshot Left, TableSnapshot Now, (int[] Columns, RowSnapshot[] Left, RowSnapshot[] Now)[] By) _rest;

        // The table as the window left it, and the reads and the write it was made of, so that all the rows that wait compare with one.
        private (TableSnapshot Before, TableSnapshot Now, Unread Written, (TableSnapshot Table, int[] Written) Left) _left;

        /// <summary>
        /// The table of before a write of the window's, with that write in it: what it holds if nobody else touched it. Rows that are alike before can be told by
        /// it (#2688), and so can those that the write put in. With it, the columns that the write gave values, but the keys.
        /// </summary>
        private (TableSnapshot Table, int[] Written) LeftBy(TableSnapshot before, TableSnapshot now, Unread written)
        {
            if (!HasColumnsOf(before, now)) return (before, new int[0]);
            if (_left.Before == before && _left.Now == now && _left.Written == written) return _left.Left;
            TableSchema schema = _schemaOf[before.TableId];
            var columnOf = new Dictionary<string, int>(TableHeaders.Comparer);
            for (int c = 0; c < now.Headers.Count; c++) if (!columnOf.ContainsKey(TableHeaders.Normalize(now.Headers[c]))) columnOf.Add(TableHeaders.Normalize(now.Headers[c]), c);
            var rows = new List<RowSnapshot>();
            for (int place = 0; place < written.From.Count; place++)
            {
                RowSnapshot was = null;
                (string Key, IReadOnlyDictionary<string, CellValue> Values)? came = written.Came[place];
                if (came == null && !RowIndex.Of(before).BySheetRow.TryGetValue(before.HeaderRow + 1 + written.From[place], out was)) continue;
                int sheetRow = now.HeaderRow + 1 + place;
                CellValue[] cells = now.Headers.Select((header, c) =>
                {
                    CellValue set;
                    if (columnOf[TableHeaders.Normalize(header)] == c && written.Cells.TryGetValue(Unread.Cell(sheetRow, header), out set)) return set;
                    if (was != null) return was.At(c);
                    return columnOf[TableHeaders.Normalize(header)] == c && came.Value.Values.TryGetValue(TableHeaders.Normalize(header), out set) ? set : CellValue.Empty;
                }).ToArray();

                // Under the name from before: a row whose name the write changed is not asked for by it (KeyTells).
                rows.Add(new RowSnapshot(was?.Key ?? came.Value.Key, sheetRow, cells, columnOf, schema));
            }

            // A column that is new came with the write where it gave a value under it, since a blank one brings none (#2643). Others can stand between: those are the
            // user's.
            bool IsWritten(string header)
            {
                string name = TableHeaders.Normalize(header), cell = Unread.Cell(1, header).Header;
                CellValue value;
                return written.Cells.Any(w => w.Key.Header == cell && !w.Value.IsBlank) ||
                       written.Came.Any(came => came != null && came.Value.Values.TryGetValue(name, out value) && !value.IsBlank);
            }
            var table = new TableSnapshot(before.TableId, before.ExcelName, now.Headers, rows, before.Problems, before.HasFormulas, before.Fingerprint, now.HeaderRow, written.From.Count, before.Formulas);
            (TableSnapshot, int[]) left = (table, Enumerable.Range(0, now.Headers.Count)
                .Where(c => IsWritten(now.Headers[c]) && !schema.KeyHeaders.Contains(TableHeaders.Normalize(now.Headers[c]), TableHeaders.Comparer)).ToArray());
            _left = (before, now, written, left);
            return left;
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
            // A column that came with what the window wrote holds that and nothing else.
            if (before == null || !HasColumnsOf(before, now)) return false;
            int place = sheetRow - now.HeaderRow - 1;
            RowSnapshot was, held;
            return place >= 0 && place < written.From.Count && written.From[place] >= 0
                   && RowIndex.Of(before).BySheetRow.TryGetValue(before.HeaderRow + 1 + written.From[place], out was)
                   && RowIndex.Of(now).BySheetRow.TryGetValue(sheetRow, out held)
                   && Enumerable.Range(0, now.Headers.Count).All(c => held.At(c) == (written.Cells.TryGetValue(Unread.Cell(sheetRow, now.Headers[c]), out CellValue set) ? set : was.At(c)));
        }

        /// <summary>
        /// Whether a read has the columns of the one before, each in its place. More can stand behind them: the first value under a column that the table lacked
        /// brings it there (#2643).
        /// </summary>
        private static bool HasColumnsOf(TableSnapshot before, TableSnapshot now) =>
            before.Headers.SequenceEqual(now.Headers.Take(before.Headers.Count), TableHeaders.Comparer);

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
            // Another set of columns cannot be compared cell by cell. One that came behind them, as where Excel took a new column and refused its value (#2643),
            // was blank in every row: what stands in it by now can be all that tells two rows apart.
            if (!HasColumnsOf(before, now)) return null;

            if (_paired.Before != before || _paired.Now != now) _paired = (before, now, RowPairs.ByContents(RowPairs.Of(before, now.Headers.Count), RowPairs.Of(now)));
            int at = _paired.At[Enumerable.Range(0, before.Rows.Count).First(i => before.Rows[i] == held)];
            return at >= 0 ? Ref(now.Rows[at]) : null;
        }

        // The rows of the two reads last compared, so that a batch of many cells compares them once.
        private (TableSnapshot Before, TableSnapshot Now, int[] At) _paired;

        /// <summary>
        /// Whether a key that names one row in each read names another one now: the row under it no longer holds what it held, and
        /// a row of another key holds that now, in every column but the keys. So it is when the user inserts a zone and fills the
        /// numbers down. Or the row under it holds what another row held, and that one is not there any more: the user's own row was deleted
        /// and the others numbered again. Rows that held the same before too are no sign of either.
        /// <para>
        /// What a formula gives changes with the place of its row, so in a table with formulas each set of <see cref="Proofs"/> is asked, and
        /// one is enough: a value that is kept with its reason is better than one in another row (#2528).
        /// </para>
        /// </summary>
        private bool NumberedAgain(TableSnapshot before, TableSnapshot now, string key)
        {
            List<RowSnapshot> were, are;
            if (!RowIndex.Of(before).ByKey.TryGetValue(key, out were) || !RowIndex.Of(now).ByKey.TryGetValue(key, out are)) return false;
            if (!HasColumnsOf(before, now)) return false;
            if (_proofs.Before != before || _proofs.Now != now) _proofs = (before, now, Enumerable.Range(before.Headers.Count, now.Headers.Count - before.Headers.Count + 1).SelectMany(columns => Proofs(before, now, columns)).ToArray());
            RowSnapshot held = were[0], here = are[0];
            return _proofs.Columns.Any(columns =>
            {
                bool Same(RowSnapshot row, RowSnapshot other) => columns.All(c => row.At(c) == other.At(c));
                int Count(TableSnapshot table, RowSnapshot like) => table.Rows.Count(row => Same(row, like));
                return !Same(here, held) && (Count(now, held) >= Count(before, held) || Count(before, here) >= Count(now, here));
            });
        }

        // The columns of the two reads last compared, so that they are looked through once for all the rows that wait.
        private (TableSnapshot Before, TableSnapshot Now, int[][] Columns) _proofs;

        /// <summary>
        /// The columns by which a row is known again under another key: all but the keys. A table says only that it has formulas, not where. So a
        /// running number, such as =ROW()-4, is left out: its cells stand as far from their rows as before. The other formulas, such as a running
        /// total, are told by what no move does to a typed column: its cells are the same by their place, or values of it are gone though no row
        /// went. One value can be gone by hand, or with a row that went as another came: so the columns are given with those that lost one too,
        /// unless there are as many rows as before and texts that differ all stand where they stood: then nothing moved.
        /// </summary>
        /// <param name="before">The read before.</param>
        /// <param name="now">The read of now.</param>
        /// <param name="columns">How many of the columns, from the first: those both have, or also those that came behind them since and were blank before.</param>
        private IEnumerable<int[]> Proofs(TableSnapshot before, TableSnapshot now, int columns)
        {
            IReadOnlyList<string> keys = _schemaOf[before.TableId].KeyHeaders;
            int[] others = Enumerable.Range(0, columns).Where(c => !keys.Contains(TableHeaders.Normalize(now.Headers[c]), TableHeaders.Comparer)).ToArray();
            if (now.HasFormulas)
            {
                others = others.Where(c => !IsRunning(before, now, c)).ToArray();
                int went = System.Math.Max(0, before.Rows.Count - now.Rows.Count);
                ILookup<bool, int> byPlace = others.ToLookup(c => IsByPlace(before, now, c));
                Dictionary<int, int> gone = byPlace[false].ToDictionary(c => c, c => Gone(before, now, c) - went);
                yield return gone.Where(g => g.Value <= 0).Select(g => g.Key).ToArray();
                bool stood = before.Rows.Count == now.Rows.Count &&
                             byPlace[true].Any(c => before.Rows.Select(r => r.At(c)).Where(v => v.Kind == CellKind.Text).Distinct().Skip(1).Any());
                if (!stood) yield return gone.Where(g => g.Value <= 1).Select(g => g.Key).ToArray();
            }
            yield return others;
        }

        // Whether every cell of a column that holds something is a number, at one distance from its row, the same in both reads.
        private static bool IsRunning(TableSnapshot before, TableSnapshot now, int column)
        {
            double?[] all = before.Rows.Concat(now.Rows).Select(r => (Cell: r.At(column), r.SheetRow)).Where(r => !r.Cell.IsBlank)
                .Select(r => r.Cell.Kind == CellKind.Number ? r.Cell.Number - r.SheetRow : (double?)null).Distinct().Take(2).ToArray();
            return all.Length == 1 && all[0] != null;
        }

        private static bool IsByPlace(TableSnapshot before, TableSnapshot now, int column) =>
            before.Rows.All(r => !RowIndex.Of(now).BySheetRow.TryGetValue(r.SheetRow, out RowSnapshot there) || there.At(column) == r.At(column));

        // How many of a column's cells have no equal of their own in the later read, wherever it stands.
        private static int Gone(TableSnapshot before, TableSnapshot now, int column)
        {
            Dictionary<CellValue, int> left = now.Rows.GroupBy(r => r.At(column)).ToDictionary(g => g.Key, g => g.Count());
            return before.Rows.GroupBy(r => r.At(column)).Sum(g => System.Math.Max(0, g.Count() - (left.TryGetValue(g.Key, out int there) ? there : 0)));
        }

        private static bool At(TableSnapshot table, RowRef row, out RowSnapshot held) =>
            RowIndex.Of(table).BySheetRow.TryGetValue(row.SheetRow, out held) && TableReading.KeyComparer.Equals(held.Key, row.Key);
    }
}
