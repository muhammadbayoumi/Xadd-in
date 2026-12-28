using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform.projects;
using mbi.window.core;

namespace mbi.window.pages
{
    /// <summary>
    /// What a window offers for one open project beside its pages (#1956, section 7): Save, Save as…, Close project, what the status
    /// line says of its file, and the banners that say why a save failed. <see cref="ProjectPlaces"/> makes one for each project.
    /// <para>Used on the window's thread. One save or Save as runs at a time; what is typed meanwhile is saved by the next one.</para>
    /// </summary>
    public sealed partial class ProjectActions
    {
        /// <summary>The id of the banner that says why the project was not saved.</summary>
        public const string NotSavedId = "project.not-saved";

        /// <summary>The id of the banner that says why the row being typed holds a save back.</summary>
        public const string TypingId = "project.typing";

        /// <summary>The id of the banner that says what is amiss though the project is saved.</summary>
        public const string SavedButId = "project.saved-but";

        /// <summary>The id of the banner that says why the project is read-only. It stays.</summary>
        public const string ReadOnlyId = "project.read-only";

        /// <summary>The id of the banner of unsaved work that came back.</summary>
        public const string CameBackId = "project.came-back";

        // What only another name helps against.
        private static readonly FileProblem[] NewName = { FileProblem.NewerVersion, FileProblem.OpenHere, FileProblem.AlreadyThere, FileProblem.PathTooLong };

        private readonly Projects _projects;
        private readonly IProjectWindow _window;
        private readonly Action _changed;
        private readonly List<PageBanner> _banners = new List<PageBanner>();
        private readonly ProjectNotices _notices;
        private readonly PageAction _discard;
        private PageBanner _readOnly, _cameBack;

        // Whether the unsaved work the project came back with is told still.
        private bool _isBack;

        // Who waits for the save that runs: whoever began it, then those who came since. Null while none runs.
        private List<Action<bool>> _waiting;

        // The write that runs, or ended and is not heard of here yet.
        private Task _write;

        // Whether the save that failed was one to the project's own file.
        private bool _failedAtHome;
        private bool _isGone;

        internal ProjectActions(Projects projects, OpenProject project, IProjectWindow window, ISpreadsheet program, Action<Action<bool>> close, Action changed)
        {
            _program = program;
            _projects = projects;
            _window = window;
            _changed = changed;
            Project = project;
            var save = new ButtonAction(Work(ended => Begin(false, null, false, ended)), () => WhyNotSave() == null, WhyNotSave, shortcut: new ButtonShortcut(ConsoleKey.S, ConsoleModifiers.Control));
            Save = new PageAction("project.save", "Save", null, save);
            SaveAs = new PageAction("project.save-as", "Save as…", null, new ButtonAction(Work(ended => Begin(true, null, false, ended)), () => WhyBusy() == null, WhyBusy));
            Close = new PageAction("project.close", "Close project", null, new ButtonAction(() => close(_ => { }), () => !_isGone));
            State = new StatusItem("project.state", "Saved", action: save);
            _discard = new PageAction("project.discard", "Discard…", null, new ButtonAction(Discard, () => WhyBusy() == null, WhyBusy));
            OpenThere = MakeOpenThere();
            _notices = new ProjectNotices(project, program?.Name, Edit, () => _changed());
            _isBack = project.CameBackFrom != null;
            Read();
        }

        /// <summary>The project.</summary>
        public OpenProject Project { get; }

        /// <summary>Its name in the window, with its folder where another one has the same name.</summary>
        public string Title => _projects.TitleOf(Project);

        /// <summary>Saves the project; one with no file yet asks for its name and place first. Active while a cell is being typed too.</summary>
        public PageAction Save { get; }

        /// <summary>Saves the project under another name, which is its file from then on.</summary>
        public PageAction SaveAs { get; }

        /// <summary>
        /// Closes the project, with a question where it has unsaved work. It can be pressed again while a save is waited for, which may never
        /// end (<see cref="ProjectPlaces.Close(IEnumerable{OpenProject}, Action{bool})"/>), so it is no work that runs.
        /// </summary>
        public PageAction Close { get; }

        /// <summary>
        /// What the project's file is to it: "Not saved yet", "Unsaved changes", "Saved 10:42", "Read-only". Pressing it saves, where
        /// there is something to save. Where the top row has no room for the project's name, the window puts <see cref="Title"/> before it.
        /// </summary>
        public StatusItem State { get; }

        /// <summary>The project's banners, above those of its open page, whichever that is.</summary>
        public IReadOnlyList<PageBanner> Banners => new[] { _readOnly }.Concat(_banners).Concat(new[] { _cameBack }).Concat(_notices.Banners).Where(b => b != null).ToList().AsReadOnly();

        /// <summary>The user closed a banner with its ×.</summary>
        public void Dismiss(string bannerId)
        {
            if (bannerId == CameBackId) _isBack = false;
            _banners.RemoveAll(b => b.Id == bannerId);
            _notices.Dismiss(bannerId);
            Read();
            _changed();
        }

        /// <summary>Reads what the status line says again.</summary>
        internal void Read()
        {
            ProjectState state = Project.State;
            DateTimeOffset? at = Project.SavedAt;
            bool isReadOnly = Project.ReadOnlyReason != null;
            State.Text = isReadOnly ? "Read-only" : state == ProjectState.NotSavedYet ? "Not saved yet" : state == ProjectState.UnsavedChanges ? "Unsaved changes"
                : at == null ? "Saved" : "Saved " + at.Value.ToString("HH:mm", CultureInfo.InvariantCulture);
            State.Tone = isReadOnly || state == ProjectState.Saved ? StatusTone.Neutral : StatusTone.Warning;

            // The change that could not be saved was undone.
            if (_failedAtHome && _waiting == null && !Project.HasUnsavedWork) _banners.RemoveAll(b => b.Id == NotSavedId);
            _isBack &= Project.HasUnsavedWork;
            _readOnly = !isReadOnly ? null : _readOnly ?? new PageBanner(ReadOnlyId, Project.ReadOnlyReason, BannerKind.StopsWork, stays: true);
            _cameBack = !_isBack ? null : _cameBack ?? new PageBanner(CameBackId, Title + " has unsaved changes from " + At(Project.CameBackFrom.Value) + ".", BannerKind.Warning, new[] { Save, _discard });
            _notices.Read();
        }

        // The day too, where it is not today's: a program can have ended on Friday.
        private string At(DateTimeOffset time) => time.ToString(time.Date == Project.Clock.Date ? "HH:mm" : "d MMMM, HH:mm", CultureInfo.InvariantCulture);

        // An answer in a banner changes the tables, so what is being typed is finished first.
        private void Edit(Action answer) => EndTyping(isEnded =>
        {
            if (_isGone) return;
            if (isEnded) answer();
            Read();
            _changed();
        });

        // Shows the project as its file has it, once the user said so. One with no file closes.
        private void Discard() => _window.Confirm(new ConfirmRequest("Discard the changes to " + Title + "?", Project.Path == null ? "It has no file, so it closes." : "It goes back to what its file has.", "Discard"), isSure =>
        {
            if (!isSure || WhyBusy() != null) return;
            if (Project.Path == null)
            {
                _projects.Close(Project);
                return;
            }
            _waiting = new List<Action<bool>>();
            string was = Project.Mark;
            Step(() =>
            {
                Task<ProjectOpened> read = _projects.ReadAgainAsync(Project);
                read.ContinueWith(_ => _window.Post(() =>
                {
                    // Closed meanwhile: nobody takes the one that was read.
                    if (_isGone && !read.IsFaulted) read.Result.Project?.Close();
                    Step(() => Replace(read, was));
                }), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            });
        });

        // was: what the project held as the user said yes. What was typed or answered since is not what they let go.
        private void Replace(Task<ProjectOpened> read, string was)
        {
            ProjectOpened file = read.IsFaulted ? null : read.Result;
            string not = file == null ? read.Exception.GetBaseException().Message : file.Project == null ? file.Reason
                : Project.Mark != was || _window.IsTyping(Project) ? Title + " was changed while its file was read." : null;
            if (not != null)
            {
                file?.Project?.Close();
                _banners.RemoveAll(b => b.Id == NotSavedId);
                _banners.Add(new PageBanner(NotSavedId, not + " So nothing was discarded.", BannerKind.Warning));
                End(false);
                return;
            }
            _projects.Replace(Project, file.Project);
            if (_projects.All.Contains(file.Project)) _window.Show(file.Project);
        }

        /// <summary>The project is closed: whoever waits for a save of it hears that there is none.</summary>
        internal void Gone()
        {
            _isGone = true;
            End(false);
        }

        /// <summary>
        /// Whether a save is on its way, or ended on its own thread and is not heard of here yet. <see cref="OpenProject.IsSaving"/> says no by then,
        /// and a Save as that failed would go unheard.
        /// </summary>
        internal bool IsWriting => _write != null;

        /// <summary>Tells once no save runs, with whether the last one went well; at once where none runs.</summary>
        internal void WhenQuiet(Action<bool> quiet)
        {
            if (_waiting == null) quiet(true);
            else _waiting.Add(quiet);
        }

        /// <summary>Finishes what is being typed. A row that cannot be finished says why in a banner.</summary>
        internal void EndTyping(Action<bool> ended) => _window.EndTyping(Project, reason =>
        {
            _banners.RemoveAll(b => b.Id == TypingId);
            if (reason != null) _banners.Add(new PageBanner(TypingId, reason, BannerKind.Warning));
            ended(reason == null);
        });

        /// <summary>Saves what is unsaved. Only while no save runs (<see cref="WhenQuiet"/>).</summary>
        /// <param name="ended">Whether everything is saved: not where it failed, or the user gave no name.</param>
        internal void SaveNow(Action<bool> ended) => Begin(false, null, false, ended);

        // The work of a button: its task ends as the save does, so the window draws the button at work until then.
        private static Func<CancellationToken, IProgress<double>, Task> Work(Action<Action<bool>> begin) => (cancellation, progress) =>
        {
            var ended = new TaskCompletionSource<bool>();
            begin(isDone => ended.TrySetResult(isDone));
            return ended.Task;
        };

        private string WhyBusy() => _isGone ? "The project is closed." : _waiting != null || Project.IsSaving ? Title + " is being saved." : null;

        // What is typed and not in the tables yet is unsaved too, and a save finishes it first.
        private string WhyNotSave() => WhyBusy() ?? Project.ReadOnlyReason ?? (Project.Path == null || Project.HasUnsavedWork || _window.IsTyping(Project) ? null : Title + " has no changes to save.");

        // isNew: under another name, whatever file it has. path: where a save that failed was going, or null for the project's own file. over: whether
        // the user said that the file there may go. One that came since is another one, which nobody was asked about.
        private void Begin(bool isNew, string path, bool over, Action<bool> ended)
        {
            _waiting = new List<Action<bool>> { ended };
            _notices.Begin();
            Step(() => EndTyping(isEnded => Step(() =>
            {
                if (!isEnded) End(false);
                else if (isNew || (path == null && Project.Path == null)) _window.AskWhere(Project, (chosen, mayGo) => Step(() => { if (chosen == null) End(false); else Write(chosen, mayGo); }));
                else if (path == null && !Project.HasUnsavedWork) End(true);
                else Write(path, over);
            })));
        }

        private void Write(string path, bool over)
        {
            // The spreadsheet program holds the file, so it saves it, also where the user named that very file for a Save as.
            IOpenBook book = path == null || FilePaths.AreSame(path, Project.Path) ? Book() : null;
            if (book != null)
            {
                SaveThere(book);
                return;
            }
            Task<ProjectFileSaved> save = path == null ? _projects.SaveAsync(Project) : _projects.SaveAsAsync(Project, path, over);
            _write = save;
            save.ContinueWith(_ => _window.Post(() => Step(() => Told(save, path, over))), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }

        private void Told(Task<ProjectFileSaved> save, string path, bool over)
        {
            _banners.RemoveAll(b => b.Id == NotSavedId || b.Id == SavedButId);
            ProjectFileSaved saved = save.IsFaulted ? new ProjectFileSaved(FileProblem.Other, Title + " was not saved. " + save.Exception.GetBaseException().Message, null, null, null) : save.Result;
            if (saved.Problem == FileProblem.None)
            {
                string but = saved.ResultsReason != null ? Title + " was saved without its results. " + saved.ResultsReason
                    : saved.Left != null ? Title + " was saved. Another program held '" + saved.Left.Substring(saved.Left.LastIndexOf('\\') + 1) + "', a copy beside it, so that copy is still there. You can delete it." : null;
                if (but != null) _banners.Add(new PageBanner(SavedButId, but, BannerKind.Warning));

                // Its workbook is another file's now.
                Book();

                // A file without its results, or a typed value that is another one now, stops the closing once: else nobody would hear of it.
                _isBack = false;
                Read();
                End(saved.ResultsReason == null && !_notices.HasCome);
                return;
            }
            NotSaved(saved.Reason, path, over, !NewName.Contains(saved.Problem), saved.Problem != FileProblem.Content);
        }

        private void NotSaved(string reason, string path, bool over, bool canAgain, bool canAs = true)
        {
            _failedAtHome = path == null;
            var actions = new List<PageAction>();
            if (canAgain)
                actions.Add(new PageAction("project.save-again", "Save again", null, new ButtonAction(Work(ended => Begin(false, path, over, ended)), () => WhyBusy() == null, WhyBusy)));
            if (canAs) actions.Add(SaveAs);
            _banners.Add(new PageBanner(NotSavedId, reason, BannerKind.Warning, actions));
            End(false);
        }

        // A step of a save. One that comes after the project closed does nothing, and one that throws ends the save, or no other could begin.
        private void Step(Action step)
        {
            if (_waiting == null) return;
            try
            {
                step();
            }
            catch
            {
                End(false);
                throw;
            }
        }

        private void End(bool isSaved)
        {
            List<Action<bool>> waiting = _waiting;
            if (waiting == null) return;
            _waiting = null;
            _write = null;
            Read();
            foreach (Action<bool> one in waiting) one(isSaved);
            _changed();
        }
    }
}
