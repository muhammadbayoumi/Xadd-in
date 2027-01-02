using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.projects;
using Platform.Tests.Editing;
using Xunit;

namespace Platform.Tests.ProjectList
{
    /// <summary>
    /// One project over several saves: each time both sides change it at random, the two are joined, and the user answers a question or leaves
    /// it (#1956, section 4.1). Every row has a number of its own, as in <see cref="ProjectJoinRandomTests"/>.
    /// </summary>
    public class ProjectQuestionRandomTests
    {
        private const int Seeds = 300;

        private static readonly ProjectFormat Format = new ProjectFormat("PileX", 1, new[] { Schema("types", new[] { "Type" }, "Type"), Schema("zones", new[] { "Type", "No." }, "Type", "No."), Schema("piles", new[] { "Mark" }, "Mark", "Type") },
            links: new[] { new KeyLink("zones", "Type", "types"), new KeyLink("piles", "Type", "types") });

        private static readonly ProjectFormat WithBands = new ProjectFormat("PileX", 1, Format.Tables.Append(Schema("bands", new[] { "Type", "No." }, "Type", "No.")).ToList(),
            links: Format.Links.Append(new KeyLink("bands", "Type", "types")).ToList());

        private static TableSchema Schema(string id, string[] keys, params string[] headers) => new TableSchema(id, "PileX_" + id, keys, headers.Concat(new[] { "Row", "A", "B" }).Select(h =>
            new ColumnSpec(h, h == "Type" || h == "Mark" ? ColumnType.Text : ColumnType.Number, required: keys.Contains(h))).ToArray(), new TableSheetLayout(id));

        private static QuestionTables Of(IReadOnlyList<TableContent> tables) => new QuestionTables(Format, Sha256Hasher.Instance, tables);

        private static IReadOnlyList<TableContent> Now(OpenProject project) => project.Tables.TableIds.Select(project.Tables.ContentOf).ToList();

        private static double RowOf(IReadOnlyList<TableContent> tables, string tableId, string key)
        {
            TableContent table = tables.Single(t => t.TableId == tableId);
            return table.Rows.Single(r => r[0].ToString() == key)[table.Headers.ToList().IndexOf("Row")].Number;
        }

        [Theory]
        [InlineData(1, 1)]
        [InlineData(2, 3)]
        [InlineData(5, 5)]
        public void A_question_waits_until_it_is_answered_and_an_answer_loses_nothing(int stepsHere, int stepsThere)
        {
            int asked = 0, renamed = 0, kept = 0;
            for (int seed = 0; seed < Seeds; seed++)
            {
                var random = new Random(seed);
                var numbers = new ProjectJoinRandomTests.Numbers(seed % 2 == 1);
                ProjectJoinRandomTests.Sides before = ProjectJoinRandomTests.Sides.Of(random, numbers, seed % 3 == 0, false);
                string text = null, story = "seed " + seed;

                // For each question, by its row: what was typed here since the version its new rows came of.
                var typed = new Dictionary<string, HashSet<double>>();
                for (int save = 0; save < 4; save++)
                {
                    ProjectJoinRandomTests.Sides here = before.Copy(), there = before.Copy();
                    for (int i = 0; i < stepsHere; i++) here.Step(random, numbers, false);
                    for (int i = 0; i < stepsThere; i++) there.Step(random, numbers, false);

                    // A name that was given to another row is that row's from then on, and nobody can follow it.
                    if (!there.GivesNoNameOf(before)) break;
                    story += "\n===== " + text + "\n--- before\n" + Joins.Text(before.Tables()) + "--- here\n" + Joins.Text(here.Tables()) + "--- there\n" + Joins.Text(there.Tables());

                    IReadOnlyList<ProjectQuestion> were = QuestionText.Read(text, Of(before.Tables()), out _);
                    IReadOnlyDictionary<string, string> Names(string id) => here.NamesSince(before, id);
                    List<ProjectQuestion> mine = were.Where(q => Names(q.TableId).ContainsKey(q.Key)).Select(q => q.Named(Names(q.TableId)[q.Key], q.News.Where(Names(q.TableId).ContainsKey).Select(n => Names(q.TableId)[n]).ToList(),
                        ProjectQuestion.WithNames(Format, q.TableId, q.Row, (id, name) => Names(id).TryGetValue(name, out string now) ? now : null))).ToList();

                    // Now and then another window has answered one.
                    ProjectQuestion gone = were.Count > 0 && random.Next(4) == 0 ? were[random.Next(were.Count)] : null;
                    List<ProjectQuestion> theirs = QuestionText.Read(text, Of(there.Tables()), out _).Where(q => gone == null || !QuestionText.IsOf(q, gone.TableId, gone.Key)).ToList();

                    Joined joined = ProjectJoin.Of(Format.Tables, Format.Links, before.Tables(), here.Tables(), there.Tables(), Names);
                    story += "--- joined\n" + Joins.Text(joined.Tables) + Joins.Text(joined.Notes);
                    if (joined.Tables.Any(Joins.IsUnclear)) break;
                    IReadOnlyList<ProjectQuestion> after = OpenQuestions.After(Of(joined.Tables), joined.Notes, Of(before.Tables()), Of(there.Tables()), were, mine, theirs, Names);

                    // Those that waited wait still while their row is there, and each row kept now is asked about. A row that has another name there
                    // by now, with nothing changed here since, is gone.
                    bool IsThere(IReadOnlyList<TableContent> tables, string id, double row, params string[] names) => tables.Single(t => t.TableId == id).Rows.Any(r => r[id == "types" ? 1 : 2].Number == row && names.Contains(r[0].ToString()));
                    string Was(ProjectQuestion q) => Names(q.TableId).Single(n => n.Value == q.Key).Key;
                    var expected = new HashSet<string>(mine.Select(q => (Table: q.TableId, Row: RowOf(here.Tables(), q.TableId, q.Key), Names: new[] { q.Key, Was(q) }))
                        .Where(q => IsThere(joined.Tables, q.Table, q.Row, q.Names) && !(gone != null && gone.TableId == q.Table && gone.Key == q.Names[1] && IsThere(there.Tables(), q.Table, q.Row, gone.Key))).Select(q => (q.Table, q.Row))
                        .Concat(joined.Notes.Where(n => n.Kind == JoinNoteKind.KeptGoneThere).Select(n => (Table: n.TableId, Row: RowOf(joined.Tables, n.TableId, n.Key)))).Select(q => q.Table + " " + q.Row));
                    Assert.True(expected.SetEquals(after.Select(q => q.TableId + " " + RowOf(joined.Tables, q.TableId, q.Key))) && after.Count == expected.Count, "Asked about " + Text(after) + ". " + story);
                    Assert.True(after.All(q => q.News.Distinct().Count() == q.News.Count && q.News.All(n => n != q.Key && Of(joined.Tables).RowsOf(q.TableId, n).Count == 1)), "A name that is not there: " + Text(after) + ". " + story);

                    // It names rows that are there, those it named before and, where one of them went there, those that came.
                    foreach (ProjectQuestion question in after)
                    {
                        ProjectQuestion was = were.FirstOrDefault(w => w.TableId == question.TableId && RowOf(before.Tables(), w.TableId, w.Key) == RowOf(joined.Tables, question.TableId, question.Key));
                        List<string> came = there.Tables().Single(t => t.TableId == question.TableId).Rows.Select(r => r[0].ToString()).Except(before.Tables().Single(t => t.TableId == question.TableId).Rows.Select(r => r[0].ToString())).ToList();

                        // By its name then, which it has again where the join took the names back.
                        bool IsKnown(string name) => was != null && Names(question.TableId).Where(k => k.Value == name).Select(k => k.Key).Concat(new[] { name }).Any(n => was.News.Contains(n) && Of(there.Tables()).RowsOf(question.TableId, n).Count == 1);
                        Assert.True(question.News.Except(came).All(IsKnown), question.Key + " names a row it cannot know: " + Text(after) + ". " + story);
                        bool hasLost = was != null && was.News.Any(n => Of(there.Tables()).RowsOf(question.TableId, n).Count == 0), isNew = joined.Notes.Any(n => n.Kind == JoinNoteKind.KeptGoneThere && n.TableId == question.TableId && n.Key == question.Key);
                        Assert.True(hasLost || isNew || !question.News.Intersect(came).Any(), question.Key + " names a row that came in no one's place: " + Text(after) + ". " + story);
                    }
                    foreach (ProjectQuestion question in after)
                    {
                        string row = question.TableId + " " + RowOf(joined.Tables, question.TableId, question.Key);
                        JoinNote note = joined.Notes.FirstOrDefault(n => n.Kind == JoinNoteKind.KeptGoneThere && n.TableId == question.TableId && n.Key == question.Key);
                        if (!typed.ContainsKey(row) || (note != null && !question.News.Except(note.Rows).Any())) typed[row] = new HashSet<double>();
                        if (!numbers.IsRepeating) typed[row].UnionWith(Joins.Values(here.Tables()).Except(Joins.Values(before.Tables())));
                    }
                    asked += after.Count;

                    // Written, and opened again.
                    text = QuestionText.Of(after, Of(joined.Tables));
                    OpenProject project = Open(joined.Tables, text);
                    Assert.True(Text(project.Questions) == Text(after) && project.State == ProjectState.Saved, "Read back as " + Text(project.Questions) + ", asked as " + Text(after) + ". " + story);

                    if (project.Questions.Count > 0 && random.Next(3) > 0)
                    {
                        ProjectQuestion question = project.Questions[random.Next(project.Questions.Count)];
                        story += "--- answered " + question.Key + "\n";
                        if (question.CanRename && random.Next(4) > 0)
                        {
                            HashSet<double> values = typed[question.TableId + " " + RowOf(joined.Tables, question.TableId, question.Key)];
                            RenameWithBlankNumber(joined.Tables, question, values, story);
                            Rename(project, question, values, story);
                            renamed++;
                        }
                        else
                        {
                            Assert.Equal(EditStatus.Written, project.Keep(question).Status);
                            kept++;
                        }
                        Assert.True(project.Questions.Count == after.Count - 1 && project.State == ProjectState.UnsavedChanges, "Asked still. " + story);
                    }
                    before = ProjectJoinRandomTests.Sides.From(Now(project));
                    if (!before.Tables().Zip(Now(project), (a, b) => a.HoldsWhat(b)).All(same => same)) break;

                    // A row that was renamed there has the number of the kept one. From here on the two are two rows.
                    before.Renumber(numbers, project.Questions.Select(q => q.Key).ToList());
                    text = QuestionText.Of(project.Questions, Of(before.Tables()));
                }
            }
            Assert.True(asked > Seeds / 10 && renamed > Seeds / 40 && kept > Seeds / 100, asked + " asked, " + renamed + " renamed, " + kept + " kept: too few to tell.");
        }

        private static string Text(IEnumerable<ProjectQuestion> questions) => string.Join("; ", questions.Select(q => q.TableId + " " + q.Key + " {" + string.Join(",", q.News) + "}" + (q.CanRename ? "*" : "")));

        private static OpenProject Open(IReadOnlyList<TableContent> tables, string text)
        {
            var rig = new Rig(new PileX(format: Format));
            rig.Files.Files[Rig.TowerA] = ProjectFileRead.Of(tables, new string[0], new UnreadCell[0], null, text, false);
            return rig.Opened();
        }

        // The next save numbers the zones afresh. Try copies with No. 1 cleared under either name or both.
        private static void RenameWithBlankNumber(IReadOnlyList<TableContent> tables, ProjectQuestion question, HashSet<double> typed, string story)
        {
            if (question.TableId != "types") return;
            TableContent zones = tables[1];
            string old = question.Key, name = question.News[0];
            foreach (string[] blank in new[] { new[] { old, name }, new[] { name }, new[] { old } })
            {
                if (!blank.All(key => zones.Rows.Any(r => r[0].Text == key && r[1].Number == 1))) continue;
                TableContent[] copy = tables.ToArray();
                copy[1] = new TableContent(zones.TableId, zones.ExcelName, zones.HeaderRow, zones.Headers, zones.Rows.Select(r =>
                    r[1].Number == 1 && blank.Contains(r[0].Text) ? r.Select((c, i) => i == 1 ? CellValue.Empty : c).ToArray() : r));
                Assert.False(Joins.IsUnclear(copy[1]));
                OpenProject project = Open(copy, QuestionText.Of(new[] { question }, Of(copy)));
                Rename(project, project.Questions.Single(), typed, story + "--- blank numbers\n" + Joins.Text(copy));
            }
        }

        private static void Rename(OpenProject project, ProjectQuestion question, HashSet<double> typed, string story)
        {
            IReadOnlyList<TableContent> were = Now(project);
            string asked = Text(project.Questions), id = question.TableId, old = question.Key, name = question.News[0];
            EditTicket ticket = project.Rename(question, out IReadOnlyList<JoinNote> notes);
            IReadOnlyList<TableContent> now = Now(project);
            story += Joins.Text(now) + Joins.Text(notes);
            Assert.True(ticket.Status == EditStatus.Written, ticket.Detail + " " + story);

            // The two are one, under the new name. Each cell of it is of one of them; what was changed here stands, or is told.
            TableContent table = were.Single(t => t.TableId == id);
            IReadOnlyList<CellValue> Row(IReadOnlyList<TableContent> of, string key) => of.Single(t => t.TableId == id).Rows.SingleOrDefault(r => r[0].ToString() == key);
            IReadOnlyList<CellValue> mine = Row(were, old), theirs = Row(were, name), one = Row(now, name);
            Assert.True(Row(now, old) == null && now.Single(t => t.TableId == id).Rows.Count == table.Rows.Count - 1, "Not one row. " + story);
            for (int c = 1; c < mine.Count; c++)
            {
                question.Row.TryGetValue(table.Headers[c], out CellValue then);
                bool isTold = notes.Any(n => n.Kind == JoinNoteKind.CellsTaken && n.Cells.Any(x => x.Header == table.Headers[c] && x.Here.Equals(mine[c]) && x.There.Equals(theirs[c])));
                Assert.True(mine[c].Equals(then) ? one[c].Equals(theirs[c]) && !isTold : one[c].Equals(mine[c]) || (one[c].Equals(theirs[c]) && isTold && !theirs[c].Equals(then)), table.Headers[c] + " of " + name + ". " + story);
            }

            // Whatever was typed here since then and stood in the kept row stands in the new one now, or is told.
            HashSet<double> told = new HashSet<double>(notes.SelectMany(n => n.Cells).Select(c => c.Here.Number)), left = Joins.Values(now);
            foreach (double value in Joins.Values(were).Where(typed.Contains)) Assert.True(left.Contains(value) || told.Contains(value), value + " was typed here and is gone, untold. " + story);

            // A zone has its own Row even when No. is blank. Each stands once, all from one side.
            if (id == "types")
            {
                double[] rows = now[1].Rows.Where(r => r[0].Text == name).Select(r => r[2].Number).ToArray();
                Assert.True(rows.Distinct().Count() == rows.Length, "A zone stands twice under " + name + ". " + story);
                string Zones(IReadOnlyList<TableContent> of, string key) => string.Join("; ", of[1].Rows.Where(r => r[0].ToString() == key).Select(r => string.Join(" ", r.Skip(1))));
                bool isMine = Zones(now, name) == Zones(were, old), changed = Of(were).PartsOf(id, old)["zones"] != question.Parts["zones"];
                Assert.True(isMine || Zones(now, name) == Zones(were, name), "Zones of both. " + story);
                Assert.True(!changed || isMine || notes.Any(n => n.Kind == JoinNoteKind.PartsTaken), "Zones changed here went untold. " + story);
                IEnumerable<CellValue> Numbers(IReadOnlyList<TableContent> of, string key) => of[1].Rows.Where(r => r[0].ToString() == key).Select(r => r[1]);
                bool empty = !Numbers(were, name).Any();
                bool takeMine = empty || (changed && Of(were).PartsOf(id, name)["zones"] == question.Parts["zones"]);
                Assert.True(takeMine ? isMine : Zones(now, name) == Zones(were, name), "Wrong side's zones. " + story);
                bool missing = Numbers(were, old).Except(Numbers(now, name)).Any();
                missing |= Numbers(were, name).Any() && !Numbers(now, name).Any();
                Assert.True(!missing || notes.Any(n => n.Kind == JoinNoteKind.PartsTaken && n.TableId == "zones" && n.Key == name), "A zone went untold. " + story);

                // Answer the same question with one part of the new type in another table.
                if (empty)
                {
                    Assert.DoesNotContain(notes, n => n.Kind == JoinNoteKind.PartsTaken);
                    TableContent bands = ProjectJoinTests.Table("bands", name + " 1 1 2 3", "Type", "No.", "Row", "A", "B");
                    var again = new List<JoinNote>();
                    OpenQuestions.Renamed(new QuestionTables(WithBands, Sha256Hasher.Instance, were.Append(bands)), question, again);
                    // Where the first zones of the type were added here, the other program never had one to miss.
                    bool hadZones = question.Parts["zones"] != Of(were).PartsOf(id, "\0")["zones"];
                    string expected = hadZones && Numbers(were, old).Any() ? "PartsTaken zones " + name + "\n" : "";
                    Assert.Equal(expected, Joins.Text(again.Where(n => n.Kind == JoinNoteKind.PartsTaken)));
                }
            }

            // Every other row is as it was, and what named the kept one names the new one.
            foreach (TableContent of in were)
            {
                int at = of.Headers.ToList().IndexOf("Row"), link = of.TableId == "zones" ? 0 : of.TableId == "piles" ? 1 : -1;
                foreach (IReadOnlyList<CellValue> row in of.Rows)
                {
                    if ((of.TableId == id && (row == mine || row[0].ToString() == name || row[0].ToString() == old)) || (of.TableId == "zones" && id == "types" && (row[0].ToString() == old || row[0].ToString() == name))) continue;
                    CellValue[] then = row.Select((cell, c) => id == "types" && c == link && cell.ToString() == old ? CellValue.FromText(name) : cell).ToArray();
                    Assert.True(now.Single(t => t.TableId == of.TableId).Rows.Any(r => r.SequenceEqual(then)), "Row " + row[at] + " of " + of.TableId + " changed. " + story);
                }
            }

            // One step back, and one step on.
            project.Edits.Undo();
            Assert.True(were.Zip(Now(project), (a, b) => a.HoldsWhat(b)).All(same => same) && Text(project.Questions) == asked && project.State == ProjectState.Saved, "Not undone. " + story);
            project.Edits.Redo();
            Assert.True(now.Zip(Now(project), (a, b) => a.HoldsWhat(b)).All(same => same), "Not done again. " + story);
        }
    }
}
