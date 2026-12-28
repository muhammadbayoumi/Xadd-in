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
    /// Three rules hold it. No row is guessed: one goes by its name, by holding the very same, or by what only the workbook can have put in it, and else the old
    /// one goes and the new one comes whole. A row
    /// that both have stays where it stands, whatever order the project has by now (<see cref="InOrderOf"/>): one that went and came again would lose its format,
    /// its comments and its formulas.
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
        /// <param name="formulas">Which of the workbook's cells hold a formula: nothing is written over one.</param>
        internal BookWriting(TableSchema schema, TableContent from, TableContent to, IReadOnlyDictionary<string, string> names, FormulaCells formulas) : this(schema, from = from.WithNewColumnsOf(schema, to), names)
        {
            _to = to;
            CellValue[][] here = Under(to);
            int[] all = Match(here), match = InOrder(all);
            Dictionary<int, int> others = Enumerable.Range(0, here.Length).Where(r => all[r] >= 0 && match[r] < 0).ToDictionary(r => all[r]);
            bool hasLeft = others.Count > 0;

            int next = 0;
            void Stays(int at, int r)
            {
                CellValue[] was = from.Rows[at].ToArray();
                hasLeft |= formulas.Tells && Enumerable.Range(0, was.Length).Any(c => formulas.Holds(at, c) && !ProjectJoin.Alike(was[c], here[r][c]));
                _rows.Add(new Row { Was = was, To = r, Meant = Enumerable.Range(0, was.Length).Select(c => IsWritten(c) && !formulas.Holds(at, c) && !ProjectJoin.Alike(was[c], here[r][c]) ? here[r][c] : was[c]).ToArray() });
            }

            void Until(int row)
            {
                int other;
                for (; next < row; next++)
                {
                    if (others.TryGetValue(next, out other)) Stays(next, other);
                    else _rows.Add(new Row { Was = from.Rows[next].ToArray(), IsBlank = IsBlank(from.Rows[next]) });
                }
            }
            for (int r = 0; r < here.Length; r++)
            {
                if (IsBlank(here[r])) continue;
                if (match[r] >= 0)
                {
                    Until(match[r]);
                    Stays(next++, r);
                }
                else if (all[r] < 0) _rows.Add(new Row { Meant = here[r].Select((cell, c) => formulas.IsKeptOut(c) ? CellValue.Empty : cell).ToArray(), To = r });
            }
            Until(from.Rows.Count);
            HasLeft = hasLeft;

            // A blank row is no data and is in no read, so no store can prove it: it stays.
            foreach (Row row in _rows.Where(r => r.IsBlank)) row.Meant = row.Was;
        }

        private BookWriting(TableSchema schema, TableContent from, IReadOnlyDictionary<string, string> names)
        {
            _schema = schema;
            _from = from;
            _names = names;
        }

        /// <summary>
        /// The project's rows as the open workbook has them in order. The window has no way to move a row, so its order is another one only where the workbook's
        /// was: a deleted row that comes back by an Undo, or a workbook that was sorted and closed unsaved. A row that the workbook has not stays under the one
        /// it follows.
        /// </summary>
        /// <param name="schema">The table.</param>
        /// <param name="there">The workbook's table.</param>
        /// <param name="here">The project's.</param>
        /// <param name="names">The workbook's rows that are in both, by their name there: their name here.</param>
        internal static TableContent InOrderOf(TableSchema schema, TableContent there, TableContent here, IReadOnlyDictionary<string, string> names)
        {
            var one = new BookWriting(schema, there, names);
            int[] match = one.Match(one.Under(here), true);
            if (match.SequenceEqual(InOrder(match))) return here;
            var groups = new List<(int There, List<int> Rows)> { (-1, new List<int>()) };
            for (int r = 0; r < match.Length; r++)
            {
                if (match[r] >= 0) groups.Add((match[r], new List<int>()));
                groups[groups.Count - 1].Rows.Add(r);
            }
            return new TableContent(here.TableId, here.ExcelName, here.HeaderRow, here.Headers, groups.OrderBy(g => g.There).SelectMany(g => g.Rows).Select(r => here.Rows[r].ToArray()));
        }

        /// <summary>The ties of a project's table as it was written, for that table as it is by now.</summary>
        /// <param name="schema">The table.</param>
        /// <param name="ties">The ties.</param>
        /// <param name="then">The project's table then.</param>
        /// <param name="now">And now.</param>
        /// <param name="names">The rows' names then: their names now.</param>
        internal static IReadOnlyList<Tie> Since(TableSchema schema, IReadOnlyList<Tie> ties, TableContent then, TableContent now, IReadOnlyDictionary<string, string> names)
        {
            var one = new BookWriting(schema, then, names);
            int[] match = one.Match(one.Under(now));
            Dictionary<int, int> places = Enumerable.Range(0, match.Length).Where(r => match[r] >= 0).ToDictionary(r => match[r]);
            return ties.Select(t => new Tie { Known = t.Known, There = t.There, To = places.TryGetValue(t.To, out int at) ? at : -1 }).ToList();
        }

        // The rows of a table under the workbook's headers.
        private CellValue[][] Under(TableContent table)
        {
            int[] columns = Enumerable.Range(0, table.Headers.Count).Select(c => ColumnIn(_from, table, c)).ToArray();
            return table.Rows.Select(row =>
            {
                CellValue[] cells = Enumerable.Repeat(CellValue.Empty, _from.Headers.Count).ToArray();
                for (int c = 0; c < columns.Length; c++) if (columns[c] >= 0) cells[columns[c]] = row[c];
                return cells;
            }).ToArray();
        }

        /// <summary>Whether something there is another than the project has, and is left as it is: what a formula gives, or the place of a row.</summary>
        internal bool HasLeft { get; }

        // The first column under its header, which is the one a store finds.
        private bool IsWritten(int column)
        {
            string header = TableHeaders.Normalize(_from.Headers[column]);
            return header.Length > 0 && QuestionTables.ColumnOf(_from, header) == column;
        }

        internal static bool IsBlank(IEnumerable<CellValue> row) => row.All(c => c.IsBlank);

        // A row the window knows by its name goes by it, whatever another one is called by now. Any other, new, with no mark or with one that others have
        // too, goes by holding the very same: first between the rows that are sure around it, then anywhere. One that was changed here holds something else, but
        // still what the user's own columns had, where the window cannot type; it stands between the same rows. Of all of them the longest run that is in one
        // order in both says where a new one comes (InOrder).
        // isOrder: only the rows that tell an order. One that goes by what it holds, and stands elsewhere, does where both sides have as many alike: else one
        // that is new, or half written, would pass for another.
        private int[] Match(CellValue[][] here, bool isOrder = false)
        {
            string[] now = Keys(here), known = Keys(_from.Rows), texts = here.Select(row => Text(row, false)).ToArray();
            var then = _names.ToDictionary(n => n.Value, n => n.Key, TableReading.KeyComparer);
            Dictionary<string, int> alone = WorkedOut.Once(known);
            var pairs = new AlignedRows(here.Length, _from.Rows.Count);
            for (int r = 0; r < here.Length; r++)
            {
                string name;
                int place;
                if (now[r].Length > 0 && then.TryGetValue(now[r], out name) && alone.TryGetValue(name, out place)) pairs.Put(r, place);
            }
            List<int> Open() => Enumerable.Range(0, here.Length).Where(r => pairs.Others[r] < 0 && !IsBlank(here[r])).ToList();
            List<int> free = Enumerable.Range(0, _from.Rows.Count).Where(t => !pairs.IsTaken(t)).ToList();

            // One that is alone with what it holds, on both sides, is as good as a named one.
            Dictionary<string, int> Single(IEnumerable<int> rows, Func<int, IReadOnlyList<CellValue>> of) => rows.GroupBy(r => Text(of(r), true)).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.Single());
            Dictionary<string, int> there = Single(free, t => _from.Rows[t]);
            foreach (KeyValuePair<string, int> one in Single(Open(), r => here[r])) if (there.TryGetValue(one.Key, out int its)) pairs.Put(one.Value, its);

            Dictionary<string, List<int>> same = free.GroupBy(t => Text(_from.Rows[t], false)).ToDictionary(g => g.Key, g => g.ToList());
            int Find(int r, int after, int before) => IsBlank(here[r]) || !same.TryGetValue(texts[r], out List<int> rows) ? -1
                : From(rows, after, before).Where(t => !pairs.IsTaken(t) && Alike(_from.Rows[t], here[r])).DefaultIfEmpty(-1).First();
            pairs.Between(Find);
            List<int> left = Open();
            if (isOrder) left = left.Where(r => same.TryGetValue(texts[r], out List<int> rows) && left.Count(o => texts[o] == texts[r] && Alike(here[o], here[r])) == rows.Count(t => !pairs.IsTaken(t) && Alike(_from.Rows[t], here[r]))).ToList();
            foreach (int r in left) pairs.Put(r, Find(r, -1, _from.Rows.Count));
            if (isOrder) return pairs.Others;
            int[] own = Enumerable.Range(0, _from.Headers.Count).Where(c => _schema.FindColumn(TableHeaders.Normalize(_from.Headers[c])) == null).ToArray();
            int Alikes(int t, int r) => Enumerable.Range(0, here[r].Length).Count(c => !here[r][c].IsBlank && ProjectJoin.Alike(_from.Rows[t][c], here[r][c]));

            // Of more than one the most alike. Where two are so as much, and one of them went here, nothing tells which is left (#2611).
            pairs.Between((r, after, before) => IsBlank(here[r]) ? -1 : Enumerable.Range(after + 1, Math.Max(0, before - after - 1))
                .Where(t => !pairs.IsTaken(t) && TableReading.KeyComparer.Equals(known[t], now[r]) && own.All(c => ProjectJoin.Alike(_from.Rows[t][c], here[r][c])) && Alikes(t, r) > 0)
                .OrderByDescending(t => Alikes(t, r)).DefaultIfEmpty(-1).First());
            return pairs.Others;
        }

        // Of rows in their order, those after one and before another.
        private static IEnumerable<int> From(List<int> rows, int after, int before)
        {
            int first = rows.BinarySearch(after + 1);
            return rows.Skip(first < 0 ? ~first : first).TakeWhile(t => t < before);
        }

        private static bool Alike(IReadOnlyList<CellValue> a, IReadOnlyList<CellValue> b)
        {
            for (int c = 0; c < a.Count; c++) if (!ProjectJoin.Alike(a[c], b[c])) return false;
            return true;
        }

        // What a row holds, to find the rows that can be the same. Of a number only that it is one, since a formula can give it one bit off; isExact: with ten
        // digits of it, which tell rows apart, and now and then two that are the same.
        private static string Text(IEnumerable<CellValue> row, bool isExact)
        {
            var text = new StringBuilder();
            foreach (CellValue cell in row)
            {
                string value = cell.IsBlank ? "" : (int)cell.Kind + (cell.Kind != CellKind.Number ? cell.ToString() : isExact ? cell.Number.ToString("G10", CultureInfo.InvariantCulture) : "");
                text.Append(value.Length).Append(':').Append(value);
            }
            return text.ToString();
        }

        // The column of another table under the same header: of two of one header, the one of the same turn.
        internal static int ColumnIn(TableContent other, TableContent table, int column)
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
        // What the program fills by itself in the row stays.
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
            return new RowCells(cells, nameless, true);
        }

        /// <summary>One row, by its places: in what is known of the workbook, in the project as it was written, and in the workbook as it was read; -1 where it is not.</summary>
        internal struct Tie
        {
            internal int Known, To, There;
        }

        /// <summary>
        /// Tells what the workbook's table holds of what is known here, however far this writing came. What somebody else changed since is not in it, so the
        /// join takes it for theirs.
        /// </summary>
        /// <param name="now">The table as it was read since.</param>
        /// <param name="formulas">Which of its cells hold a formula: what that gives tells no row from another.</param>
        /// <param name="names">The rows that were one row of the project's as it was written, by their name there: their name then.</param>
        /// <param name="ties">The rows that are in the workbook; none where a column is gone, so that no row can be told this way.</param>
        internal TableContent After(TableContent now, FormulaCells formulas, out IReadOnlyDictionary<string, string> names, out IReadOnlyList<Tie> ties)
        {
            // A column that was to come with its first value is not there yet, or is.
            now = now.WithNewColumnsOf(_schema, _to);

            // Its columns as they were: the user can have put others in, or moved them. Where one is gone, nothing is told by a row.
            int[] places = Enumerable.Range(0, _from.Headers.Count).Select(c => ColumnIn(now, _from, c)).ToArray();
            bool isOne = places.All(c => c >= 0);
            if (isOne) now = Content(now.Rows.Select(row => places.Select(c => row[c]).ToArray()));
            Dictionary<Row, int> found = isOne ? Rows(now, (r, c) => formulas.Holds(r, places[c])) : new Dictionary<Row, int>();
            var known = new List<(CellValue[] Cells, int To)>();
            var all = new List<Tie>();
            foreach (Row row in _rows)
            {
                int there;
                if (!found.TryGetValue(row, out there)) there = -1;

                // One that is not found was deleted there, went as it was meant to, or never came.
                CellValue[] cells = row.Stage != Stage.Unsure ? row.Known : there >= 0 ? Reached(row, now.Rows[there]) : row.Meant == null && isOne ? null : row.Was;
                if (cells == null) continue;
                if (there >= 0) all.Add(new Tie { Known = known.Count, To = row.To, There = there });

                // What fills itself in a new row was there before our value, which was left out.
                if (there >= 0 && row.Was == null) cells = cells.Select((cell, c) => formulas.Holds(there, places[c]) ? CellValue.Empty : cell).ToArray();
                known.Add((cells, row.To));
            }
            names = Names(known);
            ties = all;
            return Content(known.Select(k => k.Cells));
        }

        // How far a call that was refused came in a row that is there.
        private static CellValue[] Reached(Row row, IReadOnlyList<CellValue> there) => Enumerable.Range(0, there.Count).Select(c =>
        {
            if (row.Meant != null && ProjectJoin.Alike(there[c], row.Meant[c])) return there[c];
            if (row.Was != null) return ProjectJoin.Alike(there[c], row.Was[c]) ? there[c] : row.Was[c];
            return there[c].IsBlank ? there[c] : row.Meant[c];
        }).ToArray();

        // The rows of this writing that are in the table: by a name that is one row's in both, wherever it stands. Any other goes by its name, if it has one,
        // and by what it holds: first between the rows that are sure around it, the whole ones before the others, then anywhere. A name that a formula gives says
        // nothing: it can be another one by now.
        private Dictionary<Row, int> Rows(TableContent now, Func<int, int, bool> isFormula)
        {
            var rows = new Dictionary<string, List<int>>(TableReading.KeyComparer);
            for (int at = 0; at < _rows.Count; at++)
            {
                if (_rows[at].IsBlank) continue;
                IEnumerable<string> names = Forms(_rows[at]).Select(KeyOf);

                // One that came and is not written yet.
                if (_rows[at].Was == null && _rows[at].Stage == Stage.Unsure) names = names.Concat(new[] { string.Empty });
                foreach (string name in names.Distinct(TableReading.KeyComparer))
                {
                    List<int> all;
                    if (!rows.TryGetValue(name, out all)) rows.Add(name, all = new List<int>());
                    all.Add(at);
                }
            }
            string[] keys = Keys(now.Rows);
            int[] named = _schema.KeyHeaders.Select(h => QuestionTables.ColumnOf(_from, h)).Where(c => c >= 0).ToArray();
            bool[] isWorkedOut = Enumerable.Range(0, keys.Length).Select(r => named.Any(c => isFormula(r, c)) || (IsBlank(now.Rows[r]) && Enumerable.Range(0, _from.Headers.Count).Any(c => isFormula(r, c)))).ToArray();
            var pairs = new AlignedRows(keys.Length, _rows.Count);
            foreach (KeyValuePair<string, int> one in WorkedOut.Once(keys))
            {
                List<int> all;
                if (!isWorkedOut[one.Value] && rows.TryGetValue(one.Key, out all) && all.Count == 1) pairs.Put(one.Value, all[0]);
            }

            // A row that is blank there but for its formulas can be one that always was.
            int Find(int r, int after, int before, bool isWhole)
            {
                bool isBlank = IsBlank(now.Rows[r]);
                List<int> some = null;
                if (!isWorkedOut[r] && (isBlank || !rows.TryGetValue(keys[r], out some))) return -1;
                return (some == null ? Enumerable.Range(after + 1, Math.Max(0, before - after - 1)) : From(some, after, before))
                    .Where(at => (isBlank || !_rows[at].IsBlank) && !pairs.IsTaken(at) && IsOurs(_rows[at], now.Rows[r], c => isFormula(r, c), isWhole)).DefaultIfEmpty(-1).First();
            }
            foreach (bool isWhole in new[] { true, false }) pairs.Between((r, after, before) => Find(r, after, before, isWhole));
            for (int r = 0; r < keys.Length; r++) if (!isWorkedOut[r]) pairs.Put(r, Find(r, -1, _rows.Count, false));
            return Enumerable.Range(0, keys.Length).Where(r => pairs.Others[r] >= 0).ToDictionary(r => _rows[pairs.Others[r]]);
        }

        // What a row can hold by now.
        private static IEnumerable<CellValue[]> Forms(Row row) => new[] { row.Stage == Stage.Done ? null : row.Was, row.Stage == Stage.Before ? null : row.Meant }.Where(form => form != null);

        // Whether a row that was read is this one, with none, some or all of what was to be written; isWhole: with none or all of it.
        private static bool IsOurs(Row row, IReadOnlyList<CellValue> read, Func<int, bool> isFormula, bool isWhole = false)
        {
            List<CellValue[]> forms = Forms(row).ToList();
            if (isWhole) return forms.Any(form => Enumerable.Range(0, read.Count).All(c => isFormula(c) || ProjectJoin.Alike(read[c], form[c])));
            return Enumerable.Range(0, read.Count).All(c => forms.Any(form => ProjectJoin.Alike(read[c], form[c])) || isFormula(c) || (row.Was == null && row.Stage == Stage.Unsure && read[c].IsBlank));
        }
    }
}
