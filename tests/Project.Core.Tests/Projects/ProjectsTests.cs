using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform.editing;
using mbi.platform.projects;
using mbi.platform.validation;
using Xunit;

namespace Platform.Tests.ProjectList
{
    /// <summary>The projects open in a window: their names, their files, and what of them is not saved (#1956, task 6).</summary>
    public class ProjectsTests
    {
        private readonly Rig _rig = new Rig();

        private mbi.platform.projects.Projects Projects => _rig.Projects;

        private static string Titles(mbi.platform.projects.Projects projects) => string.Join("; ", projects.All.Select(projects.TitleOf));

        [Fact]
        public void Two_files_of_one_name_in_one_folder_show_their_endings()
        {
            _rig.Opened(Rig.TowerA);
            _rig.Opened(@"C:\Jobs\Tower A.xlsm");
            _rig.Opened(@"C:\Jobs\Zone 2\Tower A.xlsx");
            Assert.Equal("Tower A.xlsx (Jobs); Tower A.xlsm; Tower A (Zone 2)", Titles(Projects));
            OpenProject fourth = _rig.Opened(@"C:\Jobs\Zone 2\Tower A.xlsm");
            Assert.Equal("Tower A.xlsx (Jobs); Tower A.xlsm (Jobs); Tower A.xlsx (Zone 2); Tower A.xlsm (Zone 2)", Titles(Projects));
            Projects.Close(fourth);
            Projects.Close(Projects.All[1]);
            Assert.Equal("Tower A (Jobs); Tower A (Zone 2)", Titles(Projects));
        }

        [Fact]
        public void A_new_project_has_its_products_tables_and_the_first_free_name()
        {
            OpenProject first = Projects.New(_rig.PileX);
            Projects.New(_rig.PileX);

            Assert.Equal("Project 1; Project 2", Titles(Projects));
            Assert.Equal((ProjectState.NotSavedYet, false, (string)null), (first.State, first.HasUnsavedWork, first.Path));
            Assert.Equal(0, first.Edits.Current.Tables["types"].Rows.Count);
            Assert.Equal(75, first.Edits.Current.Tables["settings"].Rows.Single()["Cover"].Number);
            Assert.Same(_rig.PileX, first.Product);
            Assert.Null(first.FileAsOpened);
            Assert.NotEqual(first.Key, Projects.All[1].Key);
            Assert.Equal(2, _rig.Told);

            Projects.Close(first);
            Projects.New(_rig.PileX);
            Assert.Equal("Project 2; Project 1", Titles(Projects));

            _rig.Opened(@"C:\Jobs\project 3.xlsx");
            Projects.New(_rig.PileX);
            Assert.Equal("Project 2; Project 1; project 3; Project 4", Titles(Projects));
        }

        [Fact]
        public void Only_a_product_of_this_host_that_keeps_projects_has_a_new_one()
        {
            var viewer = new PileX("Viewer", keepsFiles: false);
            var rig = new Rig(viewer);
            Assert.Throws<ArgumentException>(() => rig.Projects.New(viewer));
            Assert.Throws<ArgumentException>(() => rig.Projects.New(_rig.PileX));
            Assert.Throws<ArgumentException>(() => rig.Projects.New(null));
            Assert.Equal((FileProblem.NoTables, "No product here keeps its projects in files."), Ended(rig.Projects.OpenAsync(Rig.TowerA)));
        }

        // What a project holds counts, not what was done to it.
        [Fact]
        public void A_change_is_unsaved_until_it_is_undone_and_is_told_once()
        {
            foreach (OpenProject project in new[] { _rig.Opened(), Projects.New(_rig.PileX) })
            {
                ProjectState before = project.State;
                _rig.Told = 0;
                project.Add("P7");
                project.Add("P8");
                Assert.Equal((true, 1), (project.HasUnsavedWork, _rig.Told));
                Assert.Equal(before == ProjectState.Saved ? ProjectState.UnsavedChanges : ProjectState.NotSavedYet, project.State);

                project.Edits.Undo();
                Assert.True(project.HasUnsavedWork);
                project.Edits.Undo();
                Assert.Equal((false, before, 2), (project.HasUnsavedWork, project.State, _rig.Told));
            }
        }

        [Fact]
        public void A_deleted_last_row_is_a_change_like_any_other()
        {
            OpenProject project = _rig.Opened();
            project.Delete("P2");
            Assert.Equal((true, ProjectState.UnsavedChanges), (project.HasUnsavedWork, project.State));
        }

        [Fact]
        public void The_first_save_gives_the_project_its_file_and_its_name()
        {
            OpenProject project = Projects.New(_rig.PileX);
            project.Add("P7");
            Refuses<InvalidOperationException>(() => Projects.SaveAsync(project));
            Assert.False(project.IsSaving);

            ProjectFileSaved saved = Projects.SaveAsAsync(project, @"C:\Jobs\.\Tower A.v2.xlsx", true).Result;

            Assert.Equal((FileProblem.None, null, null), (saved.Problem, saved.Reason, saved.ResultsReason));
            Assert.Equal(("Tower A.v2", @"C:\Jobs\Tower A.v2.xlsx", ProjectState.Saved, false, false), (project.Name, project.Path, project.State, project.HasUnsavedWork, project.IsSaving));
            Assert.Equal(_rig.Now, project.SavedAt);
            (string path, ProjectFileContent content, FileVersion version, bool over) = _rig.Files.Saves.Single();
            Assert.Equal((@"C:\Jobs\Tower A.v2.xlsx", "P7", null, true), (path, content.Types(), version, over));
            Assert.Equal(75, content.Tables.Single(t => t.TableId == "settings").Rows[0][0].Number);
            Assert.False(content.Date1904);
        }

        [Fact]
        public void An_opened_file_is_saved_back_with_all_it_held()
        {
            _rig.Files.Put(Rig.TowerA, questions: "1|types|P1|1|P2|", piles: new[] { "K1", "K2", "K3" });
            OpenProject project = _rig.Opened();
            Assert.Equal(("Tower A", ProjectState.Saved, null, "P1,P2"), (project.Name, project.State, project.SavedAt, project.Types()));
            Assert.Same(_rig.Files.Files[Rig.TowerA], project.FileAsOpened);

            // Opening calculates in memory and writes nothing.
            Assert.Equal((1, 0), (_rig.PileX.All.Single().Calculated, _rig.Files.Saves.Count));
            Assert.Equal(3, project.ReadResults(PileX.Count).Snapshot.Rows.Single()["Piles"].Number);

            project.Set("types", "P2", "Diameter", 750);
            Assert.Equal(FileProblem.None, Projects.SaveAsync(project).Result.Problem);

            (string path, ProjectFileContent content, FileVersion version, bool over) = _rig.Files.Saves.Single();
            Assert.Equal((Rig.TowerA, 1, false), (path, ((MadeUpFiles.Version)version).Number, over));
            Assert.Equal(("1|types|P1|1|P2|", true), (content.OpenQuestions, content.Date1904));
            Assert.Equal("P2|750|kept", string.Join("|", content.Tables.Single(t => t.TableId == "types").Rows[1]));
            Assert.Equal(3, content.Results.Sheets.Sheets.Single().Tables.Single().Rows.Single()[1].Number);
            Assert.Equal(project.Edits.Current.Fingerprint, content.Results.InputFingerprint);
            Assert.Equal(ProjectState.Saved, project.State);

            // The next one goes with what this one gave.
            project.Set("types", "P2", "Diameter", 800);
            Projects.SaveAsync(project).Wait();
            Assert.Equal(2, ((MadeUpFiles.Version)_rig.Files.Saves.Last().Version).Number);
        }

        [Fact]
        public void What_is_changed_while_a_save_runs_is_not_in_the_file_and_stays_unsaved()
        {
            OpenProject project = _rig.Opened();
            project.Add("P3");
            _rig.Files.Holds = true;
            _rig.Told = 0;
            Task<ProjectFileSaved> save = Projects.SaveAsync(project);
            Assert.Equal((true, 1), (project.IsSaving, _rig.Told));
            project.Add("P4");

            _rig.Files.HeldSaves.Dequeue().SetResult(null);

            Assert.Equal(FileProblem.None, save.Result.Problem);
            Assert.Equal("P1,P2,P3", _rig.Files.Saves.Single().Content.Types());
            Assert.Equal((false, ProjectState.UnsavedChanges), (project.IsSaving, project.State));
            project.Edits.Undo();
            Assert.Equal(ProjectState.Saved, project.State);
        }

        // The file will hold what the save took, so taking it back is a change: closing now would lose it with no question.
        [Fact]
        public void An_undo_while_a_save_runs_is_unsaved()
        {
            OpenProject project = _rig.Opened();
            project.Add("P3");
            _rig.Files.Holds = true;
            Task<ProjectFileSaved> save = Projects.SaveAsync(project);
            project.Edits.Undo();
            Assert.Equal((true, ProjectState.UnsavedChanges), (project.HasUnsavedWork, project.State));
            _rig.Files.HeldSaves.Dequeue().SetResult(null);
            Assert.Equal(FileProblem.None, save.Result.Problem);
            Assert.Equal((true, ProjectState.UnsavedChanges), (project.HasUnsavedWork, project.State));

            // Where the save fails, the file is as it was, and so is the project.
            project.Edits.Redo();
            Assert.False(project.HasUnsavedWork);
            project.Add("P4");
            save = Projects.SaveAsync(project);
            project.Edits.Undo();
            Assert.True(project.HasUnsavedWork);
            _rig.Files.HeldSaves.Dequeue().SetResult(new ProjectFileSaved(FileProblem.DiskFull, "Full.", null, null, null));
            Assert.Equal(FileProblem.DiskFull, save.Result.Problem);
            Assert.Equal((false, ProjectState.Saved), (project.HasUnsavedWork, project.State));
        }

        [Fact]
        public void A_second_save_waits_for_the_first_and_knows_what_it_wrote()
        {
            OpenProject project = _rig.Opened();
            _rig.Files.Holds = true;
            Task<ProjectFileSaved> first = Projects.SaveAsync(project);
            project.Add("P3");
            Task<ProjectFileSaved> second = Projects.SaveAsync(project);
            Assert.Single(_rig.Files.Saves);

            _rig.Files.HeldSaves.Dequeue().SetResult(null);
            Assert.True(SpinWait.SpinUntil(() => _rig.Files.HeldSaves.Count == 1, 5000));
            Assert.True(project.IsSaving);
            _rig.Files.HeldSaves.Dequeue().SetResult(null);

            Assert.Equal(FileProblem.None, second.Result.Problem);
            Assert.Equal(new[] { "P1,P2", "P1,P2,P3" }, _rig.Files.Saves.Select(s => s.Content.Types()));
            Assert.Same(first.Result.Version, _rig.Files.Saves[1].Version);
            Assert.Equal((ProjectState.Saved, false), (project.State, project.IsSaving));
        }

        // Ctrl+S twice on a new project: its name was given the first time.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_save_pressed_while_the_first_one_runs_goes_to_the_same_file(bool firstFails)
        {
            OpenProject project = Projects.New(_rig.PileX);
            _rig.Files.Holds = true;
            Projects.SaveAsAsync(project, Rig.Ramp, true);
            project.Add("P7");
            Task<ProjectFileSaved> second = Projects.SaveAsync(project);

            _rig.Files.HeldSaves.Dequeue().SetResult(firstFails ? new ProjectFileSaved(FileProblem.Held, "Held.", null, null, null) : null);
            Assert.True(SpinWait.SpinUntil(() => _rig.Files.HeldSaves.Count == 1, 5000));
            _rig.Files.HeldSaves.Dequeue().SetResult(null);

            Assert.Equal(FileProblem.None, second.Result.Problem);
            Assert.Equal((Rig.Ramp, "P7", true, firstFails), (_rig.Files.Saves[1].Path, _rig.Files.Saves[1].Content.Types(), _rig.Files.Saves[1].Over, _rig.Files.Saves[1].Version == null));
            Assert.Equal((Rig.Ramp, ProjectState.Saved), (project.Path, project.State));
        }

        // The results say whose they are, and a file's name is known before it is written.
        [Fact]
        public void The_results_in_a_file_carry_that_files_name()
        {
            OpenProject project = Projects.New(_rig.PileX);
            string Named() => _rig.Files.Saves.Last().Content.Results.Sheets.Stamp.WorkbookName;
            Projects.SaveAsAsync(project, Rig.TowerA, true).Wait();
            Assert.Equal("Tower A", Named());

            _rig.Files.Refusal = new ProjectFileSaved(FileProblem.DiskFull, "Full.", null, null, null);
            Projects.SaveAsAsync(project, Rig.Ramp, true).Wait();
            Assert.Equal(("Ramp", "Tower A"), (Named(), project.Name));

            _rig.Files.Refusal = null;
            Projects.SaveAsync(project).Wait();
            Assert.Equal("Tower A", Named());
            Projects.SaveAsAsync(project, Rig.Ramp, true).Wait();
            Assert.Equal(("Ramp", "Ramp"), (Named(), project.Name));
        }

        [Fact]
        public void A_save_behind_two_new_names_goes_to_the_last_one()
        {
            OpenProject project = _rig.Opened();
            _rig.Files.Holds = true;
            Projects.SaveAsAsync(project, Rig.Ramp, true);
            Projects.SaveAsAsync(project, @"C:\Jobs\Last.xlsx", true);
            Task<ProjectFileSaved> last = Projects.SaveAsync(project);
            for (int i = 0; i < 3; i++)
            {
                Assert.True(SpinWait.SpinUntil(() => _rig.Files.HeldSaves.Count == 1, 5000));
                _rig.Files.HeldSaves.Dequeue().SetResult(null);
            }
            Assert.Equal((FileProblem.None, @"C:\Jobs\Last.xlsx"), (last.Result.Problem, project.Path));
        }

        // The first of two saves to one new place fails: the place is still the second one's.
        [Fact]
        public void Each_save_keeps_its_file_until_it_ends()
        {
            OpenProject tower = _rig.Opened(), other = Projects.New(_rig.PileX);
            _rig.Files.Holds = true;
            Task<ProjectFileSaved> first = Projects.SaveAsAsync(tower, Rig.Ramp, true), second = Projects.SaveAsync(tower);
            _rig.Files.HeldSaves.Dequeue().SetResult(new ProjectFileSaved(FileProblem.Held, "Held.", null, null, null));
            Assert.Equal(FileProblem.Held, first.Result.Problem);

            Assert.Same(tower, Projects.OpenAsync(Rig.Ramp).Result.Project);
            Assert.Equal(FileProblem.OpenHere, Projects.SaveAsAsync(other, Rig.Ramp, true).Result.Problem);

            Assert.True(SpinWait.SpinUntil(() => _rig.Files.HeldSaves.Count == 1, 5000));
            _rig.Files.HeldSaves.Dequeue().SetResult(null);
            Assert.Equal(FileProblem.None, second.Result.Problem);
            Assert.Equal((Rig.Ramp, ProjectState.Saved), (tower.Path, tower.State));
        }

        [Fact]
        public void A_file_opened_while_a_closed_project_is_saved_to_it_holds_what_was_saved()
        {
            OpenProject project = _rig.Opened();
            project.Add("P3");
            _rig.Files.Holds = true;
            Task<ProjectFileSaved> save = Projects.SaveAsync(project);
            Projects.Close(project);
            Task<ProjectOpened> again = Projects.OpenAsync(Rig.TowerA);
            Assert.False(again.IsCompleted);
            Assert.Single(_rig.Files.Openings);

            _rig.Files.HeldSaves.Dequeue().SetResult(null);
            Assert.Equal(FileProblem.None, save.Result.Problem);
            Assert.Equal(("P1,P2,P3", ProjectState.Saved), (again.Result.Project.Types(), again.Result.Project.State));
            _rig.Files.Holds = false;
            again.Result.Project.Add("P4");
            Assert.Equal(FileProblem.None, Projects.SaveAsync(again.Result.Project).Result.Problem);
        }

        [Fact]
        public void A_save_that_fails_leaves_the_project_as_it_was_and_says_why()
        {
            OpenProject project = _rig.Opened();
            project.Add("P3");
            _rig.Files.Refusal = new ProjectFileSaved(FileProblem.Held, "It is open in Excel.", null, null, "left");
            Assert.Same(_rig.Files.Refusal, Projects.SaveAsAsync(project, Rig.Ramp, true).Result);
            Assert.Equal((Rig.TowerA, "Tower A", ProjectState.UnsavedChanges, false, null), (project.Path, project.Name, project.State, project.IsSaving, project.SavedAt));

            _rig.Files.Throws = new InvalidOperationException("broken");
            ProjectFileSaved saved = Projects.SaveAsync(project).Result;
            Assert.Equal((FileProblem.Other, "'Tower A.xlsx' could not be saved. The reason is in the Log Viewer."), (saved.Problem, saved.Reason));
            Assert.Contains("A project was not saved. broken", _rig.Logged);
            Assert.Equal((ProjectState.UnsavedChanges, false), (project.State, project.IsSaving));

            _rig.Files.Throws = null;
            _rig.Files.Refusal = null;
            Assert.Equal(FileProblem.None, Projects.SaveAsync(project).Result.Problem);

            // The name it did not get is free again.
            Assert.NotSame(project, _rig.Opened(Rig.Ramp));
            Assert.Equal(1, ((MadeUpFiles.Version)_rig.Files.Saves.Last().Version).Number);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_project_is_saved_without_results_that_cannot_be_worked_out_and_never_with_old_ones(bool throws)
        {
            OpenProject project = _rig.Opened();
            _rig.PileX.Calculating = p => throws ? throw new InvalidOperationException("broken") : "A pile has no type.";

            ProjectFileSaved saved = Projects.SaveAsync(project).Result;

            Assert.Equal("The results could not be worked out. The reason is in the Log Viewer.", OpenProject.NotWorkedOut);
            Assert.Equal((FileProblem.None, throws ? "The results could not be worked out. The reason is in the Log Viewer." : "A pile has no type."), (saved.Problem, saved.ResultsReason));
            Assert.NotNull(saved.Version);
            Assert.Null(_rig.Files.Saves.Single().Content.Results);
            Assert.Equal("P1,P2", _rig.Files.Saves.Single().Content.Types());
            Assert.Equal(throws ? 1 : 0, _rig.Logged.Count);

            // The page still has the last ones, and a product that says why in a sheet of its own has that sheet in the file.
            Assert.True(project.ReadResults(PileX.Count).Found);
            _rig.PileX.Calculating = p => { PileX.Give(p, 0); return "A pile has no type."; };
            Assert.Null(Projects.SaveAsync(project).Result.ResultsReason);
            Assert.NotNull(_rig.Files.Saves.Last().Content.Results);
        }

        [Fact]
        public void Results_are_read_back_as_a_table_and_known_by_their_values()
        {
            OpenProject project = Projects.New(_rig.PileX);
            Assert.Null(project.Results);
            Assert.False(project.ReadResults(PileX.Count).Found);
            Assert.Throws<ArgumentNullException>(() => project.ReadResults(null));

            string Fingerprint(int piles) => PileX.Give(project, piles).Sheets.Single().OutputFingerprint;
            Assert.Equal(Fingerprint(4), Fingerprint(4));
            Assert.NotEqual(Fingerprint(4), Fingerprint(5));
            Assert.Equal(new[] { "All 5" }, project.ReadResults(PileX.Count).Snapshot.Rows.Select(r => r.Key + " " + r["Piles"].Number));
            Assert.False(project.ReadResults(PileX.Types).Found);
        }

        [Fact]
        public void A_file_is_opened_once()
        {
            OpenProject project = _rig.Opened();
            ProjectOpened again = Projects.OpenAsync(@"c:\JOBS\.\tower a.xlsx").Result;
            Assert.Equal((project, true, FileProblem.None), (again.Project, again.WasOpen, again.Problem));

            // Also where the second press comes while the first is on its way.
            _rig.Files.Put(Rig.Ramp);
            _rig.Files.HeldOpening = new TaskCompletionSource<bool>();
            Task<ProjectOpened> one = Projects.OpenAsync(Rig.Ramp), two = Projects.OpenAsync(Rig.Ramp.ToUpperInvariant());
            Assert.Single(Projects.All);
            _rig.Files.HeldOpening.SetResult(true);
            Assert.Same(one.Result.Project, two.Result.Project);
            Assert.False(one.Result.WasOpen);
            Assert.Equal(("Tower A; Ramp", 2), (Titles(Projects), _rig.Files.Openings.Count));

            // And the file a project is being saved to is that project's.
            OpenProject made = Projects.New(_rig.PileX);
            _rig.Files.Holds = true;
            Projects.SaveAsAsync(made, @"C:\Jobs\New.xlsx", false);
            Assert.Same(made, Projects.OpenAsync(@"C:\Jobs\New.xlsx").Result.Project);
        }

        [Fact]
        public void A_file_that_is_not_opened_says_why_and_leaves_no_project()
        {
            Assert.Equal((FileProblem.FileGone, "It is gone."), Ended(Projects.OpenAsync(Rig.TowerA)));
            Refuses<ArgumentException>(() => Projects.OpenAsync("Tower A.xlsx"));

            _rig.Files.Throws = new InvalidOperationException("broken");
            Assert.Equal((FileProblem.Other, "'Tower A.xlsx' could not be opened. The reason is in the Log Viewer."), Ended(Projects.OpenAsync(Rig.TowerA)));
            Assert.Contains("A file could not be opened as a project. broken", _rig.Logged);
            Assert.Empty(Projects.All);

            // And it can be tried again.
            _rig.Files.Throws = null;
            Assert.NotNull(_rig.Opened());
        }

        [Fact]
        public void A_file_belongs_to_the_first_product_whose_tables_it_holds()
        {
            var ducts = new PileX("DuctX");
            var viewer = new PileX("Viewer", keepsFiles: false);
            var rig = new Rig(viewer, _rig.PileX, ducts);
            rig.Files.Put(Rig.TowerA, product: "DuctX");
            rig.Files.Put(Rig.Ramp, product: "WallX");

            Assert.Same(ducts, rig.Projects.OpenAsync(Rig.TowerA).Result.Project.Product);
            Assert.Equal(new[] { "PileX " + Rig.TowerA, "DuctX " + Rig.TowerA }, rig.Files.Openings);
            Assert.Equal((FileProblem.NoTables, "This workbook holds no project of PileX or DuctX."), Ended(rig.Projects.OpenAsync(Rig.Ramp)));

            // With one product its own words are enough.
            _rig.Files.Put(Rig.Ramp, product: "WallX");
            Assert.Equal((FileProblem.NoTables, "This workbook holds no PileX project."), Ended(Projects.OpenAsync(Rig.Ramp)));

            // What is wrong with the file is said at once: no other product is asked.
            rig.Files.Openings.Clear();
            Assert.Equal(FileProblem.FileGone, rig.Projects.OpenAsync(@"C:\Jobs\None.xlsx").Result.Problem);
            Assert.Single(rig.Files.Openings);
        }

        [Fact]
        public void The_file_of_another_open_project_is_never_saved_over()
        {
            OpenProject tower = _rig.Opened(), ramp = _rig.Opened(Rig.Ramp);
            (FileProblem, string) refused = (FileProblem.OpenHere, "Ramp.xlsx is open here as another project. Save under another name, or close that project first.");
            Assert.Equal(refused, Ended(Projects.SaveAsAsync(tower, Rig.Ramp.ToLowerInvariant().Replace("ramp", "Ramp"), true)));

            // Nor one that is on its way in, or that another project is being saved to.
            _rig.Files.Put(@"C:\Jobs\In.xlsx");
            _rig.Files.HeldOpening = new TaskCompletionSource<bool>();
            Task<ProjectOpened> opening = Projects.OpenAsync(@"C:\Jobs\In.xlsx");
            Assert.Equal(FileProblem.OpenHere, Projects.SaveAsAsync(tower, @"C:\Jobs\In.xlsx", true).Result.Problem);
            _rig.Files.HeldOpening.SetResult(true);
            Assert.NotNull(opening.Result.Project);
            _rig.Files.Holds = true;
            Task<ProjectFileSaved> moving = Projects.SaveAsAsync(ramp, @"C:\Jobs\Out.xlsx", true);
            Assert.Equal(FileProblem.OpenHere, Projects.SaveAsAsync(tower, @"C:\Jobs\Out.xlsx", true).Result.Problem);
            Assert.False(tower.IsSaving);
            Assert.Single(_rig.Files.Saves);

            // Its own is a save like any other, and one that nobody has any more can go.
            _rig.Files.HeldSaves.Dequeue().SetResult(null);
            Assert.Equal(FileProblem.None, moving.Result.Problem);
            _rig.Files.Holds = false;
            Assert.Equal(FileProblem.None, Projects.SaveAsAsync(tower, Rig.TowerA, true).Result.Problem);
            Assert.NotNull(_rig.Files.Saves.Last().Version);
            Assert.Equal(FileProblem.None, Projects.SaveAsAsync(tower, Rig.Ramp, true).Result.Problem);
            Assert.Null(_rig.Files.Saves.Last().Version);
            Refuses<ArgumentException>(() => Projects.SaveAsAsync(tower, "Tower B", true));
        }

        [Fact]
        public void A_newer_versions_file_only_shows_until_it_is_saved_under_another_name()
        {
            _rig.Files.Put(Rig.TowerA, readOnly: "A newer version saved this file.");
            OpenProject project = _rig.Opened();
            Assert.Equal("A newer version saved this file.", project.ReadOnlyReason);
            Assert.Throws<InvalidOperationException>(() => project.Add("P3"));

            Assert.Equal(FileProblem.None, Projects.SaveAsAsync(project, Rig.Ramp, false).Result.Problem);

            Assert.Null(project.ReadOnlyReason);
            project.Add("P3");
            Assert.Equal(ProjectState.UnsavedChanges, project.State);
        }

        [Fact]
        public void Projects_of_one_name_show_the_folders_that_tell_them_apart()
        {
            Projects.New(_rig.PileX);
            foreach (string path in new[] { @"C:\Jobs\Tower A.xlsx", @"D:\Zone 2\tower a.xlsx", @"D:\Old\Zone 2\Tower A.xlsx", @"\\server\share\Zone 2\Tower A.xlsx", @"E:\Tower A.xlsx", @"E:\Ramp.xlsx", @"E:\Project 1.xlsx" }) _rig.Opened(path);
            Assert.Equal(new[]
            {
                "Project 1", "Tower A (Jobs)", @"tower a (D:\Zone 2)", @"Tower A (Old\Zone 2)", @"Tower A (share\Zone 2)", "Tower A (E:)", "Ramp", "Project 1 (E:)",
            }, Projects.All.Select(Projects.TitleOf));

            foreach (OpenProject project in Projects.All.Where(p => p.Path != Rig.TowerA).ToList()) Projects.Close(project);
            Assert.Equal("Tower A", Titles(Projects));
        }

        [Fact]
        public void The_checks_run_as_a_project_comes_and_after_each_change_and_stop_as_it_goes()
        {
            _rig.Files.Put(Rig.TowerA, new[] { "P1", "" });
            OpenProject project = _rig.Opened();
            Assert.Equal("types-page", project.Findings.Current.Findings.Single().SectionId);
            Assert.Equal(1, project.Findings.Current.PassedCount);

            project.Do(b => b.Set("types", project.Row("types", ""), "Type", CellValue.FromText("P2")));
            _rig.Waits.Single()();
            Assert.Empty(project.Findings.Current.Findings);

            // Typing a row asks for them with no wait.
            int raised = 0;
            project.Findings.Changed += (sender, change) => raised++;
            project.Check();
            Assert.Equal(1, raised);

            Projects.Close(project);
            project.Check();
            project.Add("P9");
            Assert.Equal((1, 1, true), (raised, _rig.Waits.Count, _rig.PileX.All.Single().Disposed));
        }

        [Fact]
        public void A_save_on_its_way_ends_though_its_project_is_closed_and_the_file_can_be_opened_again()
        {
            OpenProject project = _rig.Opened();
            project.Add("P3");
            _rig.Files.Holds = true;
            Task<ProjectFileSaved> save = Projects.SaveAsync(project);
            Projects.Close(project);
            Projects.Close(project);
            Refuses<ArgumentException>(() => Projects.SaveAsync(project));
            _rig.Files.HeldSaves.Dequeue().SetResult(null);
            Assert.Equal(FileProblem.None, save.Result.Problem);

            OpenProject again = _rig.Opened();
            Assert.NotSame(project, again);
            Assert.Equal("P1,P2,P3", again.Types());
        }

        [Fact]
        public void The_window_closes_every_project_also_one_on_its_way_in()
        {
            OpenProject project = _rig.Opened();
            _rig.Files.Put(Rig.Ramp);
            _rig.Files.HeldOpening = new TaskCompletionSource<bool>();
            Task<ProjectOpened> opening = Projects.OpenAsync(Rig.Ramp);
            Projects.Dispose();
            _rig.Files.HeldOpening.SetResult(true);

            Assert.Equal((null, "The window was closed before 'Ramp.xlsx' was open."), (opening.Result.Project, opening.Result.Reason));
            Assert.Empty(Projects.All);
            Assert.Equal(new[] { true, true }, _rig.PileX.All.Select(o => o.Disposed));
            Assert.Throws<ObjectDisposedException>(() => Projects.New(_rig.PileX));
            Refuses<ObjectDisposedException>(() => Projects.OpenAsync(Rig.TowerA));
            Assert.Equal(3, _rig.PileX.All.Count);
            Assert.Null(project.SavedAt);
        }

        [Fact]
        public void A_view_that_fails_costs_nothing_but_a_line_in_the_log()
        {
            Projects.Changed += () => throw new InvalidOperationException("a view");
            OpenProject project = Projects.New(_rig.PileX);
            Assert.Equal(FileProblem.None, Projects.SaveAsAsync(project, Rig.Ramp, true).Result.Problem);
            Assert.Equal(ProjectState.Saved, project.State);
            Assert.All(_rig.Logged, line => Assert.Equal("A view of the projects failed; the projects themselves are as they were. a view", line));
            Assert.Equal(3, _rig.Logged.Count);
        }

        // On real threads: whatever is saved is what the project held at one moment, and the last save leaves nothing unsaved.
        [Fact]
        public async Task Typing_and_saving_at_once_loses_nothing()
        {
            for (int round = 0; round < 10; round++)
            {
                var rig = new Rig();
                using (var projects = new mbi.platform.projects.Projects(new[] { rig.PileX }, rig.Files, Editing.Sha256Hasher.Instance, new Threads(rig), rig, () => rig.Now, TimeSpan.Zero))
                {
                    OpenProject project = projects.New(rig.PileX);
                    var saves = new List<Task<ProjectFileSaved>> { projects.SaveAsAsync(project, Rig.TowerA, true) };
                    for (int i = 0; i < 40; i++)
                    {
                        project.Add("P" + i);
                        if (i % 3 == 0) saves.Add(projects.SaveAsync(project));
                    }
                    saves.Add(projects.SaveAsync(project));
                    ProjectFileSaved[] ended = await Task.WhenAll(saves);

                    Assert.All(ended, e => Assert.Equal(FileProblem.None, e.Problem));
                    Assert.Equal((ProjectState.Saved, false, false), (project.State, project.HasUnsavedWork, project.IsSaving));
                    Assert.Equal(project.Types(), rig.Files.Saves.Last().Content.Types());
                    Assert.Equal(new[] { 0 }.Concat(Enumerable.Range(0, 14).Select(i => 3 * i + 1)).Concat(new[] { 40 }), rig.Files.Saves.Select(s => s.Content.Tables[0].Rows.Count));
                    for (int i = 1; i < ended.Length; i++) Assert.Same(ended[i - 1].Version, rig.Files.Saves[i].Version);
                    Assert.Empty(rig.Logged);
                }
            }
        }

        private sealed class Threads : IValidationScheduler
        {
            private readonly Rig _rig;

            internal Threads(Rig rig) => _rig = rig;

            public IDisposable After(TimeSpan delay, Action action) => _rig.After(delay, action);

            public Task<T> Background<T>(Func<Task<T>> work) => Task.Run(work);
        }

        // Refused at the call itself, before anything is under way.
        private static void Refuses<T>(Func<Task> call) where T : Exception => Assert.IsType<T>(Record.Exception(() => { call(); }));

        private static (FileProblem, string) Ended(Task<ProjectOpened> task)
        {
            Assert.Null(task.Result.Project);
            return (task.Result.Problem, task.Result.Reason);
        }

        private static (FileProblem, string) Ended(Task<ProjectFileSaved> task) => (task.Result.Problem, task.Result.Reason);
    }
}
