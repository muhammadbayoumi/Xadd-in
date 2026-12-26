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

        // Tables whose names do not tell their rows apart, and those whose renames here are taken back. Found on the way: it then starts again.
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

        // Null where two rows of a table would end with one name: what to do about it is in the two sets by then.
        private Joined Run()
        {
            foreach (Table table in _tables.Where(t => t.Part == null)) Tie(table);
            foreach (Table table in _tables.Where(t => t.Part != null)) Group(table);
            foreach (Table table in _tables) Find(table);
            foreach (Table table in _tables) Decide(table);

            var results = new List<TableContent>();
            var arrivals = new List<JoinArrival>();
            foreach (Table table in _tables)
            {
                if (table.IsGone) _notes.Add(new JoinNote(JoinNoteKind.TableGone, table.Id, null));
                List<Line> lines = table.Taken ?? (table.Part == null ? RowLines(table) : PartLines(table));
                foreach (Line line in lines) line.Out = line.Out ?? Shown(line);
                if (!table.IsWhole && !table.IsGone && lines.GroupBy(l => KeyOf(table, l.Out), TableReading.KeyComparer).Any(g => g.Count() > 1))
                {
                    if (!table.HasRenames || !_takenBack.Add(table.Id)) _whole.Add(table.Id);
                    return null;
                }
                foreach (Line line in table.Lines[Here].Where(l => l.Gone.Count > 0)) _notes.Add(new JoinNote(JoinNoteKind.ColumnGone, table.Id, KeyOf(table, Shown(line)), line.Gone));
                JoinArrival arrival = Arrival(table, lines);
                if (arrival != null) arrivals.Add(arrival);
                results.Add(table.Result(lines.Select(l => l.Out).ToList()));
            }
            return new Joined(results, _notes.Where(IsNews).ToList(), arrivals);
        }

        // Whether a note still tells something beside the others. A row changed twice does so only where one side changed the row itself or its
        // parts: two people who change piles of one type change no type. And its parts tell for themselves where they were taken whole.
        private bool IsNews(JoinNote note)
        {
            if (note.Kind != JoinNoteKind.ChangedTwice) return true;
            Table table = _tables.First(t => t.Id == note.TableId);
            List<JoinCell> left = note.Cells.Where(c => !_notes.Any(n => n.Kind == JoinNoteKind.PartsTaken && n.TableId == c.TableId && TableReading.KeyComparer.Equals(n.Key, note.Key))).ToList();
            return left.Any(c => c.TableId == table.Id || IsPart(c.TableId, table)) && left.Any(c => c.ChangedHere) && left.Any(c => c.ChangedThere);
        }

        private bool IsPart(string tableId, Table of) => _tables.Any(t => t.Id == tableId && t.Part?.TargetTableId == of.Id);

        // Which row here and which there is which row of the first version. A line whose name is blank or repeated is tied to none.
        private void Tie(Table table)
        {
            table.IsWhole = _whole.Contains(table.Id) || !table.HasNames();
            Dictionary<string, Row> before = table.Rows[Before], here = table.Rows[Here], there = table.Rows[There];
            for (int side = Before; side <= There; side++)
            {
                HashSet<string> own = table.OwnNames(side);
                foreach (Line line in table.Lines[side])
                {
                    // Here, a name a row was given is that row's, and a name a row gave up is a new row's.
                    Row row = null;
                    string then;
                    if (own.Contains(line.Key))
                    {
                        if (side == Here && table.NameBefore.TryGetValue(line.Key, out then)) before.TryGetValue(then, out row);
                        else if (side == There || (side == Here && !table.Renamed.ContainsKey(line.Key))) before.TryGetValue(line.Key, out row);
                    }
                    if (row == null) table.All.Add(row = new Row { Id = ++_rows });
                    row.Lines[side] = line;
                    line.Row = row;
                    if (own.Contains(line.Key)) table.Rows[side].Add(line.Key, row);
                }
            }

            // A row that is new on both sides under one name is one row.
            foreach (Row mine in here.Values.Where(r => r.Lines[Before] == null).ToList())
            {
                Row theirs;
                string name = mine.Lines[Here].Key;
                if (!there.TryGetValue(name, out theirs) || theirs.Lines[Before] != null) continue;
                mine.Lines[There] = theirs.Lines[There];
                mine.Lines[There].Row = mine;
                there[name] = mine;
                table.All.Remove(theirs);
            }

            List<Row> renames = here.Values.Where(r => r.Lines[Before] != null && !TableReading.KeyComparer.Equals(r.Lines[Before].Key, r.Lines[Here].Key)).ToList();
            foreach (Row row in renames) row.IsRenamed = true;
            table.HasRenames = renames.Count > 0;

            // The names changed there too: one of the old ones is gone, or a new one is used for something else. Where a row there has the new name, two
            // rows end with one name, and Run comes back here.
            table.IsTakenBack = table.HasRenames && (_takenBack.Contains(table.Id) || (!table.IsGone && renames.Any(r => !table.HasName(There, r.Lines[Before].Key))) || IsGivenThere(table, renames));
            if (!table.IsTakenBack) return;
            _takenBack.Add(table.Id);
            _notes.Add(new JoinNote(JoinNoteKind.NamesTakenBack, table.Id, null, renames.SelectMany(r => table.KeyAt.Where(c => !Alike(r.Lines[Here][c], r.Lines[Before][c]))
                .Select(c => new JoinCell(table.Id, r.Lines[Here].Key, table.Headers[c], r.Lines[Here][c], r.Lines[Before][c], true, false, r.Id))).ToList(), renames.Select(r => r.Lines[Here].Key).ToList()));
        }

        // Whether the other program's rows use one of the new names, though no row there has it. One that used it from the first is no news.
        private bool IsGivenThere(Table target, List<Row> renames)
        {
            var free = new HashSet<string>(renames.Select(r => r.Lines[Here].Key).Where(n => !target.HasName(There, n)), TableReading.KeyComparer);
            return free.Count > 0 && _tables.Any(table => table.Links.Where(l => l.TargetTableId == target.Id).Any(link => table.Lines[There].Any(line =>
                free.Contains(NameIn(target, table, link, line)) && !table.Lines[Before].Any(was => TableReading.KeyComparer.Equals(was.Key, line.Key) && TableReading.KeyComparer.Equals(NameIn(target, table, link, was), NameIn(target, table, link, line))))));
        }

        // The parts of each row, such as a type's zones, by the row they belong to.
        private void Group(Table table)
        {
            table.IsWhole = _whole.Contains(table.Id) || !table.HasNames();
            foreach (Line line in table.Lines.SelectMany(l => l))
            {
                object owner = Meant(table, table.Part, line);
                Parts parts;
                if (!table.Groups.TryGetValue(owner, out parts)) table.Groups.Add(owner, parts = new Parts { Owner = owner as Row });
                line.Owner = parts;
                line.Number = KeyWithout(table, line);
                parts.Lines[line.Side].Add(line);
            }
            foreach (Parts parts in table.Groups.Values)
            {
                foreach (Line line in parts.Lines.SelectMany(l => l))
                {
                    Row row = table.IsWhole ? null : parts.Rows.FirstOrDefault(r => TableReading.KeyComparer.Equals(r.Number, line.Number));
                    if (row == null) parts.Rows.Add(row = new Row { Id = ++_rows, Number = line.Number });
                    row.Lines[line.Side] = line;
                    line.Row = row;
                }
            }

            // The numbers can be as they were though other parts have them now: one put in at the top, and the last one deleted.
            foreach (KeyValuePair<string, string> given in table.Renumbered)
            {
                Line then = table.Lines[Before].FirstOrDefault(l => TableReading.KeyComparer.Equals(l.Key, given.Key)), now = table.Lines[Here].FirstOrDefault(l => TableReading.KeyComparer.Equals(l.Key, given.Value));
                if (then != null && now != null && (then.Owner != now.Owner || !TableReading.KeyComparer.Equals(then.Number, now.Number))) then.Owner.IsMoved = now.Owner.IsMoved = true;
            }
        }

        private Table Target(KeyLink link) => _tables.First(t => t.Id == link.TargetTableId);

        private static string NameIn(Table target, Table table, KeyLink link, Line line) => KeyOf(target, line[table.ColumnOf(link.Header)]);

        // What a name in a link's column stands for: a row, or the name itself where no row has it for its own; nothing in a blank cell.
        private object Meant(Table table, KeyLink link, Line line)
        {
            Table target = Target(link);
            string name = NameIn(target, table, link, line);
            if (name.Length == 0) return string.Empty;
            Row row;
            if (target.Rows[line.Side].TryGetValue(name, out row)) return row;

            // Here a type can be renamed or deleted while a zone still has its old name. It means that type still, unless zones of the same numbers
            // stand under the new name too. There, a type can be gone and named all the same.
            if (!target.HasName(line.Side, name) && target.Rows[Before].TryGetValue(name, out row) && !(link == table.Part && line.Side == Here && row.Lines[Here] != null && IsApart(table, target, row))) return row;
            return TableReading.FoldKey(name);
        }

        // Whether the parts here under a row's old name and those under its new one have a number in common.
        private static bool IsApart(Table table, Table target, Row row)
        {
            bool apart;
            if (table.Apart.TryGetValue(row, out apart)) return apart;
            HashSet<string> Numbers(string name) => new HashSet<string>(table.Lines[Here].Where(l => TableReading.KeyComparer.Equals(NameIn(target, table, table.Part, l), name)).Select(l => TableReading.FoldKey(KeyWithout(table, l))), StringComparer.Ordinal);
            table.Apart.Add(row, apart = Numbers(row.Lines[Before].Key).Overlaps(Numbers(row.Lines[Here].Key)));
            return apart;
        }

        // Whether the two sides have the same in a cell. Of a link that is the row it means, and the name only where no row has it.
        private bool Same(Table table, int column, Line here, Line there)
        {
            KeyLink link = table.LinkAt(column);
            if (link == null) return Alike(here[column], there[column]);
            object one = Meant(table, link, here), other = Meant(table, link, there);
            return one.Equals(other) || (!(one is Row && other is Row) && IsOneName(table, link, here, there));
        }

        // Whether nobody typed in a cell since the first version. A name that stands as it was is no change, though its type was renamed, came or
        // went meanwhile; nor is the new name of a type that was renamed here.
        private bool IsUntouched(Table table, int column, Line line, Line was)
        {
            KeyLink link = table.LinkAt(column);
            return link == null ? Alike(line[column], was[column]) : IsOneName(table, link, line, was) || Meant(table, link, line).Equals(Meant(table, link, was));
        }

        private bool IsOneName(Table table, KeyLink link, Line a, Line b) => TableReading.KeyComparer.Equals(NameIn(Target(link), table, link, a), NameIn(Target(link), table, link, b));

        // .NET Framework can read a number one bit off from what was written.
        internal static bool Alike(CellValue a, CellValue b) => a.Equals(b) || (a.IsBlank && b.IsBlank) ||
            (a.Kind == CellKind.Number && b.Kind == CellKind.Number && Math.Abs(a.Number - b.Number) <= Math.Abs(b.Number) * 1e-15);

        // What each side changed, in every row, and what of it was changed in rows that name another.
        private void Find(Table table)
        {
            foreach (int side in new[] { Here, There })
            {
                HashSet<Line> added = table.IsWhole ? new HashSet<Line>(Added(table, side)) : null;

                // Where names do not tell the rows apart, a line is an old one where all it holds is, the columns that are gone there included.
                Dictionary<string, int> old = table.IsWhole && side == Here && table.GoneHere.Count > 0 ? Counted(table.Lines[Before].Select(l => Text(l) + Under(table, l, c => c.Before))) : null;
                foreach (Line line in table.Lines[side])
                {
                    Line was = line.Row.Lines[Before];

                    // The columns in which it differs from its row in the first version; for a new line, those with something in them.
                    line.Changed = added != null && !added.Contains(line) ? new List<int>()
                        : Enumerable.Range(0, table.Headers.Count).Where(c => was == null ? !line[c].IsBlank : !IsUntouched(table, c, line, was)).ToList();
                    if (side == Here && (old == null || !TakeOne(old, Text(line) + Under(table, line, c => c.Here)))) line.Gone = table.GoneHere.Where(c => !Alike(line.Own(c.Here), was == null ? CellValue.Empty : was.Own(c.Before)))
                        .Select(c => new JoinCell(table.Id, line.Key, c.Header, line.Own(c.Here), CellValue.Empty, true, true, line.Row.Id)).ToList();
                    IEnumerable<JoinCell> cells = Changes(line).Concat(line.Gone);
                    foreach (KeyLink link in table.Links) (Meant(table, link, line) as Row)?.Named[side].AddRange(cells);
                }

                // A part that went, or that was moved, is a change of the row it belonged to.
                foreach (Parts parts in table.Groups.Values.Where(p => p.Owner != null && !table.IsWhole && !(table.IsGone && side == There)))
                {
                    parts.Owner.Named[side].AddRange(parts.Lines[Before].Where(l => l.Row.Lines[side] == null).Select(l => Cell(l, table.ColumnOf(table.Part.Header), side)));
                    if (parts.IsOther(side)) parts.Owner.HasMoved[side] = true;
                }
            }
        }

        private static string Under(Table table, Line line, Func<(string Header, int Here, int Before), int> at) => string.Concat(table.GoneHere.Select(c => "\u001F" + line.Own(at(c))));

        private static JoinCell Cell(Line line, int column, int side)
        {
            Line here = line.Row.Lines[Here], there = line.Row.Lines[There];
            return new JoinCell(line.Table.Id, line.Key, line.Table.Headers[column], here == null ? CellValue.Empty : here[column], there == null ? CellValue.Empty : there[column], side == Here, side == There, line.Row.Id);
        }

        private static IEnumerable<JoinCell> Changes(Line line) => line.Changed.Select(c => Cell(line, c, line.Side));

        // Which rows stay, and under which name; of a table taken whole, which lines.
        private void Decide(Table table)
        {
            if (table.IsGone) table.Taken = table.Lines[Here];
            else if (table.IsWhole) table.Taken = Whole(table);
            if (table.Taken != null)
            {
                foreach (Line line in table.Taken) line.IsTaken = true;
                return;
            }
            if (table.Part != null) return;
            foreach (Row row in table.All)
            {
                Line here = row.Lines[Here], there = row.Lines[There];
                if (row.Lines[Before] == null || (here != null && there != null)) row.Stays = true;
                else if (here != null || there != null) row.Stays = row.IsKept = IsTouched(row, here != null ? Here : There);
                if (row.Stays) row.Keys = table.KeyAt.Select(c => !row.IsRenamed ? Taken(table, c, row)[c] : table.IsTakenBack ? (there ?? row.Lines[Before])[c] : here[c]).ToArray();
            }
        }

        private static bool IsTouched(Row row, int side) => row.Lines[side].Changed.Count > 0 || row.Lines[side].Gone.Count > 0 || row.Named[side].Count > 0 || row.HasMoved[side];

        // The line whose value stands in a cell: the side's that changed it, and the other program's where both did.
        private Line Taken(Table table, int column, Row row)
        {
            Line here = row.Lines[Here], there = row.Lines[There];
            if (here == null || there == null) return here ?? there;
            return there.Changed.Contains(column) && (!here.Changed.Contains(column) || !Same(table, column, here, there)) ? there : here;
        }

        private List<Line> RowLines(Table table)
        {
            List<string> news = table.All.Where(r => r.Lines[Before] == null && r.Lines[Here] == null).Select(r => r.Lines[There].Key).ToList();
            List<Line> order = Ordered(table).Where(r => r.Stays).Select(r => r.Lines[Here] ?? r.Lines[There]).ToList();
            foreach (Line line in order)
            {
                Row row = line.Row;
                Line here = row.Lines[Here], there = row.Lines[There];
                line.Out = Enumerable.Range(0, table.Headers.Count).Select(c => Array.IndexOf(table.KeyAt, c) >= 0 ? row.Keys[Array.IndexOf(table.KeyAt, c)] : Out(c, Taken(table, c, row))).ToArray();
                string key = KeyOf(table, line.Out);
                if (row.IsKept) _notes.Add(new JoinNote(there == null ? JoinNoteKind.KeptGoneThere : JoinNoteKind.KeptGoneHere, table.Id, key, Changes(line).Concat(row.Named[line.Side]).ToList(), there == null ? news : null));
                if (here == null || there == null) continue;
                Compare(table, row, key);
                if (row.Lines[Before] == null) continue;

                // The window's own rename is no change to ask about: the other program's follow it.
                List<JoinCell> mine = Changes(here).Where(c => !(row.IsRenamed && table.IsKey(c.Header))).Concat(row.Named[Here]).ToList(), theirs = Changes(there).Concat(row.Named[There]).ToList();


                // A pile that both gave this type is no less a change of it: there, another type can have the name by now.
                if (mine.Any(c => c.TableId != table.Id && !IsPart(c.TableId, table) || !theirs.Any(c.IsOf)) && theirs.Any(c => c.TableId != table.Id && !IsPart(c.TableId, table) || !mine.Any(c.IsOf))) _notes.Add(new JoinNote(JoinNoteKind.ChangedTwice, table.Id, key, mine.Concat(theirs).ToList()));
            }
            return order;
        }

        // Tells the cells both sides changed. A name given here stands, whatever its letters became there.
        private void Compare(Table table, Row row, string key)
        {
            Line here = row.Lines[Here], there = row.Lines[There];
            List<JoinCell> both = here.Changed.Intersect(there.Changed).Where(c => !Same(table, c, here, there) && !(row.IsRenamed && table.IsKey(table.Headers[c])))
                .Select(c => new JoinCell(table.Id, here.Key, table.Headers[c], here[c], there[c], true, true, row.Id)).ToList();
            if (both.Count > 0) _notes.Add(new JoinNote(JoinNoteKind.CellsTaken, table.Id, key, both));
        }

        private List<Line> PartLines(Table table)
        {
            var taken = new Dictionary<Row, Line>();
            foreach (Parts parts in table.Groups.Values)
            {
                bool isKept = parts.Owner != null && parts.Owner.IsKept, mine = parts.IsOther(Here), theirs = parts.IsOther(There);
                int side = isKept ? (parts.Owner.Lines[Here] != null ? Here : There) : theirs ? There : mine ? Here : Before;
                parts.Result = parts.Lines[side == There ? There : Here];
                foreach (Line line in parts.Result) taken.Add(line.Row, line);
                if (side == Before)
                {
                    foreach (Line line in parts.Result)
                    {
                        line.Out = Enumerable.Range(0, table.Headers.Count).Select(c => Out(c, Taken(table, c, line.Row))).ToArray();
                        Compare(table, line.Row, KeyOf(table, line.Out));
                    }
                    continue;
                }
                List<Line> left = parts.Lines[side == Here ? There : Here];
                if (left.Count == parts.Result.Count && left.Zip(parts.Result, (a, b) => a.Row == b.Row && Enumerable.Range(0, table.Headers.Count).All(c => Same(table, c, a, b))).All(same => same)) continue;

                // Only what was typed: a zone as it was before, under another number, is none of it.
                List<JoinCell> went = left.Where(l => !parts.Lines[Before].Any(b => Enumerable.Range(0, table.Headers.Count).All(c => table.IsKey(table.Headers[c]) || Alike(l[c], b[c])))).SelectMany(Changes).ToList();
                if (went.Count > 0 || (!isKept && mine && theirs))
                    _notes.Add(new JoinNote(JoinNoteKind.PartsTaken, table.Id, KeyOf(Target(table.Part), Out(table.ColumnOf(table.Part.Header), parts.Result.Concat(left).First())), went));
            }

            // Where each stands is the table's; which of a row's parts comes first is its side's.
            List<Line> order = Ordered(table).Where(taken.ContainsKey).Select(row => taken[row]).ToList();
            var next = new Dictionary<Parts, int>();
            for (int i = 0; i < order.Count; i++)
            {
                Parts parts = order[i].Owner;
                int at;
                next.TryGetValue(parts, out at);
                order[i] = parts.Result[at];
                next[parts] = at + 1;
            }
            return order;
        }

        // A table whose names do not tell its rows apart: the side that changed it, or the other program's with this window's rows after it.
        private List<Line> Whole(Table table)
        {
            List<string> before = Texts(table, Before), here = Texts(table, Here), there = Texts(table, There);
            if (there.SequenceEqual(before)) return table.Lines[Here];
            if (here.SequenceEqual(before) || here.SequenceEqual(there)) return table.Lines[There];
            Dictionary<string, int> theirs = Counted(Added(table, There).Select(l => Text(l)));
            List<Line> mine = Added(table, Here).Where(l => !TakeOne(theirs, Text(l))).ToList();
            _notes.Add(new JoinNote(JoinNoteKind.TableTaken, table.Id, null, null, mine.Select(l => KeyOf(table, Shown(l))).ToList()));
            return table.Lines[There].Concat(mine).ToList();
        }

        // The lines of a side that the first version does not have, each as often as it has more of it.
        private List<Line> Added(Table table, int side)
        {
            Dictionary<string, int> before = Counted(Texts(table, Before));
            return table.Lines[side].Where(line => !TakeOne(before, Text(line))).ToList();
        }

        private static Dictionary<string, int> Counted(IEnumerable<string> texts) => texts.GroupBy(t => t, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);

        private static bool TakeOne(Dictionary<string, int> left, string text)
        {
            int count;
            if (!left.TryGetValue(text, out count) || count == 0) return false;
            left[text] = count - 1;
            return true;
        }

        private List<string> Texts(Table table, int side) => table.Lines[side].Select(l => Text(l)).ToList();

        // All that a line holds, as one text; a link by what it means, and a name that is taken back as it was.
        private string Text(Line line) => string.Join("\u001F", Enumerable.Range(0, line.Table.Headers.Count).Select(c =>
        {
            CellValue value = Name(c, line);
            KeyLink link = line.Table.LinkAt(c);
            object meant = link == null ? null : Meant(line.Table, link, line);
            return meant != null ? (meant is Row row ? "#" + Number(row.Id) : "=" + meant) : value.IsBlank ? string.Empty : value.Kind + " " + (value.Kind == CellKind.Number ? value.Number.ToString("G15", CultureInfo.InvariantCulture) : value.ToString());
        }));

        private static string Number(int number) => number.ToString(CultureInfo.InvariantCulture);

        private CellValue[] Shown(Line line) => Enumerable.Range(0, line.Table.Headers.Count).Select(c => Out(c, line)).ToArray();

        // A line's own cell, where a rename taken back has its old name again.
        private static CellValue Name(int column, Line line) =>
            line.Side == Here && line.Table.IsTakenBack && line.Row.IsRenamed && Array.IndexOf(line.Table.KeyAt, column) >= 0 ? (line.Row.Lines[There] ?? line.Row.Lines[Before])[column] : line[column];

        // A cell as the result has it: a link says the name its row has there. A name here that no row has any more, or that stood there from the
        // first, stays as it is.
        private CellValue Out(int column, Line line)
        {
            KeyLink link = line.Table.LinkAt(column);
            if (link == null) return Name(column, line);
            Table target = Target(link);
            var row = Meant(line.Table, link, line) as Row;
            string name = NameIn(target, line.Table, link, line);
            Line was = line.Row.Lines[Before];
            if (row == null || (line.Side == Here && (!target.Rows[Here].ContainsKey(name) || (was != null && IsOneName(line.Table, link, line, was))))) return line[column];
            CellValue? now = row.Stays ? row.Keys[0] : new[] { row.Lines[line.Side], row.Lines[line.Side == Here ? There : Here] }.Where(l => l != null && l.IsTaken).Select(l => (CellValue?)Name(target.KeyAt[0], l)).FirstOrDefault();
            return now == null || TableReading.KeyComparer.Equals(KeyOf(target, now.Value), name) ? line[column] : now.Value;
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

        // What the result has from the other program: against this window's own rows, or by their names where those do not tell them apart.
        private JoinArrival Arrival(Table table, List<Line> lines)
        {
            int Differ(CellValue[] a, CellValue[] b) => a.Zip(b, Alike).Count(alike => !alike);
            int added = 0, changed = 0, deleted;
            if (!table.IsWhole)
            {
                foreach (Line line in lines)
                {
                    if (line.Row.Lines[Here] == null) added++;
                    else changed += Differ(line.Out, Shown(line.Row.Lines[Here]));
                }
                deleted = table.Lines[Here].Count + added - lines.Count;
            }
            else
            {
                var left = table.Lines[Here].Select(Shown).GroupBy(r => KeyOf(table, r), TableReading.KeyComparer).ToDictionary(g => g.Key, g => new Queue<CellValue[]>(g), TableReading.KeyComparer);
                foreach (Line line in lines)
                {
                    Queue<CellValue[]> same;
                    if (left.TryGetValue(KeyOf(table, line.Out), out same) && same.Count > 0) changed += Differ(line.Out, same.Dequeue());
                    else added++;
                }
                deleted = left.Values.Sum(q => q.Count);
            }
            return added + deleted + changed == 0 ? null : new JoinArrival(table.Id, added, deleted, changed);
        }

        private static bool IsHeader(string a, string b) => TableHeaders.Comparer.Equals(TableHeaders.Normalize(a), TableHeaders.Normalize(b));

        private static string KeyOf(Table table, CellValue name) => TableReading.KeyOf(table.Schema, new Dictionary<string, CellValue>(TableHeaders.Comparer) { [table.Schema.KeyHeaders[0]] = name });

        private static string KeyOf(Table table, CellValue[] cells) =>
            table.KeyAt.Length == 0 ? string.Empty : TableReading.KeyOf(table.Schema, table.KeyAt.ToDictionary(c => TableHeaders.Normalize(table.Headers[c]), c => cells[c], TableHeaders.Comparer));

        private static string KeyWithout(Table table, Line line) => string.Join("\u001F", table.Schema.KeyHeaders.Where(h => !IsHeader(h, table.Part.Header) && table.ColumnOf(h) >= 0).Select(h => line[table.ColumnOf(h)].ToString().Trim()));

        // One row in its three versions.
        private sealed class Row
        {
            internal readonly Line[] Lines = new Line[3];

            // What each side changed in the rows that name this one, and whether it only moved some of them.
            internal readonly List<JoinCell>[] Named = { null, new List<JoinCell>(), new List<JoinCell>() };
            internal readonly bool[] HasMoved = new bool[3];

            internal int Id;
            internal bool IsRenamed, Stays, IsKept;

            // Its name in the result, a cell for each column of the key.
            internal CellValue[] Keys;
            internal string Number;
        }

        // The parts of one row in one table, or those under a name no row has.
        private sealed class Parts
        {
            internal readonly List<Line>[] Lines = { new List<Line>(), new List<Line>(), new List<Line>() };
            internal readonly List<Row> Rows = new List<Row>();
            internal List<Line> Result;
            internal Row Owner;

            // This window gave one of them another number.
            internal bool IsMoved;

            /// <summary>Whether a side changed which of them there are, or their order.</summary>
            internal bool IsOther(int side) => (side == Here && IsMoved) || !Lines[side].Select(l => TableReading.FoldKey(l.Number)).SequenceEqual(Lines[Before].Select(l => TableReading.FoldKey(l.Number)));
        }

        private sealed class Line
        {
            private static readonly List<JoinCell> None = new List<JoinCell>();
            private readonly IReadOnlyList<CellValue> _cells;
            private readonly int[] _at;

            internal Line(Table table, int side, IReadOnlyList<CellValue> cells, int[] at)
            {
                Table = table;
                Side = side;
                _cells = cells;
                _at = at;
                Key = KeyOf(table, Enumerable.Range(0, at.Length).Select(c => this[c]).ToArray());
            }

            internal Table Table { get; }

            internal int Side { get; }

            internal string Key { get; set; }

            internal CellValue this[int column] => _at[column] < 0 ? CellValue.Empty : _cells[_at[column]];

            /// <summary>A cell by its place on its own side.</summary>
            internal CellValue Own(int column) => column < 0 ? CellValue.Empty : _cells[column];

            internal Row Row;
            internal Parts Owner;
            internal string Number;
            internal List<int> Changed;

            // What was typed here under columns that are gone there.
            internal List<JoinCell> Gone = None;
            internal bool IsTaken;
            internal CellValue[] Out;
        }

        private sealed class Table
        {
            private readonly TableContent[] _contents;
            private readonly Dictionary<string, int> _columnOf = new Dictionary<string, int>(TableHeaders.Comparer);
            private readonly KeyLink[] _linkAt;
            private readonly HashSet<string>[] _names;

            internal Table(TableSchema schema, List<KeyLink> links, IReadOnlyDictionary<string, string> renamed, TableContent before, TableContent here, TableContent there)
            {
                Schema = schema;
                IsGone = there == null;

                // A table that is gone there has no row there, and the columns it has here.
                _contents = new[] { before, here, there ?? new TableContent(here.TableId, here.ExcelName, here.HeaderRow, here.Headers, new CellValue[0][]) };
                Headers = _contents[There].Headers;
                for (int c = Headers.Count - 1; c >= 0; c--) _columnOf[TableHeaders.Normalize(Headers[c])] = c;
                Links = links.Where(l => ColumnOf(l.Header) >= 0).ToList();
                _linkAt = Enumerable.Range(0, Headers.Count).Select(c => Links.FirstOrDefault(l => ColumnOf(l.Header) == c)).ToArray();
                KeyAt = schema.KeyHeaders.Select(ColumnOf).Where(c => c >= 0).ToArray();
                Part = schema.KeyHeaders.Count < 2 ? null : Links.FirstOrDefault(l => schema.KeyHeaders.Any(k => IsHeader(k, l.Header)));
                Renamed = Part == null ? renamed : new Dictionary<string, string>();
                Renumbered = Part != null ? renamed : new Dictionary<string, string>();
                NameBefore = Renamed.ToDictionary(r => r.Value, r => r.Key, TableReading.KeyComparer);

                int[] hereAt = Columns(here.Headers, Headers), beforeAt = Columns(before.Headers, here.Headers);
                GoneHere = Enumerable.Range(0, here.Headers.Count).Where(c => !hereAt.Contains(c)).Select(c => (here.Headers[c], c, beforeAt[c])).ToList();
                Lines = Enumerable.Range(0, 3).Select(side =>
                {
                    int[] at = Columns(_contents[side].Headers, Headers);
                    List<Line> lines = _contents[side].Rows.Where(r => r.Any(c => !c.IsBlank)).Select(r => new Line(this, side, r, at)).ToList();

                    // With no name, a row is known by its turn.
                    if (schema.KeyHeaders.Count == 0) for (int i = 0; i < lines.Count; i++) lines[i].Key = Number(i);
                    return lines;
                }).ToArray();
                _names = Lines.Select(lines => new HashSet<string>(lines.Select(l => l.Key), TableReading.KeyComparer)).ToArray();
            }

            internal string Id => Schema.TableId;

            internal TableSchema Schema { get; }

            internal List<KeyLink> Links { get; }

            /// <summary>The link in its key: its rows are parts of the row that one names.</summary>
            internal KeyLink Part { get; }

            /// <summary>The columns of its key.</summary>
            internal int[] KeyAt { get; }

            internal bool IsGone { get; }

            internal IReadOnlyList<string> Headers { get; }

            /// <summary>The columns here that are gone there: the header, the place here, and the place in the first version.</summary>
            internal List<(string Header, int Here, int Before)> GoneHere { get; }

            internal List<Line>[] Lines { get; }

            internal IReadOnlyDictionary<string, string> Renamed { get; }

            internal IReadOnlyDictionary<string, string> Renumbered { get; }

            internal Dictionary<string, string> NameBefore { get; }

            internal readonly List<Row> All = new List<Row>();

            // Each side's rows by the names that are theirs alone.
            internal readonly Dictionary<string, Row>[] Rows = Enumerable.Range(0, 3).Select(_ => new Dictionary<string, Row>(TableReading.KeyComparer)).ToArray();
            internal readonly Dictionary<object, Parts> Groups = new Dictionary<object, Parts>();
            internal readonly Dictionary<Row, bool> Apart = new Dictionary<Row, bool>();
            internal bool IsWhole, HasRenames, IsTakenBack;

            // The lines of a table that is taken as it stands on one side.
            internal List<Line> Taken;

            internal bool HasNames() => (KeyAt.Length == Schema.KeyHeaders.Count) && Enumerable.Range(0, 3).All(side => OwnNames(side).Count == Lines[side].Count);

            /// <summary>The names on a side that one row alone has.</summary>
            internal HashSet<string> OwnNames(int side) =>
                new HashSet<string>(Lines[side].Where(l => l.Key.Length > 0).GroupBy(l => l.Key, TableReading.KeyComparer).Where(g => g.Count() == 1).Select(g => g.Key), TableReading.KeyComparer);

            internal bool HasName(int side, string name) => _names[side].Contains(name);

            internal bool IsKey(string header) => Schema.KeyHeaders.Any(k => IsHeader(k, header));

            /// <summary>The first column under this header, or -1.</summary>
            internal int ColumnOf(string header)
            {
                int column;
                return _columnOf.TryGetValue(TableHeaders.Normalize(header), out column) ? column : -1;
            }

            internal KeyLink LinkAt(int column) => _linkAt[column];

            // Where each of some columns is among others: by its header, and by its turn among those of one header.
            private static int[] Columns(IReadOnlyList<string> among, IReadOnlyList<string> headers) => headers.Select((header, column) =>
            {
                int nth = headers.Take(column).Count(h => IsHeader(h, header));
                return Enumerable.Range(0, among.Count).Where(c => IsHeader(among[c], header)).Skip(nth).DefaultIfEmpty(-1).First();
            }).ToArray();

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
