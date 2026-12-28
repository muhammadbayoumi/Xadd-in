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

        // The notes of rows whose parts one side alone changed or moved. A new order shows in no cell.
        private readonly HashSet<JoinNote> _moved = new HashSet<JoinNote>();

        // Tables whose renames here are taken back. Where that is found late, it starts again.
        private readonly HashSet<string> _takenBack;
        private int _rows;

        private ProjectJoin(List<Table> tables, HashSet<string> takenBack)
        {
            _tables = tables;
            _takenBack = takenBack;
        }

        /// <summary>Joins the three.</summary>
        /// <param name="schemas">The product's tables.</param>
        /// <param name="links">The columns that name a row of another table.</param>
        /// <param name="before">The version both began from, every table of it.</param>
        /// <param name="here">What this window has, every table of it, read as the other two were.</param>
        /// <param name="there">What the other program has. A table it lacks is gone there.</param>
        /// <param name="names">
        /// The rows of a table this window knows to be the same since <paramref name="before"/>: the name there, and the name here, also where the two are
        /// one. A part that is not among them is a new one, though it has the name of one that went. Of any other row its name decides.
        /// </param>
        internal static Joined Of(IReadOnlyList<TableSchema> schemas, IReadOnlyList<KeyLink> links, IReadOnlyList<TableContent> before, IReadOnlyList<TableContent> here,
                                  IReadOnlyList<TableContent> there, Func<string, IReadOnlyDictionary<string, string>> names)
        {
            foreach (KeyLink link in links)
            {
                TableSchema target = schemas.FirstOrDefault(s => s.TableId == link.TargetTableId);
                if (target == null || target.KeyHeaders.Count != 1 || links.Any(l => l.TableId == target.TableId && IsHeader(l.Header, target.KeyHeaders[0])))
                    throw new ArgumentException("'" + link.TargetTableId + "' has no name of one column for '" + link.Header + "' to give.", nameof(links));
            }
            var takenBack = new HashSet<string>(StringComparer.Ordinal);
            while (true)
            {
                var join = new ProjectJoin(schemas.Select(schema => new Table(schema, links.Where(l => l.TableId == schema.TableId).ToList(), names(schema.TableId),
                    Of(before, schema), Of(here, schema), there.FirstOrDefault(t => t.TableId == schema.TableId))).ToList(), takenBack);
                Joined joined = join.Run();
                if (joined != null) return joined;
            }
        }

        private static TableContent Of(IReadOnlyList<TableContent> tables, TableSchema schema) => tables.First(t => t.TableId == schema.TableId);

        // Null where a rename here would end with the name of another row: it is to be taken back then.
        private Joined Run()
        {
            foreach (Table table in _tables.Where(t => t.Part == null)) Tie(table);
            foreach (Table table in _tables.Where(t => t.Part == null)) foreach (Bunch bunch in table.Bunches.Where(b => b.IsUnclear)) TieAlike(bunch);
            foreach (Table table in _tables.Where(t => t.Part != null)) Group(table);
            foreach (Table table in _tables) Find(table);
            foreach (Table table in _tables.Where(t => t.Part == null)) Decide(table);
            foreach (Table table in _tables.Where(t => t.HasRenames && !t.IsTakenBack))
            {
                var names = new HashSet<string>(table.All.Where(r => r.Stays && !r.IsRenamed).Select(r => NameOf(table, r)), TableReading.KeyComparer);
                if (table.All.Any(r => r.Stays && r.IsRenamed && names.Contains(NameOf(table, r)))) _takenBack.Add(table.Id);
            }
            if (_tables.Any(t => !t.IsTakenBack && _takenBack.Contains(t.Id))) return null;

            var results = new List<TableContent>();
            var rows = new Dictionary<string, IReadOnlyList<JoinedRow>>(StringComparer.Ordinal);
            var arrivals = new List<JoinArrival>();
            foreach (Table table in _tables)
            {
                if (table.IsGone) _notes.Add(new JoinNote(JoinNoteKind.TableGone, table.Id, null));
                List<Line> lines = table.Part == null ? RowLines(table) : PartLines(table);
                foreach (Line line in lines) line.Out = line.Out ?? Shown(line);

                // A name that ends up on two rows, and that neither side gave to two.
                foreach (IGrouping<string, Line> name in lines.GroupBy(l => KeyOf(table, l.Out), TableReading.KeyComparer).Where(n => n.Key.Length > 0 && n.Count() > 1))
                    if (name.Count() > Math.Max(Count(table, Here, name.Key), Count(table, There, name.Key)) && !_notes.Any(n => n.Kind == JoinNoteKind.NameTwice && n.TableId == table.Id && TableReading.KeyComparer.Equals(n.Key, name.Key)))
                        _notes.Add(new JoinNote(JoinNoteKind.NameTwice, table.Id, name.Key));
                foreach (Line line in table.Lines[Here].Where(l => l.Gone.Count > 0)) _notes.Add(new JoinNote(JoinNoteKind.ColumnGone, table.Id, KeyOf(table, Shown(line)), line.Gone));
                JoinArrival arrival = Arrival(table, lines);
                if (arrival != null) arrivals.Add(arrival);
                results.Add(table.Result(lines.Select(l => l.Out).ToList()));
                rows.Add(table.Id, lines.Select(l => Named(table, l)).ToList());
            }
            return new Joined(results, rows, _notes.Where(IsNews).ToList(), arrivals);
        }

        // Parts of one number share a row, whichever they were, so a part goes by the window's record. Where the other program numbered them anew as
        // well, nobody can say which is which.
        private JoinedRow Named(Table table, Line line)
        {
            Line here = line.Row.Lines[Here], there = line.Row.Lines[There];
            if (table.Part != null)
            {
                here = line.Side == Here ? line : Twin(line, Here);
                there = line.Side == There ? line : IsOther((Old(line) ?? line).Owner, There) ? null : Twin(line, There);
            }
            return new JoinedRow(here?.Key, there?.Key, KeyOf(table, line.Out));
        }

        private static int Count(Table table, int side, string name) => table.Lines[side].Count(l => TableReading.KeyComparer.Equals(l.Key, name));

        // Whether a note still tells something beside the others. A row changed twice does so only where one side changed the row itself or its
        // parts: two people who change piles of one type change no type. And its parts tell for themselves where they were taken whole.
        private bool IsNews(JoinNote note)
        {
            if (note.Kind != JoinNoteKind.ChangedTwice) return true;
            Table table = _tables.First(t => t.Id == note.TableId);
            List<JoinCell> left = note.Cells.Where(c => !_notes.Any(n => n.Kind == JoinNoteKind.PartsTaken && n.TableId == c.TableId && TableReading.KeyComparer.Equals(n.Key, note.Key))).ToList();
            return left.Any(c => (c.TableId == table.Id || IsPart(c.TableId, table)) && (!Alike(c.Here, c.There) || _moved.Contains(note))) && left.Any(c => c.ChangedHere) && left.Any(c => c.ChangedThere);
        }

        private bool IsPart(string tableId, Table of) => _tables.Any(t => t.Id == tableId && t.Part?.TargetTableId == of.Id);

        // Which row here and which there is which row of the first version: by the name it had there. The lines of a name that is blank, or that two
        // rows of a side have, are left for later.
        private void Tie(Table table)
        {
            var bunches = new Dictionary<string, Bunch>(StringComparer.Ordinal);
            for (int side = Before; side <= There; side++)
            {
                foreach (Line line in table.Lines[side])
                {
                    // Here, a name a row was given is that row's, and a name a row gave up is a new row's.
                    string then, name = line.Key;
                    if (side == Here && table.NameBefore.TryGetValue(line.Key, out then)) name = then;
                    else if (side == Here && table.Renamed.Contains(line.Key)) name = "\0" + line.Key;
                    name = TableReading.FoldKey(name);
                    Bunch bunch;
                    if (!bunches.TryGetValue(name, out bunch)) table.Bunches.Add(bunch = bunches[name] = new Bunch { IsNameless = line.Key.Length == 0 });
                    bunch.Lines[side].Add(line);
                    line.Bunch = bunch;
                }
            }
            foreach (Bunch bunch in table.Bunches)
            {
                // Two that are alone under the name on their sides are one row, whatever the third side has.
                if (bunch.IsNameless) continue;
                Line before = bunch.Alone(Before), here = bunch.Alone(Here), there = bunch.Alone(There);
                if (!bunch.IsUnclear) Bind(table, before, here, there);
                else if (before != null && here != null) Bind(table, before, here, null);
                else if (before != null && there != null) Bind(table, before, null, there);
            }
            for (int side = Before; side <= There; side++)
                foreach (IGrouping<string, Line> named in table.Lines[side].Where(l => l.Key.Length > 0).GroupBy(l => l.Key, TableReading.KeyComparer).Where(n => n.Count() == 1)) table.Named[side].Add(named.Key, named.Single());

            List<Row> renames = table.All.Where(r => r.Lines[Before] != null && r.Lines[Here] != null && !TableReading.KeyComparer.Equals(r.Lines[Before].Key, r.Lines[Here].Key)).ToList();
            foreach (Row row in renames) row.IsRenamed = true;
            table.HasRenames = renames.Count > 0;

            // The names changed there too: one of the old ones is gone, or a new one is used for something else. Where a row there has the new name, two
            // rows end with one name, and Run comes back here.
            table.IsTakenBack = table.HasRenames && (_takenBack.Contains(table.Id) || (!table.IsGone && renames.Any(r => !table.HasName(There, r.Lines[Before].Key))) || IsGivenThere(table, renames));
            if (!table.IsTakenBack) return;
            _takenBack.Add(table.Id);
            _notes.Add(new JoinNote(JoinNoteKind.NamesTakenBack, table.Id, null, renames.SelectMany(r => table.KeyAt.Where(c => !Alike(r.Lines[Here][c], r.Lines[Before][c]))
                .Select(c => new JoinCell(table.Id, r.Lines[Here].Key, table.Headers[c], r.Lines[Here][c], r.Lines[Before][c], true, false, r.Id, c))).ToList(), renames.Select(r => r.Lines[Here].Key).ToList()));
        }

        private void Bind(Table table, params Line[] lines)
        {
            Row row = lines.Select(l => l?.Row).FirstOrDefault(r => r != null);
            if (row == null) table.All.Add(row = new Row { Id = ++_rows });
            for (int side = Before; side <= There; side++)
            {
                if (lines[side] == null) continue;
                row.Lines[side] = lines[side];
                lines[side].Row = row;
            }
        }

        // The lines of one name that cannot tell them apart: those that hold the same are one row, and each other one is a row of its own.
        private void TieAlike(Bunch bunch)
        {
            Dictionary<string, Queue<Line>> Free(int side, bool withGone) => bunch.Lines[side].Where(l => l.Row == null).GroupBy(l => Text(l, withGone), StringComparer.Ordinal).ToDictionary(g => g.Key, g => new Queue<Line>(g), StringComparer.Ordinal);
            Line One(Dictionary<string, Queue<Line>> of, string text)
            {
                Queue<Line> same;
                return of.TryGetValue(text, out same) && same.Count > 0 ? same.Dequeue() : null;
            }
            Table table = bunch.Lines.SelectMany(l => l).First().Table;
            Dictionary<string, Queue<Line>> here = Free(Here, true), there = Free(There, false);
            foreach (Line line in bunch.Lines[Before])
                Bind(table, line, line.Row?.Lines[Here] ?? One(here, Text(line, true)), line.Row?.Lines[There] ?? One(there, Text(line, false)));

            // Typed in here only under a column that is gone there: the same row still.
            here = Free(Here, false);
            foreach (Line line in bunch.Lines[Before].Where(l => l.Row.Lines[Here] == null)) Bind(table, line, One(here, Text(line, false)), null);
            there = Free(There, false);
            foreach (Line line in bunch.Lines[Here].Where(l => l.Row == null).ToList()) Bind(table, null, line, One(there, Text(line, false)));
            foreach (Line line in bunch.Lines[There].Where(l => l.Row == null).ToList()) Bind(table, null, null, line);
        }

        // Whether the other program's rows use one of the new names, though no row there has it. Where no row had it in the first version either, only a
        // new use is one: a pile can have had the name of a type before there was such a type.
        private bool IsGivenThere(Table target, List<Row> renames)
        {
            var free = new HashSet<string>(renames.Select(r => r.Lines[Here].Key).Where(n => !target.HasName(There, n)), TableReading.KeyComparer);
            if (free.Count == 0) return false;
            bool IsLeft(string name) => free.Contains(name) && target.HasName(Before, name);
            foreach (Table table in _tables)
            {
                foreach (KeyLink link in table.Links.Where(l => l.TargetTableId == target.Id))
                {
                    Dictionary<string, int> Uses(int side) => table.Lines[side].Where(l => free.Contains(NameIn(target, table, link, l))).GroupBy(l => TableReading.FoldKey(l.Key + "\u001F" + NameIn(target, table, link, l)), StringComparer.Ordinal)
                        .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
                    Dictionary<string, int> before = Uses(Before);
                    if (Uses(There).Any(use => !before.TryGetValue(use.Key, out int old) || old < use.Value) || table.Lines[There].Any(l => IsLeft(NameIn(target, table, link, l)))) return true;
                }
            }
            return false;
        }

        // The parts of each row, such as a type's zones, by the row they belong to.
        private void Group(Table table)
        {
            // Which part each one here was, by the window's own record. The numbers alone do not tell: with one put in at the top and the last one
            // deleted they are as they were, and other parts have them.
            Dictionary<string, Line> before = table.Lines[Before].Where(l => l.Key.Length > 0).GroupBy(l => l.Key, TableReading.KeyComparer).Where(l => l.Count() == 1).ToDictionary(l => l.Key, l => l.Single(), TableReading.KeyComparer);
            foreach (Line line in table.Lines[Here])
            {
                string then;
                if (table.NameBefore.TryGetValue(line.Key, out then)) before.TryGetValue(then, out line.Origin);
                if (line.Origin != null) line.Origin.IsOrigin = true;
            }
            foreach (Line line in table.Lines.SelectMany(l => l))
            {
                object owner = Stands(table, table.Part, line);
                Parts parts;
                if (!table.Groups.TryGetValue(owner, out parts)) table.Groups.Add(owner, parts = new Parts { Owner = owner as Row });
                line.Owner = parts;
                line.Number = KeyWithout(table, line);
                parts.Lines[line.Side].Add(line);
                line.Bunch = parts;
            }
            foreach (Parts parts in table.Groups.Values)
            {
                // Two of one number: there is no telling which is which.
                if (parts.Lines.Any(lines => lines.Select(l => TableReading.FoldKey(l.Number)).Distinct(StringComparer.Ordinal).Count() < lines.Count))
                {
                    parts.HasTwice = true;
                    TieAlike(parts);
                    continue;
                }
                foreach (IGrouping<string, Line> one in parts.Lines.SelectMany(l => l).GroupBy(l => TableReading.FoldKey(l.Number), StringComparer.Ordinal))
                    Bind(table, one.FirstOrDefault(l => l.Side == Before), one.FirstOrDefault(l => l.Side == Here), one.FirstOrDefault(l => l.Side == There));
            }
            foreach (Line line in table.Lines[Here].Where(l => l.Origin != null && (l.Origin.Owner != l.Owner || !TableReading.KeyComparer.Equals(l.Origin.Number, l.Number)))) line.Origin.Owner.IsMoved = line.Owner.IsMoved = true;
        }

        private Table Target(KeyLink link) => _tables.First(t => t.Id == link.TargetTableId);

        private static string NameIn(Table target, Table table, KeyLink link, Line line) => KeyOf(target, line[table.ColumnOf(link.Header)]);

        // The row that the name in a link's column means, or null where no row has it for its own.
        private Row Meant(Table table, KeyLink link, Line line)
        {
            Table target = Target(link);
            string name = NameIn(target, table, link, line);
            Line own;
            if (name.Length == 0) return null;
            if (target.Named[line.Side].TryGetValue(name, out own)) return own.Row;

            // Here a type can be renamed or deleted while a zone still has its old name. It means that type still, unless zones of the same numbers
            // stand under the new name too. There, a type can be gone and named all the same.
            return !target.HasName(line.Side, name) && target.Named[Before].TryGetValue(name, out own) && !(link == table.Part && line.Side == Here && own.Row.Lines[Here] != null && IsApart(table, target, own.Row)) ? own.Row : null;
        }

        // What a link's cell stands for on every side: a row of the first version, or else the name in it, so that a type which comes or goes
        // makes no difference to what names it. An error is no blank.
        private object Stands(Table table, KeyLink link, Line line)
        {
            Row row = Meant(table, link, line);
            Table target = Target(link);
            CellValue value = line[table.ColumnOf(link.Header)];
            string name = NameIn(target, table, link, line);

            // A part whose name for its type nobody typed since is of the type it was of, whatever has that name here now.
            if (link == table.Part && line.Side == Here && line.Origin != null && IsOneName(table, link, line, line.Origin))
            {
                Line old;
                if (!target.Named[Before].TryGetValue(name, out old)) return TableReading.FoldKey(name);
                if (old.Row.Lines[Here] == null || !IsApart(table, target, old.Row)) return old.Row;
            }
            if (row?.Lines[Before] != null) return row;

            // Two rows have the name on this side. It stands for the one that always had it.
            Line first;
            if (row == null && target.HasName(line.Side, name) && target.Named[Before].TryGetValue(name, out first) && !(line.Side == Here && first.Row.IsRenamed)) return first.Row;
            return name.Length > 0 || value.IsBlank ? TableReading.FoldKey(name) : "\0" + value;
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

        // Whether the two sides have the same in a cell.
        private bool Same(Table table, int column, Line here, Line there)
        {
            KeyLink link = table.LinkAt(column);
            return link == null ? Alike(here[column], there[column]) : Stands(table, link, here).Equals(Stands(table, link, there));
        }

        // Whether nobody typed in a cell since the first version. A name that stands as it was is no change, though its type was renamed, came or
        // went meanwhile; nor is the new name of a type that was renamed here.
        private bool IsUntouched(Table table, int column, Line line, Line was)
        {
            KeyLink link = table.LinkAt(column);
            if (link == null || Alike(line[column], was[column])) return Alike(line[column], was[column]);
            Row row = Meant(table, link, line);
            return IsOneName(table, link, line, was) || (row != null && row == Meant(table, link, was));
        }

        private bool IsOneName(Table table, KeyLink link, Line a, Line b)
        {
            string name = NameIn(Target(link), table, link, a);
            return name.Length > 0 && TableReading.KeyComparer.Equals(name, NameIn(Target(link), table, link, b));
        }

        // .NET Framework can read a number one bit off from what was written.
        internal static bool Alike(CellValue a, CellValue b) => a.Equals(b) || (a.IsBlank && b.IsBlank) ||
            (a.Kind == CellKind.Number && b.Kind == CellKind.Number && Math.Abs(a.Number - b.Number) <= Math.Abs(b.Number) * 1e-15);

        // What each side changed, in every row, and what of it was changed in rows that name another.
        private void Find(Table table)
        {
            foreach (int side in new[] { Here, There })
            {
                foreach (Line line in table.Lines[side])
                {
                    Line was = Old(line);

                    // The columns in which it differs from its row in the first version; for a new line, those with something in them.
                    line.Changed = Enumerable.Range(0, table.Headers.Count).Where(c => was == null ? !line[c].IsBlank : !IsUntouched(table, c, line, was)).ToList();
                    if (side == Here) line.Gone = table.GoneHere.Where(c => !IsUntouched(table, c, line)).Select(c => new JoinCell(table.Id, line.Key, c.Header, line.Own(c.Here), CellValue.Empty, true, true, line.Row.Id, -1 - c.Here)).ToList();
                    foreach (KeyLink link in table.Links) (link == table.Part ? line.Owner.Owner : Meant(table, link, line))?.Named[side].AddRange(Changes(line).Concat(line.Gone));
                }

                // A part that went, or that was moved, is a change of the row it belonged to.
                foreach (Parts parts in table.Groups.Values.Where(p => p.Owner != null && !(table.IsGone && side == There) && IsOther(p, side)))
                {
                    List<JoinCell> named = parts.Owner.Named[side];
                    parts.Owner.HasMoved[side] = true;
                    named.AddRange(parts.Lines[Before].Where(l => l.Row.Lines[side] == null).Select(l => Cell(l, table.ColumnOf(table.Part.Header), side)));
                    if (named.All(c => c.TableId != table.Id) && parts.Lines[side].Count > 0 && table.NumberAt >= 0) named.Add(Cell(parts.Lines[side][0], table.NumberAt, side));
                }
            }
        }

        // What a line was in the first version. A part here by the window's record, and by its number where that says nothing and no other has it.
        private static Line Old(Line line)
        {
            Line was = line.Row.Lines[Before];
            return line.Table.Part == null || line.Side != Here || line.Owner.HasTwice ? was : line.Origin ?? (was != null && !was.IsOrigin ? was : null);
        }

        // The same part on another side: the one that was the same in the first version, or, where both are new, the one of its number.
        private static Line Twin(Line line, int side)
        {
            Line old = Old(line), other = line.Row.Lines[side];
            if (old == null) return other != null && Old(other) == null ? other : null;
            return side == Here ? line.Table.Lines[Here].FirstOrDefault(l => Old(l) == old) : old.Row.Lines[There];
        }

        // The same of a column that is gone there. Where names do not tell the rows apart, a value that one of them had is no typed one.
        private bool IsUntouched(Table table, (string Header, int Here, int Before, KeyLink Link) column, Line line)
        {
            CellValue now = line.Own(column.Here);
            IEnumerable<Line> olds = Old(line) != null ? new[] { Old(line) } : line.Bunch == null || !line.Bunch.IsUnclear ? new Line[0] : line.Bunch.Lines[Before].Where(l => l.Row.Lines[Here] == null);
            if (now.IsBlank && Old(line) == null) return true;
            return olds.Any(old =>
            {
                CellValue was = old.Own(column.Before);
                if (Alike(now, was) || column.Link == null) return Alike(now, was);
                Table target = Target(column.Link);
                Line meant;
                return target.Named[Here].TryGetValue(KeyOf(target, now), out meant) && meant.Row.Lines[Before] != null && TableReading.KeyComparer.Equals(meant.Row.Lines[Before].Key, KeyOf(target, was));
            });
        }

        // Whether a side changed which parts there are, or their order.
        private bool IsOther(Parts parts, int side) => (side == Here && parts.IsMoved) || !Order(parts, side).SequenceEqual(Order(parts, Before));

        private IEnumerable<string> Order(Parts parts, int side) => parts.Lines[side].Select(l => parts.IsUnclear ? Text(l, false) : TableReading.FoldKey(l.Number));

        private static JoinCell Cell(Line line, int column, int side)
        {
            Line here = line.Row.Lines[Here], there = line.Row.Lines[There];
            return new JoinCell(line.Table.Id, line.Key, line.Table.Headers[column], here == null ? CellValue.Empty : here[column], there == null ? CellValue.Empty : there[column], side == Here, side == There, line.Row.Id, column);
        }

        private static IEnumerable<JoinCell> Changes(Line line) => line.Changed.Select(c => Cell(line, c, line.Side));

        // Which rows stay, and under which name.
        private void Decide(Table table)
        {
            foreach (Row row in table.All)
            {
                Line here = row.Lines[Here], there = row.Lines[There];
                if (table.IsGone) row.Stays = here != null;
                else if (row.Lines[Before] == null || (here != null && there != null)) row.Stays = true;
                else if (here != null || there != null) row.Stays = row.IsKept = IsTouched(row, here != null ? Here : There);
            }
            foreach (Bunch bunch in table.Bunches.Where(b => b.IsUnclear && !table.IsGone)) Choose(table, bunch);
            foreach (Row row in table.All.Where(r => r.Stays))
                row.Keys = table.KeyAt.Select(c => !row.IsRenamed ? Taken(table, c, row)[c] : table.IsTakenBack ? (row.Lines[There] ?? row.Lines[Before])[c] : row.Lines[Here][c]).ToArray();
        }

        // Of the rows that share a name: those of the side that changed them, or the other program's and beside them what this window changed.
        private void Choose(Table table, Bunch bunch)
        {
            // Their order is the table's, and no change of theirs.
            bool Differ(int a, int b) => !new HashSet<Row>(bunch.Lines[a].Select(l => l.Row)).SetEquals(bunch.Lines[b].Select(l => l.Row));
            bool Is(int side) => Differ(side, Before) || bunch.Lines[side].Any(l => l.Changed.Count > 0 || l.Gone.Count > 0);
            bool here = Is(Here), there = Is(There);
            int side1 = there ? There : Here;
            foreach (Row row in bunch.Lines.SelectMany(l => l).Select(l => l.Row).Distinct())
            {
                row.IsKept = false;
                row.Stays = row.Lines[side1] != null;
            }
            if (!here || !there) return;
            foreach (Row row in bunch.Lines[Here].Select(l => l.Row).Where(r => r.Lines[Before] == null || IsTouched(r, Here))) row.Stays = true;

            // Nothing to tell where both made the same of them: two that are one row by now hold the same.
            if (Differ(Here, There)) _notes.Add(new JoinNote(JoinNoteKind.NameTwice, table.Id, bunch.Lines.SelectMany(l => l).First().Key));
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
            List<string> news = table.All.Where(r => r.Lines[Before] == null && r.Lines[Here] == null).Select(r => r.Lines[There].Key).Where(n => n.Length > 0 && !table.HasName(Before, n)).Distinct(TableReading.KeyComparer).ToList();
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
                if (mine.Any(c => IsElsewhere(c, table) || !theirs.Any(c.IsOf)) && theirs.Any(c => IsElsewhere(c, table) || !mine.Any(c.IsOf)))
                {
                    var twice = new JoinNote(JoinNoteKind.ChangedTwice, table.Id, key, mine.Concat(theirs).ToList());
                    if (row.HasMoved[Here] != row.HasMoved[There]) _moved.Add(twice);
                    _notes.Add(twice);
                }
            }
            return order;
        }

        private bool IsElsewhere(JoinCell cell, Table table) => cell.TableId != table.Id && !IsPart(cell.TableId, table);

        // Tells the cells both sides changed. A name given here stands, whatever its letters became there.
        private void Compare(Table table, Row row, string key)
        {
            Line here = row.Lines[Here], there = row.Lines[There];
            List<JoinCell> both = here.Changed.Intersect(there.Changed).Where(c => !Same(table, c, here, there) && !(row.IsRenamed && table.IsKey(table.Headers[c])))
                .Select(c => new JoinCell(table.Id, here.Key, table.Headers[c], here[c], there[c], true, true, row.Id, c)).ToList();
            if (both.Count > 0) _notes.Add(new JoinNote(JoinNoteKind.CellsTaken, table.Id, key, both));
        }

        private List<Line> PartLines(Table table)
        {
            var taken = new Dictionary<Row, Line>();
            foreach (Parts parts in table.Groups.Values)
            {
                bool isKept = parts.Owner != null && parts.Owner.IsKept, mine = IsOther(parts, Here), theirs = !table.IsGone && IsOther(parts, There);
                int side = table.IsGone ? Here : isKept ? (parts.Owner.Lines[Here] != null ? Here : There) : theirs ? There : mine ? Here : Before;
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
                List<Line> left = table.IsGone ? new List<Line>() : parts.Lines[side == Here ? There : Here];
                if (table.IsGone || (left.Count == parts.Result.Count && left.Zip(parts.Result, (a, b) => a.Row == b.Row && Enumerable.Range(0, table.Headers.Count).All(c => Same(table, c, a, b))).All(same => same))) continue;

                // Only what was typed, against what the part was before it was given another number; and not what the side that stands has as well.
                List<JoinCell> went = left.SelectMany(line =>
                {
                    Line now = Twin(line, side);
                    return line.Changed.Where(c => !table.IsKey(table.Headers[c]) && !(now != null && parts.Result.Contains(now) && Same(table, c, line, now))).Select(c => Cell(line, c, line.Side));
                }).ToList();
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

        // All that a line holds, as one text, to find it again where its name does not: a link by what it stands for, and with it what stands under
        // the columns that are gone there.
        private string Text(Line line, bool withGone)
        {
            Table table = line.Table;
            string Shown(CellValue value) => value.IsBlank ? string.Empty : value.Kind + " " + (value.Kind == CellKind.Number ? value.Number.ToString("G15", CultureInfo.InvariantCulture) : value.ToString());
            IEnumerable<string> cells = Enumerable.Range(0, table.Headers.Count).Select(c =>
            {
                KeyLink link = table.LinkAt(c);
                if (link == null || line[c].IsBlank) return Shown(line[c]);

                // By the name it had in the first version, where the row it means was renamed here and the new name typed in.
                Row row = line.Side == Here ? Meant(table, link, line) : null;
                string name = NameIn(Target(link), table, link, line);
                if (row != null && row.IsRenamed && TableReading.KeyComparer.Equals(row.Lines[Here].Key, name)) name = row.Lines[Before].Key;
                return name.Length == 0 ? Shown(line[c]) : "=" + TableReading.FoldKey(name);
            });
            if (withGone) cells = cells.Concat(table.GoneHere.Select(c => Shown(line.Own(line.Side == Here ? c.Here : c.Before))));
            return string.Join("\u001F", cells);
        }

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
            Row row = Meant(line.Table, link, line);
            Line was = Old(line);
            string name = NameIn(target, line.Table, link, line);
            if (row == null || !row.Stays || (line.Side == Here && (!target.Named[Here].ContainsKey(name) || (was != null && IsOneName(line.Table, link, line, was))))) return line[column];
            return TableReading.KeyComparer.Equals(NameOf(target, row), name) ? line[column] : row.Keys[0];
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

        // What the result has from the other program, against this window's own rows.
        private JoinArrival Arrival(Table table, List<Line> lines)
        {
            int added = lines.Count(l => l.Row.Lines[Here] == null), deleted = table.Lines[Here].Count + added - lines.Count;
            int changed = lines.Where(l => l.Row.Lines[Here] != null).Sum(l => l.Out.Zip(Shown(l.Row.Lines[Here]), Alike).Count(alike => !alike));
            return added + deleted + changed == 0 ? null : new JoinArrival(table.Id, added, deleted, changed);
        }

        private static bool IsHeader(string a, string b) => TableHeaders.Comparer.Equals(TableHeaders.Normalize(a), TableHeaders.Normalize(b));

        private static string KeyOf(Table table, CellValue name) => TableReading.KeyOf(table.Schema, new Dictionary<string, CellValue>(TableHeaders.Comparer) { [table.Schema.KeyHeaders[0]] = name });

        private static string KeyOf(Table table, CellValue[] cells) =>
            table.KeyAt.Length == 0 ? string.Empty : TableReading.KeyOf(table.Schema, table.KeyAt.ToDictionary(c => TableHeaders.Normalize(table.Headers[c]), c => cells[c], TableHeaders.Comparer));

        // The name a row has in the result.
        private static string NameOf(Table table, Row row) => table.KeyAt.Length == 0 ? Number(row.Id)
            : TableReading.KeyOf(table.Schema, Enumerable.Range(0, table.KeyAt.Length).ToDictionary(k => TableHeaders.Normalize(table.Headers[table.KeyAt[k]]), k => row.Keys[k], TableHeaders.Comparer));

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
        }

        // The lines that one name of the first version stands for.
        private class Bunch
        {
            internal readonly List<Line>[] Lines = { new List<Line>(), new List<Line>(), new List<Line>() };
            internal bool IsNameless;

            /// <summary>Whether the name does not tell its rows apart.</summary>
            internal virtual bool IsUnclear => IsNameless || Lines.Any(l => l.Count > 1);

            internal Line Alone(int side) => Lines[side].Count == 1 ? Lines[side][0] : null;
        }

        // The parts of one row in one table, or those under a name no row has.
        private sealed class Parts : Bunch
        {
            internal List<Line> Result;
            internal Row Owner;

            // This window gave one of them another number.
            internal bool IsMoved;

            // Two of them have one number, or one has none.
            internal bool HasTwice;

            internal override bool IsUnclear => HasTwice;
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
            internal Bunch Bunch;
            internal Parts Owner;

            // Of a part here: the one it was in the first version.
            internal Line Origin;
            internal bool IsOrigin;
            internal string Number;
            internal List<int> Changed;

            // What was typed here under columns that are gone there.
            internal List<JoinCell> Gone = None;
            internal CellValue[] Out;
        }

        private sealed class Table
        {
            private readonly TableContent[] _contents;
            private readonly Dictionary<string, int> _columnOf = new Dictionary<string, int>(TableHeaders.Comparer);
            private readonly KeyLink[] _linkAt;
            private readonly HashSet<string>[] _names;

            internal Table(TableSchema schema, List<KeyLink> links, IReadOnlyDictionary<string, string> names, TableContent before, TableContent here, TableContent there)
            {
                Schema = schema;
                IsGone = there == null;

                // A column of the product's that came here with its first value is new here, and not gone there.
                there = there?.WithNewColumnsOf(schema, here, before);

                // A table that is gone there has no row there, and the columns it has here.
                _contents = new[] { before, here, there ?? new TableContent(here.TableId, here.ExcelName, here.HeaderRow, here.Headers, new CellValue[0][]) };
                Headers = _contents[There].Headers;
                for (int c = Headers.Count - 1; c >= 0; c--) _columnOf[TableHeaders.Normalize(Headers[c])] = c;
                Links = links.Where(l => ColumnOf(l.Header) >= 0).ToList();
                _linkAt = Enumerable.Range(0, Headers.Count).Select(c => Links.FirstOrDefault(l => ColumnOf(l.Header) == c)).ToArray();
                KeyAt = schema.KeyHeaders.Select(ColumnOf).Where(c => c >= 0).ToArray();
                Part = schema.KeyHeaders.Count < 2 ? null : Links.FirstOrDefault(l => schema.KeyHeaders.Any(k => IsHeader(k, l.Header)));
                Renamed = new HashSet<string>(names.Where(n => !TableReading.KeyComparer.Equals(n.Key, n.Value)).Select(n => n.Key), TableReading.KeyComparer);
                NameBefore = names.ToDictionary(n => n.Value, n => n.Key, TableReading.KeyComparer);

                int[] hereAt = Columns(here.Headers, Headers), beforeAt = Columns(before.Headers, here.Headers);
                GoneHere = Enumerable.Range(0, here.Headers.Count).Where(c => !hereAt.Contains(c)).Select(c => (here.Headers[c], c, beforeAt[c], links.FirstOrDefault(l => IsHeader(l.Header, here.Headers[c])))).ToList();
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

            /// <summary>The columns here that are gone there: the header, the place here, the place in the first version, and the link it is.</summary>
            internal List<(string Header, int Here, int Before, KeyLink Link)> GoneHere { get; }

            /// <summary>The column that numbers its parts, or -1.</summary>
            internal int NumberAt => KeyAt.Where(c => _linkAt[c] != Part).DefaultIfEmpty(-1).First();

            internal List<Line>[] Lines { get; }

            /// <summary>The names of the first version that their rows gave up here.</summary>
            internal HashSet<string> Renamed { get; }

            /// <summary>Each name here that a row of the first version has, and its name there.</summary>
            internal Dictionary<string, string> NameBefore { get; }

            internal readonly List<Row> All = new List<Row>();
            internal readonly List<Bunch> Bunches = new List<Bunch>();

            // Each side's lines by the names that are theirs alone.
            internal readonly Dictionary<string, Line>[] Named = Enumerable.Range(0, 3).Select(_ => new Dictionary<string, Line>(TableReading.KeyComparer)).ToArray();
            internal readonly Dictionary<object, Parts> Groups = new Dictionary<object, Parts>();
            internal readonly Dictionary<Row, bool> Apart = new Dictionary<Row, bool>();
            internal bool HasRenames, IsTakenBack;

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
