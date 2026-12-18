using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace mbi.platform.editing
{
    /// <summary>One cell the module reads whose value changed between two reads (design 3.6.6).</summary>
    public sealed class CellChange
    {
        internal CellChange(string key, int sheetRow, string header, CellValue before, CellValue after)
        {
            Key = key;
            SheetRow = sheetRow;
            Header = header;
            Before = before;
            After = after;
        }

        /// <summary>The row's key after the change.</summary>
        public string Key { get; }

        /// <summary>The row's sheet row after the change.</summary>
        public int SheetRow { get; }

        /// <summary>The schema column's own spelling of the header.</summary>
        public string Header { get; }

        /// <summary>The value the earlier read gave.</summary>
        public CellValue Before { get; }

        /// <summary>The value the later read gave.</summary>
        public CellValue After { get; }
    }

    /// <summary>A row whose key the user changed by hand: the vanished key and the new one at the same sheet row (design 3.6.5).</summary>
    public sealed class Rekey
    {
        internal Rekey(string oldKey, string newKey, int sheetRow)
        {
            OldKey = oldKey;
            NewKey = newKey;
            SheetRow = sheetRow;
        }

        /// <summary>The key the earlier read gave.</summary>
        public string OldKey { get; }

        /// <summary>The key the later read gave.</summary>
        public string NewKey { get; }

        /// <summary>The sheet row both reads found the row at.</summary>
        public int SheetRow { get; }
    }

    /// <summary>
    /// What changed in one table between two reads, by key and never by position (design 3.6.5, 3.6.6 step 2): rows
    /// inserted and deleted, cells changed, and keys changed by hand. Only the schema's columns are compared, so a user's
    /// own column or a change of format gives an empty diff, and so does a sort of rows whose keys are unique and not
    /// blank; a row with a blank or repeated key that a sort moves is matched by sheet row, so it shows as a delete and an
    /// insert.
    /// </summary>
    public sealed class TableDiff
    {
        private TableDiff(IList<RowSnapshot> inserted, IList<RowSnapshot> deleted, IList<CellChange> changed, IList<Rekey> rekeyed)
        {
            Inserted = new ReadOnlyCollection<RowSnapshot>(inserted);
            Deleted = new ReadOnlyCollection<RowSnapshot>(deleted);
            Changed = new ReadOnlyCollection<CellChange>(changed);
            Rekeyed = new ReadOnlyCollection<Rekey>(rekeyed);
        }

        /// <summary>Rows of the later read that match none of the earlier one, in its sheet order.</summary>
        public IReadOnlyList<RowSnapshot> Inserted { get; }

        /// <summary>Rows of the earlier read that match none of the later one, in its sheet order.</summary>
        public IReadOnlyList<RowSnapshot> Deleted { get; }

        /// <summary>Cells changed in matched rows, in the later read's row order, then the schema's column order.</summary>
        public IReadOnlyList<CellChange> Changed { get; }

        /// <summary>Keys changed by hand, in the later read's row order.</summary>
        public IReadOnlyList<Rekey> Rekeyed { get; }

        /// <summary>Whether nothing the module reads changed.</summary>
        public bool IsEmpty => Inserted.Count == 0 && Deleted.Count == 0 && Changed.Count == 0 && Rekeyed.Count == 0;

        /// <summary>
        /// Compares two reads of one table. Rows match by key when the key is not blank and appears once on each side;
        /// the rest match by key and sheet row together; a row left on each side at the same sheet row, both with a key, is
        /// a re-key; what is still left is inserted or deleted (design 3.6.5).
        /// </summary>
        public static TableDiff Compare(TableSchema schema, TableSnapshot before, TableSnapshot after)
        {
            if (schema == null) throw new ArgumentNullException(nameof(schema));
            if (before == null) throw new ArgumentNullException(nameof(before));
            if (after == null) throw new ArgumentNullException(nameof(after));
            if (!string.Equals(before.TableId, schema.TableId, StringComparison.Ordinal))
                throw new ArgumentException("The earlier read is of table '" + before.TableId + "', not '" + schema.TableId + "'.", nameof(before));
            if (!string.Equals(after.TableId, schema.TableId, StringComparison.Ordinal))
                throw new ArgumentException("The later read is of table '" + after.TableId + "', not '" + schema.TableId + "'.", nameof(after));

            IReadOnlyList<RowSnapshot> old = before.Rows;
            IReadOnlyList<RowSnapshot> now = after.Rows;
            var taken = new bool[old.Count];
            var rekeyed = new List<Rekey>();
            int[] partnerOf = Pair(KeyRows(old), KeyRows(now), taken, rekeyed);

            // D and the cells.
            var inserted = new List<RowSnapshot>();
            var changed = new List<CellChange>();
            for (int n = 0; n < now.Count; n++)
            {
                if (partnerOf[n] < 0)
                {
                    inserted.Add(now[n]);
                    continue;
                }
                RowSnapshot was = old[partnerOf[n]];
                foreach (ColumnSpec column in schema.Columns)
                {
                    CellValue a = was[column.Header], b = now[n][column.Header];
                    if (a != b) changed.Add(new CellChange(now[n].Key, now[n].SheetRow, column.Header, a, b));
                }
            }

            var deleted = new List<RowSnapshot>();
            for (int o = 0; o < old.Count; o++)
            {
                if (!taken[o]) deleted.Add(old[o]);
            }

            return new TableDiff(inserted, deleted, changed, rekeyed);
        }

        /// <summary>
        /// The re-keys between two lists of rows given only by key and sheet row, by the same steps as
        /// <see cref="Compare"/>: the window's own expected table against the read, where the cells are not known.
        /// </summary>
        internal static IList<Rekey> Rekeys(IReadOnlyList<(string Key, int SheetRow)> before, IReadOnlyList<(string Key, int SheetRow)> after)
        {
            if (before == null) throw new ArgumentNullException(nameof(before));
            if (after == null) throw new ArgumentNullException(nameof(after));
            var rekeyed = new List<Rekey>();
            Pair(before, after, new bool[before.Count], rekeyed);
            return rekeyed;
        }

        /// <summary>Steps A to C: each later row's partner in the earlier list, or -1; the earlier rows taken; the re-keys.</summary>
        private static int[] Pair(IReadOnlyList<(string Key, int SheetRow)> old, IReadOnlyList<(string Key, int SheetRow)> now, bool[] taken,
                                  List<Rekey> rekeyed)
        {
            var partnerOf = new int[now.Count];          // index into old, or -1
            for (int i = 0; i < partnerOf.Length; i++) partnerOf[i] = -1;

            // A: a key that is not blank and appears once on each side.
            Dictionary<string, int> oldCount = CountKeys(old), nowCount = CountKeys(now);
            var oldIndex = new Dictionary<string, int>(TableReading.KeyComparer);
            for (int o = 0; o < old.Count; o++)
            {
                if (old[o].Key.Length > 0 && oldCount[old[o].Key] == 1) oldIndex.Add(old[o].Key, o);
            }
            for (int n = 0; n < now.Count; n++)
            {
                string key = now[n].Key;
                int o;
                if (key.Length > 0 && nowCount[key] == 1 && oldIndex.TryGetValue(key, out o))
                {
                    partnerOf[n] = o;
                    taken[o] = true;
                }
            }

            // Each sheet row holds one row per read, so the rows A left are found by their sheet row, and a row B or C
            // takes is never offered again: no other row of the later read sits at its sheet row.
            var oldAt = new Dictionary<int, int>();
            for (int o = 0; o < old.Count; o++)
            {
                if (!taken[o]) oldAt[old[o].SheetRow] = o;
            }

            // B: the rest by key and sheet row together.
            for (int n = 0; n < now.Count; n++)
            {
                int o;
                if (partnerOf[n] >= 0 || !oldAt.TryGetValue(now[n].SheetRow, out o)) continue;
                if (!TableReading.KeyComparer.Equals(old[o].Key, now[n].Key)) continue;
                partnerOf[n] = o;
                taken[o] = true;
            }

            // C: a row left on each side at the same sheet row, both with a key, is a re-key.
            for (int n = 0; n < now.Count; n++)
            {
                int o;
                if (partnerOf[n] >= 0 || now[n].Key.Length == 0 || !oldAt.TryGetValue(now[n].SheetRow, out o)) continue;
                if (old[o].Key.Length == 0) continue;
                partnerOf[n] = o;
                taken[o] = true;
                rekeyed.Add(new Rekey(old[o].Key, now[n].Key, now[n].SheetRow));
            }
            return partnerOf;
        }

        private static List<(string Key, int SheetRow)> KeyRows(IReadOnlyList<RowSnapshot> rows) =>
            rows.Select(r => (r.Key, r.SheetRow)).ToList();

        private static Dictionary<string, int> CountKeys(IReadOnlyList<(string Key, int SheetRow)> rows)
        {
            var count = new Dictionary<string, int>(TableReading.KeyComparer);
            foreach ((string Key, int SheetRow) row in rows)
            {
                int seen;
                count.TryGetValue(row.Key, out seen);
                count[row.Key] = seen + 1;
            }
            return count;
        }
    }
}
