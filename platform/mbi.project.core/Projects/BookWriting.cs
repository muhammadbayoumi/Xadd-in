using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;

namespace mbi.platform.projects
{
    /// <summary>
    /// What makes a table of an open workbook hold what the project's does, by the fewest changes (#1956, section 4.1): rows that are gone here go,
    /// new ones come at their place, and a cell is written only where it holds something else. So a row keeps its formats, its height and what the user
    /// wrote beside it. Each change is proved against what the workbook held as it was read, and <see cref="Holds"/> follows call by call, so that a
    /// refusal in the middle leaves no doubt of what is there.
    /// </summary>
    internal sealed class BookWriting
    {
        private readonly TableSchema _schema;
        private readonly TableContent _from, _to;
        private readonly IReadOnlyDictionary<string, string> _names;

        // Each row of the workbook as it stands by now: what it holds, and which row of the project's table it is, or -1 for none.
        private readonly List<(CellValue[] Cells, int To)> _rows;

        /// <param name="schema">The table.</param>
        /// <param name="from">What the workbook has.</param>
        /// <param name="to">What it is to have.</param>
        /// <param name="names">The workbook's rows that are in both, by their name there: their name now.</param>
        internal BookWriting(TableSchema schema, TableContent from, TableContent to, IReadOnlyDictionary<string, string> names)
        {
            _schema = schema;
            _from = from;
            _to = to;
            _names = names;
            int[] match = Match();
            var toOf = new Dictionary<int, int>();
            for (int r = 0; r < match.Length; r++) if (match[r] >= 0) toOf.Add(match[r], r);
            _rows = from.Rows.Select((row, r) => (row.ToArray(), toOf.TryGetValue(r, out int to1) ? to1 : -1)).ToList();
        }

        /// <summary>What the workbook's table holds by now, as far as is known.</summary>
        internal TableContent Holds => new TableContent(_from.TableId, _from.ExcelName, _from.HeaderRow, _from.Headers, _rows.Select(r => (IReadOnlyList<CellValue>)r.Cells));

        /// <summary>The rows it holds that are one row of the project's, by their name there: their name now.</summary>
        internal IReadOnlyDictionary<string, string> Names
        {
            get
            {
                string[] there = _rows.Select(r => KeyOf(_from, r.Cells)).ToArray(), here = Keys(_to);
                HashSet<string> once = Once(there), onceHere = Once(here);
                return Enumerable.Range(0, there.Length).Where(r => _rows[r].To >= 0 && once.Contains(there[r]) && onceHere.Contains(here[_rows[r].To])).ToDictionary(r => there[r], r => here[_rows[r].To], TableReading.KeyComparer);
            }
        }

        private static HashSet<string> Once(IEnumerable<string> keys) =>
            new HashSet<string>(keys.Where(k => k.Length > 0).GroupBy(k => k, TableReading.KeyComparer).Where(g => g.Count() == 1).Select(g => g.Key), TableReading.KeyComparer);

        /// <summary>For each row the workbook holds, in its order, the row of the project's table that it is, or -1.</summary>
        internal IReadOnlyList<int> RowsHere => _rows.Select(r => r.To).ToList();

        // A row the window knows by its name goes by it, whatever another row is called by now. The others, new, blank or of one name, go by how much they
        // hold alike, the user's own columns too: so a note stays with its row. Of all of them the longest run that is in one order in both stays; a row
        // that moved past it goes and comes again.
        private int[] Match()
        {
            string[] there = Keys(_from), here = Keys(_to);
            var then = _names.ToDictionary(n => n.Value, n => n.Key, TableReading.KeyComparer);
            Dictionary<string, List<int>> places = Enumerable.Range(0, there.Length).GroupBy(r => there[r], TableReading.KeyComparer).ToDictionary(g => g.Key, g => g.ToList(), TableReading.KeyComparer);
            int[] match = Enumerable.Repeat(-1, here.Length).ToArray();
            var used = new HashSet<int>();
            for (int r = 0; r < here.Length; r++)
            {
                string name;
                List<int> place;
                if (!then.TryGetValue(here[r], out name) || !places.TryGetValue(name, out place) || place.Count != 1 || !used.Add(place[0])) continue;
                match[r] = place[0];
            }
            int[] columns = _to.Headers.Select((h, c) => ColumnIn(_from, c)).ToArray();
            foreach (IGrouping<string, int> alike in Enumerable.Range(0, here.Length).Where(r => match[r] < 0).GroupBy(r => here[r], TableReading.KeyComparer))
            {
                List<int> same;
                if (!places.TryGetValue(alike.Key, out same)) continue;
                List<int> free = same.Where(s => !used.Contains(s) && !_names.ContainsKey(there[s])).ToList();
                var pairs = alike.SelectMany(r => free.Select(s => (Here: r, There: s, Score: Enumerable.Range(0, columns.Length).Count(c => columns[c] >= 0 && ProjectJoin.Alike(_to.Rows[r][c], _from.Rows[s][columns[c]])))));
                foreach ((int r, int s, int _) in pairs.OrderByDescending(p => p.Score).ThenBy(p => Math.Abs(p.Here - p.There)).ToList())
                {
                    if (match[r] >= 0 || used.Contains(s)) continue;
                    match[r] = s;
                    used.Add(s);
                }
            }
            return InOrder(match);
        }

        // The column of the other table under the same header: of two of one header, the one of the same turn.
        private int ColumnIn(TableContent other, int column)
        {
            string header = TableHeaders.Normalize(_to.Headers[column]);
            int turn = Enumerable.Range(0, column).Count(c => TableHeaders.Comparer.Equals(TableHeaders.Normalize(_to.Headers[c]), header));
            return Enumerable.Range(0, other.Headers.Count).Where(c => TableHeaders.Comparer.Equals(TableHeaders.Normalize(other.Headers[c]), header)).Skip(turn).DefaultIfEmpty(-1).First();
        }

        private string[] Keys(TableContent table) => table.Rows.Select(row => KeyOf(table, row)).ToArray();

        private string KeyOf(TableContent table, IReadOnlyList<CellValue> row)
        {
            var key = new Dictionary<string, CellValue>(TableHeaders.Comparer);
            foreach (string header in _schema.KeyHeaders)
            {
                int column = QuestionTables.ColumnOf(table, header);
                if (column >= 0) key[header] = row[column];
            }
            return TableReading.KeyOf(_schema, key);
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

        private static bool IsBlank(IEnumerable<CellValue> row) => row.All(c => c.IsBlank);

        private RowRef Ref(int row) => new RowRef(KeyOf(_from, _rows[row].Cells), _from.HeaderRow + 1 + row);

        /// <summary>Makes the changes: rows that go, rows that come, then the cells. Stops at the first that is refused.</summary>
        internal WriteResult Run(ITableStore cells)
        {
            // A blank row is no data and is not in a read, so no store can prove it, and it stays. The window's own are not written either.
            RowRef[] go = Enumerable.Range(0, _rows.Count).Where(r => _rows[r].To < 0 && !IsBlank(_rows[r].Cells)).Select(Ref).ToArray();
            WriteResult result = go.Length == 0 ? WriteResult.Written : cells.DeleteRows(_schema, go);
            if (result.Outcome != WriteOutcome.Written) return result;
            _rows.RemoveAll(r => r.To < 0 && !IsBlank(r.Cells));

            var stays = new HashSet<int>(_rows.Where(r => r.To >= 0).Select(r => r.To));
            int at = 0;
            for (int r = 0; r < _to.Rows.Count; r++)
            {
                if (stays.Contains(r))
                {
                    at = _rows.FindIndex(at, row => row.To == r) + 1;
                    continue;
                }
                List<int> come = Enumerable.Range(r, _to.Rows.Count - r).TakeWhile(n => !stays.Contains(n)).ToList();
                r += come.Count - 1;
                come.RemoveAll(n => IsBlank(_to.Rows[n]));
                if (come.Count == 0) continue;
                result = cells.InsertRows(_schema, at, come.Select(Cells).ToList());
                if (result.Outcome != WriteOutcome.Written)
                {
                    // Some of them can be there: it adds them one by one.
                    ReadAgain(cells, come);
                    return result;
                }
                _rows.InsertRange(at, come.Select(n => (InColumns(_to.Rows[n]), n)));
                at += come.Count;
            }

            var writes = new List<CellWrite>();
            var done = new List<(int Row, int Column, CellValue Value)>();
            for (int r = 0; r < _rows.Count; r++)
            {
                if (_rows[r].To < 0 || !stays.Contains(_rows[r].To)) continue;
                foreach (ColumnSpec column in _schema.Columns)
                {
                    int to = QuestionTables.ColumnOf(_to, column.Header), from = QuestionTables.ColumnOf(_from, column.Header);
                    if (to < 0 || from < 0) continue;
                    CellValue then = _rows[r].Cells[from], now = _to.Rows[_rows[r].To][to];

                    // As the join compares them: a number one bit off is the same, and writing it would put a value over a formula.
                    if (ProjectJoin.Alike(then, now)) continue;
                    writes.Add(new CellWrite(Ref(r), column.Header, then, now));
                    done.Add((r, from, now));
                }
            }
            if (writes.Count > 0) result = cells.Write(_schema, writes);
            if (result.Outcome != WriteOutcome.Written) return result;
            foreach ((int row, int column, CellValue value) in done) _rows[row].Cells[column] = value;

            // A spreadsheet program fills the user's own columns of a new row, such as with their formula.
            if (stays.Count < _rows.Count(r => r.To >= 0)) TakeOwnColumns(cells);
            return result;
        }

        // What it holds after a refusal. Where that cannot be read either, what is known stays.
        private void ReadAgain(ITableStore cells, IReadOnlyList<int> come)
        {
            ReadResult read = cells.Read(_schema);
            if (!read.Found || !read.Snapshot.Headers.SequenceEqual(_from.Headers, StringComparer.Ordinal)) return;
            TableContent now = OpenProject.ContentOf(read.Snapshot);
            var left = _rows.ToList();
            var here = come.ToDictionary(n => n, n => KeyOf(_to, _to.Rows[n]));
            var used = new HashSet<int>();
            _rows.Clear();
            foreach (IReadOnlyList<CellValue> row in now.Rows)
            {
                int known = left.FindIndex(l => l.Cells.Zip(row, ProjectJoin.Alike).All(a => a));
                int to = -1;
                if (known >= 0)
                {
                    to = left[known].To;
                    left.RemoveAt(known);
                }
                else
                {
                    string key = KeyOf(now, row);
                    foreach (int n in come.Where(n => !used.Contains(n) && TableReading.KeyComparer.Equals(here[n], key)).Take(1)) used.Add(to = n);
                }
                _rows.Add((row.ToArray(), to));
            }
        }

        private void TakeOwnColumns(ITableStore cells)
        {
            ReadResult read = cells.Read(_schema);
            if (!read.Found || !read.Snapshot.Headers.SequenceEqual(_from.Headers, StringComparer.Ordinal)) return;
            TableContent now = OpenProject.ContentOf(read.Snapshot);
            if (now.Rows.Count != _rows.Count) return;
            int[] own = Enumerable.Range(0, _from.Headers.Count).Where(c => _schema.FindColumn(TableHeaders.Normalize(_from.Headers[c])) == null).ToArray();
            for (int r = 0; r < _rows.Count; r++) foreach (int c in own) _rows[r].Cells[c] = now.Rows[r][c];
        }

        // A row of the project's under the workbook's headers.
        private CellValue[] InColumns(IReadOnlyList<CellValue> row)
        {
            CellValue[] cells = Enumerable.Repeat(CellValue.Empty, _from.Headers.Count).ToArray();
            for (int c = 0; c < _to.Headers.Count; c++)
            {
                int column = ColumnIn(_from, c);
                if (column >= 0) cells[column] = row[c];
            }
            return cells;
        }

        // As a deleted row that comes back: each text is written as the text it was, and a cell under no header or a repeated one goes to its own column.
        private IReadOnlyDictionary<string, CellValue> Cells(int row)
        {
            var cells = new Dictionary<string, CellValue>(TableHeaders.Comparer);
            var seen = new Dictionary<string, int>(TableHeaders.Comparer);
            var nameless = new List<NamelessCell>();
            for (int c = 0; c < _to.Headers.Count; c++)
            {
                string header = TableHeaders.Normalize(_to.Headers[c]);
                int nth;
                seen.TryGetValue(header, out nth);
                seen[header] = nth + 1;
                CellValue value = _to.Rows[row][c];
                if (value.IsBlank) continue;
                if (header.Length == 0 || nth > 0) nameless.Add(new NamelessCell(header, nth, value));
                else cells.Add(header, value);
            }
            return new RowCells(cells, nameless);
        }
    }
}
