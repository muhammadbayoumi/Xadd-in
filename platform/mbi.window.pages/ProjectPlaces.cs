using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using mbi.platform.projects;
using mbi.window.core;

namespace mbi.window.pages
{
    /// <summary>
    /// The places of a window that are about its projects and no page of theirs, as data and with their rules (#1956, task 10): the start
    /// page and the list of projects, New and Open, what it offers for each open project (<see cref="ProjectActions"/>), and the closing
    /// of some or all of them. Any window draws them.
    /// <para>Made, used and disposed on the window's thread. It follows the list of projects, whose signals come on any thread.</para>
    /// </summary>
    public sealed partial class ProjectPlaces : IDisposable
    {
        // How long closing waits for a save on its way before it asks. Nearly every save ends within one second (section 4.3); one to a network
        // place that does not answer never does.
        internal static readonly TimeSpan Patience = TimeSpan.FromSeconds(2);

        private readonly Projects _projects;
        private readonly IProjectWindow _window;
        private readonly ISpreadsheet _program;
        private readonly List<ProjectActions> _all = new List<ProjectActions>();

        // The files on their way in that take long, and why the last one was not opened.
        private readonly List<PageBanner> _banners = new List<PageBanner>();
        private readonly PageAction _start;

        // Whether the work of a program that ended is waited for, and nothing else was opened yet.
        private bool _isBeginning;

        // Whether the unsaved work of last time is on its way back, the presses that came meanwhile, and what had been asked for by the last of them.
        private bool _isBringingBack;
        private Action _pressed;
        private int _pressedAt;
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
        /// <param name="projects">The list.</param>
        /// <param name="window">The window.</param>
        /// <param name="program">The spreadsheet program that the host runs in, or null.</param>
        /// <exception cref="ArgumentNullException">An argument but the last is null.</exception>
        public ProjectPlaces(Projects projects, IProjectWindow window, ISpreadsheet program = null)
        {
            _program = program;
            _projects = projects ?? throw new ArgumentNullException(nameof(projects));
            _window = window ?? throw new ArgumentNullException(nameof(window));
            _start = Make(ButtonEmphasis.Primary, null);
            New = Make(ButtonEmphasis.Secondary, new ButtonShortcut(ConsoleKey.N, ConsoleModifiers.Control));
            Open = new PageAction("projects.open", "Open…", null, new ButtonAction(AskAndOpen, shortcut: new ButtonShortcut(ConsoleKey.O, ConsoleModifiers.Control)));
            _projects.Changed += OnChanged;
            if (_program != null)
            {
                _program.Saved += OnSavedThere;
                _program.Closed += OnClosedThere;
            }
            Follow();
        }

        /// <summary>The title of the page of the projects.</summary>
        public const string Title = "Projects";

        /// <summary>How the id of a banner begins that says why a file was not opened, or a project not made. The file's path follows, so each has its own.</summary>
        public const string NotOpenedId = "projects.not-opened.";

        /// <summary>Makes a new project and shows it.</summary>
        public PageAction New { get; }

        /// <summary>
        /// Asks for a file, and opens it as a project: one that is open here already is shown. It can be pressed again while a file is on its way,
        /// which may never come from a network place, so it is no work that runs.
        /// </summary>
        public PageAction Open { get; }

        /// <summary>What the page of the projects says while none is open: how to begin (pictures 01 and 03). Null while there are some.</summary>
        public StartBody Start => _all.Count > 0 ? null
            : new StartBody("Start or open a project", null, new[] { _start, Open }, "Each project is saved as one .xlsx file. Anything else you add to that file is not kept.");

        /// <summary>The rows of the page of the projects, in the order they came, under <see cref="ProjectRow.Headers"/>. <see cref="New"/> stands over them.</summary>
        public IReadOnlyList<ProjectRow> Rows => _all.Select(a => new ProjectRow(a.Project.Key, new[] { a.Title, a.Project.Product.Name, a.Project.Path ?? "", a.State.Text }, () => _window.Show(a.Project), a.Close)).ToList().AsReadOnly();

        /// <summary>The banners over that page.</summary>
        public IReadOnlyList<PageBanner> Banners => _banners.ToList().AsReadOnly();

        /// <summary>The user closed one of them with its ×.</summary>
        public void Dismiss(string bannerId)
        {
            if (_banners.RemoveAll(b => b.Id == bannerId) > 0) Tell();
        }

        /// <summary>The top row's words for a page of a project: "Tower A / Pile types".</summary>
        public string TitleOf(OpenProject project, string pageTitle) => _projects.TitleOf(project) + " / " + pageTitle;

        /// <summary>
        /// The window begins: the unsaved work of a program that ended comes back by itself, and the first of it is shown, unless something else
        /// was opened before. Asked once.
        /// </summary>
        public void Begin()
        {
            _isBeginning = _all.Count == 0;
            _isBringingBack = true;
            Task<IReadOnlyList<OpenProject>> back = _projects.BringBackAsync();
            back.ContinueWith(_ => _window.Post(() =>
            {
                OnBack();
                _isBeginning = _isBringingBack = false;
                Action pressed = _pressed;
                _pressed = null;

                // What was begun here since then is the user's last word.
                if (_pressedAt == _asked) pressed?.Invoke();
            }), TaskScheduler.Default);
        }

        private void OnBack()
        {
            if (!_isBeginning || _all.Count == 0) return;
            _isBeginning = false;
            if (_all.All(a => a.Project.CameBackFrom != null)) Front(_all[0].Project);
        }

        private PageAction Make(ButtonEmphasis emphasis, ButtonShortcut key) => new PageAction("projects.new", "New project", "plus", new ButtonAction(() =>
        {
            Begun();

            // With a second product here, the window will ask which.
            _asked++;
            Told(_projects.Make(_projects.Products.First(p => p.Format != null)), "");
        }, () => _projects.Products.Any(p => p.Format != null), null, emphasis, null, key));

        // The user goes on, and has seen why the last one was not opened.
        private void Begun() => _banners.RemoveAll(b => b.Id.StartsWith(NotOpenedId, StringComparison.Ordinal));

        private void AskAndOpen() => _window.AskWhatToOpen(path =>
        {
            if (path == null || _isDisposed) return;
            Begun();
            OpenFile(path);
        });

        /// <summary>
        /// The lines of the menu of <see cref="Open"/> as they are now, asked for each time it opens: a file, then each workbook that is open in the spreadsheet
        /// program and holds tables of a product here, then all of those where there is more than one. Null where the host has no such program: then
        /// <see cref="Open"/> asks for a file by itself.
        /// </summary>
        public IReadOnlyList<PageAction> OpenLines()
        {
            if (_program == null) return null;
            var lines = new List<PageAction> { new PageAction("projects.open.file", "Project file…", null, new ButtonAction(AskAndOpen)) };
            var open = _program.All(out bool isWhole).Select(b => new { b.Path, IsOurs = IsOurs(b) }).ToList();
            List<string> ours = open.Where(b => b.Path != null && b.IsOurs == true).Select(b => b.Path).ToList();
            lines.AddRange(ours.Select(path => new PageAction("projects.open.there." + path.ToUpperInvariant(), FileOf(path), null, new ButtonAction(() => OpenThere(new[] { path })))));
            if (ours.Count > 1)
                lines.Add(new PageAction("projects.open.all", (ours.Count == 2 ? "Both" : "All " + ours.Count) + " workbooks open in " + _program.Name, null, new ButtonAction(() => OpenThere(ours))));

            bool hasHidden = open.Any(b => b.IsOurs == true && b.Path == null);
            if (hasHidden) lines.Add(Inactive("projects.open.no-file", "A project in " + _program.Name + " has no file here", NoFileHere));

            // Nothing is said to be missing that was not looked for.
            if (!isWhole || open.Any(b => b.IsOurs == null))
                lines.Add(Inactive("projects.open.busy", _program.Name + " is busy", _program.Name + " is busy, so not every workbook is listed. Finish the cell that is being edited there, or close its dialog. Then open this menu again."));
            else if (ours.Count == 0 && open.Count > 0 && !hasHidden)
                lines.Add(Inactive("projects.open.none", "No " + Products() + " project is open in " + _program.Name, "No workbook that is open in " + _program.Name + " holds " + Products() + " tables."));
            return lines.AsReadOnly();
        }

        // One that was never saved, with a sheet of a project copied into it, or one opened from the web that no folder here keeps.
        private string NoFileHere => "A workbook open in " + _program.Name + " holds " + Products() + " tables, but its file is not on this computer. Save it in a folder here, then open it.";

        private static PageAction Inactive(string id, string label, string why) => new PageAction(id, label, null, new ButtonAction(() => { }, () => false, () => why));

        private string Products() => string.Join(" or ", _projects.Products.Where(p => p.Format != null).Select(p => p.Name));

        // Whether a workbook holds a table of a product here; null while the program is busy. Only names are asked for, so many rows take no longer.
        private bool? IsOurs(IOpenBook book)
        {
            IReadOnlyCollection<string> all = book.TableNames;
            if (all == null) return null;
            var names = new HashSet<string>(all, StringComparer.OrdinalIgnoreCase);
            return _projects.Products.Any(p => p.Format != null && p.Format.Tables.Any(t => names.Contains(t.DefaultName)));
        }

        private void OpenThere(IEnumerable<string> paths)
        {
            if (_isDisposed) return;
            Begun();
            foreach (string path in paths) OpenFile(path);
        }

        /// <summary>
        /// A product's button was pressed in the spreadsheet program (#1956, section 4.5). Where the workbook in front there holds tables of a product here, its
        /// project shows, and is opened if it is not in the list; one that has no file here says so. Else the window stays at what it showed last, or at how to
        /// begin. The host brings the window to the front.
        /// </summary>
        public void Pressed()
        {
            if (_isDisposed) return;
            IOpenBook front = _program?.Front();

            // As it is now: by the time its turn comes, the workbook can be closed, or have another file.
            bool isOurs = front != null && IsOurs(front) == true;
            string path = isOurs ? front.Path : null;

            // The work of last time can be of this very file: opened now, the file as it is would take its place, and the work would stay away.
            if (!_isBringingBack)
            {
                Show(isOurs, path);
                return;
            }
            _pressed += () => Show(isOurs, path);
            _pressedAt = _asked;
        }

        // The workbook that was in front at the press: whether it holds tables of a product here, and its file.
        private void Show(bool isOurs, string path)
        {
            if (_isDisposed) return;
            if (!isOurs)
            {
                if (_all.Count == 0) _window.ShowProjects();
                return;
            }
            if (path != null)
            {
                OpenThere(new[] { path });
                return;
            }
            Begun();
            _banners.Add(new PageBanner(NotOpenedId, NoFileHere, BannerKind.Warning));
            _window.ShowProjects();
            Tell();
        }

        // How many files were asked for. What the user asked for last is what comes to the front: a slow one from before does not take its place.
        private int _asked;

        // Opens a file as a project, and shows it, or says why not.
        private void OpenFile(string path)
        {
            int turn = ++_asked;
            Task<ProjectOpened> opening = _projects.OpenAsync(path);
            var slow = new PageBanner("projects.opening." + path.ToUpperInvariant(), "'" + FileOf(path) + "' takes long to open. You can go on meanwhile.");
            if (!opening.IsCompleted)
            {
                Later(Patience, () => _window.Post(() =>
                {
                    if (opening.IsCompleted || _isDisposed) return;

                    // Asked for twice, it is told once, and shown for the last time it was asked.
                    if (_banners.All(b => b.Id != slow.Id)) _banners.Add(slow);
                    if (turn == _asked) _window.ShowProjects();
                    Tell();
                }));
            }
            opening.ContinueWith(_ => _window.Post(() =>
            {
                if (_isDisposed) return;
                _banners.RemoveAll(b => b.Id == slow.Id);
                Told(opening.Result, path, turn == _asked);
            }), TaskScheduler.Default);
        }

        private static string FileOf(string path) => path.Substring(path.LastIndexOf('\\') + 1);

        // A project to show, or why there is none. path: its file's, or blank for a new one. isLast: whether nothing else was asked for since.
        private void Told(ProjectOpened opened, string path, bool isLast = true)
        {
            Follow();
            if (opened.Project == null)
            {
                string id = NotOpenedId + path.ToUpperInvariant();
                _banners.RemoveAll(b => b.Id == id);
                _banners.Add(new PageBanner(id, WhyNot(opened, path), BannerKind.Warning));
            }
            if (isLast || opened.Project == null) Front(opened.Project);

            // Its workbook can be open already, with more in it than the file.
            if (opened.Project != null) Of(opened.Project)?.ComeBack();
            Tell();
        }

        // Shows a project that is open still. Where a file was not opened meanwhile, the page that says why stays in front, and the project is in its list.
        private void Front(OpenProject project)
        {
            if (project != null) Remember(project);
            if (_banners.Any(b => b.Id.StartsWith(NotOpenedId, StringComparison.Ordinal))) _window.ShowProjects();
            else if (_all.Any(a => a.Project == project)) _window.Show(project);
        }

        // With the file's name: several can be on their way.
        private string WhyNot(ProjectOpened opened, string path)
        {
            string file = FileOf(path);
            IOpenBook there = opened.Problem == FileProblem.NoTables ? _program?.Find(path) : null;
            if (there != null && IsOurs(there) == true)
                return "The " + Products() + " tables of '" + file + "' are not saved in its file yet. Save it in " + _program.Name + ", then open it here.";
            if (opened.Problem == FileProblem.NoTables)
                return "'" + file + "' holds no " + Products() + " tables, so there is no project to open in it.";
            return opened.Reason.Contains(file) ? opened.Reason : "'" + file + "' was not opened. " + opened.Reason;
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

        /// <summary>
        /// The window came back in front, whichever way: what the open workbooks of its projects hold by now comes in, saved there or not. While the
        /// spreadsheet program is busy, a banner says so, with a button to read again.
        /// </summary>
        public void ComeBack()
        {
            Follow();
            foreach (ProjectActions one in All) one.ComeBack();
        }

        private void OnSavedThere(IOpenBook book)
        {
            foreach (ProjectActions one in All) one.SavedThere(book);
        }

        private void OnClosedThere(IOpenBook book)
        {
            foreach (ProjectActions one in All) one.ClosedThere(book);
        }

        /// <summary>A project came or went, or something of one changed: its name, its state, its banners, or whether a button can act.</summary>
        public event Action Changed;

        /// <summary>
        /// A closing came to its end, of one project or of all: closed, cancelled, or stopped where one was not saved. Not one whose place another
        /// took, nor one that never began, since the question of another stood.
        /// </summary>
        public event Action ClosingEnded;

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
            List<OpenProject> these = projects.ToList();
            Close(() => these, ended);
        }

        /// <summary>
        /// Closes every project, as the window closes (<see cref="Close(IEnumerable{OpenProject}, Action{bool})"/>). One that was opened, or came
        /// back, while the question stood is one of them: it is asked about with the others, before any closes.
        /// </summary>
        public void CloseAll(Action<bool> ended) => Close(() => _projects.All, ended);

        // projects: those to close, asked for anew each time.
        private void Close(Func<IReadOnlyList<OpenProject>> projects, Action<bool> ended)
        {
            if (ended == null) throw new ArgumentNullException(nameof(ended));
            var which = new List<ProjectActions>();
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

            // What each had told as this closing began. What comes since, by a save, from an open workbook or while the question stands, is seen first.
            var told = new Dictionary<ProjectActions, int>();
            Step(WaitForSaves);

            void WaitForSaves()
            {
                which = projects().Select(Of).Where(a => a != null).ToList();
                foreach (ProjectActions one in which.Where(a => !told.ContainsKey(a))) told.Add(one, one.CountTold);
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
                // One can fail while the typing is finished, too.
                ProjectActions stops = failed.Concat(which.Where(a => a.CountTold != told[a])).FirstOrDefault();
                if (stops != null)
                {
                    Stop(stops);
                    return;
                }
                List<ProjectActions> unsaved = which.Where(a => a.Project.HasUnsavedWork || a.IsWriting).ToList();
                if (unsaved.Count == 0)
                {
                    CloseThem();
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
                    else if (answer == ClosingAnswer.DontSave)
                    {
                        // What came meanwhile, as from an open workbook, can have made another one unsaved, or replaced what was typed in it: nobody let go of
                        // that.
                        if (which.Any(a => (a.Project.HasUnsavedWork || a.IsWriting || a.CountTold != told[a]) && !unsaved.Contains(a))) WaitForSaves();
                        else CloseThem();
                    }
                    else if (failed.Count > 0) Stop(failed[0]);
                    else Each(unsaved, Save, WaitForSaves);   // Something may be typed meanwhile.
                }));
            }

            // After the save on its way, and not once another closing took the place of this one.
            void Save(ProjectActions one, Action<bool> then) => one.WhenQuiet(isSaved => Step(() => { if (isSaved) one.SaveNow(then); else then(false); }));

            void CloseThem()
            {
                // One that came meanwhile, and not one that was closed before or has closed since.
                IReadOnlyList<OpenProject> all = projects(), open = _projects.All;
                if (all.Any(p => open.Contains(p) && which.All(a => a.Project != p)))
                {
                    WaitForSaves();
                    return;
                }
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
                // Not one that its own file took the place of meanwhile (Discard).
                if (_projects.All.Contains(one.Project)) _window.Show(one.Project);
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
                ClosingEnded?.Invoke();
                ended(isClosed);
                Tell();
            }
        }

        /// <summary>Stops following the list. The projects stay as they are: closing them is the list's, or <see cref="CloseAll"/>'s.</summary>
        public void Dispose()
        {
            _isDisposed = true;
            _closing = null;
            _projects.Changed -= OnChanged;
            if (_program != null)
            {
                _program.Saved -= OnSavedThere;
                _program.Closed -= OnClosedThere;
            }
            foreach (ProjectActions one in _all) one.Gone();
            _all.Clear();
        }

        private void OnChanged() => _window.Post(() =>
        {
            if (_isDisposed) return;
            Follow();
            foreach (ProjectActions one in _all) one.Read();
            OnBack();
            Tell();
        });

        // The projects of the list as they are now: its signal of one that was just made comes later.
        private void Follow()
        {
            if (_isDisposed) return;
            IReadOnlyList<OpenProject> now = _projects.All;
            foreach (ProjectActions gone in _all.Where(a => !now.Contains(a.Project)).ToList())
            {
                if (gone.Project.Path != null) Remember(gone.Project);
                _all.Remove(gone);
                gone.Gone();
            }
            foreach (OpenProject project in now.Where(p => _all.All(a => a.Project != p)))
                _all.Add(new ProjectActions(_projects, project, _window, _program, ended => Close(new[] { project }, ended), Tell));
        }

        private void Tell()
        {
            if (!_isDisposed) Changed?.Invoke();
        }
    }
}
