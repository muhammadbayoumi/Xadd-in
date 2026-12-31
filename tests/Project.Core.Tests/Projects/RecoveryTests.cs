using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.platform.projects;
using Platform.Tests.Editing;
using Xunit;

namespace Platform.Tests.ProjectList
{
    /// <summary>
    /// Unsaved work that comes back after the program ended without a save (#1956, section 4.4): when it is kept and let go, and that the project
    /// goes on as if nothing had happened. What a disk does with a copy is <c>RecoveryFolderTests</c>'.
    /// </summary>
    public class RecoveryTests
    {
        private const string Types = "P1 600 150; P2 700 200", Zones = "P1 1 10; P1 2 20; P2 1 30", Piles = "K1 P1 -1; K2 P1 -2; K3 P2 -3";

        private readonly PileX _product = new PileX(format: ProjectQuestionTests.Format);
        private Rig _rig;
        private OpenProject _project;

        public RecoveryTests()
        {
            _rig = new Rig(_product);
            Excel();
            _project = _rig.Opened();
        }

        private void Excel(string types = Types, string zones = Zones, string piles = Piles, string questions = null, bool date1904 = false) =>
            _rig.Files.Files[Rig.TowerA] = ProjectFileRead.Of(new[]
            {
                ProjectJoinTests.Table("types", types, "Type", "Diameter", "Pitch"), ProjectJoinTests.Table("zones", zones, "Type", "No.", "Length"), ProjectJoinTests.Table("piles", piles, "Mark", "Type", "Level"),
            }, new string[0], new UnreadCell[0], null, questions, date1904);

        private static string Rows(TableContent table) => string.Join("; ", table.Rows.Select(r => string.Join(" ", r.Select(c => c.IsBlank ? "_" : c.ToString()))));

        private static string All(IEnumerable<TableContent> tables) => string.Join(" | ", tables.Select(Rows));

        private string File => All(_rig.Files.Files[Rig.TowerA].Tables);

        private string Window => All(_project.Tables.TableIds.Select(_project.Tables.ContentOf));

        private RecoveryCopy Copy => _rig.Copies.Kept.Values.SingleOrDefault();

        private void Saved() => Assert.Equal(FileProblem.None, _rig.Projects.SaveAsync(_project).Result.Problem);

        /// <summary>The program ends without a word, and the next one brings back what there is.</summary>
        private IReadOnlyList<OpenProject> Dies()
        {
            _rig = new Rig(_rig, _product);
            IReadOnlyList<OpenProject> back = _rig.Projects.BringBackAsync().Result;
            _project = back.FirstOrDefault();
            return back;
        }

        [Fact]
        public void A_copy_is_there_two_seconds_after_a_change_and_is_gone_with_the_save()
        {
            Assert.Empty(_rig.CopyWaits);
            _project.Set("types", "P1", "Pitch", 160);
            Assert.Null(Copy);
            _rig.Now = _rig.Now.AddMinutes(3);
            _rig.CopyTimePasses();
            Assert.Equal(("PileX", "Tower A", Rig.TowerA, _rig.Now, "P1 600 160; P2 700 200"), (Copy.Product, Copy.Name, Copy.Path, Copy.KeptAt, Rows(Copy.Content.Tables[0])));
            Assert.Same(_rig.Files.Files[Rig.TowerA], Copy.Version.Content);
            Assert.Null(Copy.Content.Results);

            Saved();
            Assert.Null(Copy);
            Assert.Empty(_rig.CopyWaits);
        }

        // It is not put off by typing on: one wait at a time, from the first change on.
        [Fact]
        public void Typing_on_does_not_put_the_copy_off()
        {
            _project.Set("types", "P1", "Pitch", 160);
            Action wait = Assert.Single(_rig.CopyWaits);
            _project.Set("types", "P1", "Pitch", 170);
            Assert.Same(wait, Assert.Single(_rig.CopyWaits));
            _rig.CopyTimePasses();
            Assert.Equal((1, "P1 600 170; P2 700 200"), (_rig.Copies.Keeps, Rows(Copy.Content.Tables[0])));
            Assert.Empty(_rig.CopyWaits);
            _project.Set("types", "P1", "Pitch", 180);
            _rig.CopyTimePasses();
            Assert.Equal((2, "P1 600 180; P2 700 200"), (_rig.Copies.Keeps, Rows(Copy.Content.Tables[0])));
        }

        [Fact]
        public void An_Undo_back_to_what_is_saved_lets_the_copy_go()
        {
            _project.Set("types", "P1", "Pitch", 160);
            _rig.CopyTimePasses();
            _project.Edits.Undo();
            _rig.CopyTimePasses();
            Assert.Null(Copy);
            Assert.Empty(Dies());
        }

        [Fact]
        public void The_project_comes_back_as_it_was_and_its_next_save_joins_by_the_names_it_had()
        {
            _project.Rename("P1", "P9");
            _project.Set("types", "P9", "Pitch", 160);
            _project.Do(b => b.DeleteRow("piles", _project.Row("piles", "K3")));
            _rig.Now = _rig.Now.AddMinutes(1);
            _rig.CopyTimePasses();
            string window = Window;
            DateTimeOffset kept = _rig.Now;

            // Another program saves the file before it comes back.
            Excel("P1 610 150; P2 700 200");
            Assert.Same(Dies().Single(), Assert.Single(_rig.Projects.All));
            Assert.Equal((window, "Tower A", Rig.TowerA, ProjectState.UnsavedChanges, true), (Window, _project.Name, _project.Path, _project.State, _project.HasUnsavedWork));
            Assert.Equal((kept, "P1>P9", false), (_project.CameBackFrom, string.Join(" ", _project.RenamedSinceFile("types").Select(r => r.Key + ">" + r.Value)), _project.Edits.CanUndo));
            Assert.Equal(1, _product.All.Last().Calculated);

            Saved();
            Assert.NotNull(_project.TakeIn());
            Assert.Equal(("P9 610 160; P2 700 200", ProjectState.Saved), (Rows(_project.Tables.ContentOf("types")), _project.State));
            Assert.Equal(Window, File);
            Assert.Null(Copy);
        }

        [Fact]
        public void A_project_with_no_file_comes_back_under_its_name()
        {
            OpenProject made = _rig.Projects.New(_product);
            _rig.CopyTimePasses();
            Assert.Null(Copy);
            made.Do(b => b.InsertRow("types", 0, new Dictionary<string, CellValue> { ["Type"] = CellValue.FromText("P5"), ["Pitch"] = CellValue.FromNumber(75) }));
            _rig.CopyTimePasses();
            Dies();
            Assert.Equal((made.Name, null, ProjectState.NotSavedYet, true), (_project.Name, _project.Path, _project.State, _project.HasUnsavedWork));
            Assert.Equal("P5 _ 75", Rows(_project.Tables.ContentOf("types")));
            Assert.NotEqual(made.Name, _rig.Projects.New(_product).Name);
            Assert.Equal(FileProblem.None, _rig.Projects.SaveAsAsync(_project, Rig.Ramp, false).Result.Problem);
            Assert.Equal(("Ramp", ProjectState.Saved, null), (_project.Name, _project.State, Copy));
        }

        private void Ask()
        {
            _project.Set("types", "P1", "Pitch", 160);
            Excel("P9 600 150; P2 700 200", Zones.Replace("P1", "P9"), Piles.Replace("P1", "P9"));
            Saved();
            _project.TakeIn();
            Assert.True(_project.Questions.Single().CanRename);
        }

        // The question is in the file too, and nothing is unsaved: then the file brings it back, and there is no copy.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void An_open_question_comes_back_and_can_be_answered(bool isRenamed)
        {
            Ask();
            _rig.CopyTimePasses();
            Assert.Null(Copy);
            _project.Set("types", "P2", "Pitch", 5);
            _rig.CopyTimePasses();
            Dies();
            ProjectQuestion question = _project.Questions.Single();
            Assert.Equal(("P1", "P9", true), (question.Key, question.News.Single(), question.CanRename));
            Assert.NotNull(isRenamed ? _project.Rename(question, out _) : _project.Keep(question));
            Assert.Empty(_project.Questions);
            Saved();
            Assert.Equal((null, ProjectState.Saved), (_rig.Files.Files[Rig.TowerA].OpenQuestions, _project.State));
            Assert.Equal(isRenamed ? "P9 600 160; P2 700 5" : "P9 600 150; P1 600 160; P2 700 5", Rows(_project.Tables.ContentOf("types")));
        }

        [Fact]
        public void An_answer_that_was_not_saved_comes_back_as_an_answer()
        {
            Ask();
            _rig.CopyTimePasses();
            Assert.Empty(_rig.CopyWaits);
            _project.Keep(_project.Questions.Single());
            _rig.CopyTimePasses();
            Assert.NotNull(Copy);
            Dies();
            Assert.Equal((0, ProjectState.UnsavedChanges), (_project.Questions.Count, _project.State));
            Saved();
            Assert.Null(_rig.Files.Files[Rig.TowerA].OpenQuestions);
        }

        // The program ends in the middle of a save: the file is the old one, or the new one is just in its place.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_save_that_never_ended_costs_nothing(bool isWritten)
        {
            _project.Set("types", "P1", "Pitch", 160);
            _rig.Files.Holds = true;
            _rig.Projects.SaveAsync(_project);
            _project.Set("types", "P2", "Pitch", 5);
            _rig.CopyTimePasses();
            string window = Window;
            Assert.Same(_rig.Files.Files[Rig.TowerA], Copy.Version.Content);
            if (isWritten) Excel("P1 600 160; P2 700 200");
            _rig.Files.HeldSaves.Clear();
            _rig.Files.Holds = false;
            Dies();
            Assert.Equal((window, ProjectState.UnsavedChanges), (Window, _project.State));
            Saved();
            ProjectNews news = _project.TakeIn();
            Assert.Empty(news?.Notes ?? new JoinNote[0]);
            Assert.Equal((window, window, ProjectState.Saved), (Window, File, _project.State));
        }

        // The same moment with a row renamed in that save. The file has P9, and nobody knows that it is P1: nothing is lost, and the user is told.
        [Fact]
        public void A_save_that_was_written_and_never_ended_leaves_both_names_of_a_renamed_row_and_says_so()
        {
            _project.Rename("P1", "P9");
            _project.Set("types", "P9", "Pitch", 160);
            _rig.Files.Holds = true;
            _rig.Projects.SaveAsync(_project);
            _rig.CopyTimePasses();
            Excel("P9 600 160; P2 700 200");
            _rig.Files.HeldSaves.Clear();
            _rig.Files.Holds = false;
            Dies();
            Assert.Equal("P9 600 160; P2 700 200", Rows(_project.Tables.ContentOf("types")));
            Saved();
            ProjectNews news = _project.TakeIn();
            Assert.Equal(("P9 600 160; P1 600 160; P2 700 200", true), (Rows(_project.Tables.ContentOf("types")), news.Notes.Any(n => n.Kind == JoinNoteKind.NamesTakenBack)));
        }

        // A save brought a pile of Excel's, and the program ends before the window has it. The copy is counted from the file as that save left it, or its
        // own 160 there would stand against the 170 that was typed after it.
        [Fact]
        public void What_a_save_brought_and_nobody_took_in_comes_back_with_the_project()
        {
            _project.Set("types", "P1", "Pitch", 160);
            Excel(piles: Piles + "; K4 P2 -4");
            Saved();
            _project.Set("types", "P1", "Pitch", 170);
            _rig.CopyTimePasses();
            Dies();
            Assert.Equal((ProjectState.UnsavedChanges, Piles + "; K4 P2 -4"), (_project.State, Rows(_project.Tables.ContentOf("piles"))));
            Saved();
            Assert.Null(_project.TakeIn());
            Assert.Equal(("P1 600 170; P2 700 200 | " + Zones + " | " + Piles + "; K4 P2 -4", ProjectState.Saved), (Window, _project.State));
            Assert.Equal(Window, File);
        }

        // The same, and what was typed since is what Excel has too: with what came, the project holds what its file does.
        [Fact]
        public void There_is_no_copy_where_what_a_save_brought_is_all_that_differs()
        {
            _project.Set("types", "P1", "Pitch", 160);
            Excel("P1 600 150; P2 710 200");
            Saved();
            _project.Set("types", "P2", "Diameter", 710);
            Assert.True(_project.HasUnsavedWork);
            _rig.CopyTimePasses();
            Assert.Null(Copy);
            _project.TakeIn();
            Assert.Equal(ProjectState.Saved, _project.State);
        }

        [Fact]
        public void Closing_a_project_lets_its_copy_go_and_ending_the_program_keeps_it_at_once()
        {
            _project.Set("types", "P1", "Pitch", 160);
            _rig.CopyTimePasses();
            _rig.Projects.Close(_project);
            Assert.Null(Copy);
            _project.Set("types", "P1", "Pitch", 165);
            _rig.CopyTimePasses();
            Assert.Null(Copy);

            _project = _rig.Opened();
            _project.Set("types", "P1", "Pitch", 170);
            Assert.True(_rig.Projects.KeepUnsavedAsync().IsCompleted);
            _rig.Projects.Dispose();
            Assert.Empty(_rig.CopyWaits);
            Dies();
            Assert.Equal("P1 600 170; P2 700 200", Rows(_project.Tables.ContentOf("types")));
        }

        [Fact]
        public void A_copy_that_cannot_be_kept_is_said_once_and_the_project_goes_on()
        {
            _rig.Copies.Refusal = "The disk is full.";
            foreach (int pitch in new[] { 160, 170 })
            {
                _project.Set("types", "P1", "Pitch", pitch);
                _rig.CopyTimePasses();
            }
            Assert.Equal(new[] { "The copy of a project's unsaved work is not up to date. The disk is full." }, _rig.Logged);
            _rig.Copies.Refusal = null;
            _rig.Copies.Throws = new OutOfMemoryException();
            _project.Set("types", "P1", "Pitch", 175);
            _rig.CopyTimePasses();
            Assert.Contains("not enough memory", _rig.Logged.Last());
            _rig.Copies.Throws = new InvalidOperationException("Broken.");
            _project.Set("types", "P1", "Pitch", 180);
            _rig.CopyTimePasses();
            Assert.Contains("Broken.", _rig.Logged.Last());
            _rig.Copies.Throws = null;
            _project.Set("types", "P1", "Pitch", 190);
            _rig.CopyTimePasses();
            Assert.Equal("P1 600 190; P2 700 200", Rows(Copy.Content.Tables[0]));
            Saved();
            Assert.Null(Copy);
        }

        // The disk was full, and the user made room and typed no more.
        [Fact]
        public void A_copy_that_failed_is_tried_again_though_nothing_changes()
        {
            _rig.Copies.Refusal = "The disk is full.";
            _project.Set("types", "P1", "Pitch", 160);
            _rig.CopyTimePasses();
            _rig.CopyTimePasses();
            Assert.Null(Copy);
            _rig.Copies.Refusal = null;
            _rig.CopyTimePasses();
            Assert.Equal("P1 600 160; P2 700 200", Rows(Copy.Content.Tables[0]));

            // The same for one that cannot be let go: it would come back with an old state.
            _rig.Copies.Refusal = "It is held.";
            Saved();
            Assert.NotNull(Copy);
            _rig.Copies.Refusal = null;
            _rig.CopyTimePasses();
            Assert.Null(Copy);
            Assert.Empty(_rig.CopyWaits);
        }

        // Closed while it saves, with something typed after: the save goes on to its end or fails, and leaves no copy of what was let go.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_save_that_ends_after_the_project_was_closed_keeps_nothing(bool isRefused)
        {
            _project.Set("types", "P1", "Pitch", 160);
            _rig.Files.Holds = true;
            Task<ProjectFileSaved> save = _rig.Projects.SaveAsync(_project);
            _project.Set("types", "P1", "Pitch", 170);
            _rig.CopyTimePasses();
            _rig.Projects.Close(_project);
            Assert.Null(Copy);
            _rig.Files.HeldSaves.Dequeue().SetResult(isRefused ? new ProjectFileSaved(FileProblem.Held, "Held.", null, null, null) : null);
            Assert.True(save.Wait(5000));
            Assert.Null(Copy);
            Assert.Empty(_rig.CopyWaits);
        }

        // The Save as ends just while the first copy is written: its project has another file by then, and the program waits for the copy that says so.
        [Fact]
        public void A_save_that_ends_as_the_last_copy_is_written_is_waited_for()
        {
            _project.Set("types", "P1", "Pitch", 160);
            _rig.Files.Holds = true;
            Task<ProjectFileSaved> save = _rig.Projects.SaveAsAsync(_project, Rig.Ramp, false);
            _project.Set("types", "P2", "Pitch", 5);
            var first = new TaskCompletionSource<bool>();
            var second = new TaskCompletionSource<bool>();
            _rig.Copies.Slow = first.Task;
            Task ends = _rig.Projects.KeepUnsavedAsync();
            _rig.Files.HeldSaves.Dequeue().SetResult(null);
            Assert.True(SpinWait.SpinUntil(() => !_project.IsSaving, 5000));
            _rig.Copies.Slow = second.Task;
            first.SetResult(true);

            // One copy follows the other: as the second has begun, the first is written, however busy the machine is.
            Assert.True(SpinWait.SpinUntil(() => _rig.Copies.Begun == 2, 20000));
            Assert.Equal((Rig.TowerA, false), (Copy.Path, ends.Wait(200)));
            second.SetResult(true);
            Assert.True(ends.Wait(20000));
            Assert.Equal((Rig.Ramp, "P1 600 160; P2 700 5", true), (Copy.Path, Rows(Copy.Content.Tables[0]), save.Wait(5000)));
        }

        // Excel closes while a save writes to a slow place, and the host waits no longer. The save ends all the same: what it wrote is no unsaved work, and
        // the renamed row must not come back beside itself.
        [Fact]
        public void A_save_that_ends_after_the_list_was_closed_takes_its_copy_away()
        {
            _project.Rename("P1", "P9");
            _project.Set("types", "P9", "Pitch", 160);
            _rig.Files.Holds = true;
            Task<ProjectFileSaved> save = _rig.Projects.SaveAsync(_project);
            Assert.False(_rig.Projects.KeepUnsavedAsync().IsCompleted);
            _rig.Projects.Dispose();
            Assert.NotNull(Copy);
            _rig.Files.HeldSaves.Dequeue().SetResult(null);
            Assert.True(save.Wait(5000));
            Assert.Null(Copy);
            Assert.Empty(Dies());
        }

        // Two projects are open and unsaved as Excel ends. Beside their copies stand one that no product here knows, one whose file is open already, and one
        // that cannot be made a project: none of them keeps the others away.
        [Fact]
        public void Every_project_comes_back_whatever_stands_beside_it()
        {
            OpenProject ramp = _rig.Projects.New(_product), made = _rig.Projects.New(_product);
            Assert.Equal(FileProblem.None, _rig.Projects.SaveAsAsync(ramp, Rig.Ramp, false).Result.Problem);
            _rig.Now = _rig.Now.AddMinutes(1);
            _project.Set("types", "P1", "Pitch", 160);
            foreach (OpenProject project in new[] { ramp, made })
                project.Do(b => b.InsertRow("types", 0, new Dictionary<string, CellValue> { ["Type"] = CellValue.FromText(project == ramp ? "R1" : "M1") }));
            Assert.True(_rig.Projects.KeepUnsavedAsync().IsCompleted);
            _rig.Projects.Dispose();
            Assert.Equal(3, _rig.Copies.Kept.Count);
            RecoveryCopy tower = _rig.Copies.Kept.Values.Single(c => c.Path == Rig.TowerA);
            var twice = new Dictionary<string, IReadOnlyDictionary<string, string>> { ["types"] = new Dictionary<string, string> { ["P1"] = "P2", ["P2"] = "P2" } };
            _rig.Copies.Kept.Add("nobody's", new RecoveryCopy("SlabX", "Slab", null, _rig.Now.AddMinutes(3), tower.Content, null, twice));
            _rig.Copies.Kept.Add("broken", new RecoveryCopy("PileX", "Broken", null, _rig.Now.AddMinutes(2), tower.Content, null, twice));

            _rig = new Rig(_rig, _product);
            _project = _rig.Opened();
            int told = 0;
            _rig.Projects.Changed += () => told++;
            Assert.Equal(new[] { made.Name + " M1", "Ramp R1" }, _rig.Projects.BringBackAsync().Result.Select(p => p.Name + " " + p.Edits.Current.Tables["types"].Rows.Single().Key).OrderBy(n => n, StringComparer.Ordinal));
            Assert.Contains("'Broken' could not be brought back", Assert.Single(_rig.Logged));
            Assert.Equal((3, 5, true), (_rig.Projects.All.Count, _rig.Copies.Kept.Count, told > 0));
        }

        // The disk was full as the first copy was written, so a part of it may be there: it is let go as a whole one would be.
        [Fact]
        public void What_may_be_there_in_part_is_let_go_too()
        {
            _rig.Copies.Refusal = "The disk is full.";
            _project.Set("types", "P1", "Pitch", 160);
            _rig.CopyTimePasses();
            _rig.Copies.Refusal = null;
            _rig.Projects.Close(_project);
            Assert.Equal(1, _rig.Copies.Forgets);
        }

        // The list is closed and the save ends after it, with a copy that cannot go: nothing waits to try again in a program that is ending.
        [Fact]
        public void Nothing_waits_once_the_list_is_closed()
        {
            _project.Set("types", "P1", "Pitch", 160);
            _rig.Files.Holds = true;
            Task<ProjectFileSaved> save = _rig.Projects.SaveAsync(_project);
            _rig.CopyTimePasses();
            _rig.Projects.Dispose();
            _rig.Copies.Refusal = "It is held.";
            _rig.Files.HeldSaves.Dequeue().SetResult(null);
            Assert.True(save.Wait(5000));
            Assert.Equal((1, true), (_rig.Copies.Forgets, Copy != null));
            Assert.Empty(_rig.CopyWaits);
        }

        // A large copy is still being written as the user types on and saves: each write takes its turn, and the last one says what is there.
        [Fact]
        public void One_write_follows_the_other()
        {
            var slow = new TaskCompletionSource<bool>();
            _rig.Copies.Slow = slow.Task;
            _project.Set("types", "P1", "Pitch", 160);
            _rig.CopyTimePasses();
            _rig.Copies.Slow = Task.CompletedTask;
            _project.Set("types", "P1", "Pitch", 170);
            Task<ProjectFileSaved> save = _rig.Projects.SaveAsync(_project);
            Assert.Equal((0, false), (_rig.Copies.Keeps, save.IsCompleted));
            slow.SetResult(true);
            Assert.True(save.Wait(5000));
            Assert.Null(Copy);
        }

        // The user says Don't save, or closes Excel, while a copy is still being written.
        [Fact]
        public void The_program_waits_for_a_copy_that_is_let_go()
        {
            var slow = new TaskCompletionSource<bool>();
            _rig.Copies.Slow = slow.Task;
            _project.Set("types", "P1", "Pitch", 160);
            _rig.CopyTimePasses();
            _rig.Projects.Close(_project);
            Task ends = _rig.Projects.KeepUnsavedAsync();
            Assert.False(ends.IsCompleted);
            slow.SetResult(true);
            Assert.True(ends.Wait(5000));
            Assert.Null(Copy);
        }

        // Or the copy from before a save would come back as unsaved work after the user has read "Saved".
        [Fact]
        public void A_save_is_told_only_when_its_copy_is_gone()
        {
            _project.Set("types", "P1", "Pitch", 160);
            _rig.CopyTimePasses();
            var slow = new TaskCompletionSource<bool>();
            _rig.Copies.Slow = slow.Task;
            Task<ProjectFileSaved> save = _rig.Projects.SaveAsync(_project);
            int told = _rig.Told;
            Assert.False(save.IsCompleted);
            slow.SetResult(true);
            Assert.True(save.Wait(5000));
            Assert.Equal((null, told + 1), (Copy, _rig.Told));
        }

        // Excel is closed while Save as writes to a slow place, and the user had typed on: the project comes back with its new file.
        [Fact]
        public void The_program_waits_for_a_save_on_its_way_and_the_copy_has_its_file()
        {
            _project.Set("types", "P1", "Pitch", 160);
            _rig.Files.Holds = true;
            Task<ProjectFileSaved> save = _rig.Projects.SaveAsAsync(_project, Rig.Ramp, false);
            _project.Set("types", "P2", "Pitch", 5);
            Task ends = _rig.Projects.KeepUnsavedAsync();

            // The copy is there at once, since the save may never end.
            Assert.Equal((Rig.TowerA, false), (Copy.Path, ends.IsCompleted));
            _rig.Files.HeldSaves.Dequeue().SetResult(null);
            Assert.True(ends.Wait(5000));
            Assert.Equal(FileProblem.None, save.Result.Problem);
            _rig.Files.Holds = false;
            Dies();
            Assert.Equal((Rig.Ramp, "Ramp", "P1 600 160; P2 700 5", ProjectState.UnsavedChanges), (_project.Path, _project.Name, Rows(_project.Tables.ContentOf("types")), _project.State));
        }

        // The user opens the file by hand while the work is brought back, before it is looked at or just as it is made a project: one file is never two
        // projects, and where the opening fails the work is there.
        [Theory]
        [InlineData(true, false)]
        [InlineData(false, false)]
        [InlineData(true, true)]
        [InlineData(false, true)]
        public void A_file_on_its_way_in_is_waited_for(bool isOpened, bool isAsItComes)
        {
            _project.Set("types", "P1", "Pitch", 160);
            _rig.CopyTimePasses();
            _rig = new Rig(_rig, _product);
            _rig.Files.HeldOpening = new TaskCompletionSource<bool>();
            Task<ProjectOpened> opening = null;
            if (isAsItComes) _product.Opening = () => opening = _rig.Projects.OpenAsync(Rig.TowerA);
            else opening = _rig.Projects.OpenAsync(Rig.TowerA);
            Task<IReadOnlyList<OpenProject>> back = _rig.Projects.BringBackAsync();
            Assert.False(back.IsCompleted);
            if (!isOpened) _rig.Files.OpeningProblem = FileProblem.DriveGone;
            _rig.Files.HeldOpening.SetResult(true);
            Assert.Equal(isOpened ? 0 : 1, back.Result.Count);
            Assert.Equal(isOpened, opening.Result.Project != null);
            Assert.Single(_rig.Projects.All);
            Assert.NotNull(Copy);
        }

        [Fact]
        public async Task A_project_that_runs_out_of_memory_leaves_its_copy_and_the_others_open()
        {
            _rig.Projects.New(_product).Do(b => b.InsertRow("types", 0, new Dictionary<string, CellValue> { ["Type"] = CellValue.FromText("M1") }));
            _rig.CopyTimePasses();
            _rig.Now = _rig.Now.AddMinutes(1);
            _project.Set("types", "P1", "Pitch", 160);
            _rig.CopyTimePasses();
            _rig = new Rig(_rig, _product);
            _product.Opening = () => throw new OutOfMemoryException();
            Assert.Null(Assert.Single(await _rig.Projects.BringBackAsync()).Path);
            Assert.Contains(Rig.TowerA, Assert.Single(_rig.Logged));
            Assert.Equal(2, _rig.Copies.Kept.Count);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task Only_a_memory_failure_blocks_older_copies_of_the_same_file(bool memory)
        {
            _project.Set("types", "P1", "Pitch", 160);
            _rig.CopyTimePasses();
            RecoveryCopy older = Copy;
            _rig.Now = _rig.Now.AddMinutes(1);
            _project.Set("types", "P1", "Pitch", 170);
            _rig.CopyTimePasses();
            _rig.Copies.Kept.Add("older", older);
            _rig.Copies.Kept.Add("oldest", older);
            _rig = new Rig(_rig, _product);
            _product.Opening = () =>
            {
                if (memory) throw new OutOfMemoryException();
                throw new InvalidOperationException();
            };
            var back = await _rig.Projects.BringBackAsync();
            Assert.Equal(memory ? 0 : 1, back.Count);
            Assert.Equal(3, _rig.Copies.Kept.Count);
            Assert.Contains(memory ? Rig.TowerA : older.Name, Assert.Single(_rig.Logged));
        }

        // There is no callback between the two operations at which to stop the opening thread.
        [Fact]
        public void Publishing_a_project_and_releasing_its_path_share_one_lock()
        {
            var root = new System.IO.DirectoryInfo(AppContext.BaseDirectory);
            while (root != null && !System.IO.File.Exists(System.IO.Path.Combine(root.FullName, "mbiXaddin.slnx"))) root = root.Parent;
            Assert.NotNull(root);
            string source = System.IO.File.ReadAllText(System.IO.Path.Combine(root.FullName, "platform", "mbi.project.core", "Projects", "Projects.cs"));
            Assert.Matches(@"lock\s*\(_gate\)\s*\{(?=[^{}]*_opening\.Remove\(path\))[^{}]*_all\.Add\(end\.Project\)", source);
        }

        [Fact]
        public async Task A_listener_that_runs_out_of_memory_does_not_hide_a_restored_project()
        {
            _project.Set("types", "P1", "Pitch", 160);
            _rig.CopyTimePasses();
            _rig = new Rig(_rig, _product);
            _rig.Projects.Changed += () => throw new OutOfMemoryException();
            var back = await _rig.Projects.BringBackAsync();
            Assert.Same(Assert.Single(_rig.Projects.All), Assert.Single(back));
            Assert.DoesNotContain(_rig.Logged, message => message.Contains("restore unsaved work"));
        }

        [Fact]
        public async Task An_opening_that_runs_out_of_memory_releases_the_waiting_copy()
        {
            _project.Set("types", "P1", "Pitch", 160);
            _rig.CopyTimePasses();
            _rig = new Rig(_rig, _product);
            _rig.Files.HeldOpening = new TaskCompletionSource<bool>();
            _rig.Files.Throws = new OutOfMemoryException();
            var opening = _rig.Projects.OpenAsync(Rig.TowerA);
            Assert.Same(opening, _rig.Projects.OpenAsync(Rig.TowerA));
            var back = _rig.Projects.BringBackAsync();
            Assert.False(back.IsCompleted);
            _rig.Files.HeldOpening.SetResult(true);
            Assert.True(opening.Wait(5000));
            Assert.Equal(FileProblem.Other, (await opening).Problem);
            Assert.Contains("enough memory", (await opening).Reason);
            Assert.True(back.Wait(5000));
            _rig.Projects.Close(Assert.Single(await back));
            _rig.Files.Throws = null;
            Assert.NotNull((await _rig.Projects.OpenAsync(Rig.TowerA)).Project);
        }

        [Fact]
        public void Only_the_newest_copy_waits_for_a_file_that_fails_to_open()
        {
            _project.Set("types", "P1", "Pitch", 160);
            _rig.CopyTimePasses();
            RecoveryCopy older = Copy;
            _rig.Now = _rig.Now.AddMinutes(1);
            _project.Set("types", "P1", "Pitch", 170);
            _rig.CopyTimePasses();
            _rig.Copies.Kept.Add("older", older);
            _rig = new Rig(_rig, _product);
            _rig.Files.HeldOpening = new TaskCompletionSource<bool>();
            _rig.Files.OpeningProblem = FileProblem.DriveGone;
            Task<ProjectOpened> opening = _rig.Projects.OpenAsync(Rig.TowerA);
            int before = _product.All.Count;
            var back = _rig.Projects.BringBackAsync();
            int waiting = _product.All.Count - before;
            Assert.False(back.IsCompleted);
            _rig.Files.HeldOpening.SetResult(true);
            Assert.Null(opening.Result.Project);
            _project = Assert.Single(back.Result);
            Assert.Contains("P1 600 170", Window);
            Assert.Same(older, _rig.Copies.Kept["older"]);
            Assert.Equal(1, waiting);
        }

        // The newest one's file is being opened from a network place that does not answer: the others are there all the same, and the window hears of them.
        // One that the user closes before the answer is in is not in it.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void One_that_is_waited_for_does_not_keep_the_others_away(bool isClosed)
        {
            OpenProject made = _rig.Projects.New(_product);
            made.Do(b => b.InsertRow("types", 0, new Dictionary<string, CellValue> { ["Type"] = CellValue.FromText("M1") }));
            _rig.CopyTimePasses();
            _rig.Now = _rig.Now.AddMinutes(1);
            _project.Set("types", "P1", "Pitch", 160);
            _rig.CopyTimePasses();
            _rig = new Rig(_rig, _product);
            _rig.Files.HeldOpening = new TaskCompletionSource<bool>();
            _ = _rig.Projects.OpenAsync(Rig.TowerA);
            int told = _rig.Told;
            Task<IReadOnlyList<OpenProject>> back = _rig.Projects.BringBackAsync();
            Assert.Equal((false, made.Name, true), (back.IsCompleted, Assert.Single(_rig.Projects.All).Name, _rig.Told > told));
            if (isClosed) _rig.Projects.Close(_rig.Projects.All.Single());
            _rig.Files.HeldOpening.SetResult(true);
            Assert.Equal(isClosed ? new string[0] : new[] { made.Name }, back.Result.Select(p => p.Name));
        }

        // The window asks for the results of whatever is in the list.
        [Fact]
        public void A_project_that_comes_back_is_in_the_list_with_its_results()
        {
            _project.Set("types", "P1", "Pitch", 160);
            _rig.CopyTimePasses();
            _rig = new Rig(_rig, _product);
            var there = new List<int>();
            _product.Calculating = p =>
            {
                there.Add(_rig.Projects.All.Count);
                return null;
            };
            Assert.Single(_rig.Projects.BringBackAsync().Result);
            Assert.Equal(new[] { 0 }, there);
        }

        // Memory runs out in a save and is there again: that save has ended, so the program's end does not wait for it, and the work is kept.
        [Fact]
        public void A_save_that_ran_out_of_memory_has_ended()
        {
            _project.Set("types", "P1", "Pitch", 160);
            _rig.Files.Throws = new OutOfMemoryException();
            Assert.IsType<OutOfMemoryException>(Record.Exception(() => { _rig.Projects.SaveAsync(_project).GetAwaiter().GetResult(); }));
            _rig.Files.Throws = null;
            Assert.False(_project.IsSaving);
            Assert.True(_rig.Projects.KeepUnsavedAsync().Wait(5000));
            Assert.Equal("P1 600 160; P2 700 200", Rows(Copy.Content.Tables[0]));
            Saved();
            Assert.Null(Copy);
        }

        // A timer of Excel's ticks on its window's thread alone. The wait for a copy ends on any: one that failed is tried again from a thread of the pool, and
        // a window that hangs keeps no copy from being written.
        [Fact]
        public async Task The_wait_for_a_copy_needs_no_window()
        {
            var ended = new TaskCompletionSource<bool>();
            int never = 0;
            await Task.Run(() =>
            {
                var host = new ProjectHost();
                host.Wait(TimeSpan.FromMilliseconds(100), () => never++).Dispose();
                host.Wait(TimeSpan.FromMilliseconds(200), () => ended.SetResult(true));
            });
            Assert.Same(ended.Task, await Task.WhenAny(ended.Task, Task.Delay(10000)));
            Assert.Equal(0, never);
        }

        // The add-in was updated in between, and its product has a table more: the project has it as it starts, and can be saved.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_copy_of_an_older_product_gets_the_tables_that_are_new(bool hasFile)
        {
            if (!hasFile) _project = _rig.Projects.New(_product);
            _project.Do(b => b.InsertRow("types", 0, new Dictionary<string, CellValue> { ["Type"] = CellValue.FromText("P5") }));
            _rig.CopyTimePasses();
            var format = new ProjectFormat("PileX", 2, ProjectQuestionTests.Format.Tables.Concat(new[] { PileX.Settings }).ToArray(),
                new Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, CellValue>>> { ["settings"] = new[] { new Dictionary<string, CellValue> { ["Cover"] = CellValue.FromNumber(75) } } });
            _rig = new Rig(_rig, new PileX(format: format));
            OpenProject back = _rig.Projects.BringBackAsync().Result.Single();
            Assert.Equal((4, "75", ProjectState.UnsavedChanges == back.State || !hasFile), (back.Tables.TableIds.Count, Rows(back.Tables.ContentOf("settings")), true));
            Assert.Equal(FileProblem.None, (hasFile ? _rig.Projects.SaveAsync(back) : _rig.Projects.SaveAsAsync(back, Rig.Ramp, false)).Result.Problem);
            Assert.Equal((4, ProjectState.Saved), (_rig.Files.Saves.Last().Content.Tables.Count, back.State));
        }

        // It waits for another time: a project that is open is the user's, and a product that is not here says nothing of its tables.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_copy_that_has_no_place_here_stays(bool isOpen)
        {
            _project.Set("types", "P1", "Pitch", 160);
            _rig.CopyTimePasses();
            _rig = isOpen ? new Rig(_rig, _product) : new Rig(_rig, new PileX("Other"));
            if (isOpen) _rig.Opened();
            Assert.Empty(_rig.Projects.BringBackAsync().Result);
            Assert.Equal(isOpen ? 1 : 0, _rig.Projects.All.Count);
            Assert.NotNull(Copy);

            // Asked again, it is still this program's own and not brought twice; the next program has it.
            Assert.Equal("P1 600 160; P2 700 200", Rows(Dies().Single().Tables.ContentOf("types")));
            Assert.Empty(_rig.Projects.BringBackAsync().Result);
        }

        [Fact]
        public void Dates_from_1904_and_a_host_that_keeps_none()
        {
            _rig.Projects.Close(_project);
            Excel(date1904: true);
            _project = _rig.Opened();
            _project.Set("types", "P1", "Pitch", 160);
            _rig.CopyTimePasses();
            Dies();
            Saved();
            Assert.True(_rig.Files.Saves.Last().Content.Date1904);

            var without = new mbi.platform.projects.Projects(new IProduct[] { _product }, _rig.Files, Sha256Hasher.Instance, _rig, _rig, () => _rig.Now, TimeSpan.Zero);
            OpenProject project = without.OpenAsync(Rig.TowerA).Result.Project;
            project.Set("types", "P1", "Pitch", 170);
            Assert.Empty(_rig.CopyWaits);
            Assert.Empty(without.BringBackAsync().Result);
            Assert.True(without.KeepUnsavedAsync().IsCompleted);
            without.Close(project);
        }
    }
}
