using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;

namespace mbi.platform.projects
{
    /// <summary>
    /// Joins a project with what another program made of its file since the two were one (#1956, section 4.1): the version both began from,
    /// what this window has, and what is there. Pure: it changes none of the three.
    /// <para>
    /// It follows rows, not names. A row here is tied to the row it was in the first version by the window's own renames, and a row there by
    /// its name; a link means the row its side meant by the name. What each row is called is settled last, so names that were swapped, passed
    /// on or taken again need no rule of their own.
    /// </para>
    /// </summary>
    internal sealed class ProjectJoin
    {
        private const int Before = 0, Here = 1, There = 2;

        private readonly List<Table> _tables;
        private readonly List<JoinNote> _notes = new List<JoinNote>();

        // Tables whose names cannot tell their rows apart, and those whose renames here are taken back. Found on the way: it then starts again.
        private readonly HashSet<string> _whole, _takenBack;
        private int _rows;

        private ProjectJoin(List<Table> tables, HashSet<string> whole, HashSet<string> takenBack)
        {
            _tables = tables;
            _whole = whole;
            _takenBack = takenBack;
        }

        /// <summary>Joins the three.</summary>
        /// <param name="schemas">The product's tables.</param>
        /// <param name="links">The columns that name a row of another table.</param>
        /// <param name="before">The version both began from, every table of it.</param>
        /// <param name="here">What this window has, every table of it, read as the other two were.</param>
        /// <param name="there">What the other program has. A table it lacks is gone there.</param>
        /// <param name="renamed">The rows of a table this window renamed since <paramref name="before"/>: the name there, and the name here.</param>
        internal static Joined Of(IReadOnlyList<TableSchema> schemas, IReadOnlyList<KeyLink> links, IReadOnlyList<TableContent> before, IReadOnlyList<TableContent> here,
                                  IReadOnlyList<TableContent> there, Func<string, IReadOnlyDictionary<string, string>> renamed)
        {
            foreach (KeyLink link in links)
            {
                TableSchema target = schemas.FirstOrDefault(s => s.TableId == link.TargetTableId);
                if (target == null || target.KeyHeaders.Count != 1 || links.Any(l => l.TableId == target.TableId && IsHeader(l.Header, target.KeyHeaders[0])))
                    throw new ArgumentException("'" + link.TargetTableId + "' has no name of one column for '" + link.Header + "' to give.", nameof(links));
            }
            HashSet<string> whole = new HashSet<string>(StringComparer.Ordinal), takenBack = new HashSet<string>(StringComparer.Ordinal);
            while (true)
            {
                var join = new ProjectJoin(schemas.Select(schema => new Table(schema, links.Where(l => l.TableId == schema.TableId).ToList(), renamed(schema.TableId),
                    Of(before, schema), Of(here, schema), there.FirstOrDefault(t => t.TableId == schema.TableId))).ToList(), whole, takenBack);
                Joined joined = join.Run();
                if (joined != null) return joined;
            }
        }

        private static TableContent Of(IReadOnlyList<TableContent> tables, TableSchema schema) => tables.First(t => t.TableId == schema.TableId);

        // Null where a table was found to need another way: what is known by now is in the two sets.
        private Joined Run()
        {
            foreach (Table table in _tables.Where(t => t.Part == null))
            {
                table.IsWhole = _whole.Contains(table.Id) || !(table.IsKeyless || table.HasNames());
                if (!table.IsWhole) Tie(table);
            }
            foreach (Table table in _tables.Where(t => t.Part != null))
            {
                table.IsWhole = _whole.Contains(table.Id) || !table.HasNames();
                if (!table.IsWhole && !Group(table)) table.IsWhole = true;
            }
            foreach (Table table in _tables) Find(table);
            foreach (Table table in _tables) Decide(table);

            var results = new List<TableContent>();
            var arrivals = new List<JoinArrival>();
            foreach (Table table in _tables)
            {
                if (table.IsGone) _notes.Add(new JoinNote(JoinNoteKind.TableGone, table.Id, null));
                List<Line> lines = table.IsWhole ? WholeLines(table) : table.Part == null ? RowLines(table) : PartLines(table);
                List<CellValue[]> rows = lines.Select(line => line.Out ?? Shown(line)).ToList();
                if (!table.IsWhole && !table.IsKeyless && rows.Select(r => KeyOf(table, r)).GroupBy(k => k, TableReading.KeyComparer).Any(g => g.Count() > 1))
                {
                    // Two rows would have one name.
                    if (table.Renamed.Count == 0 || !_takenBack.Add(table.Id)) _whole.Add(table.Id);
                    return null;
                }
                JoinArrival arrival = Arrival(table, rows);
                if (arrival != null) arrivals.Add(arrival);
                results.Add(table.Result(rows));
            }
            return new Joined(results, _notes.Where(IsNews).ToList(), arrivals);
        }

        // Whether a note still tells something beside the others. A row changed twice does so only where one side changed the row itself or its
        // parts: two people who change piles of one type change no type. And its parts tell for themselves where they were taken whole.
        private bool IsNews(JoinNote note)
        {
            if (note.Kind != JoinNoteKind.ChangedTwice) return true;
            var own = new HashSet<string>(_tables.Where(t => t.Id == note.TableId || t.Part?.TargetTableId == note.TableId).Select(t => t.Id), StringComparer.Ordinal);
            List<JoinCell> left = note.Cells.Where(c => !_notes.Any(n => n.Kind == JoinNoteKind.PartsTaken && n.TableId == c.TableId && TableReading.KeyComparer.Equals(n.Key, note.Key))).ToList();
            return left.Any(c => own.Contains(c.TableId)) && left.Any(c => c.ChangedHere) && left.Any(c => c.ChangedThere);
        }

        // Which row here and which there is which row of the first version.
        private void Tie(Table table)
        {
            Dictionary<string, Row> before = table.Rows[Before], here = table.Rows[Here], there = table.Rows[There];
            for (int side = Before; side <= There; side++)
            {
                foreach (Line line in table.Lines[side])
                {
                    // Here, a name a row was given is that row's, and a name a row gave up is a new row's.
                    Row row = null;
                    string then;
                    if (side == Here && table.NameBefore.TryGetValue(line.Key, out then)) before.TryGetValue(then, out row);
                    else if (side == There || (side == Here && !table.Renamed.ContainsKey(line.Key))) before.TryGetValue(line.Key, out row);
                    if (row == null) table.All.Add(row = new Row { Id = ++_rows });
                    row.Lines[side] = line;
                    line.Row = row;
                    table.Rows[side].Add(line.Key, row);
                }
            }

            // A row that is new on both sides under one name is one row.
            foreach (Row mine in table.All.Where(r => r.Lines[Before] == null && r.Lines[Here] != null).ToList())
            {
                Row theirs;
                if (!there.TryGetValue(mine.Lines[Here].Key, out theirs) || theirs.Lines[Before] != null) continue;
                mine.Lines[There] = theirs.Lines[There];
                there[mine.Lines[There].Key] = mine;
                mine.Lines[There].Row = mine;
                table.All.Remove(theirs);
            }

            Dictionary<string, string> renames = table.Renamed.Where(r => before.ContainsKey(r.Key) && here.ContainsKey(r.Value)).ToDictionary(r => r.Key, r => r.Value, TableReading.KeyComparer);
            foreach (string then in renames.Keys) before[then].IsRenamed = true;

            // The names changed there too: one of the old ones is gone, or a new one is used for something else. Where a row there has the new name, two
            // rows end with one name, and Run comes back here.
            table.IsTakenBack = renames.Count > 0 && (_takenBack.Contains(table.Id) || renames.Keys.Any(then => !there.ContainsKey(then)) || IsGivenThere(table, renames.Values));
            if (table.IsTakenBack)
            {
                _takenBack.Add(table.Id);
                _notes.Add(new JoinNote(JoinNoteKind.NamesTakenBack, table.Id, null,
                    renames.Select(r => new JoinCell(table.Id, r.Value, table.Schema.KeyHeaders[0], CellValue.FromText(r.Value), CellValue.FromText(r.Key), true, false)).ToList(), renames.Values.ToList()));
            }
        }

        // Whether the other program's rows use one of these names for a row that it does not have.
        private bool IsGivenThere(Table target, IEnumerable<string> names)
        {
            var free = new HashSet<string>(names.Where(n => !target.Rows[Before].ContainsKey(n)), TableReading.KeyComparer);
            return free.Count > 0 && _tables.Any(table => table.Links.Where(l => l.TargetTableId == target.Id).Any(link => table.Lines[There].Any(line => free.Contains(KeyOf(target, line[table.ColumnOf(link.Header)])))));
        }

        // The parts of each row, such as a type's zones, by the row they belong to. False where two of them have one number.
        private bool Group(Table table)
        {
            for (int side = Before; side <= There; side++)
            {
                foreach (Line line in table.Lines[side])
                {
                    object owner = Meant(table, table.Part, line);
                    Parts parts;
                    if (!table.Groups.TryGetValue(owner, out parts)) table.Groups.Add(owner, parts = new Parts { Owner = owner as Row });
                    line.Owner = owner;
                    line.Number = KeyWithout(table, line);
                    if (parts.Lines[side].Any(l => TableReading.KeyComparer.Equals(l.Number, line.Number))) return false;
                    parts.Lines[side].Add(line);
                }
            }
            // The numbers can be as they were though other parts have them now: one put in at the top, and the last one deleted.
            foreach (KeyValuePair<string, string> given in table.Renumbered)
            {
                Line then = table.Lines[Before].FirstOrDefault(l => TableReading.KeyComparer.Equals(l.Key, given.Key)), now = table.Lines[Here].FirstOrDefault(l => TableReading.KeyComparer.Equals(l.Key, given.Value));
                if (then != null && now != null && !TableReading.KeyComparer.Equals(then.Number, now.Number)) table.Groups[now.Owner].IsMoved = true;
            }
            foreach (Parts parts in table.Groups.Values)
            {
                foreach (Line line in parts.Lines.SelectMany(l => l))
                {
                    Row row = parts.Rows.FirstOrDefault(r => TableReading.KeyComparer.Equals(r.Number, line.Number));
                    if (row == null) parts.Rows.Add(row = new Row { Id = ++_rows, Number = line.Number });
                    row.Lines[line.Side] = line;
                    line.Row = row;
                }
            }
            return true;
        }

        // What a name in a link's column stands for: a row, or the name itself where no row has it; nothing in a blank cell.
        private object Meant(Table table, KeyLink link, Line line)
        {
            Table target = _tables.First(t => t.Id == link.TargetTableId);
            string name = KeyOf(target, line[table.ColumnOf(link.Header)]);
            if (name.Length == 0) return string.Empty;
            Row row;
            if (target.IsWhole) return TableReading.FoldKey(name);
            if (target.Rows[line.Side].TryGetValue(name, out row)) return row;

            // Here a type can be renamed or deleted while a zone still has its old name. It means that type still, unless this table has zones
            // under the new name too.
            if (target.Rows[Before].TryGetValue(name, out row) && !(line.Side == Here && row.Lines[Here] != null && NamesHere(table, link, target).Contains(row.Lines[Here].Key))) return row;
            return TableReading.FoldKey(name);
        }

        private static HashSet<string> NamesHere(Table table, KeyLink link, Table target)
        {
            HashSet<string> names;
            if (!table.NamesHere.TryGetValue(link, out names))
                table.NamesHere.Add(link, names = new HashSet<string>(table.Lines[Here].Select(l => KeyOf(target, l[table.ColumnOf(link.Header)])), TableReading.KeyComparer));
            return names;
        }

        private bool Same(Table table, int column, Line a, Line b)
        {
            KeyLink link = table.LinkAt(column);
            return link == null ? Alike(a[column], b[column]) : Meant(table, link, a).Equals(Meant(table, link, b));
        }

        // .NET Framework can read a number one bit off from what was written.
        internal static bool Alike(CellValue a, CellValue b) => a.Equals(b) || (a.IsBlank && b.IsBlank) ||
            (a.Kind == CellKind.Number && b.Kind == CellKind.Number && Math.Abs(a.Number - b.Number) <= Math.Abs(b.Number) * 1e-15);

        // The columns in which a line differs from its row in the first version; for a new line, those with something in them.
        private List<int> Changes(Table table, Line line)
        {
            Line was = line.Row?.Lines[Before];
            return Enumerable.Range(0, table.Headers.Count).Where(c => was == null ? !line[c].IsBlank : !Same(table, c, line, was)).ToList();
        }

        // What each side changed, in every row, and what of it was changed in rows that name another.
        private void Find(Table table)
        {
            if (table.IsWhole)
            {
                foreach (int side in new[] { Here, There }) foreach (Line line in Added(table, side)) Mention(table, line, Enumerable.Range(0, table.Headers.Count).Where(c => !line[c].IsBlank));
                return;
            }
            foreach (int side in new[] { Here, There })
            {
                foreach (Line line in table.Lines[side])
                {
                    line.Changed = Changes(table, line);
                    if (line.Changed.Count > 0) Mention(table, line, line.Changed);
                }

                // A part that went is a change of the row it belonged to.
                foreach (Parts parts in table.Groups.Values.Where(p => p.Owner != null))
                    foreach (Line gone in parts.Lines[Before].Where(l => l.Row.Lines[side] == null)) parts.Owner.Named[side].Add(Cell(table, gone, table.ColumnOf(table.Part.Header), side));
            }
        }

        private void Mention(Table table, Line line, IEnumerable<int> changed)
        {
            foreach (KeyLink link in table.Links)
            {
                var row = Meant(table, link, line) as Row;
                if (row != null) row.Named[line.Side].AddRange(changed.Select(c => Cell(table, line, c, line.Side)));
            }
        }

        private JoinCell Cell(Table table, Line line, int column, int side)
        {
            Line here = line.Row?.Lines[Here] ?? (line.Side == Here ? line : null), there = line.Row?.Lines[There] ?? (line.Side == There ? line : null);
            return new JoinCell(table.Id, line.Key, table.Headers[column], here == null ? CellValue.Empty : here[column], there == null ? CellValue.Empty : there[column], side == Here, side == There);
        }

        // Which rows stay, and under which name.
        private void Decide(Table table)
        {
            if (table.IsWhole || table.Part != null) return;
            foreach (Row row in table.All)
            {
                Line here = row.Lines[Here], there = row.Lines[There];
                if (row.Lines[Before] == null || (here != null && there != null)) row.Stays = true;
                else if (here != null) row.Stays = row.IsKept = here.Changed.Count > 0 || row.Named[Here].Count > 0;
                else if (there != null) row.Stays = row.IsKept = there.Changed.Count > 0 || row.Named[There].Count > 0;
                if (row.Stays && table.NameAt >= 0) row.Name = row.IsRenamed && table.IsTakenBack ? (there ?? row.Lines[Before])[table.NameAt] : Taken(table, table.NameAt, row)[table.NameAt];
            }
        }

        // The line whose value stands in a cell: the side's that changed it, and the other program's where both did.
        private Line Taken(Table table, int column, Row row)
        {
            Line here = row.Lines[Here], there = row.Lines[There];
            if (here == null || there == null) return here ?? there;
            return there.Changed.Contains(column) && !Same(table, column, here, there) ? there : here;
        }

        private List<Line> RowLines(Table table)
        {
            List<string> news = table.All.Where(r => r.Lines[Before] == null && r.Lines[Here] == null).Select(r => r.Lines[There].Key).ToList();
            List<Line> order = Ordered(table).Where(r => r.Stays).Select(r => r.Lines[Here] ?? r.Lines[There]).ToList();
            foreach (Line line in order)
            {
                Row row = line.Row;
                Line here = row.Lines[Here], there = row.Lines[There];
                line.Out = Enumerable.Range(0, table.Headers.Count).Select(c => c == table.NameAt ? row.Name : Out(table, c, Taken(table, c, row))).ToArray();
                string key = table.IsKeyless ? string.Empty : KeyOf(table, line.Out);
                if (!table.IsKeyless)
                {
                    if (row.IsKept && there == null) _notes.Add(new JoinNote(JoinNoteKind.KeptGoneThere, table.Id, key, Changes(table, here, Here).Concat(row.Named[Here]).ToList(), news));
                    if (row.IsKept && here == null) _notes.Add(new JoinNote(JoinNoteKind.KeptGoneHere, table.Id, key, Changes(table, there, There).Concat(row.Named[There]).ToList()));
                }
                if (here == null || there == null) continue;
                Compare(table, row, key);
                if (row.Lines[Before] == null) continue;

                // The window's own rename is no change to ask about: the other program's follow it.
                List<JoinCell> mine = Changes(table, here, Here).Where(c => !(row.IsRenamed && IsHeader(c.Header, table.Headers[table.NameAt]))).Concat(row.Named[Here]).ToList(),
                    theirs = Changes(table, there, There).Concat(row.Named[There]).ToList();
                if (mine.Any(c => !theirs.Any(o => IsOne(c, o))) && theirs.Any(c => !mine.Any(o => IsOne(c, o)))) _notes.Add(new JoinNote(JoinNoteKind.ChangedTwice, table.Id, key, mine.Concat(theirs).ToList()));
            }
            return order;
        }

        private static bool IsOne(JoinCell a, JoinCell b) => a.TableId == b.TableId && IsHeader(a.Header, b.Header) && TableReading.KeyComparer.Equals(a.Key, b.Key);

        private IEnumerable<JoinCell> Changes(Table table, Line line, int side) => line.Changed.Select(c => Cell(table, line, c, side));

        // Tells the cells both sides changed.
        private void Compare(Table table, Row row, string key)
        {
            Line here = row.Lines[Here], there = row.Lines[There];
            List<JoinCell> both = here.Changed.Intersect(there.Changed).Where(c => !Same(table, c, here, there))
                .Select(c => new JoinCell(table.Id, here.Key, table.Headers[c], here[c], there[c], true, true)).ToList();
            if (both.Count > 0) _notes.Add(new JoinNote(JoinNoteKind.CellsTaken, table.Id, key, both));
            foreach (string gone in table.GoneHeaders)
            {
                CellValue now = here.Under(gone), was = row.Lines[Before] == null ? CellValue.Empty : row.Lines[Before].Under(gone);
                if (!Alike(now, was)) _notes.Add(new JoinNote(JoinNoteKind.ColumnGone, table.Id, key, new[] { new JoinCell(table.Id, here.Key, gone, now, CellValue.Empty, true, true) }));
            }
        }

        private List<Line> PartLines(Table table)
        {
            var taken = new List<Line>();
            foreach (Parts parts in table.Groups.Values)
            {
                List<Line> before = parts.Lines[Before], here = parts.Lines[Here], there = parts.Lines[There];
                bool isKept = parts.Owner != null && parts.Owner.IsKept, mine = parts.IsMoved || !Numbers(here).SequenceEqual(Numbers(before)), theirs = !Numbers(there).SequenceEqual(Numbers(before));
                int side = isKept ? (parts.Owner.Lines[Here] != null ? Here : There) : theirs ? There : mine ? Here : Before;
                if (side != Before)
                {
                    List<Line> whole = parts.Lines[side], left = parts.Lines[side == Here ? There : Here];
                    taken.AddRange(whole);
                    if (Numbers(left).SequenceEqual(Numbers(whole)) && left.Zip(whole, (a, b) => Enumerable.Range(0, table.Headers.Count).All(c => Same(table, c, a, b))).All(same => same)) continue;
                    List<JoinCell> went = left.SelectMany(l => Changes(table, l, l.Side)).ToList();
                    if (went.Count > 0 || (!isKept && mine && theirs)) _notes.Add(new JoinNote(JoinNoteKind.PartsTaken, table.Id, NameOf(table, whole.Concat(left).First()), went));
                    continue;
                }
                foreach (Line line in here)
                {
                    line.Out = Enumerable.Range(0, table.Headers.Count).Select(c => Out(table, c, Taken(table, c, line.Row))).ToArray();
                    Compare(table, line.Row, KeyOf(table, line.Out));
                }
                taken.AddRange(here);
            }
            var lines = new Dictionary<Row, Line>();
            foreach (Line line in taken) lines.Add(line.Row, line);
            return Ordered(table).Where(lines.ContainsKey).Select(row => lines[row]).ToList();
        }

        private static IEnumerable<string> Numbers(IEnumerable<Line> lines) => lines.Select(l => TableReading.FoldKey(l.Number));

        private string NameOf(Table table, Line line) => KeyOf(_tables.First(t => t.Id == table.Part.TargetTableId), Out(table, table.ColumnOf(table.Part.Header), line));

        // A table whose names do not tell its rows apart: the side that changed it, or the other program's with this window's rows after it.
        private List<Line> WholeLines(Table table)
        {
            List<Line> mine = Added(table, Here), theirs = Added(table, There);
            bool here = mine.Count > 0 || table.Lines[Here].Count != table.Lines[Before].Count, there = theirs.Count > 0 || table.Lines[There].Count != table.Lines[Before].Count;
            if (!there) return table.Lines[Here];
            if (!here) return table.Lines[There];
            HashSet<string> alike = new HashSet<string>(theirs.Select(l => Text(table, l)), StringComparer.Ordinal);
            mine = mine.Where(l => !alike.Contains(Text(table, l))).ToList();
            _notes.Add(new JoinNote(JoinNoteKind.TableTaken, table.Id, null, null, mine.Select(l => l.Key).ToList()));
            return table.Lines[There].Concat(mine).ToList();
        }

        // The lines of a side that the first version does not have, each as often as it has more of it.
        private List<Line> Added(Table table, int side)
        {
            Dictionary<string, int> before = table.Lines[Before].GroupBy(l => Text(table, l), StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
            return table.Lines[side].Where(line =>
            {
                string text = Text(table, line);
                int left;
                if (!before.TryGetValue(text, out left) || left == 0) return true;
                before[text] = left - 1;
                return false;
            }).ToList();
        }

        // All that a line holds, as one text; a link by what it means.
        private string Text(Table table, Line line) => string.Join("\u001F", Enumerable.Range(0, table.Headers.Count).Select(c =>
        {
            CellValue value = line[c];
            KeyLink link = table.LinkAt(c);
            object meant = link == null ? null : Meant(table, link, line);
            return meant != null ? (meant is Row row ? "#" + Number(row.Id) : "=" + meant) : value.IsBlank ? string.Empty : value.Kind + " " + (value.Kind == CellKind.Number ? value.Number.ToString("G15", CultureInfo.InvariantCulture) : value.ToString());
        }));

        private static string Number(int number) => number.ToString(CultureInfo.InvariantCulture);

        private CellValue[] Shown(Line line) => Enumerable.Range(0, line.Table.Headers.Count).Select(c => Out(line.Table, c, line)).ToArray();

        // A cell as the result has it: a link says the name its row has there. A name here that no row has any more stays as it was typed.
        private CellValue Out(Table table, int column, Line line)
        {
            CellValue value = line[column];
            KeyLink link = table.LinkAt(column);
            if (link == null) return value;
            Table target = _tables.First(t => t.Id == link.TargetTableId);
            var row = Meant(table, link, line) as Row;
            if (row == null || !row.Stays) return value;
            string name = KeyOf(target, value);
            if (line.Side == Here && !target.Rows[Here].ContainsKey(name)) return value;
            return TableReading.KeyComparer.Equals(KeyOf(target, row.Name), name) ? value : row.Name;
        }

        // Every row in the other program's order, where that moved what it had, else in this window's. What only the other side has follows what it
        // followed there.
        private static IEnumerable<Row> Ordered(Table table)
        {
            List<Row> before = table.Lines[Before].Select(l => l.Row).ToList(), here = table.Lines[Here].Select(l => l.Row).ToList(), there = table.Lines[There].Select(l => l.Row).ToList();
            bool moved = !before.Where(r => r.Lines[There] != null).SequenceEqual(there.Where(r => r.Lines[Before] != null));
            var order = new LinkedList<Row>(moved ? there : here);
            var at = new Dictionary<Row, LinkedListNode<Row>>();
            for (LinkedListNode<Row> node = order.First; node != null; node = node.Next) at.Add(node.Value, node);
            LinkedListNode<Row> last = null;
            foreach (Row row in moved ? here : there)
            {
                LinkedListNode<Row> own;
                last = at.TryGetValue(row, out own) ? own : last == null ? order.AddFirst(row) : order.AddAfter(last, row);
            }
            return order;
        }

        // What the result has from the other program, against this window's rows under the names they have now.
        private JoinArrival Arrival(Table table, List<CellValue[]> rows)
        {
            List<CellValue[]> mine = table.Lines[Here].Select(l => Shown(l)).ToList();
            int added = 0, changed = 0;
            var left = new Dictionary<string, Queue<CellValue[]>>(TableReading.KeyComparer);
            for (int i = 0; i < mine.Count; i++)
            {
                string key = table.IsKeyless ? Number(i) : KeyOf(table, mine[i]);
                Queue<CellValue[]> same;
                if (!left.TryGetValue(key, out same)) left.Add(key, same = new Queue<CellValue[]>());
                same.Enqueue(mine[i]);
            }
            for (int i = 0; i < rows.Count; i++)
            {
                Queue<CellValue[]> same;
                if (!left.TryGetValue(table.IsKeyless ? Number(i) : KeyOf(table, rows[i]), out same) || same.Count == 0) added++;
                else changed += same.Dequeue().Zip(rows[i], Alike).Count(alike => !alike);
            }
            int deleted = left.Values.Sum(q => q.Count);
            return added + deleted + changed == 0 ? null : new JoinArrival(table.Id, added, deleted, changed);
        }

        private static bool IsHeader(string a, string b) => TableHeaders.Comparer.Equals(TableHeaders.Normalize(a), TableHeaders.Normalize(b));

        private static string KeyOf(Table table, CellValue name) => TableReading.KeyOf(table.Schema, new Dictionary<string, CellValue>(TableHeaders.Comparer) { [table.Schema.KeyHeaders[0]] = name });

        private static string KeyOf(Table table, CellValue[] cells) => TableReading.KeyOf(table.Schema, table.Schema.KeyHeaders.Where(h => table.ColumnOf(h) >= 0).ToDictionary(h => h, h => cells[table.ColumnOf(h)], TableHeaders.Comparer));

        private static string KeyWithout(Table table, Line line) => string.Join("\u001F", table.Schema.KeyHeaders.Where(h => !IsHeader(h, table.Part.Header)).Select(h => line[table.ColumnOf(h)].ToString().Trim()));

        // One row in its three versions.
        private sealed class Row
        {
            internal readonly Line[] Lines = new Line[3];

            // What each side changed in the rows that name this one.
            internal readonly List<JoinCell>[] Named = { null, new List<JoinCell>(), new List<JoinCell>() };

            internal int Id;
            internal bool IsRenamed, Stays, IsKept;
            internal CellValue Name;
            internal string Number;
        }

        // The parts of one row in one table, or those under a name no row has.
        private sealed class Parts
        {
            internal readonly List<Line>[] Lines = { new List<Line>(), new List<Line>(), new List<Line>() };
            internal readonly List<Row> Rows = new List<Row>();
            internal Row Owner;

            // This window gave one of them another number.
            internal bool IsMoved;
        }

        private sealed class Line
        {
            private readonly IReadOnlyList<CellValue> _cells;
            private readonly int[] _at;

            internal Line(Table table, int side, IReadOnlyList<CellValue> cells, int[] at)
            {
                Table = table;
                Side = side;
                _cells = cells;
                _at = at;
                Key = table.IsKeyless ? string.Empty : KeyOf(table, Enumerable.Range(0, at.Length).Select(c => this[c]).ToArray());
            }

            internal Table Table { get; }

            internal int Side { get; }

            internal string Key { get; set; }

            internal CellValue this[int column] => _at[column] < 0 ? CellValue.Empty : _cells[_at[column]];

            internal Row Row;
            internal object Owner;
            internal string Number;
            internal List<int> Changed;
            internal CellValue[] Out;

            internal CellValue Under(string header)
            {
                int column = Table.ContentOf(Side).Headers.ToList().FindIndex(h => IsHeader(h, header));
                return column < 0 ? CellValue.Empty : _cells[column];
            }
        }

        private sealed class Table
        {
            private readonly TableContent[] _contents;
            private readonly Dictionary<string, int> _columnOf = new Dictionary<string, int>(TableHeaders.Comparer);
            private readonly KeyLink[] _linkAt;

            internal Table(TableSchema schema, List<KeyLink> links, IReadOnlyDictionary<string, string> renamed, TableContent before, TableContent here, TableContent there)
            {
                Schema = schema;
                IsGone = there == null;
                _contents = new[] { before, here, there ?? before };
                Headers = _contents[There].Headers;
                for (int c = Headers.Count - 1; c >= 0; c--) _columnOf[TableHeaders.Normalize(Headers[c])] = c;
                Links = links.Where(l => ColumnOf(l.Header) >= 0).ToList();
                _linkAt = Enumerable.Range(0, Headers.Count).Select(c => Links.FirstOrDefault(l => ColumnOf(l.Header) == c)).ToArray();
                IsKeyless = schema.KeyHeaders.Count == 0;
                NameAt = schema.KeyHeaders.Count == 1 ? ColumnOf(schema.KeyHeaders[0]) : -1;
                Part = Links.FirstOrDefault(l => schema.KeyHeaders.Count > 1 && schema.KeyHeaders.Any(k => IsHeader(k, l.Header)));
                Renamed = schema.KeyHeaders.Count == 1 ? renamed : new Dictionary<string, string>();
                Renumbered = Part != null ? renamed : new Dictionary<string, string>();
                NameBefore = Renamed.ToDictionary(r => r.Value, r => r.Key, TableReading.KeyComparer);
                GoneHeaders = here.Headers.Where(h => h.Trim().Length > 0 && !Headers.Any(o => IsHeader(o, h))).ToList();
                Lines = Enumerable.Range(0, 3).Select(side =>
                {
                    int[] at = Columns(_contents[side].Headers);
                    List<Line> lines = _contents[side].Rows.Where(r => r.Any(c => !c.IsBlank)).Select(r => new Line(this, side, r, at)).ToList();
                    if (IsKeyless) for (int i = 0; i < lines.Count; i++) lines[i].Key = Number(i);
                    return lines;
                }).ToArray();
            }

            internal string Id => Schema.TableId;

            internal TableSchema Schema { get; }

            internal List<KeyLink> Links { get; }

            /// <summary>The link in its key: its rows are parts of the row that one names.</summary>
            internal KeyLink Part { get; }

            internal bool IsKeyless { get; }

            /// <summary>The column that names a row, where one does alone; -1 otherwise.</summary>
            internal int NameAt { get; }

            internal bool IsGone { get; }

            internal IReadOnlyList<string> Headers { get; }

            internal IReadOnlyList<string> GoneHeaders { get; }

            internal List<Line>[] Lines { get; }

            internal IReadOnlyDictionary<string, string> Renamed { get; }

            internal IReadOnlyDictionary<string, string> Renumbered { get; }

            internal Dictionary<string, string> NameBefore { get; }

            internal readonly List<Row> All = new List<Row>();
            internal readonly Dictionary<string, Row>[] Rows = Enumerable.Range(0, 3).Select(_ => new Dictionary<string, Row>(TableReading.KeyComparer)).ToArray();
            internal readonly Dictionary<object, Parts> Groups = new Dictionary<object, Parts>();
            internal readonly Dictionary<KeyLink, HashSet<string>> NamesHere = new Dictionary<KeyLink, HashSet<string>>();
            internal bool IsWhole, IsTakenBack;

            internal TableContent ContentOf(int side) => _contents[side];

            internal bool HasNames() => Schema.KeyHeaders.All(h => ColumnOf(h) >= 0) && Lines.All(lines => lines.All(l => l.Key.Length > 0) && lines.Select(l => l.Key).Distinct(TableReading.KeyComparer).Count() == lines.Count);

            /// <summary>The first column under this header, or -1.</summary>
            internal int ColumnOf(string header)
            {
                int column;
                return _columnOf.TryGetValue(TableHeaders.Normalize(header), out column) ? column : -1;
            }

            internal KeyLink LinkAt(int column) => _linkAt[column];

            // Where each of its columns is in a version: by its header, and by its turn among those of one header.
            private int[] Columns(IReadOnlyList<string> headers)
            {
                return Headers.Select((header, column) =>
                {
                    int nth = Headers.Take(column).Count(h => IsHeader(h, header));
                    return Enumerable.Range(0, headers.Count).Where(c => IsHeader(headers[c], header)).Skip(nth).DefaultIfEmpty(-1).First();
                }).ToArray();
            }

            // The rows as a table. Where they are just what one side has, it is that side's own, with the blank rows between.
            internal TableContent Result(List<CellValue[]> rows)
            {
                foreach (int side in new[] { Here, There })
                    if (_contents[side].Headers.SequenceEqual(Headers, StringComparer.Ordinal) && Lines[side].Count == rows.Count &&
                        Lines[side].Zip(rows, (line, row) => row.Select((cell, c) => cell.Equals(line[c])).All(same => same)).All(same => same)) return _contents[side];
                return new TableContent(Id, _contents[There].ExcelName, _contents[There].HeaderRow, Headers, rows);
            }
        }
    }
}
