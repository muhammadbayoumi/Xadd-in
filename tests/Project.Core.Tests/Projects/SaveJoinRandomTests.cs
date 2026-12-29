using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using mbi.platform.editing;
using mbi.platform.projects;
using Xunit;

namespace Platform.Tests.ProjectList
{
    /// <summary>
    /// One project in the window and in another program at once, at random (#1956, section 4.3): both type, the window saves, also while a save
    /// is on its way, saves are held and tried again, and the window takes in what came when it gets to it. Every value typed is a new one, so
    /// each can be found at the end: in the file, or in what was told, unless someone who had it before their eyes took it out.
    /// </summary>
    public class SaveJoinRandomTests
    {
        private const int Seeds = 40;

        internal static readonly ProjectFormat Format = new ProjectFormat("PileX", 1, new[] { Schema("types", new[] { "Type" }, "Type"), Schema("zones", new[] { "Type", "No." }, "Type", "No."), Schema("piles", new[] { "Mark" }, "Mark", "Type") },
            links: new[] { new KeyLink("zones", "Type", "types"), new KeyLink("piles", "Type", "types") });

        private static TableSchema Schema(string id, string[] keys, params string[] headers) => new TableSchema(id, "PileX_" + id, keys, headers.Concat(new[] { "Row", "A", "B" }).Select(h =>
            new ColumnSpec(h, h == "Type" || h == "Mark" ? ColumnType.Text : ColumnType.Number, required: keys.Contains(h))).ToArray(), new TableSheetLayout(id));

        private static HashSet<double> Values(IReadOnlyList<TableContent> tables) => Joins.Values(tables);

        [Theory]
        [InlineData(12, false, false)]
        [InlineData(40, false, false)]
        [InlineData(40, true, false)]
        [InlineData(40, false, true)]
        public void Whatever_the_order_of_saves_nothing_typed_is_lost_untold_and_the_two_end_as_one(int steps, bool isRough, bool mayDie)
        {
            int joined = 0, overlapping = 0, late = 0, clear = 0, calm = 0, deaths = 0, back = 0, settled = 0;
            for (int seed = 0; seed < Seeds; seed++)
            {
                var random = new Random(seed);
                var numbers = new ProjectJoinRandomTests.Numbers(false);
                var rig = new Rig(new PileX(format: Format));
                void Put(IReadOnlyList<TableContent> tables, string questions) => rig.Files.Files[Rig.TowerA] = ProjectFileRead.Of(tables, new string[0], new UnreadCell[0], null, questions, false);
                Put(ProjectJoinRandomTests.Sides.Of(random, numbers, seed % 3 == 0, false).Tables(), null);
                OpenProject project = rig.Opened();
                rig.Files.Holds = true;

                ProjectFileRead File() => rig.Files.Files[Rig.TowerA];
                IReadOnlyList<TableContent> Window() => project.Tables.TableIds.Select(project.Tables.ContentOf).ToList();
                var typed = new HashSet<double>();
                var told = new HashSet<double>();
                var saves = new List<Task<ProjectFileSaved>>();

                // Whether every row can be followed to the end: not once the other program gives a row the name of another, both sides give a new
                // row one name, a question makes one row of two, or a new zone or pile has the name of one that went.
                bool isClear = true, isTakenIn = true;
                IReadOnlyList<TableContent> agreed = File().Tables;
                string story = "seed " + seed + "\n--- file\n" + Joins.Text(File().Tables);

                // What one side does: values it typed count from here on, and those it took out, seeing them, do so no more. One that an Undo puts
                // back is no new one where the file had it at any time.
                var known = new HashSet<double>(Values(File().Tables));
                void Did(HashSet<double> before, HashSet<double> after)
                {
                    typed.UnionWith(after.Except(before).Except(known));
                    typed.ExceptWith(before.Except(after));
                    known.UnionWith(Values(File().Tables));
                }
                void TakeIn()
                {
                    ProjectNews news = project.TakeIn();

                    // While a save is on its way, what came before it stays where it is.
                    isTakenIn |= !project.IsSaving;
                    if (news == null) return;
                    joined++;
                    isClear &= !news.Notes.Any(n => n.Kind == JoinNoteKind.NameTwice || (n.Kind == JoinNoteKind.CellsTaken && n.TableId == "zones") || n.Cells.Any(c => c.Header == "Row"));
                    told.UnionWith(news.Notes.SelectMany(n => n.Cells).SelectMany(c => new[] { c.Here, c.There }).Where(v => v.Kind == CellKind.Number).Select(v => v.Number));
                    story += "--- took in\n" + Joins.Text(Window()) + Joins.Text(news.Notes);
                }

                void Types()
                {
                    HashSet<double> before = Values(Window());
                    string did = Edit(project, random, numbers);
                    isClear &= !did.Contains("answered") && !agreed.Single(t => t.TableId == "piles").Rows.Any(r => did == "new pile " + r[0]);
                    Did(before, Values(Window()));
                    story += "window: " + did + "\n";
                }

                // Every save on its way comes to its end.
                void Settle()
                {
                    while (rig.Files.HeldSaves.Count > 0)
                    {
                        rig.Files.HeldSaves.Dequeue().SetResult(null);
                        SettleDown(rig, saves);
                        isTakenIn = false;
                        known.UnionWith(Values(File().Tables));
                    }
                    Assert.True(saves.All(s => s.IsCompleted), "A save does not end. " + story);
                }

                // The program ends without a word, with whatever is on its way, and the next one goes on from the copy, or from the file where nothing
                // was unsaved. What was typed since the last copy is gone; where the copy is up to date, nothing is.
                void Dies()
                {
                    // One time in two all is still and one edit follows, so that a copy is asked for after a save and after a join too (#2481).
                    bool isStill = random.Next(2) == 0;
                    if (isStill)
                    {
                        Settle();
                        TakeIn();
                        if (!ReferenceEquals(agreed, File().Tables)) agreed = File().Tables;
                        Types();
                    }
                    deaths++;
                    bool isKept = random.Next(3) > 0;
                    if (isKept) rig.CopyTimePasses();
                    HashSet<double> before = Values(Window());
                    IReadOnlyList<TableContent> was = Window();
                    int questions = project.Questions.Count;
                    bool isUnsaved = project.HasUnsavedWork;
                    RecoveryCopy copy = rig.Copies.Kept.Values.SingleOrDefault();
                    rig.Files.HeldSaves.Clear();
                    saves.Clear();
                    rig = new Rig(rig, new PileX(format: Format));
                    project = rig.Projects.BringBackAsync().Result.SingleOrDefault();
                    Assert.Equal(copy != null, project != null);
                    if (isKept && isTakenIn) Assert.True(isUnsaved == (copy != null), "Unsaved work and its copy: " + isUnsaved + ", " + (copy != null) + ". " + story);
                    if (project != null) back++;
                    if (isStill && isKept && copy != null) settled++;
                    project = project ?? rig.Opened();
                    agreed = copy != null ? copy.Version.Content.Tables : File().Tables;
                    story += "--- died" + (isKept ? ", its copy up to date" : "") + "\n" + Joins.Text(Window());
                    if (isKept && isTakenIn && copy != null) Assert.True(Same(was, Window()) && questions == project.Questions.Count, "Not as it was: " + questions + " and " + project.Questions.Count + " questions, state " + project.State + ".\n--- it was\n" + Joins.Text(was) + story);
                    typed.ExceptWith(before.Except(Values(Window())));

                    // What a join told goes with the program where the window had not asked for it yet.
                    // That is what the copy's own version of the file has and the project let go; what Excel typed after that is still to come.
                    HashSet<double> here = Values(Window()), both = Values(agreed), there = Values(File().Tables);
                    if (!isTakenIn) typed.RemoveWhere(v => !here.Contains(v) && (both.Contains(v) || !there.Contains(v)));
                    isClear &= isTakenIn;
                    isTakenIn = true;
                }
                for (int step = 0; step < steps; step++)
                {
                    int what = random.Next(10);
                    if (what == 9 && mayDie && random.Next(2) == 0) Dies();
                    if (what < 4) Types();
                    else if (what < 6)
                    {
                        HashSet<double> before = Values(File().Tables);
                        ProjectJoinRandomTests.Sides excel = ProjectJoinRandomTests.Sides.From(File().Tables);
                        excel.Step(random, numbers, isRough);
                        Put(excel.Tables(), File().OpenQuestions);
                        isClear &= excel.GivesNoNameOf(ProjectJoinRandomTests.Sides.From(agreed));
                        HashSet<double> after = Values(File().Tables);
                        known.ExceptWith(after.Except(before));
                        Did(before, after);
                        story += "--- excel\n" + Joins.Text(File().Tables);
                    }
                    else if (what < 8)
                    {
                        if (saves.Any(s => !s.IsCompleted)) overlapping++;
                        saves.Add(rig.Projects.SaveAsync(project));
                        story += "save " + saves.Count + "\n";
                    }
                    else if (what < 9 && rig.Files.HeldSaves.Count > 0)
                    {
                        IReadOnlyList<TableContent> before = File().Tables;
                        rig.Files.HeldSaves.Dequeue().SetResult(null);
                        SettleDown(rig, saves);
                        isTakenIn = false;
                        if (!ReferenceEquals(before, File().Tables)) agreed = File().Tables;
                        known.UnionWith(Values(File().Tables));
                        story += "--- a save went on\n" + Joins.Text(File().Tables);
                        if (random.Next(2) == 0) late += saves.All(s => s.IsCompleted) ? 1 : 0;
                        else TakeIn();
                    }
                    if (what >= 6 && what < 8) SettleDown(rig, saves);

                    // Each row of the file is known by the name it has in the window: the two have one number.
                    if (!project.IsSaving && isTakenIn && isClear)
                    {
                        foreach (TableContent table in agreed)
                        {
                            int at = table.Headers.ToList().IndexOf("Row"), keys = table.TableId == "zones" ? 2 : 1;
                            IReadOnlyList<CellValue> By(TableContent of, string name) => of.Rows.Single(r => string.Join("\u001F", r.Take(keys)) == name);
                            foreach (KeyValuePair<string, string> name in project.NamesSinceFile(table.TableId))
                                Assert.True(By(table, name.Key)[at].Equals(By(project.Tables.ContentOf(table.TableId), name.Value)[at]), "In " + table.TableId + " the file's " + name.Key + " is taken for " + name.Value + " " + string.Join("|", By(table, name.Key)) + " and " + string.Join("|", By(project.Tables.ContentOf(table.TableId), name.Value)) + ". " + story);
                        }
                    }

                    // Saved means that the file has all that the window has. What came and is not taken in yet is in the file alone.
                    if (!project.IsSaving && isTakenIn && ReferenceEquals(agreed, File().Tables))
                    {
                        calm++;
                        Assert.True(project.State != ProjectState.Saved || Same(Window(), File().Tables), "Saved, and it is not. " + story);
                    }
                }

                // Everything comes to its end: what is on its way, what came, and what is typed still.
                for (int i = 0; i < 40; i++)
                {
                    Settle();
                    TakeIn();
                    if (project.State == ProjectState.Saved && Same(Window(), File().Tables)) break;
                    saves.Add(rig.Projects.SaveAsync(project));
                    SettleDown(rig, saves);
                    story += "save at the end\n";
                }
                story += "--- file at the end\n" + Joins.Text(File().Tables) + "--- window at the end\n" + Joins.Text(Window());

                // One that the other program overtakes again and again says so, and the next one saves.
                Assert.True(saves.All(s => s.Result.Problem == FileProblem.None || s.Result.Problem == FileProblem.Changed) && (saves.Count == 0 || saves.Last().Result.Problem == FileProblem.None), string.Join(",", saves.Select(s => s.Result.Problem)) + ". " + story);
                Assert.True(Same(Window(), File().Tables) && project.State == ProjectState.Saved && !project.HasUnsavedWork, "The two are not one: " + project.State + ". " + story);
                rig.CopyTimePasses();
                Assert.True(rig.Copies.Kept.Count == 0, "A copy is left of what is saved. " + story);
                if (isClear) clear++;
                foreach (TableContent table in isClear ? File().Tables : new TableContent[0])
                {
                    int at = table.Headers.ToList().IndexOf("Row");
                    foreach (IReadOnlyList<CellValue> row in table.Rows)
                        Assert.True(row.Skip(at + 1).All(v => numbers.RowOf[v.Number] == row[at].Number), "A value on another row in " + table.TableId + ": " + string.Join("|", row) + ". " + story);
                }
                List<double> lost = typed.Except(Values(File().Tables)).Except(told).ToList();
                Assert.True(lost.Count == 0, "Typed, and neither kept nor told: " + string.Join(", ", lost) + ". " + story);
            }
            Assert.True(joined > Seeds / 2 && overlapping > Seeds / 10 && late > 0 && clear > 0 && calm > Seeds && (!mayDie || (deaths > Seeds && back > Seeds / 2 && settled > Seeds / 2)), joined + " joined, " + overlapping + " overlapping, " + late + " taken in late, " + clear + " to follow every row in, " + calm + " times all still, " + deaths + " deaths, " + settled + " of them after all was still and with their last edit kept, " + back + " brought back: too few to tell.");
        }

        internal static bool Same(IReadOnlyList<TableContent> a, IReadOnlyList<TableContent> b) => a.Zip(b, (x, y) => x.HoldsWhat(y)).All(same => same);

        // A save goes on by itself until it is held again, or ends.
        private static void SettleDown(Rig rig, List<Task<ProjectFileSaved>> saves)
        {
            int held = -1;
            Assert.True(System.Threading.SpinWait.SpinUntil(() =>
            {
                held = rig.Files.HeldSaves.Count;
                return saves.All(s => s.IsCompleted) || held > 0;
            }, 10000), "Nothing goes on.");
        }

        // What a user does besides: numbers types or piles anew, and puts a zone in at the top or takes one out.
        private static string Renumber(OpenProject project, Random random, ProjectJoinRandomTests.Numbers numbers)
        {
            IReadOnlyList<RowSnapshot> Of(string table) => project.Edits.Current.Tables[table].Rows;
            RowRef Ref(RowSnapshot row) => new RowRef(row.Key, row.SheetRow);
            string Free(string letter, string table) => Enumerable.Range(1, 9).Select(i => letter + i).Where(n => Of(table).All(r => r.Key != n)).OrderBy(_ => random.Next()).FirstOrDefault();
            string kind = new[] { "types", "piles", "zones" }[random.Next(3)];
            string Submit(EditBatch batch, string did) { EditTicket t = project.Edits.Submit(batch); return did + (t.Status == EditStatus.Written ? "" : " " + t.Refusal); }
            string Name(string table, string from, string to)
            {
                var batch = new EditBatch("Rename");
                batch.Set(table, Ref(Of(table).Single(r => r.Key == from)), table == "types" ? "Type" : "Mark", CellValue.FromText(to));
                if (table == "types") foreach (string part in new[] { "zones", "piles" }) foreach (RowSnapshot row in Of(part).Where(r => r["Type"].ToString() == from)) batch.Set(part, Ref(row), "Type", CellValue.FromText(to));
                return Submit(batch, from + " is " + to);
            }
            if (kind != "zones")
            {
                List<RowSnapshot> two = Of(kind).OrderBy(_ => random.Next()).Take(2).ToList();
                string free = Free(kind == "types" ? "P" : "K", kind);
                if (two.Count < 2 || free == null || Of(kind).GroupBy(r => r.Key).Any(g => g.Count() > 1)) return "nothing";
                string a = two[0].Key, b = two[1].Key;
                return Name(kind, b, free) + ", " + Name(kind, a, b);
            }
            RowSnapshot zone = Of("zones").Count == 0 ? null : Of("zones")[random.Next(Of("zones").Count)];
            if (zone == null) return "nothing";
            string type = zone["Type"].ToString();
            List<RowSnapshot> all = Of("zones").Where(r => r["Type"].ToString() == type).ToList();
            var zones = new EditBatch("Zones");
            if (random.Next(3) > 0)
            {
                foreach (RowSnapshot row in all) zones.Set("zones", Ref(row), "No.", CellValue.FromNumber(row["No."].Number + 1));
                double number = numbers.Row();
                zones.InsertRow("zones", Of("zones").ToList().IndexOf(all[0]), new Dictionary<string, CellValue> { ["Type"] = CellValue.FromText(type), ["No."] = CellValue.FromNumber(1), ["Row"] = CellValue.FromNumber(number), ["A"] = CellValue.FromNumber(numbers.Value(number)), ["B"] = CellValue.FromNumber(numbers.Value(number)) });
                return Submit(zones, "zone " + number + " in at the top of " + type);
            }
            foreach (RowSnapshot row in all.Where(r => r["No."].Number > zone["No."].Number)) zones.Set("zones", Ref(row), "No.", CellValue.FromNumber(row["No."].Number - 1));
            zones.DeleteRow("zones", Ref(zone));
            return Submit(zones, "zone " + zone.Key.Replace('\u001F', '/') + " out");
        }

        // One thing a user does in the window. A row and its parts are named together, as the window's pages do it.
        internal static string Edit(OpenProject project, Random random, ProjectJoinRandomTests.Numbers numbers)
        {
            TableSnapshot types = project.Edits.Current.Tables["types"], zones = project.Edits.Current.Tables["zones"], piles = project.Edits.Current.Tables["piles"];
            RowSnapshot Any(TableSnapshot table) => table.Rows.Count == 0 ? null : table.Rows[random.Next(table.Rows.Count)];
            RowRef Ref(RowSnapshot row) => new RowRef(row.Key, row.SheetRow);
            string Free(string letter, TableSnapshot table) => Enumerable.Range(1, 9).Select(i => letter + i).Where(n => table.Rows.All(r => r.Key != n)).OrderBy(_ => random.Next()).FirstOrDefault();
            RowSnapshot type = Any(types), zone = Any(zones), pile = Any(piles);
            CellValue New(RowSnapshot row) => CellValue.FromNumber(numbers.Value(row["Row"].Number));
            var batch = new EditBatch("A step");
            string did;
            switch (random.Next(12))
            {
                case 0:
                case 1:
                    if (type == null) return "nothing";
                    batch.Set("types", Ref(type), random.Next(2) == 0 ? "A" : "B", New(type));
                    did = "type " + type.Key;
                    break;
                case 2:
                    if (zone == null) return "nothing";
                    batch.Set("zones", Ref(zone), "A", New(zone));
                    did = "zone " + zone.Key.Replace('\u001F', '/');
                    break;
                case 3:
                    if (pile == null) return "nothing";
                    batch.Set("piles", Ref(pile), "B", New(pile));
                    did = "pile " + pile.Key;
                    break;
                case 4:
                    string name = Free("P", types);
                    if (type == null || name == null) return "nothing";
                    batch.Set("types", Ref(type), "Type", CellValue.FromText(name));
                    foreach (RowSnapshot row in zones.Rows.Where(r => r["Type"].ToString() == type.Key)) batch.Set("zones", Ref(row), "Type", CellValue.FromText(name));
                    foreach (RowSnapshot row in piles.Rows.Where(r => r["Type"].ToString() == type.Key)) batch.Set("piles", Ref(row), "Type", CellValue.FromText(name));
                    did = type.Key + " is " + name;
                    break;
                case 5:
                    string mark = Free("K", piles);
                    if (mark == null || type == null) return "nothing";
                    double number = numbers.Row();
                    batch.InsertRow("piles", piles.BodyRowCount, new Dictionary<string, CellValue>
                    {
                        ["Mark"] = CellValue.FromText(mark), ["Type"] = CellValue.FromText(type.Key), ["Row"] = CellValue.FromNumber(number), ["A"] = CellValue.FromNumber(numbers.Value(number)), ["B"] = CellValue.FromNumber(numbers.Value(number)),
                    });
                    did = "new pile " + mark;
                    break;
                case 6:
                    if (pile == null) return "nothing";
                    batch.DeleteRow("piles", Ref(pile));
                    did = "pile " + pile.Key + " deleted";
                    break;
                case 7:
                    if (type == null) return "nothing";
                    batch.DeleteRow("types", Ref(type));
                    foreach (RowSnapshot row in zones.Rows.Where(r => r["Type"].ToString() == type.Key)) batch.DeleteRow("zones", Ref(row));
                    did = "type " + type.Key + " deleted";
                    break;
                case 8:
                case 9:
                case 10:
                    return Renumber(project, random, numbers);
                default:
                    ProjectQuestion question = project.Questions.FirstOrDefault();
                    if (question != null && random.Next(2) == 0) return (question.CanRename ? project.Rename(question, out _) : project.Keep(question)).Status + ": answered " + question.Key;
                    if (!project.Edits.CanUndo) return "nothing";
                    string step = project.Edits.UndoDescription;
                    return "undo " + step + ": " + project.Edits.Undo().Status;
            }
            EditTicket ticket = project.Edits.Submit(batch);
            return did + (ticket.Status == EditStatus.Written ? "" : " " + ticket.Refusal);
        }
    }
}
