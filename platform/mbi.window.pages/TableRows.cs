using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;

namespace mbi.platform.window
{
    /// <summary>
    /// Which row is which after a new read, and where the user's place goes, for every window's table (#2098). It keeps nothing
    /// between calls: the row the window held goes on, with what waits on it.
    /// </summary>
    public static class TableRows
    {
        /// <summary>
        /// The row held before for each row of a read, or null for one the window did not hold. In this order: a row the window
        /// added, where the project says it stands; by a key that one
        /// row has in both reads; a row with no key, or a shared one, by all it holds (<see cref="RowPairs"/>); a row the window
        /// added, by the key its values make; a row changed where it stands; and a row whose key alone was cleared, in its place.
        /// </summary>
        /// <param name="schema">The table's columns.</param>
        /// <param name="read">The new read.</param>
        /// <param name="bodyRows">The body rows of the read before it.</param>
        /// <param name="held">The rows held before, shown and hidden.</param>
        /// <param name="waits">Whether a cell waits for Excel, by its row and header: the sheet does not hold its value yet.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static TableEditorRow[] Match(TableSchema schema, TableSnapshot read, int bodyRows, IReadOnlyList<TableEditorRow> held, Func<TableEditorRow, string, bool> waits)
        {
            if (schema == null) throw new ArgumentNullException(nameof(schema));
            if (read == null) throw new ArgumentNullException(nameof(read));
            if (held == null) throw new ArgumentNullException(nameof(held));
            if (waits == null) throw new ArgumentNullException(nameof(waits));

            var match = new TableEditorRow[read.Rows.Count];
            var claimed = new HashSet<TableEditorRow>();
            void Take(int i, TableEditorRow row)
            {
                if (match[i] == null && claimed.Add(row)) match[i] = row;
            }

            List<TableEditorRow> were = held.Where(r => !r.IsNew).ToList();
            ILookup<string, TableEditorRow> byKey = were.Where(r => r.Key.Length > 0).ToLookup(r => r.Key, TableReading.KeyComparer);
            ILookup<string, TableEditorRow> added = held.Where(r => r.IsNew).ToLookup(r => TableReading.KeyOf(schema, r.Values), TableReading.KeyComparer);
            ILookup<string, int> now = Enumerable.Range(0, match.Length).Where(i => KeyOf(read, i).Length > 0).ToLookup(i => KeyOf(read, i), TableReading.KeyComparer);
            Dictionary<int, int> at = Enumerable.Range(0, match.Length).ToDictionary(i => read.Rows[i].SheetRow);
            // A key another row has too, before or now, does not tell the row.
            bool ByPlace(TableEditorRow row) => row.Key.Length == 0 || byKey[row.Key].Count() > 1 || now[row.Key].Count() > 1;
            foreach (TableEditorRow row in held.Where(r => r.IsNew && r.Placed != null))
            {
                RowSnapshot stands = Find(read, row.Placed);
                if (stands != null) Take(at[stands.SheetRow], row);
            }
            foreach (TableEditorRow row in were.Where(r => !ByPlace(r)))
                foreach (int i in now[row.Key]) Take(i, row);

            var pairs = new int[were.Count];
            if (were.Any(ByPlace))
            {
                // A row the window added is told already, so it is none of those that may hold the same as before.
                IReadOnlyList<(int SheetRow, IReadOnlyList<CellValue> Cells)> all = RowPairs.Of(read);
                int[] others = Enumerable.Range(0, match.Length).Where(i => match[i]?.IsNew != true).ToArray();
                pairs = RowPairs.ByContents(were.Select(r => (r.SheetRow, CellsOf(schema, read, r, waits))).ToList(), others.Select(i => all[i]).ToList());
                for (int r = 0; r < were.Count; r++)
                    if (ByPlace(were[r]) && pairs[r] >= 0) Take(others[pairs[r]], were[r]);
            }
            foreach (IGrouping<string, TableEditorRow> named in added.Where(a => a.Key.Length > 0))
            {
                // Of several rows of its name, the one that holds its values; another is no row of the window's.
                TableEditorRow row = named.First();
                List<int> free = now[named.Key].Where(i => match[i] == null).ToList();
                foreach (int i in free.Where(i => free.Count == 1 || schema.Columns.All(c => read.Rows[i][c.Header] == row[c.Header])).Take(1)) Take(i, row);
            }

            // None holds it, and no row came or went: it was changed where it stands. Not so where the columns are others: then no
            // row can be compared, and its place proves nothing.
            for (int r = 0; r < were.Count && read.BodyRowCount == bodyRows; r++)
            {
                int i;
                if (!ByPlace(were[r]) || pairs[r] != RowPairs.None || !SameColumns(schema, read, were[r]) || !at.TryGetValue(were[r].SheetRow, out i)) continue;
                string key = KeyOf(read, i);
                // A name typed after the row's other values leaves the user on their row (#1925).
                if (key.Length == 0 || TableReading.KeyComparer.Equals(key, were[r].Key) || TableReading.KeyComparer.Equals(key, TableReading.KeyOf(schema, were[r].Values))) Take(i, were[r]);
            }

            // Not where the row still stands, more or fewer times than before.
            foreach (TableEditorRow row in were.Where((r, n) => r.Key.Length > 0 && !claimed.Contains(r) && pairs[n] != RowPairs.Untold))
            {
                int i;
                if (at.TryGetValue(row.SheetRow, out i) && match[i] == null && KeyOf(read, i).Length == 0 && KeyAloneCleared(schema, read, read.Rows[i], row, waits)) Take(i, row);
            }
            return match;
        }

        /// <summary>
        /// The row the user's place goes to after a read: the same row; else the row Excel's user typed in its place; else the nearest
        /// of the rows shown before that is still shown, the one below first. Null where none is, as when a filter shows others.
        /// </summary>
        /// <param name="current">The row the user was on.</param>
        /// <param name="sheetRow">Its sheet row before the read, 0 for one Excel does not hold.</param>
        /// <param name="shownBefore">The rows shown before, in their order.</param>
        /// <param name="shownNow">The rows shown now.</param>
        /// <param name="held">The rows held before, shown and hidden: a row now shown that is none of them came with the read.</param>
        /// <param name="newRowLine">The empty last row, which is no row to go to, or null.</param>
        /// <param name="same">Whether it is the row the user was on: only there does a half-typed text go on.</param>
        /// <exception cref="ArgumentNullException">An argument but <paramref name="newRowLine"/> is null.</exception>
        public static TableEditorRow Current(TableEditorRow current, int sheetRow, IReadOnlyList<TableEditorRow> shownBefore, IReadOnlyList<TableEditorRow> shownNow,
                                             IReadOnlyCollection<TableEditorRow> held, TableEditorRow newRowLine, out bool same)
        {
            if (current == null) throw new ArgumentNullException(nameof(current));
            if (shownBefore == null) throw new ArgumentNullException(nameof(shownBefore));
            if (shownNow == null) throw new ArgumentNullException(nameof(shownNow));
            if (held == null) throw new ArgumentNullException(nameof(held));
            var now = new HashSet<TableEditorRow>(shownNow);
            same = now.Contains(current);
            if (same) return current;

            TableEditorRow typed = sheetRow == 0 ? null : shownNow.FirstOrDefault(r => r.SheetRow == sheetRow);
            if (typed != null && !held.Contains(typed)) return typed;

            int from = shownBefore.ToList().IndexOf(current);
            for (int away = 1; from >= 0 && away < shownBefore.Count; away++)
            {
                foreach (int near in new[] { from + away, from - away })
                    if (near >= 0 && near < shownBefore.Count && shownBefore[near] != newRowLine && now.Contains(shownBefore[near])) return shownBefore[near];
            }
            return null;
        }

        /// <summary>The row of a read that a reference names: the one on its sheet row with its key, else the only one with that key; null for none.</summary>
        internal static RowSnapshot Find(TableSnapshot read, RowRef named)
        {
            List<RowSnapshot> keyed = read.Rows.Where(r => TableReading.KeyComparer.Equals(r.Key ?? string.Empty, named.Key)).ToList();
            return keyed.FirstOrDefault(r => r.SheetRow == named.SheetRow) ?? (named.Key.Length > 0 && keyed.Count == 1 ? keyed[0] : null);
        }

        private static string KeyOf(TableSnapshot read, int i) => read.Rows[i].Key ?? string.Empty;

        // One of the product's that came behind the others with its first value (#2643) leaves them what they are.
        private static bool SameColumns(TableSchema schema, TableSnapshot read, TableEditorRow row) =>
            row.ReadHeaders == null || (row.ReadHeaders.SequenceEqual(read.Headers.Take(row.ReadHeaders.Count), TableHeaders.Comparer)
                                        && read.Headers.Skip(row.ReadHeaders.Count).All(h => schema.ColumnToAdd(h) != null));

        // What the sheet holds in a row's cells, as far as the window knows: its last read, with the values the window wrote since; a
        // cell that waits counts with the value the read gave it. None for a table whose columns are others now.
        private static IReadOnlyList<CellValue> CellsOf(TableSchema schema, TableSnapshot read, TableEditorRow row, Func<TableEditorRow, string, bool> waits)
        {
            if (!SameColumns(schema, read, row)) return new CellValue[0];
            var seen = new HashSet<string>(TableHeaders.Comparer);
            return read.Headers.Select((header, c) =>
            {
                string name = TableHeaders.Normalize(header);
                bool own = seen.Add(name) && schema.FindColumn(name) != null;
                return own && !waits(row, name) ? row[name] : row.Read?.At(c) ?? CellValue.Empty;
            }).ToList();
        }

        // Whether a read row without a key is the row held on its sheet row, whose key alone was cleared (#1553). A sheet row alone
        // proves nothing (#147 S1), so every other cell is compared, but one whose value the sheet does not hold yet.
        private static bool KeyAloneCleared(TableSchema schema, TableSnapshot read, RowSnapshot now, TableEditorRow row, Func<TableEditorRow, string, bool> waits)
        {
            if (!SameColumns(schema, read, row)) return false;
            IReadOnlyList<CellValue> cells = CellsOf(schema, read, row, waits);
            return Enumerable.Range(0, cells.Count).All(c =>
            {
                string name = TableHeaders.Normalize(read.Headers[c]);
                bool key = schema.KeyHeaders.Contains(name, TableHeaders.Comparer);
                return now.At(c) == cells[c] || (key ? now.At(c).IsBlank : waits(row, name));
            });
        }
    }
}
