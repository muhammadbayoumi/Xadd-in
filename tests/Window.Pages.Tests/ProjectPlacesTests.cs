using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using mbi.platform.projects;
using mbi.window.core;
using mbi.window.pages;
using Platform.Tests.ProjectList;
using Xunit;

namespace Window.Pages.Tests
{
    /// <summary>
    /// What a window offers for its projects (#1956, task 10): Save, Save as…, the state of the file, why a save failed, and the question
    /// before unsaved work goes. Held to the real list of projects, with made-up files.
    /// </summary>
    public sealed class ProjectPlacesTests : IDisposable
    {
        /// <summary>A window whose user answers as the test says, and whose thread runs what was posted when the test says.</summary>
        private sealed class MadeUpWindow : IProjectWindow
        {
            private readonly ConcurrentQueue<Action> _posted = new ConcurrentQueue<Action>();
            private int _posts;
            internal readonly Queue<string> Chosen = new Queue<string>();
            internal readonly Queue<ClosingAnswer> Answers = new Queue<ClosingAnswer>();
            internal readonly List<ClosingQuestion> Asked = new List<ClosingQuestion>();
            internal readonly List<string> AskedWhere = new List<string>();
            internal OpenProject Typing, Shown;
            internal string CannotEnd;
            internal bool MayGo;
            internal Exception Throws;
            internal Action Ending = () => { };
            internal Action<ClosingAnswer> Waits;

            /// <summary>A page that takes its time to finish the typing.</summary>
            internal bool IsSlow;
            internal Action EndsTyping;

            public bool IsTyping(OpenProject project) => project == Typing;

            public void EndTyping(OpenProject project, Action<string> ended)
            {
                if (project == Typing && CannotEnd == null) { Typing = null; Ending(); }
                if (IsSlow) EndsTyping = () => ended(null);
                else ended(project == Typing ? CannotEnd : null);
            }

            public void AskWhere(OpenProject project, Action<string, bool> chosen)
            {
                if (Throws != null) throw Throws;
                AskedWhere.Add(project.Name);
                chosen(Chosen.Dequeue(), MayGo);
            }

            public void Ask(ClosingQuestion question, Action<ClosingAnswer> answered)
            {
                Asked.Add(question);
                if (Answers.Count > 0) answered(Answers.Dequeue());
                else Waits = answered;
            }

            public void AskWhatToOpen(Action<string> chosen) => chosen(ToOpen.Dequeue());
            public void ShowProjects() => ShownProjects++;
            internal readonly Queue<string> ToOpen = new Queue<string>();
            internal int ShownProjects;
            public void Confirm(ConfirmRequest question, Action<bool> answered) => answered(true);
            public void Show(OpenProject project) => Shown = project;

            public void Post(Action action)
            {
                _posted.Enqueue(action);
                Interlocked.Increment(ref _posts);
            }

            internal void Run() { while (_posted.TryDequeue(out Action action)) action(); }

            /// <summary>Does something that another thread ends, waits until that has posted so often, and runs it here.</summary>
            internal void RunAfter(Action action, int posts)
            {
                WaitAfter(action, posts);
                Run();
            }

            internal void WaitAfter(Action action, int posts)
            {
                int wanted = Volatile.Read(ref _posts) + posts;
                action();
                Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref _posts) >= wanted, TimeSpan.FromSeconds(20)), "The save did not end.");
            }
        }

        private readonly Rig _rig = new Rig();
        private readonly MadeUpWindow _window = new MadeUpWindow();
        private readonly ProjectPlaces _places;
        private Action _timePasses;
        private bool? _closed;

        public ProjectPlacesTests() => _places = new ProjectPlaces(_rig.Projects, _window) { Later = (time, action) => { Assert.Equal(ProjectPlaces.Patience, time); _timePasses = action; } };

        public void Dispose()
        {
            _places.Dispose();
            _rig.Projects.Dispose();
        }

        private ProjectActions Open(string path = Rig.TowerA) => _places.Of(_rig.Opened(path));

        private ProjectActions New() => _places.Of(_rig.Projects.New(_rig.PileX));

        private ProjectActions Changed(string path = Rig.TowerA)
        {
            ProjectActions one = Open(path);
            one.Project.Add("P9");
            _window.Run();
            return one;
        }

        private static ButtonSlot Slot(PageAction action) => new ButtonSlot(ButtonScope.PerProduct, action.Id, action.Glyph, action.Action);

        private void Press(PageAction action)
        {
            Assert.True(Slot(action).Press(), action.Label + " could not be pressed: " + Slot(action).ReasonText);
            _window.Run();
        }

        private void Close(params ProjectActions[] which)
        {
            _closed = null;
            _places.Close(which.Select(a => a.Project), isClosed => _closed = isClosed);
            _window.Run();
        }

        private static ProjectFileSaved Refusal(FileProblem problem, string reason = "It says why.") => new ProjectFileSaved(problem, reason, null, null, null);

        private static string Says(ProjectActions one) => string.Join(" / ", one.Banners.Select(b => b.Text + string.Concat(b.Actions.Select(a => " [" + a.Label + "]"))));

        [Fact]
        public void The_state_follows_the_file()
        {
            ProjectActions one = New();
            Assert.Equal(("Not saved yet", StatusTone.Warning), (one.State.Text, one.State.Tone));

            _window.Chosen.Enqueue(Rig.TowerA);
            Press(one.Save);
            Assert.Equal(("Saved 09:15", StatusTone.Neutral), (one.State.Text, one.State.Tone));
            Assert.Equal("Tower A has no changes to save.", Slot(one.Save).ReasonText);

            one.Project.Add("P9");
            _window.Run();
            Assert.Equal(("Unsaved changes", StatusTone.Warning), (one.State.Text, one.State.Tone));
            _rig.Now = _rig.Now.AddHours(4);
            Assert.True(one.State.Place.Press());
            _window.Run();
            Assert.Equal("Saved 13:15", one.State.Text);
            Assert.Equal(new[] { "Project 1" }, _window.AskedWhere);
        }

        [Fact]
        public void A_file_that_was_opened_reads_Saved() => Assert.Equal(("Saved", ButtonState.Inactive), (Open().State.Text, Slot(Open().Save).State));

        [Fact]
        public void A_newer_versions_file_is_saved_under_another_name_only()
        {
            _rig.Files.Put(Rig.TowerA, readOnly: "A newer version saved this file.");
            ProjectActions one = Open();
            Assert.Equal(("Read-only", StatusTone.Neutral, "A newer version saved this file."), (one.State.Text, one.State.Tone, Slot(one.Save).ReasonText));

            _window.Chosen.Enqueue(Rig.Ramp);
            Press(one.SaveAs);
            Assert.Equal(("Ramp", "Saved 09:15"), (one.Title, one.State.Text));
        }

        [Fact]
        public void No_name_given_saves_nothing_and_the_button_can_be_pressed_again()
        {
            ProjectActions one = New();
            _window.Chosen.Enqueue(null);
            Press(one.Save);
            Assert.Equal(("Not saved yet", 0, ButtonState.Active), (one.State.Text, _rig.Files.Saves.Count, Slot(one.Save).State));
        }

        [Fact]
        public void What_is_typed_is_finished_first_also_where_nothing_else_changed()
        {
            ProjectActions one = Open();
            _window.Typing = one.Project;
            _window.Ending = () => one.Project.Add("P9");
            Press(one.Save);
            Assert.Contains("P9", _rig.Files.Saves.Single().Content.Types());
            Assert.Equal("Saved 09:15", one.State.Text);
        }

        [Fact]
        public void A_cell_left_as_it_was_writes_nothing()
        {
            ProjectActions one = Open();
            _window.Typing = one.Project;
            Press(one.Save);
            Assert.Empty(_rig.Files.Saves);
        }

        [Fact]
        public void A_row_that_cannot_be_finished_stops_the_save_and_says_why_until_it_is()
        {
            ProjectActions one = Changed();
            _window.Typing = one.Project;
            _window.CannotEnd = "The new pile type has no name.";
            Press(one.Save);
            Assert.Equal(("The new pile type has no name.", 0), (Says(one), _rig.Files.Saves.Count));

            _window.CannotEnd = null;
            Press(one.Save);
            Assert.Equal(("", 1), (Says(one), _rig.Files.Saves.Count));
        }

        [Theory]
        [InlineData(FileProblem.Held, "It says why. [Save again] [Save as…]")]
        [InlineData(FileProblem.ReadOnlyFile, "It says why. [Save again] [Save as…]")]
        [InlineData(FileProblem.DriveGone, "It says why. [Save again] [Save as…]")]
        [InlineData(FileProblem.NewerVersion, "It says why. [Save as…]")]
        [InlineData(FileProblem.PathTooLong, "It says why. [Save as…]")]
        [InlineData(FileProblem.AlreadyThere, "It says why. [Save as…]")]
        [InlineData(FileProblem.Content, "It says why. [Save again]")]
        public void A_save_that_failed_says_why_with_what_can_help(FileProblem problem, string says)
        {
            ProjectActions one = Changed();
            _rig.Files.Refusal = Refusal(problem);
            Press(one.Save);
            Assert.Equal((says, BannerKind.Warning, "Unsaved changes"), (Says(one), one.Banners.Single().Kind, one.State.Text));
        }

        [Fact]
        public void Save_again_goes_where_the_failed_one_went_and_takes_the_banner_away()
        {
            ProjectActions one = Changed();
            _window.Chosen.Enqueue(Rig.Ramp);
            _rig.Files.Refusal = Refusal(FileProblem.Held);
            Press(one.SaveAs);
            PageAction again = one.Banners.Single().Actions[0];
            Press(again);
            Assert.Equal(("It says why. [Save again] [Save as…]", 2), (Says(one), _rig.Files.Saves.Count));

            _rig.Files.Refusal = null;
            Press(again);
            Assert.Equal(("", "Ramp"), (Says(one), one.Title));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Save_again_replaces_a_file_only_where_the_user_said_that_it_may_go(bool mayGo)
        {
            ProjectActions one = Changed();
            _window.Chosen.Enqueue(Rig.Ramp);
            _window.MayGo = mayGo;
            _rig.Files.Refusal = Refusal(FileProblem.DiskFull);
            Press(one.SaveAs);
            Press(one.Banners.Single().Actions[0]);
            Assert.Equal(new[] { mayGo, mayGo }, _rig.Files.Saves.Select(s => s.Over));
        }

        [Fact]
        public void A_dialog_that_threw_leaves_the_project_ready_to_save()
        {
            ProjectActions one = Changed();
            _window.Throws = new InvalidOperationException("No dialog.");
            Assert.Throws<InvalidOperationException>(() => Slot(one.SaveAs).Press());
            _window.Throws = null;
            Press(one.Save);
            Assert.Equal("Saved 09:15", one.State.Text);
        }

        [Fact]
        public void The_banner_of_a_failed_save_goes_with_the_change_that_was_undone()
        {
            ProjectActions one = Changed();
            _rig.Files.Refusal = Refusal(FileProblem.Held);
            Press(one.Save);
            one.Project.Edits.Undo();
            _window.Run();
            Assert.Equal(("", "Saved"), (Says(one), one.State.Text));
        }

        [Fact]
        public void The_banner_of_a_failed_Save_as_stays_since_that_file_is_not_there()
        {
            ProjectActions one = Open();
            _window.Chosen.Enqueue(Rig.Ramp);
            _rig.Files.Refusal = Refusal(FileProblem.Held);
            Press(one.SaveAs);
            one.Project.Check();
            _rig.Opened(@"C:\Jobs\Other.xlsx");
            _window.Run();
            Assert.Equal("It says why. [Save again] [Save as…]", Says(one));
            one.Dismiss(ProjectActions.NotSavedId);
            Assert.Empty(one.Banners);
        }

        [Fact]
        public void The_file_of_another_open_project_is_refused_by_its_name()
        {
            Open(Rig.Ramp);
            ProjectActions one = Changed();
            _window.Chosen.Enqueue(Rig.Ramp);
            Press(one.SaveAs);
            Assert.Equal("Ramp.xlsx is open here as another project. Save under another name, or close that project first. [Save as…]", Says(one));
        }

        [Fact]
        public void A_save_without_its_results_says_so()
        {
            ProjectActions one = Changed();
            _rig.PileX.Calculating = _ => "The piles have no type.";
            Press(one.Save);
            Assert.Equal(("Tower A was saved without its results. The piles have no type.", "Saved 09:15"), (Says(one), one.State.Text));
        }

        [Fact]
        public void A_save_without_its_results_stops_the_closing_once()
        {
            ProjectActions one = Changed();
            _rig.PileX.Calculating = _ => "The piles have no type.";
            _window.Answers.Enqueue(ClosingAnswer.Save);
            Close(one);
            Assert.False(_closed);
            Assert.Equal((one.Project, "Tower A was saved without its results. The piles have no type."), (_window.Shown, Says(one)));
            Close(one);
            Assert.True(_closed);
        }

        [Fact]
        public void A_copy_that_was_left_over_is_named_and_the_project_is_saved()
        {
            ProjectActions one = Changed();
            _rig.Files.Holds = true;
            Press(one.Save);
            FileVersion version = new MadeUpFiles.Version(_rig.Files.Files[Rig.TowerA], 9);
            Release(new ProjectFileSaved(FileProblem.None, null, version, null, @"C:\Jobs\Tower A.1f2e.tmp"));
            Assert.Equal("Tower A was saved. Another program held 'Tower A.1f2e.tmp', a copy beside it, so that copy is still there. You can delete it.", Says(one));
        }

        [Fact]
        public void A_save_that_threw_ends_with_its_reason_and_the_next_one_goes()
        {
            ProjectActions one = Changed();
            _rig.Files.Throws = new OutOfMemoryException("No memory.");
            Press(one.Save);
            Assert.Equal("Tower A was not saved. No memory. [Save again] [Save as…]", Says(one));
            _rig.Files.Throws = null;
            Press(one.Save);
            Assert.Equal("Saved 09:15", one.State.Text);
        }

        [Fact]
        public void One_save_runs_at_a_time_and_what_is_typed_meanwhile_stays_unsaved()
        {
            ProjectActions one = Changed();
            _rig.Files.Holds = true;
            Press(one.Save);
            Assert.All(new[] { one.Save, one.SaveAs }, a => Assert.Equal((ButtonState.Inactive, "Tower A is being saved."), (Slot(a).State, Slot(a).ReasonText)));
            one.Project.Add("P10");
            Release(null);
            Assert.Equal(("Unsaved changes", ButtonState.Active), (one.State.Text, Slot(one.Save).State));
            Assert.False(Slot(one.Save).Running.IsRunning);
        }

        // The list tells of the end first, unless nobody follows it any more, and the save's own answer comes last.
        private void Release(ProjectFileSaved answer, int posts = 2) => _window.RunAfter(() => End(answer), posts);

        // On another thread, as a disk does.
        private void End(ProjectFileSaved answer)
        {
            var thread = new Thread(() => _rig.Files.HeldSaves.Dequeue().SetResult(answer));
            thread.Start();
            thread.Join();
        }

        [Fact]
        public void The_window_hears_of_each_change_on_its_own_thread_only()
        {
            ProjectActions one = Open();
            _window.Run();
            int told = 0;
            _places.Changed += () => told++;
            one.Project.Add("P9");
            Assert.Equal((0, "Saved"), (told, one.State.Text));
            _window.Run();
            Assert.Equal((1, "Unsaved changes"), (told, one.State.Text));

            // A save ends on another thread.
            var threads = new List<int>();
            _places.Changed += () => threads.Add(Thread.CurrentThread.ManagedThreadId);
            _rig.Files.Holds = true;
            Press(one.Save);
            Release(null);
            Assert.Equal(new[] { Thread.CurrentThread.ManagedThreadId }, threads.Distinct());
        }

        [Fact]
        public void A_project_with_nothing_unsaved_closes_with_no_question()
        {
            ProjectActions one = Open(), empty = New();
            Close(one, empty);
            Assert.True(_closed);
            Assert.Empty(_window.Asked);
            Assert.Empty(_places.All);
        }

        [Fact]
        public void The_question_names_one_project()
        {
            _window.Answers.Enqueue(ClosingAnswer.Cancel);
            Close(Changed());
            ClosingQuestion asked = _window.Asked.Single();
            Assert.Equal(("Save the changes to Tower A?", "If you don't save them, they are lost.", "Save", "Don't save", "Cancel"), (asked.Title, asked.Message, asked.Save, asked.DontSave, asked.Cancel));
            Assert.False(_closed);
            Assert.Single(_places.All);
        }

        [Fact]
        public void The_question_names_two_projects_and_the_one_with_no_file()
        {
            ProjectActions one = Changed(), two = New();
            two.Project.Add("P1");
            _window.Answers.Enqueue(ClosingAnswer.Cancel);
            Close(one, two);
            ClosingQuestion asked = _window.Asked.Single();
            Assert.Equal(("Save the changes to 2 projects?", "Tower A and Project 1 have changes that are not saved. Project 1 has no file yet, so you name it next. If you don't save them, they are lost.", "Save both"),
                (asked.Title, asked.Message, asked.Save));
        }

        [Fact]
        public void The_question_names_every_project()
        {
            ProjectActions[] all = Enumerable.Range(1, 4).Select(_ => New()).ToArray();
            foreach (ProjectActions one in all) one.Project.Add("P1");
            _window.Answers.Enqueue(ClosingAnswer.Cancel);
            Close(all);
            ClosingQuestion asked = _window.Asked.Single();
            const string names = "Project 1, Project 2, Project 3 and Project 4 have ";
            Assert.Equal(("Save the changes to 4 projects?", names + "changes that are not saved. " + names + "no file yet, so you name them next. If you don't save them, they are lost.", "Save all"),
                (asked.Title, asked.Message, asked.Save));
        }

        [Fact]
        public void A_Save_as_that_does_not_end_is_asked_about_though_nothing_else_changed()
        {
            ProjectActions one = Open(), two = Changed(Rig.Ramp);
            _rig.Files.Holds = true;
            _window.Chosen.Enqueue(@"C:\Jobs\New.xlsx");
            Press(one.SaveAs);
            _window.Answers.Enqueue(ClosingAnswer.Cancel);
            Close(one);
            _timePasses();
            _window.Run();
            Assert.Equal(("Save Tower A?", "Tower A is still being saved. If you don't save, the file may be missing, or not have everything."), (_window.Asked[0].Title, _window.Asked[0].Message));
            _window.Answers.Enqueue(ClosingAnswer.Cancel);
            Close(one, two);
            _timePasses();
            _window.Run();
            Assert.Equal(("Save the changes to 2 projects?", "Ramp has changes that are not saved. Tower A is still being saved. If you don't save them, they are lost."), (_window.Asked[1].Title, _window.Asked[1].Message));
        }

        [Fact]
        public void Dont_save_lets_the_work_go()
        {
            ProjectActions one = Changed();
            _window.Answers.Enqueue(ClosingAnswer.DontSave);
            Close(one);
            Assert.True(_closed);
            Assert.Empty(_rig.Files.Saves);
            Assert.Empty(_rig.Projects.All);
        }

        [Fact]
        public void Save_asks_the_name_of_the_one_with_no_file_and_closes_all()
        {
            ProjectActions one = Changed(), two = New();
            two.Project.Add("P1");
            _window.Answers.Enqueue(ClosingAnswer.Save);
            _window.Chosen.Enqueue(Rig.Ramp);
            Close(one, two);
            Assert.True(_closed);
            Assert.Equal(new[] { Rig.TowerA, Rig.Ramp }, _rig.Files.Saves.Select(s => s.Path));
            Assert.Single(_window.Asked);
        }

        [Fact]
        public void A_name_that_was_not_given_keeps_every_project_open()
        {
            ProjectActions one = Changed(), two = New();
            two.Project.Add("P1");
            _window.Answers.Enqueue(ClosingAnswer.Save);
            _window.Chosen.Enqueue(null);
            Close(one, two);
            Assert.False(_closed);
            Assert.Equal((2, "Saved 09:15", "Not saved yet"), (_places.All.Count, one.State.Text, two.State.Text));
            Assert.Same(two.Project, _window.Shown);
        }

        [Fact]
        public void A_save_that_fails_keeps_every_project_open_and_shows_whose_it_is()
        {
            ProjectActions one = Changed(), two = Changed(Rig.Ramp);
            _window.Answers.Enqueue(ClosingAnswer.Save);
            _rig.Files.Refusal = Refusal(FileProblem.DiskFull);
            Close(one, two);
            Assert.False(_closed);
            Assert.Same(one.Project, _window.Shown);
            Assert.Equal((2, "It says why. [Save again] [Save as…]", ""), (_places.All.Count, Says(one), Says(two)));
        }

        [Fact]
        public void A_row_that_cannot_be_finished_keeps_the_projects_open()
        {
            ProjectActions one = Open();
            _window.Typing = one.Project;
            _window.CannotEnd = "The new pile type has no name.";
            Close(one);
            Assert.False(_closed);
            Assert.Equal("The new pile type has no name.", Says(one));
            Assert.Empty(_window.Asked);
        }

        [Fact]
        public void What_is_being_typed_counts_as_unsaved_work()
        {
            ProjectActions one = Open();
            _window.Typing = one.Project;
            _window.Ending = () => one.Project.Add("P9");
            _window.Answers.Enqueue(ClosingAnswer.Cancel);
            Close(one);
            Assert.Single(_window.Asked);
        }

        [Fact]
        public void A_save_on_its_way_is_waited_for_and_nothing_is_asked()
        {
            ProjectActions one = Changed();
            _rig.Files.Holds = true;
            Press(one.Save);
            Close(one);
            Assert.Null(_closed);
            Release(null);
            Assert.True(_closed);
            Assert.Empty(_window.Asked);
        }

        [Fact]
        public void A_Save_as_that_fails_while_the_window_closes_is_heard()
        {
            ProjectActions one = Open();
            _rig.Files.Holds = true;
            _window.Chosen.Enqueue(Rig.Ramp);
            Press(one.SaveAs);
            Assert.False(one.Project.HasUnsavedWork);
            Close(one);
            Release(Refusal(FileProblem.Held));
            Assert.False(_closed);
            Assert.Same(one.Project, _window.Shown);
            Assert.Equal("It says why. [Save again] [Save as…]", Says(one));
        }

        [Theory]
        [InlineData(ClosingAnswer.DontSave, true)]
        [InlineData(ClosingAnswer.Cancel, false)]
        public void A_save_that_does_not_end_is_asked_about_after_a_while(ClosingAnswer answer, bool isClosed)
        {
            ProjectActions one = Changed();
            _rig.Files.Holds = true;
            Press(one.Save);
            Close(one);
            Assert.Empty(_window.Asked);
            _window.Answers.Enqueue(answer);
            _timePasses();
            _window.Run();
            Assert.Single(_window.Asked);
            Assert.Equal(isClosed, _closed);
            Release(null);
            Assert.Equal(isClosed ? 0 : 1, _places.All.Count);
        }

        [Fact]
        public void Save_after_that_waits_for_it_to_the_end()
        {
            ProjectActions one = Changed();
            _rig.Files.Holds = true;
            Press(one.Save);
            Close(one);
            _window.Answers.Enqueue(ClosingAnswer.Save);
            _timePasses();
            _window.Run();
            Assert.Null(_closed);
            Release(null);
            Assert.True(_closed);
            Assert.Single(_rig.Files.Saves);
        }

        [Fact]
        public void What_is_typed_while_a_save_is_waited_for_is_finished_and_asked_about()
        {
            ProjectActions one = Changed();
            _rig.Files.Holds = true;
            Press(one.Save);
            Close(one);
            _window.Typing = one.Project;
            _window.Ending = () => one.Project.Add("P10");
            _window.Answers.Enqueue(ClosingAnswer.Cancel);
            Release(null);
            Assert.False(_closed);
            Assert.Single(_window.Asked);
        }

        [Fact]
        public void A_Save_as_that_fails_while_the_question_stands_is_heard()
        {
            ProjectActions one = Open();
            _rig.Files.Holds = true;
            _window.Chosen.Enqueue(Rig.Ramp);
            Press(one.SaveAs);
            Close(one);
            _timePasses();
            _window.Run();
            Release(Refusal(FileProblem.Held));
            Assert.Null(_closed);
            _window.Waits(ClosingAnswer.Save);
            Assert.False(_closed);
            Assert.Equal((one.Project, "It says why. [Save again] [Save as…]"), (_window.Shown, Says(one)));
        }

        [Fact]
        public void Closing_again_asks_where_a_save_the_closing_waits_for_does_not_end()
        {
            ProjectActions one = Changed();
            _rig.Files.Holds = true;
            _window.Answers.Enqueue(ClosingAnswer.Save);
            Close(one);
            Assert.Null(_closed);
            bool? again = null;
            _places.Close(new[] { one.Project }, isClosed => again = isClosed);
            Assert.False(_closed);
            _window.Answers.Enqueue(ClosingAnswer.DontSave);
            _timePasses();
            _window.Run();
            Assert.True(again);
            Assert.Empty(_places.All);
        }

        [Fact]
        public void Close_project_can_be_pressed_again_while_a_save_does_not_end()
        {
            ProjectActions one = Changed();
            _rig.Files.Holds = true;
            _window.Answers.Enqueue(ClosingAnswer.Save);
            Press(one.Close);
            Press(one.Close);
            _window.Answers.Enqueue(ClosingAnswer.DontSave);
            _timePasses();
            _window.Run();
            Assert.Empty(_places.All);
        }

        [Fact]
        public void A_closing_that_another_one_replaced_saves_nothing_more()
        {
            ProjectActions one = Changed();
            _rig.Files.Holds = true;
            Press(one.Save);
            Close(one);
            _window.Answers.Enqueue(ClosingAnswer.Save);
            _timePasses();
            _window.Run();
            one.Project.Add("P10");
            _window.Answers.Enqueue(ClosingAnswer.Cancel);
            Close(one);
            _timePasses();
            _window.Run();
            Release(null);
            Assert.Equal((1, "Unsaved changes"), (_rig.Files.Saves.Count, one.State.Text));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_Save_as_that_ended_and_is_not_heard_of_yet_is_asked_about(bool isSaved)
        {
            ProjectActions one = Open();
            _rig.Files.Holds = true;
            _window.Chosen.Enqueue(Rig.Ramp);
            Press(one.SaveAs);
            Close(one);
            _window.IsSlow = true;
            _timePasses();
            _window.Run();
            _window.WaitAfter(() => End(isSaved ? null : Refusal(FileProblem.Held)), 2);

            // The page is done before this thread hears of the save.
            Assert.False(one.Project.IsSaving);
            _window.EndsTyping();
            Assert.Null(_closed);
            _window.Run();
            _window.IsSlow = false;
            _window.Waits(ClosingAnswer.Save);
            _window.Run();
            Assert.Equal((isSaved, isSaved ? null : one.Project), (_closed, _window.Shown));
        }

        [Fact]
        public void A_closing_that_another_one_replaced_asks_nothing_more()
        {
            ProjectActions one = Changed();
            _rig.Files.Holds = true;
            _window.Answers.Enqueue(ClosingAnswer.Save);
            Close(one);
            one.Project.Add("P10");
            Close(one);
            _timePasses();
            _window.Run();
            Assert.Equal(2, _window.Asked.Count);
            Release(null);
            Assert.Equal((2, 1), (_window.Asked.Count, _places.All.Count));
        }

        [Fact]
        public void A_question_takes_one_answer()
        {
            ProjectActions one = Changed();
            _rig.Files.Holds = true;
            Close(one);
            _window.Waits(ClosingAnswer.Save);
            _window.Waits(ClosingAnswer.DontSave);
            Assert.Null(_closed);
            Assert.Single(_places.All);
            Release(null);
            Assert.True(_closed);
        }

        [Fact]
        public void A_Save_as_that_fails_while_the_typing_is_finished_is_heard()
        {
            ProjectActions one = Open();
            _rig.Files.Holds = true;
            _window.Chosen.Enqueue(Rig.Ramp);
            Press(one.SaveAs);
            Close(one);
            _window.IsSlow = true;
            _timePasses();
            _window.Run();
            Release(Refusal(FileProblem.Held));
            _window.EndsTyping();
            Assert.False(_closed);
            Assert.Same(one.Project, _window.Shown);
        }

        [Fact]
        public void An_answer_given_twice_does_nothing_to_a_later_closing()
        {
            ProjectActions one = Changed(), two = Changed(Rig.Ramp);
            Close(one);
            Action<ClosingAnswer> old = _window.Waits;
            old(ClosingAnswer.Cancel);
            Close(two);
            old(ClosingAnswer.DontSave);
            Assert.Equal(2, _places.All.Count);
            _window.Waits(ClosingAnswer.DontSave);
            Assert.True(_closed);
            Assert.Same(one, _places.All.Single());
        }

        [Fact]
        public void What_was_typed_while_a_closing_saved_is_asked_about()
        {
            ProjectActions one = Changed();
            _rig.Files.Holds = true;
            _window.Answers.Enqueue(ClosingAnswer.Save);
            Close(one);
            one.Project.Add("P10");
            _window.Answers.Enqueue(ClosingAnswer.Cancel);
            Release(null);
            Assert.False(_closed);
            Assert.Equal((2, "Unsaved changes"), (_window.Asked.Count, one.State.Text));
        }

        [Fact]
        public void A_second_press_on_close_while_the_question_stands_does_nothing()
        {
            ProjectActions one = Changed();
            Close(one);
            Action<ClosingAnswer> answer = _window.Waits;
            Close(one);
            Assert.False(_closed);
            Assert.Single(_window.Asked);
            answer(ClosingAnswer.DontSave);
            Assert.Empty(_places.All);
        }

        [Fact]
        public void Close_project_closes_that_one_alone()
        {
            ProjectActions one = Open(), two = Open(Rig.Ramp);
            Press(one.Close);
            Assert.Same(two, _places.All.Single());
            Assert.Equal(ButtonState.Inactive, Slot(one.Close).State);
            Assert.Equal("The project is closed.", Slot(one.SaveAs).ReasonText);
        }

        [Fact]
        public void After_the_window_closed_nothing_is_told()
        {
            ProjectActions one = Changed();
            _rig.Files.Holds = true;
            Press(one.Save);
            int told = 0;
            _places.Changed += () => told++;
            _places.Dispose();
            Release(null, 1);
            Assert.Equal(0, told);
        }
    }
}
