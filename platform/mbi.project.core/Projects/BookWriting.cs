using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using mbi.platform.editing;

namespace mbi.platform.projects
{
    /// <summary>
    /// What makes a table of an open workbook hold what the project's does, by the fewest changes (#1956, section 4.1): rows that are gone here go,
    /// new ones come at their place, and a cell is written only where it holds something else. So a row keeps its formats, its height and what the user
    /// wrote beside it.
    /// <para>
    /// Two rules hold it. No row is guessed: one goes by its name, or by holding the very same, and else the old one goes and the new one comes whole.
    /// And no call that was refused is trusted: a spreadsheet program takes a call apart, and can stop after some of its rows or cells. What is there then
    /// is found by <see cref="After"/>, from the next read.
    /// </para>
    /// </summary>
    internal sealed class BookWriting
    {
        private readonly TableSchema _schema;
        private readonly TableContent _from, _to;
        private readonly IReadOnlyDictionary<string, string> _names;
        private readonly bool _withOwn;

        // The workbook's rows and the new ones, in the order they stand in once all is done; a row that is to go stands where it was.
        private readonly List<Row> _rows = new List<Row>();

        private sealed class Row
        {
            // What it held: null for a new one.
            internal CellValue[] Was;

            // What it is to hold: null for one that is to go.
            internal CellValue[] Meant;

            // The project's row it is, or -1.
            internal int To = -1;
            internal bool IsBlank;
        }

        /// <param name="schema">The table.</param>
        /// <param name="from">What the workbook has.</param>
        /// <param name="to">What it is to have.</param>
        /// <param name="names">The workbook's rows that are in both, by their name there: their name now.</param>
        /// <param name="withOwn">Whether the user's own columns are written too: not where a formula can stand in one.</param>
        internal BookWriting(TableSchema schema, TableContent from, TableContent to, IReadOnlyDictionary<string, string> names, bool withOwn)
        {
            _schema = schema;
            _from = from;
            _to = to;
            _names = names;
            _withOwn = withOwn;
            int[] columns = Enumerable.Range(0, to.Headers.Count).Select(c => ColumnIn(from, c)).ToArray();
            CellValue[][] here = to.Rows.Select(row =>
            {
                CellValue[] cells = Enumerable.Repeat(CellValue.Empty, from.Headers.Count).ToArray();
                for (int c = 0; c < columns.Length; c++) if (columns[c] >= 0) cells[columns[c]] = row[c];
                return cells;
            }).ToArray();
            int[] match = Match(here);

            int next = 0;
            void Until(int row)
            {
                for (; next < row; next++) _rows.Add(new Row { Was = from.Rows[next].ToArray(), IsBlank = IsBlank(from.Rows[next]) });
            }
            for (int r = 0; r < here.Length; r++)
            {
                if (IsBlank(here[r])) continue;
                if (match[r] < 0)
                {
                    _rows.Add(new Row { Meant = here[r], To = r });
                    continue;
                }
                Until(match[r]);
                CellValue[] was = from.Rows[next++].ToArray();
                _rows.Add(new Row { Was = was, To = r, Meant = Enumerable.Range(0, was.Length).Select(c => IsWritten(c) && !ProjectJoin.Alike(was[c], here[r][c]) ? here[r][c] : was[c]).ToArray() });
            }
            Until(from.Rows.Count);

            // A blank row is no data and is in no read, so no store can prove it: it stays.
            foreach (Row row in _rows.Where(r => r.IsBlank)) row.Meant = row.Was;
        }

        // A product's column, or one of the user's own where those are written: the first under its header, which is the one a store finds.
        private bool IsWritten(int column)
        {
            string header = TableHeaders.Normalize(_from.Headers[column]);
            return header.Length > 0 && QuestionTables.ColumnOf(_from, header) == column && (_withOwn || _schema.FindColumn(header) != null);
        }

        internal static bool IsBlank(IEnumerable<CellValue> row) => row.All(c => c.IsBlank);

        // A row the window knows by its name goes by it, whatever another one is called by now. Any other, new, with no mark or with one that others have
        // too, goes by holding the very same. Of all of them the longest run that is in one order in both stays; a row that moved past it goes and comes
        // again.
        private int[] Match(CellValue[][] here)
        {
            string[] there = Keys(_from.Rows), now = Keys(here);
            var then = _names.ToDictionary(n => n.Value, n => n.Key, TableReading.KeyComparer);
            Dictionary<string, int> alone = Enumerable.Range(0, there.Length).Where(r => there[r].Length > 0).GroupBy(r => there[r], TableReading.KeyComparer).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.Single(), TableReading.KeyComparer);
            int[] match = Enumerable.Repeat(-1, here.Length).ToArray();
            var used = new HashSet<int>();
            for (int r = 0; r < here.Length; r++)
            {
                string name;
                int place;
                if (now[r].Length > 0 && then.TryGetValue(now[r], out name) && alone.TryGetValue(name, out place) && used.Add(place)) match[r] = place;
            }
            var same = new Dictionary<string, Queue<int>>(StringComparer.Ordinal);
            for (int r = 0; r < there.Length; r++)
            {
                if (used.Contains(r) || (_names.ContainsKey(there[r]) && alone.ContainsKey(there[r])) || IsBlank(_from.Rows[r])) continue;
                string text = Text(_from.Rows[r]);
                Queue<int> rows;
                if (!same.TryGetValue(text, out rows)) same.Add(text, rows = new Queue<int>());
                rows.Enqueue(r);
            }
            for (int r = 0; r < here.Length; r++)
            {
                Queue<int> rows;
                if (match[r] < 0 && !IsBlank(here[r]) && same.TryGetValue(Text(here[r]), out rows) && rows.Count > 0) match[r] = rows.Dequeue();
            }
            return InOrder(match);
        }

        // All that a row holds. A formula can give a number one bit off.
        private static string Text(IEnumerable<CellValue> row)
        {
            var text = new StringBuilder();
            foreach (CellValue cell in row)
            {
                string value = cell.IsBlank ? "" : (int)cell.Kind + (cell.Kind == CellKind.Number ? cell.Number.ToString("G14", CultureInfo.InvariantCulture) : cell.ToString());
                text.Append(value.Length).Append(':').Append(value);
            }
            return text.ToString();
        }

        // The column of the other table under the same header: of two of one header, the one of the same turn.
        private int ColumnIn(TableContent other, int column)
        {
            string header = TableHeaders.Normalize(_to.Headers[column]);
            int turn = Enumerable.Range(0, column).Count(c => TableHeaders.Comparer.Equals(TableHeaders.Normalize(_to.Headers[c]), header));
            return Enumerable.Range(0, other.Headers.Count).Where(c => TableHeaders.Comparer.Equals(TableHeaders.Normalize(other.Headers[c]), header)).Skip(turn).DefaultIfEmpty(-1).First();
        }

        private string[] Keys(IReadOnlyList<IReadOnlyList<CellValue>> rows) => rows.Select(KeyOf).ToArray();

        // Of a row under the workbook's headers.
        private string KeyOf(IReadOnlyList<CellValue> row)
        {
            var key = new Dictionary<string, CellValue>(TableHeaders.Comparer);
            foreach (string header in _schema.KeyHeaders)
            {
                int column = QuestionTables.ColumnOf(_from, header);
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

        /// <summary>Whether rows came with it: a spreadsheet program can have filled some of their cells by itself.</summary>
        internal bool HasNewRows => _rows.Any(r => r.Was == null);

        /// <summary>The table once all is written.</summary>
        internal TableContent Meant => Content(_rows.Where(r => r.Meant != null).Select(r => r.Meant));

        /// <summary>The rows of <see cref="Meant"/> that are one row of the project's, by their name there: their name now.</summary>
        internal IReadOnlyDictionary<string, string> MeantNames => Names(_rows.Where(r => r.Meant != null).Select(r => (r.Meant, r.To)));

        private TableContent Content(IEnumerable<CellValue[]> rows) => new TableContent(_from.TableId, _from.ExcelName, _from.HeaderRow, _from.Headers, rows);

        private IReadOnlyDictionary<string, string> Names(IEnumerable<(CellValue[] Cells, int To)> rows)
        {
            var all = rows.Select(r => (There: KeyOf(r.Cells), r.To)).ToList();
            var once = new HashSet<string>(all.Where(r => r.There.Length > 0).GroupBy(r => r.There, TableReading.KeyComparer).Where(g => g.Count() == 1).Select(g => g.Key), TableReading.KeyComparer);
            int[] columns = _schema.KeyHeaders.Select(h => QuestionTables.ColumnOf(_to, h)).ToArray();
            string[] here = _to.Rows.Select(row => TableReading.KeyOf(_schema, Enumerable.Range(0, columns.Length).Where(k => columns[k] >= 0).ToDictionary(k => _schema.KeyHeaders[k], k => row[columns[k]], TableHeaders.Comparer))).ToArray();
            var onceHere = new HashSet<string>(here.Where(k => k.Length > 0).GroupBy(k => k, TableReading.KeyComparer).Where(g => g.Count() == 1).Select(g => g.Key), TableReading.KeyComparer);
            return all.Where(r => r.To >= 0 && once.Contains(r.There) && onceHere.Contains(here[r.To])).ToDictionary(r => r.There, r => here[r.To], TableReading.KeyComparer);
        }

        /// <summary>Makes the changes: rows that go, rows that come, then the cells. Stops at the first call that is refused; what it left is not known then.</summary>
        internal WriteResult Run(ITableStore cells)
        {
            RowRef[] go = _rows.Where(r => r.Was != null).Select((r, i) => (Row: r, SheetRow: _from.HeaderRow + 1 + i)).Where(r => r.Row.Meant == null).Select(r => new RowRef(KeyOf(r.Row.Was), r.SheetRow)).ToArray();
            WriteResult result = go.Length == 0 ? WriteResult.Written : cells.DeleteRows(_schema, go);
            List<Row> stand = _rows.Where(r => r.Meant != null).ToList();
            for (int r = 0; r < stand.Count && result.Outcome == WriteOutcome.Written; r++)
            {
                if (stand[r].Was != null) continue;
                List<Row> come = stand.Skip(r).TakeWhile(row => row.Was == null).ToList();
                result = cells.InsertRows(_schema, r, come.Select(row => Cells(row.Meant)).ToList());
                r += come.Count - 1;
            }
            if (result.Outcome != WriteOutcome.Written) return result;

            var writes = new List<CellWrite>();
            for (int r = 0; r < stand.Count; r++)
            {
                Row row = stand[r];
                if (row.Was == null) continue;
                for (int c = 0; c < row.Was.Length; c++)
                    if (!row.Was[c].Equals(row.Meant[c])) writes.Add(new CellWrite(new RowRef(KeyOf(row.Was), _from.HeaderRow + 1 + r), TableHeaders.Normalize(_from.Headers[c]), row.Was[c], row.Meant[c], true));
            }
            return writes.Count == 0 ? result : cells.Write(_schema, writes);
        }

        // As a deleted row that comes back: each text is written as the text it was, and a cell under no header or a repeated one goes to its own column.
        private IReadOnlyDictionary<string, CellValue> Cells(CellValue[] row)
        {
            var cells = new Dictionary<string, CellValue>(TableHeaders.Comparer);
            var seen = new Dictionary<string, int>(TableHeaders.Comparer);
            var nameless = new List<NamelessCell>();
            for (int c = 0; c < row.Length; c++)
            {
                string header = TableHeaders.Normalize(_from.Headers[c]);
                int nth;
                seen.TryGetValue(header, out nth);
                seen[header] = nth + 1;
                if (row[c].IsBlank) continue;
                if (header.Length == 0 || nth > 0) nameless.Add(new NamelessCell(header, nth, row[c]));
                else cells.Add(header, row[c]);
            }
            return new RowCells(cells, nameless);
        }

        /// <summary>What is known of the workbook's table once it is read after this writing.</summary>
        internal sealed class Found
        {
            internal Found(TableContent known, IReadOnlyDictionary<string, string> names, IReadOnlyList<(int Row, string Name, int Column, CellValue Value)> filled)
            {
                Known = known;
                Names = names;
                Filled = filled;
            }

            /// <summary>
            /// What was there before, with every change of ours that is there now. What somebody else changed since is not in it, so the join takes it
            /// for theirs.
            /// </summary>
            internal TableContent Known { get; }

            /// <summary>Its rows that were one row of the project's as it was written, by their name there: their name then.</summary>
            internal IReadOnlyDictionary<string, string> Names { get; }

            /// <summary>The cells of new rows that were left blank and are filled: the row in the project's table as it was written, its name there, the column, and what is there.</summary>
            internal IReadOnlyList<(int Row, string Name, int Column, CellValue Value)> Filled { get; }
        }

        /// <summary>Tells what of this writing is in the table, however far it came.</summary>
        /// <param name="now">The table as it was read since.</param>
        internal Found After(TableContent now)
        {
            if (!now.Headers.SequenceEqual(_from.Headers, StringComparer.Ordinal)) return new Found(_from, _names, new (int, string, int, CellValue)[0]);

            // Every call keeps the rows' order, so each row read is looked for behind the one before it.
            var places = new Dictionary<string, List<int>>(TableReading.KeyComparer);
            void Place(string key, int row)
            {
                List<int> rows;
                if (!places.TryGetValue(key, out rows)) places.Add(key, rows = new List<int>());
                if (rows.Count == 0 || rows[rows.Count - 1] != row) rows.Add(row);
            }
            for (int r = 0; r < _rows.Count; r++)
            {
                if (_rows[r].Was != null) Place(KeyOf(_rows[r].Was), r);
                if (_rows[r].Meant != null) Place(KeyOf(_rows[r].Meant), r);
                if (_rows[r].Was == null) Place("", r);
            }
            var found = new Dictionary<int, IReadOnlyList<CellValue>>();
            int next = 0;
            foreach (IReadOnlyList<CellValue> row in now.Rows)
            {
                List<int> rows;
                if (!places.TryGetValue(KeyOf(row), out rows)) continue;
                int first = rows.BinarySearch(next);
                if (first < 0) first = ~first;
                int at = -1;
                for (int i = first; i < rows.Count && at < 0; i++) if (IsOurs(_rows[rows[i]], row)) at = rows[i];

                // One of ours that somebody changed as well: known by its name alone, where that is one row's.
                if (at < 0 && KeyOf(row).Length > 0 && rows.Count == 1 && first == 0) at = rows[0];
                if (at < 0) continue;
                found.Add(at, row);
                next = at + 1;
            }

            var known = new List<(CellValue[] Cells, int To)>();
            var filled = new List<(int, string, int, CellValue)>();
            for (int r = 0; r < _rows.Count; r++)
            {
                Row row = _rows[r];
                IReadOnlyList<CellValue> there;
                if (!found.TryGetValue(r, out there))
                {
                    // Gone as it was meant to, or not come. One that was to stay was deleted there: it is known as it was, so that the join sees it go.
                    if (row.Was != null && row.Meant != null) known.Add((row.Was, row.To));
                    continue;
                }
                var cells = new CellValue[there.Count];
                for (int c = 0; c < cells.Length; c++)
                {
                    bool isMeant = row.Meant != null && ProjectJoin.Alike(there[c], row.Meant[c]);
                    if (row.Was != null) cells[c] = isMeant || ProjectJoin.Alike(there[c], row.Was[c]) ? there[c] : row.Was[c];
                    else if (isMeant || there[c].IsBlank) cells[c] = there[c];
                    else if (!row.Meant[c].IsBlank) cells[c] = row.Meant[c];
                    else
                    {
                        cells[c] = there[c];
                        int column = Enumerable.Range(0, _to.Headers.Count).Where(t => ColumnIn(_from, t) == c).DefaultIfEmpty(-1).First();
                        if (column >= 0) filled.Add((row.To, KeyOf(row.Meant), column, there[c]));
                    }
                }
                known.Add((cells, row.To));
            }
            return new Found(Content(known.Select(k => k.Cells)), Names(known), filled);
        }

        // Whether a row that was read is this one, with none, some or all of what was to be written.
        private static bool IsOurs(Row row, IReadOnlyList<CellValue> read)
        {
            for (int c = 0; c < read.Count; c++)
            {
                if (row.Was != null && ProjectJoin.Alike(read[c], row.Was[c])) continue;
                if (row.Meant != null && ProjectJoin.Alike(read[c], row.Meant[c])) continue;

                // A new one: not written yet, or filled by the program.
                if (row.Was == null && (read[c].IsBlank || row.Meant[c].IsBlank)) continue;
                return false;
            }
            return true;
        }
    }
}
