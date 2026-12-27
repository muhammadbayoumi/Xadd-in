using System;
using System.Collections.Generic;
using System.Linq;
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
            _project.Set("types", "P1", "Pitch", 170);
            Assert.Single(_rig.CopyWaits);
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
