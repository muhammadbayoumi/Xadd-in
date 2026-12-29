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
    /// A save onto a file that another program changed meanwhile (#1956, sections 4.1 and 4.3): the two are joined and written, and the window
    /// takes in what came. The join's own rules are <see cref="ProjectJoinTests"/>'s and <see cref="ProjectQuestionTests"/>'s.
    /// </summary>
    public class SaveJoinTests
    {
        private const string Types = "P1 600 150; P2 700 200", Zones = "P1 1 10; P1 2 20; P2 1 30", Piles = "K1 P1 -1; K2 P1 -2; K3 P2 -3";

        private readonly PileX _product = new PileX(format: ProjectQuestionTests.Format);
        private readonly Rig _rig;
        private OpenProject _project;

        public SaveJoinTests()
        {
            _rig = new Rig(_product);
            Excel();
            _project = _rig.Opened();
        }

        private static TableContent[] Tables(string types = Types, string zones = Zones, string piles = Piles) => new[]
        {
            ProjectJoinTests.Table("types", types, "Type", "Diameter", "Pitch"), ProjectJoinTests.Table("zones", zones, "Type", "No.", "Length"), ProjectJoinTests.Table("piles", piles, "Mark", "Type", "Level"),
        };

        /// <summary>Another program saves the file.</summary>
        private void Excel(string types = Types, string zones = Zones, string piles = Piles, string questions = null, bool date1904 = false, string missing = null, UnreadCell unread = null) =>
            _rig.Files.Files[Rig.TowerA] = ProjectFileRead.Of(Tables(types, zones, piles), missing == null ? new string[0] : new[] { missing }, unread == null ? new UnreadCell[0] : new[] { unread }, null, questions, date1904);

        private Task<ProjectFileSaved> Save() => _rig.Projects.SaveAsync(_project);

        private void Saved(string with = null) => Assert.Equal((FileProblem.None, with), (Save().Result.Problem, _rig.Files.Saves.Last().Content.OpenQuestions == null ? null : "questions"));

        private static string Rows(TableContent table) => string.Join("; ", table.Rows.Select(r => string.Join(" ", r.Select(c => c.IsBlank ? "_" : c.ToString()))));

        private static string All(IEnumerable<TableContent> tables) => string.Join(" | ", tables.Select(Rows));

        private string File => All(_rig.Files.Files[Rig.TowerA].Tables);

        private string Window => All(_project.Tables.TableIds.Select(_project.Tables.ContentOf));

        private static string Told(ProjectNews news) => news == null ? null : Joins.Text(news.Notes).TrimEnd('\n') + string.Concat(news.Arrivals.Select(a => " " + a.TableId + " +" + a.Added + " -" + a.Deleted + " ~" + a.Changed));

        [Fact]
        public void The_file_has_both_and_the_window_takes_in_what_came()
        {
            _project.Set("types", "P1", "Pitch", 160);
            Excel("P1 600 150; P2 710 200", piles: Piles + "; K4 P2 -4");
            Saved();
            const string both = "P1 600 160; P2 710 200 | " + Zones + " | " + Piles + "; K4 P2 -4";
            Assert.Equal((both, "P1 600 160; P2 700 200 | " + Zones + " | " + Piles), (File, Window));

            // The project holds nothing that its file lacks.
            Assert.Equal((ProjectState.Saved, false), (_project.State, _project.HasUnsavedWork));
            _rig.Told = 0;
            Assert.Equal(" types +0 -0 ~1 piles +1 -0 ~0", Told(_project.TakeIn()));
            Assert.Equal(_project.Edits.Current.Fingerprint, _project.Results.InputFingerprint);
            Assert.Equal((both, ProjectState.Saved, 1), (Window, _project.State, _rig.Told));
            Assert.Null(_project.TakeIn());

            // From here on the file's version is what both know.
            _project.Set("types", "P2", "Pitch", 5);
            Assert.Equal(ProjectState.UnsavedChanges, _project.State);
            Saved();
            Assert.Equal((Window, "P1 600 160; P2 710 5"), (File, Rows(_rig.Files.Files[Rig.TowerA].Tables[0])));
            Assert.Null(_project.TakeIn());
        }

        [Fact]
        public void A_file_nobody_changed_is_saved_as_ever()
        {
            _project.Set("types", "P1", "Pitch", 160);
            Saved();
            Assert.Equal((1, Window, true), (_rig.Files.Saves.Count, File, _project.TakeIn() == null));
        }

        [Fact]
        public void The_schedule_in_the_file_is_of_the_joined_project()
        {
            Excel(piles: Piles + "; K4 P2 -4; K5 P2 -5");
            _project.Do(b => b.DeleteRow("piles", _project.Row("piles", "K1")));
            Saved();
            ProjectFileContent content = _rig.Files.Saves.Last().Content;
            Assert.Equal(4, content.Results.Sheets.Sheets.Single().Tables.Single().Rows.Single()[1].Number);
            Assert.Equal("Tower A", content.Results.Sheets.Stamp.WorkbookName);

            // And the window shows that one, which is of the tables it takes in.
            Assert.Equal(4, _project.ReadResults(PileX.Count).Snapshot.Rows.Single()["Piles"].Number);
            _project.TakeIn();
            Assert.Equal(_project.Edits.Current.Fingerprint, content.Results.InputFingerprint);

            // It was worked out on tables of its own, which are gone again.
            Assert.Equal((2, true, false), (_product.All.Count, _product.All[1].Disposed, _product.All[0].Disposed));
        }

        [Fact]
        public void A_schedule_that_cannot_be_worked_out_is_said_and_the_project_is_saved()
        {
            Excel(piles: Piles + "; K4 P2 -4");
            _project.Set("types", "P1", "Pitch", 160);
            _product.Calculating = project =>
            {
                if (project.Edits.Current.Tables["piles"].Rows.Count == 4) return "Four piles are too many.";
                PileX.Give(project, 3);
                return null;
            };
            ProjectFileSaved saved = Save().Result;
            Assert.Equal((FileProblem.None, "Four piles are too many."), (saved.Problem, saved.ResultsReason));
            Assert.Null(_rig.Files.Saves.Last().Content.Results);

            // The window keeps the one it has, which is not of the tables that come.
            Assert.Equal(3, PilesInResults());
            _project.TakeIn();
            Assert.NotEqual(_project.Edits.Current.Fingerprint, _project.Results.InputFingerprint);
        }

        private double? PilesInResults() => _project.ReadResults(PileX.Count).Snapshot.Rows.Single()["Piles"].Number;

        // #2801: the save works out the joined project's schedule, and one that the user made since is newer than that.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_schedule_made_while_the_save_joins_stays(bool isMade)
        {
            _project.Set("types", "P1", "Pitch", 160);
            Excel(piles: Piles + "; K4 P2 -4");
            _rig.Files.Holds = true;
            Task<ProjectFileSaved> save = Save();
            _project.Do(b => b.DeleteRow("piles", _project.Row("piles", "K1")));
            if (isMade) Assert.Null(_project.Work.Calculate());
            ProjectFileResults made = _project.Results;
            Release(save);

            // The file has the joined one either way.
            Assert.Equal((FileProblem.None, 4d), (save.Result.Problem, _rig.Files.Saves.Last().Content.Results.Sheets.Sheets.Single().Tables.Single().Rows.Single()[1].Number));
            Assert.Equal(isMade, ReferenceEquals(made, _project.Results));
            Assert.Equal(isMade ? 2 : 4, PilesInResults());

            // What came is not in it, and the project says so until it is made again.
            _project.TakeIn();
            Assert.NotEqual(_project.Edits.Current.Fingerprint, _project.Results.InputFingerprint);
            Assert.Null(_project.Work.Calculate());
            Assert.Equal((3d, _project.Edits.Current.Fingerprint), (PilesInResults(), _project.Results.InputFingerprint));
        }

        // The project had none before, so nothing says by itself that this one is newer than what the save took.
        [Fact]
        public void The_first_schedule_of_a_project_stays_where_it_is_made_while_a_save_joins()
        {
            string path = Rig.TowerA.Replace("Tower A", "Tower B");
            void File(string piles) => _rig.Files.Files[path] = ProjectFileRead.Of(Tables(piles: piles), new string[0], new UnreadCell[0], null, null, false);
            File(Piles);
            _product.Calculating = _ => "Not yet.";
            _project = _rig.Opened(path);
            Assert.Null(_project.Results);
            _project.Set("types", "P1", "Pitch", 160);
            File(Piles + "; K4 P2 -4");
            _rig.Files.Holds = true;
            Task<ProjectFileSaved> save = Save();
            _product.Calculating = null;
            _project.Do(b => b.DeleteRow("piles", _project.Row("piles", "K1")));
            Assert.Null(_project.Work.Calculate());
            ProjectFileResults made = _project.Results;
            Release(save);
            Assert.Equal((FileProblem.None, 4d), (save.Result.Problem, _rig.Files.Saves.Last().Content.Results.Sheets.Sheets.Single().Tables.Single().Rows.Single()[1].Number));
            Assert.Same(made, _project.Results);
        }

        // The same tables worked out again are no newer than what the save took: the joined schedule comes in, and is right once the tables are.
        [Fact]
        public void A_schedule_made_again_of_the_same_tables_gives_way_to_the_joined_one()
        {
            _project.Set("types", "P1", "Pitch", 160);
            Excel(piles: Piles + "; K4 P2 -4");
            _rig.Files.Holds = true;
            Task<ProjectFileSaved> save = Save();
            Assert.Null(_project.Work.Calculate());
            Release(save);
            Assert.Equal(4, PilesInResults());
            _project.TakeIn();
            Assert.Equal(_project.Edits.Current.Fingerprint, _project.Results.InputFingerprint);
        }

        // The first save's join puts a schedule in the window that is of no table there. The window's own, worked out again, is still no newer than what the second took.
        [Fact]
        public void A_schedule_made_again_between_two_saves_that_join_gives_way_to_the_second_ones()
        {
            _project.Set("types", "P1", "Pitch", 160);
            Excel(piles: Piles + "; K4 P2 -4");
            _rig.Files.Holds = true;
            Task<ProjectFileSaved> first = Save(), second = Save();
            _rig.Files.HeldSaves.Dequeue().SetResult(null);
            Assert.True(System.Threading.SpinWait.SpinUntil(() => _rig.Files.HeldSaves.Count > 0, 10000));
            _rig.Files.HeldSaves.Dequeue().SetResult(null);
            Assert.True(System.Threading.SpinWait.SpinUntil(() => first.IsCompleted && _rig.Files.HeldSaves.Count > 0, 10000));
            Assert.Equal(4, PilesInResults());
            Assert.Null(_project.Work.Calculate());
            Assert.Equal(3, PilesInResults());
            Release(first, second);
            Assert.Equal(4, PilesInResults());
            _project.TakeIn();
            Assert.Equal(_project.Edits.Current.Fingerprint, _project.Results.InputFingerprint);
        }

        // A pile goes, a schedule is made without it, and the pile comes back. Where it was there as the save was taken, the joined schedule is the right one; where it
        // was not, the window's is.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void The_window_shows_the_schedule_of_its_tables_whatever_was_undone_while_the_save_joins(bool isTakenWithIt)
        {
            _product.Calculating = project =>
            {
                int piles = project.Edits.Current.Tables["piles"].Rows.Count;
                if (!isTakenWithIt && piles == 2) return "Two piles are too few.";
                PileX.Give(project, piles);
                return null;
            };
            _project.Set("types", "P1", "Pitch", 160);
            Assert.Null(_project.Work.Calculate());
            Excel(piles: Piles + "; K4 P2 -4");
            _rig.Files.Holds = true;
            void Goes() => _project.Do(b => b.DeleteRow("piles", _project.Row("piles", "K1")));
            if (!isTakenWithIt) Goes();
            Task<ProjectFileSaved> save = Save();
            if (isTakenWithIt)
            {
                Goes();
                Assert.Null(_project.Work.Calculate());
                Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            }
            else
            {
                Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
                Assert.Null(_project.Work.Calculate());
            }
            ProjectFileResults own = _project.Results;
            Release(save);
            Assert.Equal(!isTakenWithIt, ReferenceEquals(own, _project.Results));
            if (!isTakenWithIt) Assert.Equal(_project.Edits.Current.Fingerprint, _project.Results.InputFingerprint);
            _project.TakeIn();
            Assert.Equal(isTakenWithIt, _project.Edits.Current.Fingerprint == _project.Results.InputFingerprint);
        }

        // The second save has no schedule of its own as it is taken, only of what it joins. That is newer than the one that the first save joined.
        [Fact]
        public void The_joined_schedule_of_a_later_save_comes_in_where_its_own_could_not_be_worked_out()
        {
            _project.Set("types", "P1", "Pitch", 160);
            Excel(piles: Piles + "; K4 P2 -4");
            _product.Calculating = project =>
            {
                int piles = project.Edits.Current.Tables["piles"].Rows.Count;
                if (piles == 2) return "Two piles are too few.";
                PileX.Give(project, piles);
                return null;
            };
            _rig.Files.Holds = true;
            Task<ProjectFileSaved> first = Save();
            _project.Do(b => b.DeleteRow("piles", _project.Row("piles", "K1")));
            Task<ProjectFileSaved> second = Save();
            Assert.Equal(3, PilesInResults());
            Release(first, second);
            Assert.Equal((FileProblem.None, 3d), (second.Result.Problem, PilesInResults()));
            _project.TakeIn();
            Assert.Equal(_project.Edits.Current.Fingerprint, _project.Results.InputFingerprint);
        }

        // The schedule that the second save took is newer than the first one's, and gives way to the one that this save joins.
        [Fact]
        public void The_schedule_of_a_later_save_stays_as_the_one_before_it_ends()
        {
            _project.Set("types", "P1", "Pitch", 160);
            Excel(piles: Piles + "; K4 P2 -4");
            _rig.Files.Holds = true;
            Task<ProjectFileSaved> first = Save();
            _project.Do(b => b.DeleteRow("piles", _project.Row("piles", "K1")));
            Task<ProjectFileSaved> second = Save();
            ProjectFileResults taken = _project.Results;
            Assert.Equal(2, PilesInResults());
            _rig.Files.HeldSaves.Dequeue().SetResult(null);
            Assert.True(System.Threading.SpinWait.SpinUntil(() => _rig.Files.HeldSaves.Count > 0, 10000));
            _rig.Files.HeldSaves.Dequeue().SetResult(null);
            Assert.True(System.Threading.SpinWait.SpinUntil(() => first.IsCompleted && _rig.Files.HeldSaves.Count > 0, 10000));
            Assert.Same(taken, _project.Results);
            Release(first, second);
            Assert.Equal((FileProblem.None, 3d), (second.Result.Problem, PilesInResults()));
            _project.TakeIn();
            Assert.Equal(_project.Edits.Current.Fingerprint, _project.Results.InputFingerprint);
        }

        [Fact]
        public void What_is_typed_while_the_save_runs_stays_and_is_unsaved()
        {
            _project.Set("types", "P1", "Pitch", 160);
            Excel("P1 620 150; P2 700 210");
            _rig.Files.Holds = true;
            Task<ProjectFileSaved> save = Save();
            _project.Set("types", "P2", "Pitch", 220);
            _project.Set("piles", "K1", "Level", -9);
            Assert.Null(_project.TakeIn());
            Release(save);

            Assert.Equal(("P1 620 160; P2 700 210", ProjectState.UnsavedChanges), (Rows(_rig.Files.Files[Rig.TowerA].Tables[0]), _project.State));
            Assert.Equal("ChangedTwice types P1 [types P1 Pitch h 160|150] [piles K1 Level h -9|-1] [types P1 Diameter t 600|620]\nCellsTaken types P2 [types P2 Pitch ht 220|210] types +0 -0 ~2", Told(_project.TakeIn()));
            Assert.Equal(("P1 620 160; P2 700 210 | " + Zones + " | K1 P1 -9; K2 P1 -2; K3 P2 -3", ProjectState.UnsavedChanges), (Window, _project.State));
            _rig.Files.Holds = false;
            Saved();
            Assert.Equal((Window, ProjectState.Saved), (File, _project.State));
        }

        // Lets a held save, and whatever it tries again, end.
        private void Release(params Task[] saves)
        {
            while (!saves.All(s => s.IsCompleted))
            {
                Assert.True(System.Threading.SpinWait.SpinUntil(() => _rig.Files.HeldSaves.Count > 0 || saves.All(s => s.IsCompleted), 10000), "Nothing goes on.");

                // One that is held as these end is the next save's: that begins only once they have ended.
                if (saves.All(s => s.IsCompleted)) return;
                _rig.Files.HeldSaves.Dequeue().SetResult(null);
            }
        }

        // The second save was pressed before the first one's join was known. Written as it was taken, it would take Excel's pile out again.
        [Fact]
        public void A_save_pressed_while_another_joins_keeps_what_that_one_brought()
        {
            _project.Set("types", "P1", "Pitch", 160);
            Excel(piles: Piles + "; K4 P2 -4");
            _rig.Files.Holds = true;
            Task<ProjectFileSaved> first = Save();
            _project.Set("types", "P1", "Pitch", 170);
            _project.Rename("P2", "P5");
            Task<ProjectFileSaved> second = Save();

            // Renamed again after the second one was taken: that one goes by the name it was taken with.
            _project.Rename("P5", "P6");
            _project.Set("types", "P1", "Pitch", 180);

            // While the second one is on its way, nothing is taken in and nothing told.
            _rig.Files.HeldSaves.Dequeue().SetResult(null);
            Assert.True(System.Threading.SpinWait.SpinUntil(() => _rig.Files.HeldSaves.Count > 0, 10000));
            _rig.Files.HeldSaves.Dequeue().SetResult(null);
            Assert.True(System.Threading.SpinWait.SpinUntil(() => first.IsCompleted && _rig.Files.HeldSaves.Count > 0, 10000));
            Assert.Equal((true, 3), (_project.TakeIn() == null, _project.Tables.ContentOf("piles").Rows.Count));
            Release(first, second);
            Assert.Equal((FileProblem.None, FileProblem.None), (first.Result.Problem, second.Result.Problem));
            Assert.Equal("P1 600 170; P5 700 200 | " + Zones + " | " + Piles + "; K4 P5 -4", File);
            Assert.Equal(" piles +1 -0 ~0", Told(_project.TakeIn()));
            Assert.Equal(("P1 600 180; P6 700 200 | " + Zones + " | " + Piles + "; K4 P6 -4", ProjectState.UnsavedChanges), (Window, _project.State));
        }

        // Pressed again before the window took anything in.
        [Fact]
        public void The_next_save_takes_in_what_came_first()
        {
            _project.Set("types", "P1", "Pitch", 160);
            Excel(piles: Piles + "; K4 P2 -4");
            Saved();
            _project.Set("types", "P1", "Pitch", 170);
            Saved();
            Assert.Equal(("P1 600 170; P2 700 200 | " + Zones + " | " + Piles + "; K4 P2 -4", ProjectState.Saved), (File, _project.State));
            Assert.Equal(4, _rig.Files.Saves.Last().Content.Results.Sheets.Sheets.Single().Tables.Single().Rows.Single()[1].Number);
            Assert.Equal((File, " piles +1 -0 ~0"), (Window, Told(_project.TakeIn())));
        }

        [Fact]
        public void Names_given_here_go_on_from_one_join_to_the_next()
        {
            _project.Rename("P1", "P9");
            Excel("P1 610 150; P2 700 200");
            Saved();
            _project.TakeIn();
            Assert.Equal("P9 610 150; P2 700 200", Rows(_project.Tables.ContentOf("types")));

            // The file has P9 by now, and P9 becomes P8 here, once before a save and once while it runs.
            _project.Rename("P9", "P8");
            Excel("P9 610 155; P2 700 200");
            _rig.Files.Holds = true;
            Task<ProjectFileSaved> save = Save();
            _project.Rename("P8", "P7");
            Release(save);
            Assert.Equal("P8 610 155; P2 700 200", Rows(_rig.Files.Files[Rig.TowerA].Tables[0]));
            _project.TakeIn();
            Assert.Equal(("P7 610 155; P2 700 200", "P8>P7"), (Rows(_project.Tables.ContentOf("types")), _project.Renames()));

            _rig.Files.Holds = false;
            Excel("P8 625 155; P2 700 200");
            Saved();
            _project.TakeIn();
            Assert.Equal("P7 625 155; P2 700 200", Rows(_project.Tables.ContentOf("types")));
        }

        [Fact]
        public void Undo_takes_back_the_windows_own_step_and_never_what_came()
        {
            _project.Set("types", "P1", "Pitch", 160);
            _project.Set("types", "P2", "Pitch", 210);
            Excel("P1 620 150; P2 700 200");
            Saved();
            _project.TakeIn();
            _project.Edits.Undo();
            _project.Edits.Undo();
            Assert.Equal("P1 620 150; P2 700 200", Rows(_project.Tables.ContentOf("types")));

            // A cell that Excel changed since the step is not put back.
            _project.Edits.Redo();
            Excel("P1 620 199; P2 700 200");
            Saved();
            Assert.Equal(" types +0 -0 ~1", Told(_project.TakeIn()));
            Assert.Equal(EditRefusal.Conflict, _project.Edits.Undo().Refusal);
        }

        [Fact]
        public void A_question_is_asked_by_a_save_and_its_answer_reaches_the_file()
        {
            _project.Set("types", "P1", "Pitch", 160);
            Excel("P9 600 150; P2 700 200", Zones.Replace("P1", "P9"), Piles.Replace("P1", "P9"));
            Assert.Equal(FileProblem.None, Save().Result.Problem);
            Assert.NotNull(_rig.Files.Saves.Last().Content.OpenQuestions);
            Assert.Empty(_project.Questions);
            _project.TakeIn();
            ProjectQuestion question = _project.Questions.Single();
            Assert.Equal(("P1", "P9", true, ProjectState.Saved), (question.Key, question.News.Single(), question.CanRename, _project.State));

            // Answered, and joined once more before it is saved.
            _project.Keep(question);
            Excel("P9 600 150; P1 600 160; P2 700 205", Rows(_project.Tables.ContentOf("zones")), Piles.Replace("P1", "P9"), _rig.Files.Saves.Last().Content.OpenQuestions);
            Saved();
            _project.TakeIn();
            Assert.Empty(_project.Questions);

            // An Undo of the answer asks again. What became of the row in between nobody can say here, so there is no button.
            _project.Edits.Undo();
            question = _project.Questions.Single();
            Assert.Equal(("P1", "P9", false, ProjectState.UnsavedChanges), (question.Key, question.News.Single(), question.CanRename, _project.State));
            _project.Edits.Redo();
            Assert.Empty(_project.Questions);
        }

        [Fact]
        public void A_table_that_is_gone_there_is_written_again()
        {
            Excel(piles: "", missing: "piles");
            _project.Set("types", "P1", "Pitch", 160);
            Saved();
            Assert.Equal(("P1 600 160; P2 700 200 | " + Zones + " | " + Piles, "TableGone piles"), (File, Told(_project.TakeIn())));
        }

        [Fact]
        public void A_table_the_file_never_had_is_not_said_to_be_gone()
        {
            _rig.Projects.Close(_project);
            Excel(piles: "", missing: "piles");
            _project = _rig.Opened();
            _project.Set("types", "P1", "Pitch", 160);
            Excel("P1 600 150; P2 700 205", piles: "", missing: "piles");
            Saved();
            Assert.Equal(" types +0 -0 ~1", Told(_project.TakeIn()));
        }

        public static IEnumerable<object[]> Refusals() => new[] { "dates", "unread", "damaged", "left", "newer" }.Select(w => new object[] { w });

        // Nothing goes over a file that cannot be read whole, and nothing of either side is lost.
        [Theory]
        [MemberData(nameof(Refusals))]
        public void What_cannot_be_joined_is_not_written_over(string why)
        {
            _project.Set("types", "P1", "Pitch", 160);
            string window = Window;
            Excel("P1 999 150; P2 700 200", date1904: why == "dates", unread: why == "unread" ? new UnreadCell("types", "Diameter", 5, UnreadReason.NoSavedValue) : null);
            if (why == "left") _rig.Files.Left = "~abc.tmp";
            if (why == "damaged") _rig.Files.OpeningProblem = FileProblem.NotReadable;
            if (why == "newer") _rig.Files.Refusal = new ProjectFileSaved(FileProblem.NewerVersion, "Newer.", null, null, null);
            ProjectFileRead file = _rig.Files.Files[Rig.TowerA];
            Assert.Equal(why == "newer" ? FileProblem.NewerVersion : FileProblem.Changed, Save().Result.Problem);
            Assert.Same(file, _rig.Files.Files[Rig.TowerA]);
            Assert.Equal((window, ProjectState.UnsavedChanges, true), (Window, _project.State, _project.TakeIn() == null));

            // Once it can be joined, it is.
            _rig.Files.Left = null;
            _rig.Files.OpeningProblem = FileProblem.None;
            _rig.Files.Refusal = null;
            Excel("P1 999 150; P2 700 200");
            Saved();
            Assert.Equal("P1 999 160; P2 700 200", Rows(_rig.Files.Files[Rig.TowerA].Tables[0]));
        }

        [Fact]
        public void A_file_that_another_program_goes_on_saving_is_joined_a_few_times_and_then_said()
        {
            _project.Set("types", "P1", "Pitch", 160);
            int saves = 0;
            _rig.Files.Saving = () => Excel("P1 " + (600 + ++saves) + " 150; P2 700 200");
            Assert.Equal(FileProblem.Changed, Save().Result.Problem);
            Assert.Equal((4, "P1 604 150; P2 700 200", ProjectState.UnsavedChanges), (saves, Rows(_rig.Files.Files[Rig.TowerA].Tables[0]), _project.State));

            // Twice is no trouble, and what came last stands.
            saves = 0;
            _rig.Files.Saving = () =>
            {
                if (++saves <= 2) Excel("P1 " + (700 + saves) + " 150; P2 700 200");
            };
            Saved();
            Assert.Equal("P1 702 160; P2 700 200", Rows(_rig.Files.Files[Rig.TowerA].Tables[0]));
            _project.TakeIn();
            Assert.Equal((File, ProjectState.Saved), (Window, _project.State));
        }

        [Fact]
        public void A_save_that_fails_after_the_join_leaves_both_as_they_were()
        {
            _project.Set("types", "P1", "Pitch", 160);
            Excel("P1 610 150; P2 700 200");
            int tries = 0;
            _rig.Files.Saving = () =>
            {
                if (++tries == 2) _rig.Files.Refusal = new ProjectFileSaved(FileProblem.Held, "Excel has it open.", null, null, null);
            };
            Assert.Equal((FileProblem.Held, "Excel has it open."), (Save().Result.Problem, _rig.Files.Refusal.Reason));
            Assert.Equal(("P1 610 150; P2 700 200", "P1 600 160; P2 700 200", true, ProjectState.UnsavedChanges),
                (Rows(_rig.Files.Files[Rig.TowerA].Tables[0]), Rows(_project.Tables.ContentOf("types")), _project.TakeIn() == null, _project.State));
            _rig.Files.Saving = null;
            _rig.Files.Refusal = null;
            Saved();
            Assert.Equal("P1 610 160; P2 700 200", Rows(_rig.Files.Files[Rig.TowerA].Tables[0]));
        }

        // Two saves of the other program while one of ours goes on give the same as its last one alone, and tell no less.
        [Theory]
        [InlineData("new zone", Zones + "; P1 3 5", Zones + "; P1 3 6")]
        [InlineData("typed anew", "P1 1 11; P1 2 20; P2 1 30", "P1 1 11; P1 2 21; P2 1 30")]
        [InlineData("renamed", "P1 1 11; P1 2 20; P2 1 30", "P1 1 11; P1 2 21; P2 1 30")]
        [InlineData("its own name", "P1 1 11; P1 2 20; P2 1 30", "P1 1 11; P1 2 21; P2 1 30")]
        public void What_the_other_program_saves_twice_meanwhile_comes_out_as_its_last_save(string here, string first, string last)
        {
            string types = here == "its own name" ? Types + "; P9 1 1" : Types;
            var ends = new List<(string Tables, HashSet<string> Told)>();
            foreach (bool isTwice in new[] { false, true })
            {
                _rig.Projects.Close(_project);
                Excel();
                _project = _rig.Opened();
                _project.Set("types", "P2", "Pitch", 5);
                if (here == "typed anew")
                {
                    _project.Do(b => b.DeleteRow("zones", _project.Row("zones", "P1\u001F2")));
                    _project.Do(b => b.InsertRow("zones", 1, new Dictionary<string, CellValue> { ["Type"] = CellValue.FromText("P1"), ["No."] = CellValue.FromNumber(2), ["Length"] = CellValue.FromNumber(77) }));
                }
                if (here == "renamed" || here == "its own name")
                    _project.Do(b => b.Set("types", _project.Row("types", "P1"), "Type", CellValue.FromText("P9")).Set("zones", _project.Row("zones", "P1\u001F1"), "Type", CellValue.FromText("P9")).Set("zones", _project.Row("zones", "P1\u001F2"), "Type", CellValue.FromText("P9")));
                int saves = 0;
                Excel(types, isTwice ? first : last);
                _rig.Files.Saving = () =>
                {
                    if (++saves == 2 && isTwice) Excel(types, last);
                };
                Assert.Equal(FileProblem.None, Save().Result.Problem);
                _rig.Files.Saving = null;
                Assert.Equal(isTwice ? 3 : 2, saves);
                ProjectNews news = _project.TakeIn();
                ends.Add((File + " // " + Window, new HashSet<string>(news.Notes.Select(n => n.Kind + " " + n.Key?.Replace('\u001F', '/')))));
            }
            Assert.Equal(ends[0].Tables, ends[1].Tables);
            Assert.True(ends[1].Told.IsSupersetOf(ends[0].Told), string.Join("; ", ends[0].Told) + " // " + string.Join("; ", ends[1].Told));
        }

        // P1 is P9 here, and there a P9 of its own came, so P9 is P1 again. What Excel does to P1 after that is P1's.
        [Fact]
        public void After_a_rename_is_taken_back_the_next_join_goes_by_the_old_names()
        {
            _project.Rename("P1", "P9");
            Excel(Types + "; P9 1 1");
            Assert.Equal(FileProblem.None, Save().Result.Problem);
            _project.TakeIn();
            Assert.Equal((Types + "; P9 1 1", ""), (Rows(_project.Tables.ContentOf("types")), _project.Renames()));
            Excel("P1 666 150; P2 700 200; P9 1 1");
            _project.Set("types", "P2", "Pitch", 5);
            Saved();
            _project.TakeIn();
            Assert.Equal("P1 666 150; P2 700 5; P9 1 1", Rows(_project.Tables.ContentOf("types")));
        }

        // The same, and then Excel deletes P1. The only P9 is Excel's own, and the window's step gave no name to that row, so neither Undo nor Redo
        // writes in it. With isTogether, the window takes in both joins at once.
        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public void A_step_never_writes_in_the_other_programs_row_that_has_its_rows_name_by_now(bool isRedo, bool isTogether)
        {
            _project.Rename("P1", "P9");
            if (isRedo)
            {
                _project.Set("types", "P9", "Pitch", 160);
                Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            }
            Excel(Types + "; P9 600 150");
            _rig.Files.Holds = isTogether;
            Task<ProjectFileSaved> one = Save(), two = isTogether ? Save() : null;
            if (isTogether) Release(one);
            Assert.Equal(FileProblem.None, one.Result.Problem);
            if (!isTogether) _project.TakeIn();
            Excel("P2 700 200; P9 600 150");
            if (isTogether) Release(two);
            Assert.Equal(FileProblem.None, (two ?? Save()).Result.Problem);
            _project.TakeIn();
            Assert.Equal("P2 700 200; P9 600 150", Rows(_project.Tables.ContentOf("types")));

            Assert.Equal(EditRefusal.Conflict, (isRedo ? _project.Edits.Redo() : _project.Edits.Undo()).Refusal);
            Assert.Equal("P2 700 200; P9 600 150", Rows(_project.Tables.ContentOf("types")));
        }

        // Two piles have one mark, and Excel deletes the one that was edited here: the other holds the same level, and is not that pile. Where nothing
        // in the piles changed, the step is still undone.
        [Theory]
        [InlineData("K1")]
        [InlineData("_")]
        public void A_step_on_one_of_two_rows_of_a_name_is_undone_only_while_the_table_is_as_it_was(string mark)
        {
            string Both(int level) => mark + " P1 " + level + "; " + mark + " P2 -2";
            _rig.Projects.Close(_project);
            Excel(piles: Both(-1));
            _project = _rig.Opened();
            void Edit() => _project.Do(b => b.Set("piles", new RowRef(_project.Edits.Current.Tables["piles"].Rows[0].Key, _project.Edits.Current.Tables["piles"].Rows[0].SheetRow), "Level", CellValue.FromNumber(-2)));
            Edit();
            Excel("P1 600 155; P2 700 200", piles: Both(-1));
            Assert.Equal(FileProblem.None, Save().Result.Problem);
            _project.TakeIn();
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Assert.Equal(Both(-1), Rows(_project.Tables.ContentOf("piles")));

            Edit();
            Assert.Equal(FileProblem.None, Save().Result.Problem);
            _project.TakeIn();
            string after = mark + " P2 -2; K4 P1 -7";
            Excel("P1 600 155; P2 700 200", piles: after);
            Assert.Equal(FileProblem.None, Save().Result.Problem);
            _project.TakeIn();
            Assert.Equal(after, Rows(_project.Tables.ContentOf("piles")));
            Assert.Equal(EditRefusal.Conflict, _project.Edits.Undo().Refusal);
            Assert.Equal(after, Rows(_project.Tables.ContentOf("piles")));
        }

        // Of two piles of one mark, one is edited here and then renamed, and Excel puts them the other way round. Undo gives it its mark again, and
        // from then on nothing tells the two apart: the edit before is not undone.
        [Fact]
        public void A_step_is_not_undone_once_a_later_one_gave_its_row_a_repeated_name_again()
        {
            _rig.Projects.Close(_project);
            Excel(piles: "K1 P1 -1; K1 P2 -2");
            _project = _rig.Opened();
            void Set(string header, CellValue value) => _project.Do(b => b.Set("piles", new RowRef("K1", _project.Edits.Current.Tables["piles"].Rows[0].SheetRow), header, value));
            Set("Level", CellValue.FromNumber(-2));
            Set("Mark", CellValue.FromText("K4"));
            Saved();
            Excel(piles: "K1 P2 -2; K4 P1 -2");
            Assert.Equal(FileProblem.None, Save().Result.Problem);
            _project.TakeIn();
            Assert.Equal("K1 P2 -2; K4 P1 -2", Rows(_project.Tables.ContentOf("piles")));
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Assert.Equal(EditRefusal.Conflict, _project.Edits.Undo().Refusal);
            Assert.Equal("K1 P2 -2; K1 P1 -2", Rows(_project.Tables.ContentOf("piles")));
        }

        // The same with two piles that had no mark yet: both have none again, and stand the other way round. With isAlone, only the edited one had
        // none, so it is still told by that, and all is undone.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_step_is_not_undone_once_its_row_is_one_of_several_without_a_name_again(bool isAlone)
        {
            _rig.Projects.Close(_project);
            Excel(piles: isAlone ? "_ P1 -1; K5 P2 -2" : "_ P1 -1; _ P2 -2");
            _project = _rig.Opened();
            void Set(int row, string header, CellValue value) => _project.Do(b => b.Set("piles", new RowRef("", _project.Edits.Current.Tables["piles"].Rows[row].SheetRow), header, value));
            Set(0, "Level", CellValue.FromNumber(-2));
            Set(0, "Mark", CellValue.FromText("K4"));
            if (!isAlone) Set(1, "Mark", CellValue.FromText("K5"));
            Saved();
            Excel(piles: isAlone ? "K4 P1 -2; K5 P2 -7" : "K5 P2 -2; K4 P1 -2");
            Assert.Equal(FileProblem.None, Save().Result.Problem);
            _project.TakeIn();
            if (!isAlone) Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Assert.Equal(isAlone ? EditRefusal.None : EditRefusal.Conflict, _project.Edits.Undo().Refusal);
            Assert.Equal(isAlone ? "_ P1 -1; K5 P2 -7" : "_ P2 -2; _ P1 -2", Rows(_project.Tables.ContentOf("piles")));
        }

        // Two saves join one after the other before the window takes anything in, and the piles stay as they are through both.
        [Theory]
        [InlineData("K1 P1 {0}; K1 P2 -2")]
        [InlineData("_ P1 {0}; K1 P2 -2")]
        public void A_step_in_a_table_that_two_joins_left_alone_is_undone(string piles)
        {
            _rig.Projects.Close(_project);
            Excel(piles: string.Format(piles, -1));
            _project = _rig.Opened();
            RowSnapshot first = _project.Edits.Current.Tables["piles"].Rows[0];
            _project.Do(b => b.Set("piles", new RowRef(first.Key, first.SheetRow), "Level", CellValue.FromNumber(-5)));
            Excel("P1 600 155; P2 700 200", piles: string.Format(piles, -1));
            _rig.Files.Holds = true;
            Task<ProjectFileSaved> one = Save(), two = Save();
            Release(one);
            Excel("P1 600 160; P2 700 200", piles: string.Format(piles, -5));
            Release(two);
            Assert.Equal((FileProblem.None, FileProblem.None), (one.Result.Problem, two.Result.Problem));
            _project.TakeIn();
            Assert.Equal("P1 600 160; P2 700 200", Rows(_project.Tables.ContentOf("types")));
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Assert.Equal(string.Format(piles, -1), Rows(_project.Tables.ContentOf("piles")));
        }

        // Excel puts a pile of the same mark in the place of the one edited here, with the same level, and deletes another.
        [Fact]
        public void A_step_is_not_undone_in_a_new_row_of_its_rows_name()
        {
            _project.Set("piles", "K1", "Level", -2);
            Saved();
            string after = "K1 P2 -2; K1 P1 -2; K2 P1 -2";
            Excel(piles: after);
            Assert.Equal(FileProblem.None, Save().Result.Problem);
            _project.TakeIn();
            Assert.Equal(after, Rows(_project.Tables.ContentOf("piles")));
            Assert.Equal(EditRefusal.Conflict, _project.Edits.Undo().Refusal);
            Assert.Equal(after, Rows(_project.Tables.ContentOf("piles")));
        }

        // Excel deletes the row that was added here, and adds one of its own that is alike in every cell.
        [Fact]
        public void Undo_never_deletes_the_other_programs_row_that_is_like_the_one_added_here()
        {
            _project.Do(b => b.InsertRow("types", 2, new Dictionary<string, CellValue> { ["Type"] = CellValue.FromText("P9"), ["Diameter"] = CellValue.FromNumber(1), ["Pitch"] = CellValue.FromNumber(1) }));
            Saved();
            foreach (string types in new[] { Types, Types + "; P9 1 1" })
            {
                Excel(types);
                Saved();
                _project.TakeIn();
                Assert.Equal(types, Rows(_project.Tables.ContentOf("types")));
            }
            Assert.Equal(EditRefusal.Conflict, _project.Edits.Undo().Refusal);
            Assert.Equal(Types + "; P9 1 1", Rows(_project.Tables.ContentOf("types")));
        }

        // A question that waits still goes through the next join, and one that is answered while a save joins stays answered.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_question_that_waits_goes_through_the_next_join(bool isAnsweredMeanwhile)
        {
            Ask();
            ProjectFileRead file = _rig.Files.Files[Rig.TowerA];
            Excel(Rows(file.Tables[0]).Replace("P2 700 200", "P2 700 205"), Rows(file.Tables[1]), Rows(file.Tables[2]), file.OpenQuestions);
            _rig.Files.Holds = true;
            Task<ProjectFileSaved> save = Save();
            if (isAnsweredMeanwhile) _project.Keep(_project.Questions.Single());
            Release(save);
            _project.TakeIn();
            Assert.NotNull(_rig.Files.Files[Rig.TowerA].OpenQuestions);
            Assert.Equal(isAnsweredMeanwhile ? (0, ProjectState.UnsavedChanges) : (1, ProjectState.Saved), (_project.Questions.Count, _project.State));
            if (!isAnsweredMeanwhile) Assert.True(_project.Questions.Single().CanRename);
        }

        // Of three saves in a row, each after a new name, one fails.
        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        public void A_save_that_fails_among_others_leaves_the_next_ones_right(int which)
        {
            _project.Rename("P1", "P9");
            Excel(piles: Piles + "; K4 P1 -4");
            _rig.Files.Holds = true;
            Task<ProjectFileSaved> one = Save();
            _project.Rename("P9", "P8");
            _project.Set("types", "P8", "Pitch", 171);
            Task<ProjectFileSaved> two = Save();
            _project.Rename("P8", "P7");
            _project.Set("types", "P7", "Diameter", 601);
            Task<ProjectFileSaved>[] all = { one, two, Save() };
            while (!all.All(s => s.IsCompleted))
            {
                Assert.True(System.Threading.SpinWait.SpinUntil(() => _rig.Files.HeldSaves.Count > 0 || all.All(s => s.IsCompleted), 10000), "Nothing goes on.");
                if (_rig.Files.HeldSaves.Count == 0) break;
                bool fails = all.Take(which - 1).All(s => s.IsCompleted) && !all[which - 1].IsCompleted;
                _rig.Files.HeldSaves.Dequeue().SetResult(fails ? new ProjectFileSaved(FileProblem.Held, "Held.", null, null, null) : null);
            }
            Assert.Equal(FileProblem.Held, all[which - 1].Result.Problem);
            _project.TakeIn();
            _rig.Files.Holds = false;
            Saved();
            _project.TakeIn();
            Assert.Equal((Window, ProjectState.Saved), (File, _project.State));
            Assert.Equal("P7 601 171; P2 700 200 | " + Zones + " | " + Piles + "; K4 P7 -4", Window);
        }

        [Fact]
        public void The_dates_of_a_joined_file_count_from_its_own_year()
        {
            _rig.Projects.Close(_project);
            Excel(date1904: true);
            _project = _rig.Opened();
            _project.Set("types", "P1", "Pitch", 160);
            Excel("P1 600 150; P2 710 200", date1904: true);
            Saved();
            Assert.True(_rig.Files.Saves.Last().Content.Date1904);
        }

        [Fact]
        public void A_pile_renamed_here_keeps_its_name_as_the_types_have_theirs_again()
        {
            _project.Rename("P1", "P9");
            _project.Rename("K1", "K7", "piles");
            Excel(Types + "; P9 1 1");
            Assert.Equal(FileProblem.None, Save().Result.Problem);
            _project.TakeIn();
            Excel(Types + "; P9 1 1", piles: Piles.Replace("K1 P1 -1", "K7 P1 -77"));
            Saved();
            _project.TakeIn();
            Assert.Equal("K7 P1 -77; K2 P1 -2; K3 P2 -3", Rows(_project.Tables.ContentOf("piles")));
        }

        // What the first reads found. P1 is P9 here, and there a P9 of its own came, so the save has P1 again and Excel's P9. What is typed in
        // the renamed row meanwhile is that row's.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void What_is_typed_in_a_renamed_row_while_the_save_runs_never_lands_on_the_other_programs_row_of_that_name(bool isSavedTwice)
        {
            _project.Rename("P1", "P9");
            Excel(Types + "; P9 900 150");
            _rig.Files.Holds = true;
            Task<ProjectFileSaved> first = Save(), second = null;
            _project.Set("types", "P9", "Pitch", 160);
            if (isSavedTwice) second = Save();
            Release(isSavedTwice ? new Task[] { first, second } : new Task[] { first });
            _project.TakeIn();
            Assert.Equal("P1 600 160; P2 700 200; P9 900 150", Rows(_project.Tables.ContentOf("types")));
            if (isSavedTwice) Assert.Equal((Window, ProjectState.Saved), (File, _project.State));

            // And what Excel types in P1 after that is P1's.
            _rig.Files.Holds = false;
            Saved();
            Excel("P1 666 160; P2 700 200; P9 900 150");
            _project.Set("types", "P2", "Pitch", 5);
            Saved();
            _project.TakeIn();
            Assert.Equal("P1 666 160; P2 700 5; P9 900 150", Rows(_project.Tables.ContentOf("types")));
        }

        [Fact]
        public void Save_as_right_behind_a_save_that_joins_has_what_that_one_brought()
        {
            _project.Set("types", "P1", "Pitch", 160);
            Excel("P1 610 150; P2 700 200");
            _rig.Files.Holds = true;
            Task<ProjectFileSaved> first = Save(), second = _rig.Projects.SaveAsAsync(_project, Rig.Ramp, false);
            Release(first, second);
            Assert.Equal((FileProblem.None, "P1 610 160; P2 700 200", Rig.Ramp), (second.Result.Problem, Rows(_rig.Files.Files[Rig.Ramp].Tables[0]), _project.Path));
            Assert.NotNull(_project.TakeIn());
            Assert.Equal(("P1 610 160; P2 700 200", ProjectState.Saved), (Rows(_project.Tables.ContentOf("types")), _project.State));
        }

        // The question about P1 and P9 waits. Something is done to it, a join comes in between, and that is undone, or done again.
        [Theory]
        [InlineData("deleted")]
        [InlineData("renamed")]
        [InlineData("kept")]
        public void An_Undo_after_a_join_asks_again_whatever_ended_the_question(string how)
        {
            Ask();
            if (how == "deleted") _project.Do(b => b.DeleteRow("types", _project.Row("types", "P1")));
            if (how == "renamed") _project.Rename(_project.Questions.Single(), out _);
            if (how == "kept") _project.Keep(_project.Questions.Single());
            Assert.Empty(_project.Questions);
            ExcelChangesP2();
            Assert.Empty(_project.Questions);

            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            ProjectQuestion question = _project.Questions.Single();
            Assert.Equal(("P1", "P9", ProjectState.UnsavedChanges), (question.Key, question.News.Single(), _project.State));
            _project.Edits.Redo();
            Assert.Empty(_project.Questions);
            _project.Edits.Undo();
            Saved("questions");
            Assert.Equal(ProjectState.Saved, _project.State);
        }

        [Fact]
        public void A_Redo_of_an_answer_after_a_join_answers_the_question_that_is_asked_now()
        {
            Ask();
            _project.Keep(_project.Questions.Single());
            _project.Edits.Undo();
            ExcelChangesP2();
            Assert.Single(_project.Questions);
            _project.Edits.Redo();
            Assert.Equal((0, ProjectState.UnsavedChanges), (_project.Questions.Count, _project.State));
            _project.Edits.Undo();
            Assert.Equal((1, true, ProjectState.Saved), (_project.Questions.Count, _project.Questions[0].CanRename, _project.State));
        }

        [Fact]
        public void An_Undo_of_an_answer_asks_nothing_about_a_row_that_a_join_took_out()
        {
            Ask();
            _project.Keep(_project.Questions.Single());
            Saved();
            ProjectFileRead file = _rig.Files.Files[Rig.TowerA];
            Excel(Rows(file.Tables[0]).Replace("P1 600 160; ", ""), Rows(file.Tables[1]).Replace("P1 1 10; P1 2 20; ", ""), Rows(file.Tables[2]).Replace("K1 P1", "K1 P9").Replace("K2 P1", "K2 P9"));
            Saved();
            _project.TakeIn();
            Assert.Equal("P9 600 150; P2 700 200", Rows(_project.Tables.ContentOf("types")));
            _project.Edits.Undo();
            Assert.Equal((0, ProjectState.Saved), (_project.Questions.Count, _project.State));
        }

        // P1 is P8 here as it is answered about, and P1 again by the join: Excel has a P8 of its own.
        [Fact]
        public void An_Undo_of_an_answer_asks_about_the_row_and_not_about_the_one_that_has_its_name_now()
        {
            Ask();
            _project.Rename("P1", "P8");
            _project.Keep(_project.Questions.Single());
            ProjectFileRead file = _rig.Files.Files[Rig.TowerA];
            Excel(Rows(file.Tables[0]) + "; P8 1 1", Rows(file.Tables[1]), Rows(file.Tables[2]), file.OpenQuestions);
            Assert.Equal(FileProblem.None, Save().Result.Problem);
            _project.TakeIn();
            Assert.Equal("P9 600 150; P1 600 160; P2 700 200; P8 1 1", Rows(_project.Tables.ContentOf("types")));
            Assert.Empty(_project.Questions);
            _project.Edits.Undo();
            Assert.Equal(("P1", "P9"), (_project.Questions.Single().Key, _project.Questions.Single().News.Single()));
        }

        // Excel copies P1 to another row, its name with it. Which of the two was asked about, nobody can say.
        [Fact]
        public void An_Undo_of_an_answer_asks_again_where_two_rows_have_the_name_by_now()
        {
            Ask();
            _project.Keep(_project.Questions.Single());
            Saved();
            ProjectFileRead file = _rig.Files.Files[Rig.TowerA];
            Excel(Rows(file.Tables[0]) + "; P1 600 160", Rows(file.Tables[1]), Rows(file.Tables[2]));
            Saved();
            _project.TakeIn();
            Assert.Equal("P9 600 150; P1 600 160; P2 700 200; P1 600 160", Rows(_project.Tables.ContentOf("types")));
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            ProjectQuestion question = _project.Questions.Single();
            Assert.Equal(("P1", "P9", false), (question.Key, question.News.Single(), question.CanRename));
        }

        [Fact]
        public void A_question_that_another_window_answered_does_not_come_back_from_before_the_join()
        {
            Ask();
            ProjectFileRead file = _rig.Files.Files[Rig.TowerA];
            Excel(Rows(file.Tables[0]).Replace("P2 700 200", "P2 710 200"), Rows(file.Tables[1]), Rows(file.Tables[2]));
            _project.Set("types", "P2", "Pitch", 5);
            Saved();
            _project.TakeIn();
            Assert.Equal((0, ProjectState.Saved), (_project.Questions.Count, _project.State));
        }

        // Two piles take each other's marks in one step. The file has them so after the save, and the next join begins there.
        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        public void Two_names_that_change_places_do_so_once(int saves)
        {
            _project.Do(b =>
            {
                b.Set("piles", _project.Row("piles", "K1"), "Mark", CellValue.FromText("K2"));
                b.Set("piles", _project.Row("piles", "K2"), "Mark", CellValue.FromText("K1"));
            });
            Excel("P1 600 150; P2 710 200");
            _rig.Files.Holds = true;
            Release(Enumerable.Range(0, saves).Select(_ => (Task)Save()).ToArray());
            _rig.Files.Holds = false;
            _project.TakeIn();
            Assert.Equal((Window, ProjectState.Saved), (File, _project.State));
            Assert.Equal("K2 P1 -1; K1 P1 -2; K3 P2 -3", Rows(_project.Tables.ContentOf("piles")));

            ProjectFileRead file = _rig.Files.Files[Rig.TowerA];
            Excel(Rows(file.Tables[0]), Rows(file.Tables[1]), "K2 P1 -1; K1 P1 -7; K3 P2 -3");
            _project.Set("types", "P2", "Pitch", 5);
            Saved();
            _project.TakeIn();
            Assert.Equal("K2 P1 -1; K1 P1 -7; K3 P2 -3", Rows(_project.Tables.ContentOf("piles")));
        }

        // Excel saves a new pile, and then takes it out again, while one save goes on: it is nowhere.
        [Fact]
        public void What_the_other_program_had_for_a_moment_does_not_come_in()
        {
            _project.Set("types", "P1", "Pitch", 160);
            Excel(piles: Piles + "; K4 P2 -4");
            int saves = 0;
            _rig.Files.Saving = () =>
            {
                if (++saves == 2) Excel("P1 600 150; P2 710 200");
            };
            Saved();
            Assert.DoesNotContain("piles", Told(_project.TakeIn()));
            Assert.Equal((Window, ProjectState.Saved), (File, _project.State));
            Assert.Equal(Piles, Rows(_project.Tables.ContentOf("piles")));
        }

        // The second save was taken as P2 had its old name still. The new one is of later, and that save knows nothing of it.
        [Fact]
        public void A_save_that_waited_joins_by_the_names_it_was_taken_with()
        {
            _rig.Files.Holds = true;
            _project.Set("types", "P1", "Pitch", 160);
            Task<ProjectFileSaved> first = Save(), second = Save();
            _project.Rename("P2", "P8");
            int saves = 0;
            _rig.Files.Saving = () =>
            {
                if (++saves == 2) Excel("P1 600 160; P2 710 200");
            };
            Release(first, second);
            _project.TakeIn();
            Assert.Equal("P1 600 160; P2 710 200", Rows(_rig.Files.Files[Rig.TowerA].Tables[0]));
            Assert.Equal("P1 600 160; P8 710 200", Rows(_project.Tables.ContentOf("types")));
        }

        // The third save is taken after the first one joined, and before the second one ended: what came is not in the window yet.
        [Fact]
        public void A_save_taken_between_two_that_join_has_all_and_so_does_the_window()
        {
            _project.Rename("P1", "P9");
            Excel("P1 610 150; P2 700 200", piles: Piles + "; K4 P1 -4");
            _rig.Files.Holds = true;
            Task<ProjectFileSaved> first = Save();
            _project.Rename("P9", "P8");
            Task<ProjectFileSaved> second = Save();
            Release(first);
            Assert.False(second.IsCompleted);
            Assert.Null(_project.TakeIn());
            _project.Rename("P8", "P7");
            Task<ProjectFileSaved> third = Save();
            Release(second, third);
            Assert.Equal(FileProblem.None, third.Result.Problem);
            _project.TakeIn();
            Assert.Equal((Window, ProjectState.Saved), (File, _project.State));
            Assert.Equal("P7 610 150; P2 700 200 | " + Zones + " | " + Piles + "; K4 P7 -4", Window);
        }

        // Asks about P1, which is P9 in Excel.
        private void Ask()
        {
            _project.Set("types", "P1", "Pitch", 160);
            Excel("P9 600 150; P2 700 200", Zones.Replace("P1", "P9"), Piles.Replace("P1", "P9"));
            Saved("questions");
            _project.TakeIn();
            Assert.True(_project.Questions.Single().CanRename);
        }

        private void ExcelChangesP2()
        {
            ProjectFileRead file = _rig.Files.Files[Rig.TowerA];
            Excel(Rows(file.Tables[0]).Replace("P2 700 200", "P2 710 200"), Rows(file.Tables[1]), Rows(file.Tables[2]), file.OpenQuestions);
            Assert.Equal(FileProblem.None, Save().Result.Problem);
            Assert.NotNull(_project.TakeIn());
        }

        // Excel saves the very value typed here, and then the old one again, while one save goes on: against what both knew, it changed nothing.
        [Fact]
        public void A_value_the_other_program_had_for_a_moment_is_not_its_own()
        {
            _project.Set("types", "P1", "Pitch", 160);
            Excel("P1 600 160; P2 700 200");
            int saves = 0;
            _rig.Files.Saving = () =>
            {
                if (++saves == 2) Excel();
            };
            Saved();
            Assert.Equal("P1 600 160; P2 700 200", Rows(_rig.Files.Files[Rig.TowerA].Tables[0]));
        }

        [Fact]
        public void The_file_of_another_name_is_replaced_and_not_joined()
        {
            _rig.Files.Files[Rig.Ramp] = ProjectFileRead.Of(Tables("P7 1 1", "", ""), new string[0], new UnreadCell[0], null, null, false);
            Assert.Equal(FileProblem.None, _rig.Projects.SaveAsAsync(_project, Rig.Ramp, true).Result.Problem);
            Assert.Equal((Types, true, Rig.Ramp), (Rows(_rig.Files.Files[Rig.Ramp].Tables[0]), _project.TakeIn() == null, _project.Path));
        }

        [Fact]
        public void Under_another_name_nothing_is_joined()
        {
            _project.Set("types", "P1", "Pitch", 160);
            Excel("P1 610 150; P2 700 200");
            Assert.Equal(FileProblem.None, _rig.Projects.SaveAsAsync(_project, Rig.Ramp, true).Result.Problem);
            Assert.Equal(("P1 600 160; P2 700 200", "P1 610 150; P2 700 200", true),
                (Rows(_rig.Files.Files[Rig.Ramp].Tables[0]), Rows(_rig.Files.Files[Rig.TowerA].Tables[0]), _project.TakeIn() == null));
        }

        [Fact]
        public void Whoever_hears_that_the_tables_changed_finds_the_projects_state_after_it()
        {
            _project.Set("types", "P1", "Pitch", 160);
            Excel("P1 600 150; P2 710 200");
            Saved();
            var heard = new List<(ProjectState, ChangeOrigin, string)>();
            _project.Edits.ModelChanged += (s, change) => heard.Add((_project.State, change.Origin, string.Join(",", change.Tables)));
            _project.TakeIn();
            Assert.Equal(new[] { (ProjectState.Saved, ChangeOrigin.Manual, "types") }, heard);
        }

        [Fact]
        public void A_project_closed_as_its_save_joins_is_saved_all_the_same()
        {
            _project.Set("types", "P1", "Pitch", 160);
            Excel("P1 610 150; P2 700 200");
            _rig.Files.Holds = true;
            Task<ProjectFileSaved> save = Save();
            _rig.Projects.Close(_project);
            Release(save);
            Assert.Equal(("P1 610 160; P2 700 200", FileProblem.None), (Rows(_rig.Files.Files[Rig.TowerA].Tables[0]), save.Result.Problem));
        }
    }
}
