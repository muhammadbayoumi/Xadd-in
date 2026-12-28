using System;
using System.Collections.Generic;
using System.Linq;

namespace mbi.platform.editing
{
    /// <summary>
    /// Pairs the rows of a table in two reads by all they hold: the rule for a row that no key of its own finds, in the edits that
    /// wait (<see cref="EditService"/>, #1001) and in every window's table (#2098).
    /// </summary>
    public static class RowPairs
    {
        /// <summary>No row holds what the row held.</summary>
        public const int None = -1;

        /// <summary>Rows hold it, but not as many as before, so which of them is the row cannot be told.</summary>
        public const int Untold = -2;

        /// <summary>
        /// For each row before, the index of the row now that holds the same in every column. Of rows that hold the same, by its
        /// turn among them from the top of the sheet, while there are as many as before. <see cref="None"/> or
        /// <see cref="Untold"/> where there is no such row.
        /// </summary>
        /// <param name="before">The rows before, each with its sheet row and its cells in the columns' order.</param>
        /// <param name="now">The rows now, the same.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static int[] ByContents(IReadOnlyList<(int SheetRow, IReadOnlyList<CellValue> Cells)> before, IReadOnlyList<(int SheetRow, IReadOnlyList<CellValue> Cells)> now)
        {
            if (before == null) throw new ArgumentNullException(nameof(before));
            if (now == null) throw new ArgumentNullException(nameof(now));
            Dictionary<IReadOnlyList<CellValue>, List<int>> are = Groups(now);
            var pairs = new int[before.Count];
            foreach (KeyValuePair<IReadOnlyList<CellValue>, List<int>> were in Groups(before))
            {
                List<int> same;
                if (!are.TryGetValue(were.Key, out same)) same = null;
                for (int turn = 0; turn < were.Value.Count; turn++)
                    pairs[were.Value[turn]] = same == null ? None : same.Count == were.Value.Count ? same[turn] : Untold;
            }
            return pairs;
        }

        /// <summary>The rows of a read as <see cref="ByContents"/> takes them: every column, the user's own too.</summary>
        internal static IReadOnlyList<(int SheetRow, IReadOnlyList<CellValue> Cells)> Of(TableSnapshot table) => Of(table, table.Headers.Count);

        /// <summary>The rows as a table with as many columns has them: those behind the table's own are blank.</summary>
        internal static IReadOnlyList<(int SheetRow, IReadOnlyList<CellValue> Cells)> Of(TableSnapshot table, int columns) =>
            table.Rows.Select(row => (row.SheetRow, (IReadOnlyList<CellValue>)Enumerable.Range(0, columns).Select(row.At).ToArray())).ToList();

        // The rows' indexes by what they hold, each group from the top of the sheet.
        private static Dictionary<IReadOnlyList<CellValue>, List<int>> Groups(IReadOnlyList<(int SheetRow, IReadOnlyList<CellValue> Cells)> rows)
        {
            var groups = new Dictionary<IReadOnlyList<CellValue>, List<int>>(Contents.Rule);
            foreach (int i in Enumerable.Range(0, rows.Count).OrderBy(i => rows[i].SheetRow))
            {
                List<int> group;
                if (!groups.TryGetValue(rows[i].Cells, out group)) groups.Add(rows[i].Cells, group = new List<int>());
                group.Add(i);
            }
            return groups;
        }

        private sealed class Contents : IEqualityComparer<IReadOnlyList<CellValue>>
        {
            internal static readonly Contents Rule = new Contents();

            public bool Equals(IReadOnlyList<CellValue> one, IReadOnlyList<CellValue> other) =>
                one.Count == other.Count && Enumerable.Range(0, one.Count).All(c => one[c] == other[c]);

            public int GetHashCode(IReadOnlyList<CellValue> cells)
            {
                unchecked
                {
                    int hash = 17;
                    foreach (CellValue cell in cells) hash = hash * 31 + cell.GetHashCode();
                    return hash;
                }
            }
        }
    }
}
