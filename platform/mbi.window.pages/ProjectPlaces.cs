using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using mbi.platform.projects;

namespace mbi.window.pages
{
    /// <summary>
    /// The places of a window that are about its projects and no page of theirs, as data and with their rules (#1956, task 10): what it
    /// offers for each open project (<see cref="ProjectActions"/>), and the closing of some or all of them. Any window draws them.
    /// <para>Made, used and disposed on the window's thread. It follows the list of projects, whose signals come on any thread.</para>
    /// </summary>
    public sealed class ProjectPlaces : IDisposable
    {
        // How long closing waits for a save on its way before it asks. Nearly every save ends within one second (section 4.3); one to a network
        // place that does not answer never does.
        internal static readonly TimeSpan Patience = TimeSpan.FromSeconds(2);

        private readonly Projects _projects;
        private readonly IProjectWindow _window;
        private readonly List<ProjectActions> _all = new List<ProjectActions>();
        private bool _isDisposed;

        // The closing that runs, or null. What an earlier one was waiting for finds another here, and does nothing.
        private Closing _closing;

        private sealed class Closing
        {
            // Whether its question stands.
            internal bool IsAsking;
            internal Action<bool> Ended;
        }

        /// <summary>Follows the projects of a list from now on.</summary>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public ProjectPlaces(Projects projects, IProjectWindow window)
        {
            _projects = projects ?? throw new ArgumentNullException(nameof(projects));
            _window = window ?? throw new ArgumentNullException(nameof(window));
            _projects.Changed += OnChanged;
            Follow();
        }

        // A test says when the time has passed.
        internal Action<TimeSpan, Action> Later { get; set; } = (time, action) => Task.Delay(time).ContinueWith(_ => action(), TaskScheduler.Default);

        /// <summary>What there is for each open project, in the order they came.</summary>
        public IReadOnlyList<ProjectActions> All => _all.ToList().AsReadOnly();

        /// <summary>What there is for a project, or null for one that is not open.</summary>
        public ProjectActions Of(OpenProject project)
        {
            Follow();
            return _all.FirstOrDefault(a => a.Project == project);
        }

        /// <summary>A project came or went, or something of one changed: its name, its state, its banners, or whether a button can act.</summary>
        public event Action Changed;

        /// <summary>
        /// Closes projects, all or none. A save on its way is waited for, a short while, and what is being typed is finished. Where
        /// something is unsaved then, the user is asked, once for all. Saving goes one by one, and stops where one is not saved. A save
        /// may never end, so closing again while one is waited for takes the place of the closing before it, and asks.
        /// </summary>
        /// <param name="projects">Those to close: one, or all as the window closes.</param>
        /// <param name="ended">Whether they are closed. Not where the user cancelled, a save failed, or the question of another closing stands.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public void Close(IEnumerable<OpenProject> projects, Action<bool> ended)
        {
            if (projects == null) throw new ArgumentNullException(nameof(projects));
            if (ended == null) throw new ArgumentNullException(nameof(ended));
            List<ProjectActions> which = projects.Select(Of).Where(a => a != null).ToList();
            if (_isDisposed || (_closing != null && _closing.IsAsking))
            {
                ended(false);
                return;
            }
            Closing before = _closing, mine = new Closing { Ended = ended };
            _closing = mine;
            before?.Ended(false);

            // Those of which a save failed since this closing began to wait: also while its question stands.
            var failed = new List<ProjectActions>();
            Step(WaitForSaves);

            void WaitForSaves()
            {
                bool isOver = false;
                int left = which.Count;
                failed.Clear();
                void Go()
                {
                    if (isOver) return;
                    isOver = true;
                    Each(which, (one, then) => one.EndTyping(then), Ask);
                }
                foreach (ProjectActions one in which)
                {
                    one.WhenQuiet(isSaved => Step(() =>
                    {
                        if (!isSaved) failed.Add(one);
                        if (--left == 0 || !isSaved) Go();
                    }));
                }
                if (which.Count == 0) Go();
                if (!isOver) Later(Patience, () => _window.Post(() => Step(Go)));
            }

            void Ask()
            {
                // One can end while the typing is finished, too. The project knows it before this thread hears how.
                ProjectActions ending = which.FirstOrDefault(a => a.IsEnding);
                if (ending != null)
                {
                    ending.WhenQuiet(_ => Step(Ask));
                    return;
                }
                if (failed.Count > 0)
                {
                    Stop(failed[0]);
                    return;
                }
                List<ProjectActions> unsaved = which.Where(a => a.Project.HasUnsavedWork || a.Project.IsSaving).ToList();
                if (unsaved.Count == 0)
                {
                    CloseAll();
                    return;
                }
                bool isAnswered = false;
                mine.IsAsking = true;
                _window.Ask(new ClosingQuestion(unsaved.Select(a => a.Project).ToList(), _projects.TitleOf), answer => Step(() =>
                {
                    if (isAnswered) return;
                    isAnswered = true;
                    mine.IsAsking = false;
                    if (answer == ClosingAnswer.Cancel) End(false);
                    else if (answer == ClosingAnswer.DontSave) CloseAll();
                    else if (failed.Count > 0) Stop(failed[0]);
                    else Each(unsaved, Save, WaitForSaves);   // Something may be typed meanwhile.
                }));
            }

            // After the save on its way, and not once another closing took the place of this one.
            void Save(ProjectActions one, Action<bool> then) => one.WhenQuiet(isSaved => Step(() => { if (isSaved) one.SaveNow(then); else then(false); }));

            void CloseAll()
            {
                foreach (ProjectActions one in which) _projects.Close(one.Project);
                Follow();
                End(true);
            }

            // One after another, as long as each goes well.
            void Each(IReadOnlyList<ProjectActions> all, Action<ProjectActions, Action<bool>> job, Action then, int from = 0)
            {
                if (from == all.Count) then();
                else job(all[from], isDone => Step(() => { if (isDone) Each(all, job, then, from + 1); else Stop(all[from]); }));
            }

            // Its banner says why, so the user sees that project.
            void Stop(ProjectActions one)
            {
                _window.Show(one.Project);
                End(false);
            }

            void Step(Action step)
            {
                if (_closing != mine) return;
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

            void End(bool isClosed)
            {
                if (_closing != mine) return;
                _closing = null;
                ended(isClosed);
                Tell();
            }
        }

        /// <summary>Stops following the list. The projects stay as they are: closing them is the list's, or <see cref="Close"/>'s.</summary>
        public void Dispose()
        {
            _isDisposed = true;
            _closing = null;
            _projects.Changed -= OnChanged;
            foreach (ProjectActions one in _all) one.Gone();
            _all.Clear();
        }

        private void OnChanged() => _window.Post(() =>
        {
            if (_isDisposed) return;
            Follow();
            foreach (ProjectActions one in _all) one.Read();
            Tell();
        });

        // The projects of the list as they are now: its signal of one that was just made comes later.
        private void Follow()
        {
            if (_isDisposed) return;
            IReadOnlyList<OpenProject> now = _projects.All;
            foreach (ProjectActions gone in _all.Where(a => !now.Contains(a.Project)).ToList())
            {
                _all.Remove(gone);
                gone.Gone();
            }
            foreach (OpenProject project in now.Where(p => _all.All(a => a.Project != p)))
                _all.Add(new ProjectActions(_projects, project, _window, ended => Close(new[] { project }, ended), Tell));
        }

        private void Tell()
        {
            if (!_isDisposed) Changed?.Invoke();
        }
    }
}
