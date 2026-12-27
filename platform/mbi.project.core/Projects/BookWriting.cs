using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;

namespace mbi.platform.projects
{
    /// <summary>
    /// What makes a table of an open workbook hold what the project's does, by the fewest changes (#1956, section 4.1): rows that are gone here go,
    /// new ones come at their place, and a cell is written only where it holds something else. So a row keeps its formats, its height and what the user
    /// wrote beside it. Each change is proved against what the workbook held as it was read.
    /// </summary>
    internal sealed class BookWriting
    {
        private readonly TableSchema _schema;
        private readonly TableContent _from, _to;

        // For each row of the project's table, the workbook's row it is, or -1 for a new one. The workbook's rows are in their order in it.
        private readonly int[] _rows;

        /// <param name="schema">The table.</param>
        /// <param name="from">What the workbook has.</param>
        /// <param name="to">What it is to have.</param>
        /// <param name="names">The workbook's rows that are in both, by their name there: their name now.</param>
        internal BookWriting(TableSchema schema, TableContent from, TableContent to, IReadOnlyDictionary<string, string> names)
        {
            _schema = schema;
            _from = from;
            _to = to;
            _rows = Match(names);
        }

        // Rows that have a name go by it. The others, blank or of one name, go by what they hold, and then by their turn. Of those, the longest run that is
        // in one order in both stays; a row that moved past it goes and comes again.
        private int[] Match(IReadOnlyDictionary<string, string> names)
        {
            string[] there = Keys(_from), here = Keys(_to);
            var then = names.ToDictionary(n => n.Value, n => n.Key, TableReading.KeyComparer);
            Dictionary<string, List<int>> places = Enumerable.Range(0, there.Length).GroupBy(r => there[r], TableReading.KeyComparer).ToDictionary(g => g.Key, g => g.ToList(), TableReading.KeyComparer);
            int[] match = Enumerable.Repeat(-1, here.Length).ToArray();
            var used = new HashSet<int>();
            void Take(Func<int, int, bool> isOne)
            {
                for (int r = 0; r < here.Length; r++)
                {
                    string name;
                    List<int> same;
                    if (match[r] >= 0 || !places.TryGetValue(then.TryGetValue(here[r], out name) ? name : here[r], out same)) continue;
                    int at = same.FindIndex(s => !used.Contains(s) && isOne(r, s));
                    if (at < 0) continue;
                    match[r] = same[at];
                    used.Add(same[at]);
                }
            }
            Take((r, s) => _to.Rows[r].SequenceEqual(_from.Rows[s]));

            // A name of the workbook's that the window gave to another row is not this one's.
            Take((r, s) => then.ContainsKey(here[r]) || !names.ContainsKey(there[s]));
            return InOrder(match);
        }

        private string[] Keys(TableContent table)
        {
            int[] columns = _schema.KeyHeaders.Select(h => QuestionTables.ColumnOf(table, h)).ToArray();
            return table.Rows.Select(row =>
            {
                var key = new Dictionary<string, CellValue>(TableHeaders.Comparer);
                for (int k = 0; k < columns.Length; k++) if (columns[k] >= 0) key[_schema.KeyHeaders[k]] = row[columns[k]];
                return TableReading.KeyOf(_schema, key);
            }).ToArray();
        }

        // Keeps the longest rising run of the matched rows: patience sorting.
        private static int[] InOrder(int[] match)
        {
            var ends = new List<int>();
            var before = new int[match.Length];
            for (int r = 0; r < match.Length; r++)
            {
                if (match[r] < 0) continue;
                int low = 0, high = ends.Count;
                while (low < high)
                {
                    int middle = (low + high) / 2;
                    if (match[ends[middle]] < match[r]) low = middle + 1;
                    else high = middle;
                }
                before[r] = low == 0 ? -1 : ends[low - 1];
                if (low == ends.Count) ends.Add(r);
                else ends[low] = r;
            }
            int[] kept = Enumerable.Repeat(-1, match.Length).ToArray();
            for (int r = ends.Count == 0 ? -1 : ends[ends.Count - 1]; r >= 0; r = before[r]) kept[r] = match[r];
            return kept;
        }

        /// <summary>Makes the changes: rows that go, rows that come, then the cells.</summary>
        internal WriteResult Run(ITableStore cells)
        {
            string[] there = Keys(_from);
            var stays = new HashSet<int>(_rows.Where(r => r >= 0));
            RowRef Ref(int row, int sheetRow) => new RowRef(there[row], sheetRow);
            RowRef[] go = Enumerable.Range(0, _from.Rows.Count).Where(r => !stays.Contains(r)).Select(r => Ref(r, _from.HeaderRow + 1 + r)).ToArray();
            WriteResult result = go.Length == 0 ? WriteResult.Written : cells.DeleteRows(_schema, go);
            for (int r = 0; r < _rows.Length && result.Outcome == WriteOutcome.Written; r++)
            {
                if (_rows[r] >= 0) continue;
                int count = _rows.Skip(r).TakeWhile(n => n < 0).Count();
                result = cells.InsertRows(_schema, r, Enumerable.Range(r, count).Select(n => Cells(_to.Rows[n])).ToList());
                r += count - 1;
            }
            if (result.Outcome != WriteOutcome.Written) return result;

            var writes = new List<CellWrite>();
            for (int r = 0; r < _rows.Length; r++)
            {
                if (_rows[r] < 0) continue;
                foreach (ColumnSpec column in _schema.Columns)
                {
                    int to = QuestionTables.ColumnOf(_to, column.Header), from = QuestionTables.ColumnOf(_from, column.Header);
                    if (to < 0 || from < 0) continue;
                    CellValue then = _from.Rows[_rows[r]][from], now = _to.Rows[r][to];
                    if (!then.Equals(now)) writes.Add(new CellWrite(Ref(_rows[r], _from.HeaderRow + 1 + r), column.Header, then, now));
                }
            }
            return writes.Count == 0 ? WriteResult.Written : cells.Write(_schema, writes);
        }

        private IReadOnlyDictionary<string, CellValue> Cells(IReadOnlyList<CellValue> row)
        {
            var cells = new Dictionary<string, CellValue>(TableHeaders.Comparer);
            for (int c = 0; c < _to.Headers.Count; c++)
            {
                string header = TableHeaders.Normalize(_to.Headers[c]);
                if (header.Length > 0 && !cells.ContainsKey(header) && !row[c].IsBlank) cells.Add(header, row[c]);
            }
            return cells;
        }
    }
}
