using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using mbi.platform.editing;
using mbi.platform.projects;
using Xunit;

namespace Platform.Tests.ProjectList
{
    /// <summary>
    /// Two people change one project at random: here, and in the other program. Every row has a number that nobody changes, and every value
    /// typed is a new one, so what the join did with each can be seen whatever happened before (#1956, section 4.1).
    /// </summary>
    public class ProjectJoinRandomTests
    {
        private const int Seeds = 400;

        [Theory]
        [InlineData(1, 1, false)]
        [InlineData(3, 3, false)]
        [InlineData(8, 8, false)]
        [InlineData(6, 0, false)]
        [InlineData(0, 6, false)]
        [InlineData(2, 2, true)]
        [InlineData(5, 5, true)]
        [InlineData(6, 0, true)]
        [InlineData(0, 6, true)]
        public void Nothing_typed_is_lost_silently_and_nothing_lands_on_another_row(int stepsHere, int stepsThere, bool isRough)
        {
            for (int seed = 0; seed < Seeds; seed++)
            {
                var random = new Random(seed);
                // In every other history the values repeat, as pitches and lengths do.
                var numbers = new Numbers(seed % 2 == 1);
                Sides before = Sides.Of(random, numbers, seed % 3 == 0, isRough && seed % 4 == 0), here = before.Copy(), there = before.Copy();
                for (int i = 0; i < stepsHere; i++) here.Step(random, numbers, isRough);
                for (int i = 0; i < stepsThere; i++) there.Step(random, numbers, isRough);

                // Roughly, the other program also deletes a column, or a whole sheet.
                IReadOnlyList<TableContent> left = there.Tables();
                if (isRough && stepsThere > 0 && random.Next(4) == 0)
                {
                    int cut = random.Next(3);
                    left = left.Select((t, i) => i != cut ? t : new TableContent(t.TableId, t.ExcelName, t.HeaderRow, t.Headers.Take(t.Headers.Count - 1).ToList(), t.Rows.Select(c => (IReadOnlyList<CellValue>)c.Take(c.Count - 1).ToList()))).ToArray();
                }
                if (isRough && stepsThere > 0 && random.Next(6) == 0) left = left.Where((t, i) => i != random.Next(3)).ToArray();

                Joined joined = Joins.Of(before.Tables(), here.Tables(), left, id => here.NamesSince(before, id));

                string story = "seed " + seed + "\n--- before\n" + Joins.Text(before.Tables()) + "--- here\n" + Joins.Text(here.Tables()) + "--- there\n" + Joins.Text(left) + "--- joined\n" + Joins.Text(joined.Tables) + Joins.Text(joined.Notes);
                if (stepsThere == 0) Assert.True(here.Tables().Zip(joined.Tables, (a, b) => a.HoldsWhat(b)).All(same => same) && joined.Notes.Count == 0 && joined.Arrivals.Count == 0, "Not what is here. " + story);
                if (stepsHere == 0) Assert.True(joined.Tables.All(t => t.HoldsWhat((left.FirstOrDefault(l => l.TableId == t.TableId) ?? here.Tables().Single(l => l.TableId == t.TableId)))) && joined.Notes.All(n => n.Kind == JoinNoteKind.TableGone), "Not what is there. " + story);
                Check(numbers, before, here, there, left, joined, story);
            }
        }

        private static void Check(Numbers numbers, Sides before, Sides here, Sides there, IReadOnlyList<TableContent> left, Joined joined, string story)
        {
            var told = new HashSet<double>(joined.Notes.SelectMany(n => n.Cells).SelectMany(c => new[] { c.Here, c.There }).Where(v => v.Kind == CellKind.Number).Select(v => v.Number));
            var result = new HashSet<double>();
            foreach (TableContent table in joined.Tables)
            {
                int row = table.Headers.ToList().IndexOf("Row"), first = row + 1;
                List<string> names = table.Rows.Select(r => string.Join("/", r.Take(table.TableId == "zones" ? 2 : 1))).ToList();

                // Told where a table was taken whole, and where a rename is taken back though zones were typed under both names.
                bool isTold = joined.Notes.Any(n => (n.Kind == JoinNoteKind.NameTwice && n.TableId == table.TableId) || (n.Kind == JoinNoteKind.NamesTakenBack && (table.TableId == "zones" || n.TableId == table.TableId)))
                    || new[] { here.Tables(), left }.SelectMany(t => t).Where(t => t.TableId == table.TableId).Any(t => Joins.IsUnclear(t));
                Assert.True(isTold || names.Distinct(StringComparer.OrdinalIgnoreCase).Count() == names.Count, "Two rows of one name in " + table.TableId + ". " + story);

                // No row stands more often than on either side, or than both together made of it, unless that is told. Where the other program gave a row another name, nobody
                // can know that the two are one; and zones are taken whole.
                int Times(IReadOnlyList<TableContent> side, double number) => side.Where(t => t.TableId == table.TableId).Sum(t => t.Rows.Count(r => r[row].Number == number));
                int Most(double number) => new[] { 1, Times(here.Tables(), number), Times(left, number), Times(here.Tables(), number) + Times(left, number) - Times(before.Tables(), number) }.Max();
                if (table.TableId != "zones" && left.Count == 3 && there.KeepsTheNamesOfItsRows(before))
                    foreach (IGrouping<double, IReadOnlyList<CellValue>> same in table.Rows.GroupBy(r => r[row].Number).Where(g => g.Count() > Most(g.Key)))
                        Assert.True(joined.Notes.Any(n => n.TableId == table.TableId && n.Kind != JoinNoteKind.CellsTaken && n.Kind != JoinNoteKind.ChangedTwice && n.Kind != JoinNoteKind.ColumnGone), "Row " + same.Key + " of " + table.TableId + " stands twice, untold. " + story);
                foreach (IReadOnlyList<CellValue> cells in table.Rows)
                {
                    foreach (CellValue value in cells.Skip(first)) result.Add(value.Number);
                    if (numbers.IsRepeating || cells.Skip(first).All(v => numbers.RowOf[v.Number] == cells[row].Number)) continue;

                    // The name was given to another row meanwhile. The user is asked to look at it.
                    string key = cells[0].ToString();
                    Assert.True(table.TableId != "zones" || joined.Notes.Any(n => n.Kind == JoinNoteKind.NamesTakenBack || (n.Kind == JoinNoteKind.CellsTaken && n.Key == cells[0] + "\u001F" + cells[1])) || here.RenamedSince(before, "zones").All(z => z.Key.Split('\u001F')[1] == z.Value.Split('\u001F')[1] || z.Value.Split('\u001F')[0] != key), "Zones were moved here, and one has another's value. " + story);
                    Assert.True(joined.Notes.Any(n => (n.Kind == JoinNoteKind.ChangedTwice || n.Kind == JoinNoteKind.CellsTaken) && n.Key.Split('\u001F')[0] == key), "A value on another row in " + table.TableId + ": " + string.Join("|", cells) + ". " + story);
                }
            }
            foreach ((string where, IReadOnlyList<TableContent> side) in new[] { ("here", here.Tables()), ("there", left) })
                foreach (double typed in Joins.Values(side).Except(Joins.Values(before.Tables())))
                    Assert.True(numbers.IsRepeating || result.Contains(typed) || told.Contains(typed), "The value " + typed + " typed " + where + " is neither kept nor told. " + story);

            // What was typed in a cell stands in that cell of that row, or is told of that very cell.
            Dictionary<string, Dictionary<string, string>> firstNames = new[] { "types", "zones", "piles" }.ToDictionary(id => id, id => here.NamesSince(before, id).ToDictionary(n => n.Value, n => n.Key));
            foreach ((bool isHere, IReadOnlyList<TableContent> side, IReadOnlyList<TableContent> other) in new[] { (true, here.Tables(), left), (false, left, here.Tables()) })
            {
                foreach (TableContent table in side)
                {
                    int at = table.Headers.ToList().IndexOf("Row");
                    string Name(IReadOnlyList<CellValue> r) => table.TableId == "zones" ? r[0] + "\u001F" + r[1] : r[0].ToString();
                    IReadOnlyList<CellValue> One(IReadOnlyList<TableContent> of, Func<IReadOnlyList<CellValue>, bool> isIt)
                    {
                        List<IReadOnlyList<CellValue>> rows = of.Where(t => t.TableId == table.TableId).SelectMany(t => t.Rows).Where(isIt).ToList();
                        return rows.Count == 1 ? rows[0] : null;
                    }

                    // The name a row has in the first version, or would have there.
                    string First(bool isMine, IReadOnlyList<CellValue> r)
                    {
                        if (!isMine) return Name(r);
                        string Then(string id, string name) => firstNames[id].TryGetValue(name, out string then) ? then : null;
                        return Then(table.TableId, Name(r)) ?? (table.TableId == "zones" ? (Then("types", r[0].ToString()) ?? r[0].ToString()) + "\u001F" + r[1] : Name(r));
                    }
                    foreach (IReadOnlyList<CellValue> row in table.Rows.Where(r => table.Rows.Count(o => o[at].Equals(r[at]) || Name(o) == Name(r)) == 1 && !r[0].IsBlank))
                    {
                        // A name that was given to another row is that row's from then on, also that of a zone typed anew under an old number:
                        // its cells are the two rows', and told as such.
                        IReadOnlyList<CellValue> was = One(before.Tables(), r => r[at].Equals(row[at])), named = One(before.Tables(), r => Name(r) == First(isHere, row)), theirs = One(other, r => First(!isHere, r) == First(isHere, row));
                        if ((named != null && !named[at].Equals(row[at])) || (theirs != null && !theirs[at].Equals(row[at]))) continue;
                        for (int c = at + 1; c < row.Count; c++)
                        {
                            if (was != null && was[c].Equals(row[c])) continue;
                            string header = table.Headers[c];
                            Assert.True(joined.Tables.Single(t => t.TableId == table.TableId).Rows.Any(r => r[at].Equals(row[at]) && r.Count > c && r[c].Equals(row[c])) ||
                                joined.Notes.SelectMany(n => n.Cells).Any(x => x.TableId == table.TableId && x.Header == header && x.Key == Name(row) && (isHere ? x.Here : x.There).Equals(row[c])) ||
                                (table.TableId == "zones" && joined.Notes.Any(n => n.Kind == JoinNoteKind.PartsTaken && n.Cells.Any(x => x.Key == Name(row)))),
                                "The " + header + " of " + table.TableId + " " + Name(row).Replace('\u001F', '/') + " typed " + (isHere ? "here" : "there") + " is neither kept nor told. " + story);
                        }
                    }
                }
            }

            // Every cell that is said to be changed was typed in on that side.
            foreach (JoinCell cell in joined.Notes.Where(n => n.Kind != JoinNoteKind.ColumnGone).SelectMany(n => n.Cells).Where(c => c.TableId != "zones"))
            {
                IReadOnlyList<TableContent> side = cell.ChangedHere ? here.Tables() : left;
                Dictionary<string, CellValue> Of(IReadOnlyList<TableContent> tables, Func<IReadOnlyDictionary<string, CellValue>, bool> isIt)
                {
                    TableContent table = tables.FirstOrDefault(t => t.TableId == cell.TableId);
                    List<Dictionary<string, CellValue>> rows = table == null ? new List<Dictionary<string, CellValue>>() : table.Rows.Select(r => table.Headers.Zip(r, (h, v) => (h, v)).ToDictionary(x => x.h, x => x.v)).Where(r => isIt(r)).ToList();
                    return rows.Count == 1 ? rows[0] : null;
                }
                Dictionary<string, CellValue> now = Of(side, r => r[cell.TableId == "types" ? "Type" : "Mark"].ToString() == cell.Key), old = now == null ? null : Of(before.Tables(), r => r["Row"].Equals(now["Row"]));
                if (old == null || !old.ContainsKey(cell.Header) || !now.ContainsKey(cell.Header)) continue;

                // Of rows that shared a name, or had none, nobody can say which is which: one that was changed is a new one, with every cell of it.
                CellValue then = old[cell.TableId == "types" ? "Type" : "Mark"];
                if (then.IsBlank || before.Tables().Single(t => t.TableId == cell.TableId).Rows.Count(r => r[0].Equals(then)) > 1) continue;

                // By its name: a row that was given another one's is that one from then on.
                string name = cell.TableId == "types" ? "Type" : "Mark";
                if (!old[name].Equals(now[name]) && !(cell.ChangedHere && here.RenamedSince(before, cell.TableId).ContainsKey(old[name].ToString()))) continue;
                Assert.True(!old[cell.Header].Equals(now[cell.Header]), "Told of a change nobody made: " + cell.TableId + " " + cell.Key + " " + cell.Header + (cell.ChangedHere ? " here. " : " there. ") + story);
            }

            // Where both changed one cell of one row, the user is told both.
            foreach ((int table, int first) in new[] { (0, 2), (2, 3) })
            {
                Dictionary<double, IReadOnlyList<CellValue>> Rows(IReadOnlyList<TableContent> side) => side.Where(t => t.TableId == before.Tables()[table].TableId).SelectMany(t => t.Rows).GroupBy(r => r[first - 1].Number).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.Single());
                Dictionary<double, IReadOnlyList<CellValue>> old = Rows(before.Tables()), ours = Rows(here.Tables()), others = Rows(left);
                foreach (double row in old.Keys.Where(k => ours.ContainsKey(k) && others.ContainsKey(k) && others[k][0].Equals(old[k][0]) && !ours[k][0].IsBlank && here.Tables()[table].Rows.Count(r => r[0].Equals(ours[k][0])) == 1))
                    for (int c = first; c < others[row].Count; c++)
                        if (!ours[row][c].Equals(old[row][c]) && !others[row][c].Equals(old[row][c]) && !ours[row][c].Equals(others[row][c]))
                            Assert.True(joined.Notes.Any(n => n.Kind == JoinNoteKind.CellsTaken && n.Cells.Any(x => x.Here.Equals(ours[row][c]) && x.There.Equals(others[row][c]))) || joined.Notes.Any(n => n.Kind == JoinNoteKind.NameTwice), "Both changed a cell and nobody is told. " + story);
            }

            // A pile is of the type its side meant. Where the other program gave a name to another row, nobody can know what it meant.
            if (!there.KeepsTheNamesOf(before) || left.Count < 3 || here.Tables().Concat(left).Any(Joins.IsUnclear) || joined.Notes.Any(n => n.Kind == JoinNoteKind.NameTwice)) return;

            // Two new types of one name are one type from then on, and so is one deleted and typed again.
            if (joined.Notes.Any(n => (n.Kind == JoinNoteKind.CellsTaken || n.Kind == JoinNoteKind.ChangedTwice) && n.TableId == "types" && n.Cells.Any(c => c.TableId == "types" && c.Header == "Row"))) return;
            foreach (string id in joined.Notes.Any(n => n.Kind == JoinNoteKind.PartsTaken) ? new[] { "piles" } : new[] { "piles", "zones" })
            {
                Dictionary<double, double> was = Joins.TypesOf(before.Tables(), id), mine = Joins.TypesOf(here.Tables(), id), theirs = Joins.TypesOf(left, id);
                Dictionary<double, string> old = Joins.NamesOfTypes(before.Tables(), id), ours = Joins.NamesOfTypes(here.Tables(), id), others = Joins.NamesOfTypes(left, id);
                foreach (KeyValuePair<double, double> row in Joins.TypesOf(joined.Tables, id).Where(p => was.ContainsKey(p.Key) && mine.ContainsKey(p.Key) && theirs.ContainsKey(p.Key)))
                {
                    // Where the name stands as it stood, nobody typed in it, whatever its type did.
                    bool isMine = ours[row.Key] != old[row.Key] && mine[row.Key] != was[row.Key], isTheirs = others[row.Key] != old[row.Key];
                    if (!isTheirs && !isMine && mine[row.Key] != was[row.Key]) continue;
                    double expected = isTheirs ? theirs[row.Key] : isMine ? mine[row.Key] : was[row.Key];
                    Assert.True(row.Value == expected, "Row " + row.Key + " of " + id + " is of type row " + row.Value + ", not " + expected + ". " + story);
                }
            }
        }

        /// <summary>Numbers nobody gives twice: of rows, and of values with the row each was typed in.</summary>
        internal sealed class Numbers
        {
            private int _row = 100, _value = 100000;

            internal Numbers(bool isRepeating) => IsRepeating = isRepeating;

            internal bool IsRepeating { get; }

            internal readonly Dictionary<double, double> RowOf = new Dictionary<double, double>();

            internal double Row() => ++_row;

            internal double Value(double row)
            {
                if (IsRepeating) return 10 * (++_value * 7 % 3 + 1);
                RowOf.Add(++_value, row);
                return _value;
            }
        }

        /// <summary>One side's project: types, their zones, and piles.</summary>
        internal sealed class Sides
        {
            internal sealed class Line
            {
                internal string Name, Type;
                internal double Row, A, B;

                internal Line Copy() => (Line)MemberwiseClone();
            }

            private List<Line> _types = new List<Line>(), _zones = new List<Line>(), _piles = new List<Line>();

            internal static Sides Of(Random random, Numbers numbers, bool isLoose, bool isUnclear)
            {
                var sides = new Sides();
                for (int i = 0; i < 3; i++) sides.AddType(numbers, "P" + (i + 1), random.Next(4));
                for (int i = 0; i < 4; i++) sides.Add(sides._piles, numbers, "K" + (i + 1), "P" + (random.Next(3) + 1));

                // A pile can name a type that nobody has made yet.
                if (isLoose) sides._piles[0].Type = "P" + (random.Next(3) + 4);
                if (isLoose) for (int i = 0; i < 2; i++) sides.Add(sides._zones, numbers, null, "P5");

                // Two piles share a mark, and one has none yet.
                if (isUnclear) sides._piles[1].Name = "K1";
                if (isUnclear) sides._piles[3].Name = "";
                return sides;
            }

            internal Sides Copy() => new Sides { _types = _types.Select(l => l.Copy()).ToList(), _zones = _zones.Select(l => l.Copy()).ToList(), _piles = _piles.Select(l => l.Copy()).ToList() };

            private void Add(List<Line> table, Numbers numbers, string name, string type, int at = -1)
            {
                double row = numbers.Row();
                table.Insert(at < 0 ? table.Count : at, new Line { Name = name, Type = type, Row = row, A = numbers.Value(row), B = numbers.Value(row) });
            }

            private void AddType(Numbers numbers, string name, int zones)
            {
                Add(_types, numbers, name, null);
                for (int i = 0; i < zones; i++) Add(_zones, numbers, null, name);
            }

            internal void Step(Random random, Numbers numbers, bool isRough)
            {
                T Any<T>(IList<T> of) => of.Count == 0 ? default(T) : of[random.Next(of.Count)];
                string Free(string letter, List<Line> table) => Enumerable.Range(1, 7).Select(i => letter + i).Where(n => table.All(l => l.Name != n)).OrderBy(_ => random.Next()).FirstOrDefault();
                Line type = Any(_types), pile = Any(_piles), zone = Any(_zones);
                switch (random.Next(isRough ? 18 : 14))
                {
                    case 0:
                    case 1:
                        if (type != null) type.A = numbers.Value(type.Row);
                        break;
                    case 2:
                    case 3:
                        if (zone != null) { if (random.Next(2) == 0) zone.A = numbers.Value(zone.Row); else zone.B = numbers.Value(zone.Row); }
                        break;
                    case 4:
                        if (pile != null) pile.B = numbers.Value(pile.Row);
                        break;
                    case 5:
                    case 6:
                        // A rename, in the types alone or everywhere.
                        string name = Free("P", _types);
                        if (type == null || name == null) break;
                        if (random.Next(3) > 0) foreach (Line line in _zones.Concat(_piles).Where(l => l.Type == type.Name)) line.Type = name;
                        type.Name = name;
                        break;
                    case 7:
                        // Two types take each other's names.
                        Line other = Any(_types);
                        if (type == null || other == type) break;
                        string mine = type.Name;
                        foreach (Line line in _zones.Concat(_piles)) line.Type = line.Type == mine ? other.Name : line.Type == other.Name ? mine : line.Type;
                        type.Name = other.Name;
                        other.Name = mine;
                        break;
                    case 8:
                        // A type goes, with its zones or without.
                        if (type == null) break;
                        _types.Remove(type);
                        if (random.Next(3) > 0) _zones.RemoveAll(z => z.Type == type.Name);
                        break;
                    case 9:
                        string added = Free("P", _types);
                        if (added != null) AddType(numbers, added, random.Next(3));
                        break;
                    case 10:
                        // A zone at any place renumbers those below it.
                        if (type != null) Add(_zones, numbers, null, type.Name, zone == null ? -1 : _zones.IndexOf(zone));
                        break;
                    case 11:
                        if (zone != null) _zones.Remove(zone);
                        break;
                    case 12:
                        string mark = Free("K", _piles);
                        if (mark == null) break;
                        if (pile != null && random.Next(2) == 0) pile.Name = mark;
                        else Add(_piles, numbers, mark, type?.Name ?? "P1", random.Next(_piles.Count + 1));
                        break;
                    case 13:
                        if (pile == null) break;
                        if (random.Next(2) == 0) _piles.Remove(pile);
                        else if (type != null) pile.Type = type.Name;
                        break;
                    case 14:
                        // A sheet is sorted.
                        List<Line> sorted = random.Next(2) == 0 ? _types : _piles;
                        List<Line> order = sorted.OrderBy(_ => random.Next()).ToList();
                        sorted.Clear();
                        sorted.AddRange(order);
                        break;
                    case 15:
                        // A name is given twice, or none.
                        if (type != null) type.Name = random.Next(2) == 0 ? "" : Any(_types).Name;
                        break;
                    case 16:
                        if (pile != null) pile.Name = random.Next(2) == 0 ? "" : Any(_piles).Name;
                        break;
                    default:
                        // The same row is pasted once more.
                        if (pile != null) _piles.Add(pile.Copy());
                        break;
                }
            }

            /// <summary>Whether every type and pile still there has the name it had, and no other row took one.</summary>
            internal bool KeepsTheNamesOf(Sides before) => _types.All(t => before._types.All(b => (b.Name == t.Name) == (b.Row == t.Row))) && _piles.All(t => before._piles.All(b => (b.Name == t.Name) == (b.Row == t.Row)));

            /// <summary>Whether every row still there has the name it had, and every new one a new name.</summary>
            internal bool KeepsTheNamesOfItsRows(Sides before)
            {
                bool Keeps(List<Line> now, List<Line> then) => now.All(n => then.Any(t => t.Row == n.Row) ? then.All(t => t.Row != n.Row || t.Name == n.Name) : then.All(t => t.Name != n.Name));
                return Keeps(_types, before._types) && Keeps(_piles, before._piles);
            }

            /// <summary>The names given here to rows of the first version, as the window records them; a zone's is its type's and its number.</summary>
            internal IReadOnlyDictionary<string, string> RenamedSince(Sides before, string tableId) => NamesSince(before, tableId).Where(n => n.Key != n.Value).ToDictionary(n => n.Key, n => n.Value);

            /// <summary>The same with the rows whose name is as it was.</summary>
            internal IReadOnlyDictionary<string, string> NamesSince(Sides before, string tableId)
            {
                IEnumerable<(double Row, string Name)> Names(Sides side) => side.Tables().Single(t => t.TableId == tableId).Rows
                    .Select(r => tableId == "zones" ? (r[2].Number, r[0] + "\u001F" + r[1]) : (r[tableId == "types" ? 1 : 2].Number, r[0].ToString()));
                List<(double Row, string Name)> then = Names(before).ToList(), now = Names(this).ToList();

                // A blank or a repeated name names no row, so the window records none.
                bool IsOwn(List<(double Row, string Name)> of, (double Row, string Name) one) => one.Name.Length > 0 && one.Name[0] != '\u001F' && of.Count(o => o.Name == one.Name || o.Row == one.Row) == 1;
                return then.Where(t => IsOwn(then, t)).Join(now.Where(n => IsOwn(now, n)), l => l.Row, l => l.Row, (a, b) => (Then: a.Name, Now: b.Name)).ToDictionary(n => n.Then, n => n.Now);
            }

            /// <summary>Whether no row has a name that another row of the first version had.</summary>
            internal bool GivesNoNameOf(Sides before) => _types.All(t => before._types.All(b => b.Name != t.Name || b.Row == t.Row)) && _piles.All(t => before._piles.All(b => b.Name != t.Name || b.Row == t.Row));

            /// <summary>The side that holds these tables, as <see cref="Tables"/> writes them.</summary>
            internal static Sides From(IReadOnlyList<TableContent> tables)
            {
                List<Line> Lines(int table, int name, int type, int row) => tables[table].Rows.Select(r => new Line { Name = name < 0 ? null : r[name].ToString(), Type = type < 0 ? null : r[type].ToString(), Row = r[row].Number, A = r[row + 1].Number, B = r[row + 2].Number }).ToList();
                return new Sides { _types = Lines(0, 0, -1, 1), _zones = Lines(1, -1, 0, 2), _piles = Lines(2, 0, 1, 2) };
            }

            /// <summary>Gives each row that has the number of another a new one, but for those that the named types and piles are or hold.</summary>
            internal void Renumber(Numbers numbers, ICollection<string> kept)
            {
                foreach (List<Line> table in new[] { _types, _zones, _piles })
                {
                    var seen = new HashSet<double>();
                    foreach (Line line in table.OrderBy(l => kept.Contains(l.Name ?? l.Type) ? 0 : 1).ToList()) if (!seen.Add(line.Row)) line.Row = numbers.Row();
                }
            }

            internal IReadOnlyList<TableContent> Tables()
            {
                CellValue[] Cells(params object[] cells) => cells.Select(c => c is string text ? (text.Length == 0 ? CellValue.Empty : CellValue.FromText(text)) : CellValue.FromNumber(Convert.ToDouble(c))).ToArray();
                var number = new Dictionary<string, int>();
                return new[]
                {
                    new TableContent("types", "PileX_Types", 4, new[] { "Type", "Row", "A", "B" }, _types.Select(l => Cells(l.Name, l.Row, l.A, l.B))),
                    new TableContent("zones", "PileX_Zones", 4, new[] { "Type", "No.", "Row", "A", "B" }, _zones.Select(l => Cells(l.Type, number[l.Type] = (number.TryGetValue(l.Type, out int n) ? n : 0) + 1, l.Row, l.A, l.B))),
                    new TableContent("piles", "PileX_Piles", 4, new[] { "Mark", "Type", "Row", "A", "B" }, _piles.Select(l => Cells(l.Name, l.Type, l.Row, l.A, l.B))),
                };
            }
        }
    }

    /// <summary>A product's tables as the join's tests use them: types, zones that are parts of one, and piles that name one.</summary>
    internal static class Joins
    {
        internal static readonly TableSchema Types = Schema("types", new[] { "Type" }, "Type"), Zones = Schema("zones", new[] { "Type", "No." }, "Type", "No."), Piles = Schema("piles", new[] { "Mark" }, "Mark", "Type"),
            Settings = Schema("settings", new string[0], "Cover", "Code");

        internal static readonly KeyLink[] Links = { new KeyLink("zones", "Type", "types"), new KeyLink("piles", "Type", "types") };

        private static TableSchema Schema(string id, string[] keys, params string[] headers) => new TableSchema(id, "PileX_" + id, keys,
            headers.Select(h => new ColumnSpec(h, h == "No." ? ColumnType.Integer : ColumnType.Text, required: keys.Contains(h))).ToArray(), new TableSheetLayout(id));

        internal static Joined Of(IReadOnlyList<TableContent> before, IReadOnlyList<TableContent> here, IReadOnlyList<TableContent> there, Func<string, IReadOnlyDictionary<string, string>> renamed) =>
            ProjectJoin.Of(new[] { Types, Zones, Piles, Settings }.Where(s => before.Any(t => t.TableId == s.TableId)).ToArray(), Links, before, here, there, renamed);

        internal static string Text(IEnumerable<TableContent> tables)
        {
            var text = new StringBuilder();
            foreach (TableContent table in tables)
            {
                text.Append(table.TableId).Append(": ");
                text.Append(string.Join("; ", table.Rows.Select(r => string.Join(" ", r.Select(c => c.IsBlank ? "-" : c.ToString()))))).Append('\n');
            }
            return text.ToString();
        }

        internal static string Text(IEnumerable<JoinNote> notes) => string.Concat(notes.Select(n => n.Kind + " " + n.TableId + (n.Key == null ? "" : " " + n.Key.Replace('\u001F', '/')) +
            (n.Rows.Count == 0 ? "" : " {" + string.Join(",", n.Rows) + "}") + string.Concat(n.Cells.Select(c => " [" + c.TableId + " " + c.Key.Replace('\u001F', '/') + " " + c.Header + " " + (c.ChangedHere ? "h" : "") + (c.ChangedThere ? "t" : "") + " " + c.Here + "|" + c.There + "]")) + "\n"));

        /// <summary>Whether a table's names do not tell its rows apart.</summary>
        internal static bool IsUnclear(TableContent table)
        {
            List<string> names = table.Rows.Select(r => r[0].IsBlank ? "" : table.TableId == "zones" ? r[0] + "/" + r[1] : r[0].ToString()).ToList();
            return names.Contains("") || names.Distinct().Count() < names.Count;
        }

        /// <summary>Every value typed in the tables.</summary>
        internal static HashSet<double> Values(IReadOnlyList<TableContent> tables) =>
            new HashSet<double>(tables.SelectMany(t => t.Rows.SelectMany(r => r.Skip(t.Headers.ToList().IndexOf("Row") + 1))).Select(c => c.Number));

        /// <summary>The name of a type that each row has, by the row's own number, where that is there once.</summary>
        internal static Dictionary<double, string> NamesOfTypes(IReadOnlyList<TableContent> tables, string tableId) =>
            tables.Single(t => t.TableId == tableId).Rows.GroupBy(r => r[2].Number).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.First()[tableId == "zones" ? 0 : 1].ToString());

        /// <summary>For each row's own number, that of the type its name leads to.</summary>
        internal static Dictionary<double, double> TypesOf(IReadOnlyList<TableContent> tables, string tableId)
        {
            Dictionary<string, double> types = tables[0].Rows.GroupBy(r => r[0].ToString()).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.Single()[1].Number);
            int at = tableId == "zones" ? 0 : 1;
            return tables.Single(t => t.TableId == tableId).Rows.GroupBy(r => r[2].Number).Where(g => g.Count() == 1 && types.ContainsKey(g.First()[at].ToString())).ToDictionary(g => g.Key, g => types[g.First()[at].ToString()]);
        }
    }
}
