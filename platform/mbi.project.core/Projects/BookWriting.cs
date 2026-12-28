using System;
using System.Collections.Generic;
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
    /// is found by <see cref="After"/>, from the next read. What a call that went through wrote is known, whatever is read later: another value is the
    /// user's.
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
            internal Stage Stage;

            // What is known of it without a look: null where it is not there.
            internal CellValue[] Known => Stage == Stage.Done ? Meant : Was;
        }

        private enum Stage
        {
            // No call for it began.
            Before,

            // Its call was refused, or threw, and can have done some of it.
            Unsure,

            // Its call went through.
            Done,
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
            int[] columns = Enumerable.Range(0, to.Headers.Count).Select(c => ColumnIn(from, to, c)).ToArray();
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
            var same = new Dictionary<string, LinkedList<int>>(StringComparer.Ordinal);
            for (int r = 0; r < there.Length; r++)
            {
                if (used.Contains(r) || (_names.ContainsKey(there[r]) && alone.ContainsKey(there[r])) || IsBlank(_from.Rows[r])) continue;
                string text = Text(_from.Rows[r]);
                LinkedList<int> rows;
                if (!same.TryGetValue(text, out rows)) same.Add(text, rows = new LinkedList<int>());
                rows.AddLast(r);
            }
            for (int r = 0; r < here.Length; r++)
            {
                LinkedList<int> rows;
                if (match[r] >= 0 || IsBlank(here[r]) || !same.TryGetValue(Text(here[r]), out rows)) continue;
                LinkedListNode<int> one = rows.First;
                while (one != null && !Alike(_from.Rows[one.Value], here[r])) one = one.Next;
                if (one == null) continue;
                match[r] = one.Value;
                rows.Remove(one);
            }
            return InOrder(match);
        }

        private static bool Alike(IReadOnlyList<CellValue> a, IReadOnlyList<CellValue> b)
        {
            for (int c = 0; c < a.Count; c++) if (!ProjectJoin.Alike(a[c], b[c])) return false;
            return true;
        }

        // What a row holds, to find the rows that can be the same. Of a number only that it is one: a formula can give it one bit off.
        private static string Text(IEnumerable<CellValue> row)
        {
            var text = new StringBuilder();
            foreach (CellValue cell in row)
            {
                string value = cell.IsBlank ? "" : (int)cell.Kind + (cell.Kind == CellKind.Number ? "" : cell.ToString());
                text.Append(value.Length).Append(':').Append(value);
            }
            return text.ToString();
        }

        // The column of another table under the same header: of two of one header, the one of the same turn.
        private static int ColumnIn(TableContent other, TableContent table, int column)
        {
            string header = TableHeaders.Normalize(table.Headers[column]);
            int turn = Enumerable.Range(0, column).Count(c => TableHeaders.Comparer.Equals(TableHeaders.Normalize(table.Headers[c]), header));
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

        /// <summary>Whether it asked the workbook for anything.</summary>
        internal bool HasCalled => _rows.Any(r => r.Stage != Stage.Before);

        private TableContent Content(IEnumerable<CellValue[]> rows) => new TableContent(_from.TableId, _from.ExcelName, _from.HeaderRow, _from.Headers, rows);

        private IReadOnlyDictionary<string, string> Names(IEnumerable<(CellValue[] Cells, int To)> rows)
        {
            var all = rows.Select(r => (There: KeyOf(r.Cells), r.To)).ToList();
            var once = new HashSet<string>(all.Where(r => r.There.Length > 0).GroupBy(r => r.There, TableReading.KeyComparer).Where(g => g.Count() == 1).Select(g => g.Key), TableReading.KeyComparer);
            string[] here = Here();
            return all.Where(r => r.To >= 0 && once.Contains(r.There) && here[r.To] != null).ToDictionary(r => r.There, r => here[r.To], TableReading.KeyComparer);
        }

        // The names of the project's rows as they were written: null for one with none, or with one that others have too.
        private string[] Here()
        {
            int[] columns = _schema.KeyHeaders.Select(h => QuestionTables.ColumnOf(_to, h)).ToArray();
            string[] keys = _to.Rows.Select(row => TableReading.KeyOf(_schema, Enumerable.Range(0, columns.Length).Where(k => columns[k] >= 0).ToDictionary(k => _schema.KeyHeaders[k], k => row[columns[k]], TableHeaders.Comparer))).ToArray();
            var once = new HashSet<string>(keys.Where(k => k.Length > 0).GroupBy(k => k, TableReading.KeyComparer).Where(g => g.Count() == 1).Select(g => g.Key), TableReading.KeyComparer);
            return keys.Select(k => once.Contains(k) ? k : null).ToArray();
        }

        /// <summary>Makes the changes: rows that go, rows that come, then the cells. Stops at the first call that is refused; what it left is not known then.</summary>
        internal WriteResult Run(ITableStore cells)
        {
            (Row Row, int SheetRow)[] go = _rows.Where(r => r.Was != null).Select((r, i) => (Row: r, SheetRow: _from.HeaderRow + 1 + i)).Where(r => r.Row.Meant == null).ToArray();
            WriteResult result = go.Length == 0 ? WriteResult.Written : Call(go.Select(r => r.Row), () => cells.DeleteRows(_schema, go.Select(r => new RowRef(KeyOf(r.Row.Was), r.SheetRow)).ToArray()));
            List<Row> stand = _rows.Where(r => r.Meant != null).ToList();
            for (int r = 0; r < stand.Count && result.Outcome == WriteOutcome.Written; r++)
            {
                if (stand[r].Was != null) continue;
                List<Row> come = stand.Skip(r).TakeWhile(row => row.Was == null).ToList();
                int at = r;
                result = Call(come, () => cells.InsertRows(_schema, at, come.Select(row => Cells(row.Meant)).ToList()));
                r += come.Count - 1;
            }
            if (result.Outcome != WriteOutcome.Written) return result;

            var writes = new List<CellWrite>();
            var written = new List<Row>();
            for (int r = 0; r < stand.Count; r++)
            {
                Row row = stand[r];
                if (row.Was == null) continue;
                int count = writes.Count;
                for (int c = 0; c < row.Was.Length; c++)
                    if (!row.Was[c].Equals(row.Meant[c])) writes.Add(new CellWrite(new RowRef(KeyOf(row.Was), _from.HeaderRow + 1 + r), TableHeaders.Normalize(_from.Headers[c]), row.Was[c], row.Meant[c], true));
                if (writes.Count > count) written.Add(row);
            }
            return writes.Count == 0 ? result : Call(written, () => cells.Write(_schema, writes));
        }

        private static WriteResult Call(IEnumerable<Row> of, Func<WriteResult> call)
        {
            List<Row> rows = of.ToList();
            foreach (Row row in rows) row.Stage = Stage.Unsure;
            WriteResult result = call();
            if (result.Outcome == WriteOutcome.Written) foreach (Row row in rows) row.Stage = Stage.Done;
            return result;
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

        /// <summary>A cell that the program can have worked out by itself: what was written, what is there, and where it is in the project.</summary>
        internal sealed class WorkedOut
        {
            /// <summary>The row in the project's table as it was written, or -1 for one that the project has no more.</summary>
            internal int Row { get; set; }

            /// <summary>The row's name in the project as it was written; null where it had none, or shared it.</summary>
            internal string Name { get; set; }

            /// <summary>The column in the project's table.</summary>
            internal int Column { get; set; }

            internal CellValue Written { get; set; }

            internal CellValue There { get; set; }
        }

        /// <summary>
        /// Tells what the workbook's table holds of what is known here, however far this writing came. What somebody else changed since is not in it, so the
        /// join takes it for theirs.
        /// </summary>
        /// <param name="now">The table as it was read since.</param>
        /// <param name="hasFormulas">Whether a formula is somewhere in it. Then the program can have worked out one of the user's own columns, or a cell that was left blank in a new row.</param>
        /// <param name="isKnown">Whether such a cell is known from now on, or false for one that counts as a change there.</param>
        /// <param name="names">The rows that were one row of the project's as it was written, by their name there: their name then.</param>
        internal TableContent After(TableContent now, bool hasFormulas, Func<WorkedOut, bool> isKnown, out IReadOnlyDictionary<string, string> names)
        {
            // Its columns as they were: the user can have put others in, or moved them. Where one is gone, nothing is told by a row.
            int[] places = Enumerable.Range(0, _from.Headers.Count).Select(c => ColumnIn(now, _from, c)).ToArray();
            bool isOne = places.All(c => c >= 0);
            if (isOne) now = Content(now.Rows.Select(row => places.Select(c => row[c]).ToArray()));
            Dictionary<Row, IReadOnlyList<CellValue>> found = isOne ? Find(now, hasFormulas) : new Dictionary<Row, IReadOnlyList<CellValue>>();
            string[] here = Here();
            int[] columns = Enumerable.Range(0, _from.Headers.Count).Select(c => Enumerable.Range(0, _to.Headers.Count).Where(t => ColumnIn(_from, _to, t) == c).DefaultIfEmpty(-1).First()).ToArray();
            var known = new List<(CellValue[] Cells, int To)>();
            foreach (Row row in _rows)
            {
                IReadOnlyList<CellValue> there;
                found.TryGetValue(row, out there);

                // One that is not found was deleted there, went as it was meant to, or never came.
                CellValue[] cells = row.Stage != Stage.Unsure ? row.Known : there != null ? Reached(row, there) : row.Meant == null && isOne ? null : row.Was;
                if (cells == null) continue;
                if (there != null && hasFormulas)
                {
                    cells = cells.ToArray();
                    for (int c = 0; c < cells.Length; c++)
                    {
                        if (columns[c] < 0 || ProjectJoin.Alike(there[c], cells[c]) || !IsWorkedOut(row, c)) continue;
                        string name = row.To < 0 ? null : here[row.To];
                        if (isKnown(new WorkedOut { Row = row.To, Name = name, Column = columns[c], Written = cells[c], There = there[c] })) cells[c] = there[c];
                    }
                }
                known.Add((cells, row.To));
            }
            names = Names(known);
            return Content(known.Select(k => k.Cells));
        }

        private bool IsWorkedOut(Row row, int column) => _schema.FindColumn(TableHeaders.Normalize(_from.Headers[column])) == null || (row.Was == null && row.Meant[column].IsBlank);

        // How far a call that was refused came in a row that is there.
        private static CellValue[] Reached(Row row, IReadOnlyList<CellValue> there) => Enumerable.Range(0, there.Count).Select(c =>
        {
            if (row.Meant != null && ProjectJoin.Alike(there[c], row.Meant[c])) return there[c];
            if (row.Was != null) return ProjectJoin.Alike(there[c], row.Was[c]) ? there[c] : row.Was[c];
            return there[c].IsBlank ? there[c] : row.Meant[c];
        }).ToArray();

        // The rows of this writing that are in the table: by a name that is one row's in both, wherever it stands, and else in the order they had.
        private Dictionary<Row, IReadOnlyList<CellValue>> Find(TableContent now, bool hasFormulas)
        {
            var rows = new Dictionary<string, List<Row>>(TableReading.KeyComparer);
            void Add(string key, Row row)
            {
                List<Row> all;
                if (!rows.TryGetValue(key, out all)) rows.Add(key, all = new List<Row>());
                if (all.Count == 0 || all[all.Count - 1] != row) all.Add(row);
            }
            foreach (Row row in _rows.Where(r => !r.IsBlank))
            {
                foreach (CellValue[] form in Forms(row)) Add(KeyOf(form), row);

                // One that came and is not written yet.
                if (row.Was == null && row.Stage == Stage.Unsure) Add(string.Empty, row);
            }
            string[] keys = Keys(now.Rows);
            Dictionary<string, int> count = keys.GroupBy(k => k, TableReading.KeyComparer).ToDictionary(g => g.Key, g => g.Count(), TableReading.KeyComparer);
            var next = new Dictionary<string, int>(TableReading.KeyComparer);
            var found = new Dictionary<Row, IReadOnlyList<CellValue>>();
            for (int r = 0; r < keys.Length; r++)
            {
                List<Row> all;
                if (IsBlank(now.Rows[r]) || !rows.TryGetValue(keys[r], out all)) continue;
                bool isAlone = keys[r].Length > 0 && all.Count == 1 && count[keys[r]] == 1;
                int at;
                next.TryGetValue(keys[r], out at);
                while (at < all.Count && (found.ContainsKey(all[at]) || !(isAlone || IsOurs(all[at], now.Rows[r], hasFormulas)))) at++;
                if (at == all.Count) continue;
                found.Add(all[at], now.Rows[r]);
                next[keys[r]] = at + 1;
            }
            return found;
        }

        // What a row can hold by now.
        private static IEnumerable<CellValue[]> Forms(Row row) => new[] { row.Stage == Stage.Done ? null : row.Was, row.Stage == Stage.Before ? null : row.Meant }.Where(form => form != null);

        // Whether a row that was read is this one, with none, some or all of what was to be written.
        private bool IsOurs(Row row, IReadOnlyList<CellValue> read, bool hasFormulas) => Enumerable.Range(0, read.Count).All(c =>
            Forms(row).Any(form => ProjectJoin.Alike(read[c], form[c])) || (hasFormulas && IsWorkedOut(row, c)) || (row.Was == null && row.Stage == Stage.Unsure && read[c].IsBlank));
    }
}
