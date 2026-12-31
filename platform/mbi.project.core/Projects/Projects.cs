using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.validation;

namespace mbi.platform.projects
{
    /// <summary>How opening a file as a project ended.</summary>
    public sealed class ProjectOpened
    {
        internal ProjectOpened(OpenProject project, bool wasOpen, FileProblem problem, string reason)
        {
            Project = project;
            WasOpen = wasOpen;
            Problem = problem;
            Reason = reason;
        }

        /// <summary>The project, or null when the file was not opened.</summary>
        public OpenProject Project { get; }

        /// <summary>Whether the file was open here already: this is that project, with whatever is unsaved in it.</summary>
        public bool WasOpen { get; }

        /// <summary>What went wrong, or <see cref="FileProblem.None"/>.</summary>
        public FileProblem Problem { get; }

        /// <summary>Why the file was not opened, in words for the user; null when it was.</summary>
        public string Reason { get; }
    }

    /// <summary>
    /// The projects open in one window (#1956, sections 4.4, 4.6 and 4.10): it makes a new one, opens a file once, saves, and closes. It
    /// knows no "current" project: what is shown is the window's own.
    /// <para>
    /// New, save and close are called on the window's thread, where the projects' tables are used. A file is opened and written on another
    /// thread (<see cref="IValidationScheduler.Background{T}"/>), and <see cref="Changed"/> is raised on the thread that ends it: a view
    /// posts it to its own, and reads there what holds by then.
    /// </para>
    /// </summary>
    public sealed class Projects : IDisposable
    {
        private readonly IProjectFiles _files;
        private readonly IValidationScheduler _scheduler;
        private readonly IModuleLog _log;
        private readonly ProjectHost _host;

        // Held for every use of the fields below it, and only for work in memory. A project's own lock may be taken inside it, never the other way.
        private readonly object _gate = new object();
        private readonly List<OpenProject> _all = new List<OpenProject>();
        private readonly Dictionary<string, Task<ProjectOpened>> _opening = new Dictionary<string, Task<ProjectOpened>>(StringComparer.OrdinalIgnoreCase);
        private readonly List<Going> _going = new List<Going>();

        // The copies of closed projects that are still on their way out.
        private readonly List<Task> _lettingGo = new List<Task>();
        private bool _disposed;

        /// <summary>Begins with no project.</summary>
        /// <param name="products">The products of this host, in their order. One with no <see cref="IProduct.Format"/> has no project here.</param>
        /// <param name="files">What opens and saves the files.</param>
        /// <param name="hasher">What fingerprints are made with.</param>
        /// <param name="scheduler">The checks' timer and the background thread.</param>
        /// <param name="log">Where a failure is recorded.</param>
        /// <param name="clock">The time, for when a project was saved.</param>
        /// <param name="debounce">How long a project's tables stay unchanged before its checks run.</param>
        /// <param name="copies">What keeps the copies of unsaved work, or null for a host that keeps none.</param>
        /// <exception cref="ArgumentNullException">An argument but the last is null.</exception>
        public Projects(IReadOnlyList<IProduct> products, IProjectFiles files, IContentHasher hasher, IValidationScheduler scheduler, IModuleLog log,
                        Func<DateTimeOffset> clock, TimeSpan debounce, IRecoveryCopies copies = null)
        {
            Products = (products ?? throw new ArgumentNullException(nameof(products))).ToList().AsReadOnly();
            _files = files ?? throw new ArgumentNullException(nameof(files));
            _scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _host = new ProjectHost
            {
                Files = files, Copies = copies, Hasher = hasher ?? throw new ArgumentNullException(nameof(hasher)), Scheduler = scheduler, Log = log,
                Clock = clock ?? throw new ArgumentNullException(nameof(clock)), Debounce = debounce, Changed = Tell,
            };
        }

        // A test says when two seconds have passed.
        internal Func<TimeSpan, Action, IDisposable> Wait { set => _host.Wait = value; }

        /// <summary>The products of this host.</summary>
        public IReadOnlyList<IProduct> Products { get; }

        /// <summary>The open projects, in the order they came.</summary>
        public IReadOnlyList<OpenProject> All
        {
            get { lock (_gate) return _all.ToList().AsReadOnly(); }
        }

        /// <summary>A project came or went, or the name, the state or the save of one changed.</summary>
        public event Action Changed;

        /// <summary>
        /// A project's name in a list of them: "Tower A", and "Tower A (Zone 2)" with its folder where another one has that name too. Folders
        /// of one name show those above them, until the two differ. Two files in one folder show their endings: "Tower A.xlsm", with the folder
        /// where another one has that name and ending too.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="project"/> is null.</exception>
        public string TitleOf(OpenProject project)
        {
            if (project == null) throw new ArgumentNullException(nameof(project));
            string name = project.Name, path = project.Path;
            List<string> others = All.Where(p => p != project && string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)).Select(p => p.Path).ToList();
            if (others.Count == 0 || path == null) return name;
            string folder = path.Substring(0, path.Length - FilePaths.FileOf(path).Length);
            if (others.Any(o => o != null && FilePaths.AreSame(o.Substring(0, o.Length - FilePaths.FileOf(o).Length), folder)))
            {
                name = FilePaths.FileOf(path);
                others.RemoveAll(o => o == null || !FilePaths.AreSame(FilePaths.FileOf(o), name));
                if (others.Count == 0) return name;
            }
            for (int count = 1; ; count++)
            {
                string folders = FilePaths.FoldersOf(path, count);
                if (folders == FilePaths.FoldersOf(path, count + 1) || !others.Any(o => o != null && FilePaths.AreSame(FilePaths.FoldersOf(o, count), folders)))
                    return name + " (" + folders + ")";
            }
        }

        /// <summary>Makes a new project, with the tables its product starts with and no file: "Project 1".</summary>
        /// <exception cref="ArgumentException">The product is not one of this host's, or keeps no file.</exception>
        /// <exception cref="ObjectDisposedException">The list was closed.</exception>
        public OpenProject New(IProduct product)
        {
            if (product == null || !Products.Contains(product) || product.Format == null) throw new ArgumentException("A product of this host that keeps projects.", nameof(product));
            var names = new HashSet<string>(All.Select(p => p.Name), StringComparer.OrdinalIgnoreCase);
            string name = Enumerable.Range(1, int.MaxValue).Select(i => "Project " + i.ToString(CultureInfo.InvariantCulture)).First(n => !names.Contains(n));

            // The product's own code runs in it, so under no lock.
            var project = new OpenProject(product, name, null, null, _host);
            lock (_gate)
            {
                if (_disposed) throw new ObjectDisposedException(nameof(Projects));
                _all.Add(project);
            }
            project.Check();
            Tell();
            return project;
        }

        /// <summary><see cref="New"/>, with what goes wrong in the product's own code as an answer with its reason, as an opening has it.</summary>
        internal ProjectOpened Make(IProduct product)
        {
            try
            {
                return new ProjectOpened(New(product), false, FileProblem.None, null);
            }
            catch (Exception exception) when (!(exception is OutOfMemoryException))
            {
                _log.Error("A new project could not be made.", exception);
                return Refused(FileProblem.Other, "A new " + product.Name + " project could not be made. The reason is in the Log Viewer.");
            }
        }

        /// <summary>
        /// Opens a file as a project of the first product whose tables it holds. A file that is open here already, or on its way, is not
        /// opened again: the answer is that project. What goes wrong is an answer with its reason.
        /// </summary>
        /// <param name="path">The file, with its whole path.</param>
        /// <exception cref="ArgumentException"><paramref name="path"/> is no file with its whole path.</exception>
        /// <exception cref="ObjectDisposedException">The list was closed.</exception>
        public Task<ProjectOpened> OpenAsync(string path)
        {
            path = _files.WholePath(path);
            var opened = new TaskCompletionSource<ProjectOpened>(TaskCreationOptions.RunContinuationsAsynchronously);
            Task[] saves;
            lock (_gate)
            {
                if (_disposed) throw new ObjectDisposedException(nameof(Projects));
                OpenProject there = HolderOf(path);
                if (there != null) return Task.FromResult(new ProjectOpened(there, true, FileProblem.None, null));
                Task<ProjectOpened> onItsWay;
                if (_opening.TryGetValue(path, out onItsWay)) return onItsWay;
                // A project that was closed as its save ran: what that writes is what is opened.
                saves = _going.Where(g => FilePaths.AreSame(g.Path, path)).Select(g => (Task)g.Ended.Task).ToArray();
                _opening.Add(path, opened.Task);
            }
            _ = FinishOpening(path, saves, opened);
            return opened.Task;
        }

        private async Task FinishOpening(string path, Task[] saves, TaskCompletionSource<ProjectOpened> opened)
        {
            ProjectOpened end = null;
            bool reserved = true;
            try
            {
                end = await _scheduler.Background(async () =>
                {
                    await Task.WhenAll(saves).ConfigureAwait(false);
                    return await Read(path).ConfigureAwait(false);
                }).ConfigureAwait(false);
                bool late;
                lock (_gate)
                {
                    _opening.Remove(path);
                    reserved = false;
                    late = _disposed;
                    if (end.Project != null && !late) _all.Add(end.Project);
                }
                if (end.Project != null && late)
                {
                    end.Project.Close();
                    end = Refused(FileProblem.Other, "The window was closed before '" + FilePaths.FileOf(path) + "' was open.");
                }
            }
            catch (Exception exception)
            {
                end = OpeningProblem(path, exception);
            }
            finally
            {
                // A later opening can already own this path.
                if (reserved) lock (_gate) _opening.Remove(path);
                try { Tell(); }
                finally { opened.SetResult(end); }
            }
        }

        private ProjectOpened OpeningProblem(string path, Exception exception)
        {
            if (exception is OutOfMemoryException)
                return Refused(FileProblem.Other, "There wasn't enough memory to open '" + FilePaths.FileOf(path) + "'. Close other apps and try again.");
            _log.Error("A file could not be opened as a project.", exception);
            return Refused(FileProblem.Other, "'" + FilePaths.FileOf(path) + "' could not be opened. The reason is in the Log Viewer.");
        }

        // only: the one product it may be of, or null for any of this host's.
        private async Task<ProjectOpened> Read(string path, IProduct only = null)
        {
            try
            {
                List<IProduct> products = Products.Where(p => p.Format != null && (only == null || p == only)).ToList();
                ProjectFileOpened file = null;
                IProduct product = null;
                foreach (IProduct candidate in products)
                {
                    product = candidate;
                    file = await _files.OpenAsync(product.Format, path).ConfigureAwait(false);
                    if (file.Problem != FileProblem.NoTables) break;
                }
                if (file == null) return Refused(FileProblem.NoTables, "No product here keeps its projects in files.");
                if (file.Problem == FileProblem.NoTables && products.Count > 1)
                    return Refused(FileProblem.NoTables, "This workbook holds no project of " + string.Join(", ", products.Select(p => p.Name).Take(products.Count - 1)) + " or " + products.Last().Name + ".");
                if (file.Problem != FileProblem.None) return Refused(file.Problem, file.Reason);

                var project = new OpenProject(product, null, path, file.Version, _host);
                project.Calculate();
                project.Check();
                return new ProjectOpened(project, false, FileProblem.None, null);
            }
            catch (Exception exception)
            {
                return OpeningProblem(path, exception);
            }
        }

        /// <summary>
        /// Brings back the unsaved work of a program that ended without saving it: each project as it was, not saved still, with its file, its
        /// questions and what its next save needs. Undo begins anew. The copy of one whose file is open here already, or whose product this
        /// host has not, stays for another time. One whose file is being opened waits for that, and comes back where it failed. Asked once, as the
        /// host begins. Each is in <see cref="All"/> as soon as it is back, and <see cref="Changed"/> says so: an opening from a network place that
        /// does not answer does not keep the others away.
        /// </summary>
        /// <returns>The projects that came back and are open still, the newest first, once none is waited for any more.</returns>
        /// <exception cref="ObjectDisposedException">The list was closed.</exception>
        public Task<IReadOnlyList<OpenProject>> BringBackAsync()
        {
            lock (_gate) if (_disposed) throw new ObjectDisposedException(nameof(Projects));
            return _host.Copies == null ? Task.FromResult<IReadOnlyList<OpenProject>>(new OpenProject[0]) : _scheduler.Background(BringBack);
        }

        private async Task<IReadOnlyList<OpenProject>> BringBack()
        {
            IReadOnlyList<KeyValuePair<string, RecoveryCopy>> copies = new KeyValuePair<string, RecoveryCopy>[0];
            try
            {
                copies = await _host.Copies.TakeOverAsync().ConfigureAwait(false);
            }
            catch (Exception exception) when (!(exception is OutOfMemoryException))
            {
                _log.Error("Unsaved work could not be looked for.", exception);
            }
            // Copies arrive newest first. Only copies of the same file wait for one another.
            var pending = new Dictionary<string, Task<bool>>(StringComparer.OrdinalIgnoreCase);
            var attempts = new Task<bool>[copies.Count];
            var back = new OpenProject[copies.Count];
            for (int i = 0; i < copies.Count; i++)
            {
                string path = copies[i].Value.Path;
                Task<bool> newer = null;
                if (path != null) pending.TryGetValue(path, out newer);
                attempts[i] = TryCopy(i, newer);
                if (path != null) pending[path] = attempts[i];
            }
            await Task.WhenAll(attempts).ConfigureAwait(false);

            // Not one that the user closed while another was waited for.
            IReadOnlyList<OpenProject> all = All;
            return back.Where(all.Contains).ToList();

            // True stops older copies of this file. Lack of memory says nothing about the newer copy's contents.
            async Task<bool> TryCopy(int index, Task<bool> newer)
            {
                if (newer != null && await newer.ConfigureAwait(false)) return true;
                RecoveryCopy copy = copies[index].Value;
                try
                {
                    back[index] = await BringBack(copies[index].Key, copy).ConfigureAwait(false);
                    return back[index] != null;
                }
                catch (OutOfMemoryException exception)
                {
                    _log.Error("There wasn't enough memory to restore unsaved work for '" + (copy.Path ?? copy.Name) + "'. Close other apps and restart the program to try again.", exception);
                    return true;
                }
            }
        }

        // Each by itself: one that waits for its file, or cannot come back, is no reason for the others to stay away. Null where it has no place now.
        private async Task<OpenProject> BringBack(string id, RecoveryCopy copy)
        {
            try
            {
                IProduct product = Products.FirstOrDefault(p => p.Format != null && p.Format.Product == copy.Product);
                if (product == null) return null;
                var project = new OpenProject(product, id, copy, _host);
                project.Calculate();
                project.Check();
                for (;;)
                {
                    Task<ProjectOpened> onItsWay = null;
                    bool isHere;
                    lock (_gate)
                    {
                        isHere = !_disposed && (copy.Path == null || (HolderOf(copy.Path) == null && !_opening.TryGetValue(copy.Path, out onItsWay)));
                        if (isHere) _all.Add(project);
                    }
                    if (isHere) break;
                    if (onItsWay == null)
                    {
                        project.Close();
                        return null;
                    }

                    // The user opens its file just now. Where that fails, the work comes back all the same.
                    await Task.WhenAny(onItsWay).ConfigureAwait(false);
                }
                // The project is open even if a view runs out of memory while updating.
                try { Tell(); }
                catch (OutOfMemoryException) { }
                return project;
            }
            catch (Exception exception) when (!(exception is OutOfMemoryException))
            {
                _log.Error("The unsaved work of '" + copy.Name + "' could not be brought back. Its copy stays for the next time.", exception);
                return null;
            }
        }

        /// <summary>
        /// Brings the copies of all unsaved work up to date at once, and once more after the saves on their way, since a Save as gives a project
        /// another file. What the user let go is gone then too. The host calls it as it ends, and gives it a few seconds before
        /// <see cref="Dispose"/>, which leaves the copies for the next time: a save to a network place that does not answer never ends.
        /// </summary>
        public async Task KeepUnsavedAsync()
        {
            for (;;)
            {
                // Asked before the copies are written: a save that ends meanwhile has given its project another file since.
                Task[] saves, others;
                lock (_gate)
                {
                    saves = _going.Select(g => (Task)g.Ended.Task).ToArray();
                    others = _lettingGo.ToArray();
                }
                await Task.WhenAll(All.Select(p => p.KeepUnsaved()).Concat(others)).ConfigureAwait(false);
                if (saves.Length == 0) return;
                await Task.WhenAll(saves).ConfigureAwait(false);
            }
        }

        private static ProjectOpened Refused(FileProblem problem, string reason) => new ProjectOpened(null, false, problem, reason);

        /// <summary>
        /// Saves a project to its own file, or to the one it is on its way to. What the project holds now is saved; a change made
        /// meanwhile stays unsaved. A second save waits for the first. How it ended is in the answer.
        /// </summary>
        /// <exception cref="ArgumentException">The project is not one of this list's.</exception>
        /// <exception cref="InvalidOperationException">The project has no file yet, so it needs a name: <see cref="SaveAsAsync"/>.</exception>
        public Task<ProjectFileSaved> SaveAsync(OpenProject project) => Save(project, null, false);

        /// <summary>
        /// Saves a project under a name of the user's, which is its file from then on. The file of another project open here is
        /// refused: replacing it would make that project's next save join the two.
        /// </summary>
        /// <param name="project">The project.</param>
        /// <param name="path">The file, with its whole path.</param>
        /// <param name="over">Whether a file that is there may go, since the user said so.</param>
        /// <exception cref="ArgumentException">The project is not one of this list's, or <paramref name="path"/> is no file with its whole path.</exception>
        public Task<ProjectFileSaved> SaveAsAsync(OpenProject project, string path, bool over) => Save(project, _files.WholePath(path), over);

        private Task<ProjectFileSaved> Save(OpenProject project, string path, bool over)
        {
            Going mine;
            lock (_gate)
            {
                if (project == null || !_all.Contains(project)) throw new ArgumentException("A project open here.", nameof(project));
                if (path == null)
                {
                    // Pressed while its first save, or a Save as, is on its way, it goes to the same place.
                    Going last = _going.LastOrDefault(g => g.Project == project);
                    over = last != null && last.Over;
                    path = last?.Path ?? project.Path ?? throw new InvalidOperationException("The project has no file yet: it needs a name first.");
                }
                OpenProject there = HolderOf(path);
                if ((there != null && there != project) || _opening.ContainsKey(path))
                    return Task.FromResult(new ProjectFileSaved(FileProblem.OpenHere, FilePaths.FileOf(path) + " is open here as another project. Save under another name, or close that project first.", null, null, null));
                _going.Add(mine = new Going(project, path, over));
            }
            OpenProject.Saving saving;
            try
            {
                saving = project.Take(path, over);
            }
            catch
            {
                Release();
                throw;
            }
            Tell();
            return project.Start(saving, _scheduler, Release);

            void Release()
            {
                lock (_gate) _going.Remove(mine);
                mine.Ended.TrySetResult(true);
            }
        }

        // A save on its way: until it ends, its file is its project's.
        private sealed class Going
        {
            internal Going(OpenProject project, string path, bool over)
            {
                Project = project;
                Path = path;
                Over = over;
            }

            internal OpenProject Project { get; }

            internal string Path { get; }

            internal bool Over { get; }

            internal TaskCompletionSource<bool> Ended { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        /// <summary>
        /// Closes a project; what is unsaved in it goes, so the window asks first (<see cref="OpenProject.HasUnsavedWork"/>). A save on its
        /// way goes on to its end. Does nothing for one that is not in the list.
        /// </summary>
        public void Close(OpenProject project)
        {
            lock (_gate)
            {
                if (!_all.Remove(project)) return;
            }
            Task gone = project.LetGo();
            lock (_gate)
            {
                _lettingGo.RemoveAll(t => t.IsCompleted);
                _lettingGo.Add(gone);
            }
            Tell();
        }

        /// <summary>
        /// Reads the file of a project that is open, for a project as the file has it. It is not in the list: <see cref="Replace"/> puts it there, on
        /// the window's thread. The one that is open stays as it is, also where the file cannot be read.
        /// </summary>
        /// <exception cref="ArgumentException">The project is not one of this list's, or has no file.</exception>
        internal Task<ProjectOpened> ReadAgainAsync(OpenProject project)
        {
            string path;
            lock (_gate) path = project != null && _all.Contains(project) ? project.Path : null;
            if (path == null) throw new ArgumentException("A project open here that has a file.", nameof(project));
            return _scheduler.Background(() => Read(path, project.Product));
        }

        /// <summary>Reads the file of a project that is open, as the spreadsheet program saved it just now (<see cref="OpenProject.BookSaved"/>). What goes wrong is an answer.</summary>
        /// <exception cref="ArgumentException">The project is not one of this list's, or has no file.</exception>
        internal Task<ProjectFileOpened> LookAsync(OpenProject project)
        {
            string path;
            lock (_gate) path = project != null && _all.Contains(project) ? project.Path : null;
            if (path == null) throw new ArgumentException("A project open here that has a file.", nameof(project));
            return _scheduler.Background(() => _files.OpenAsync(project.Product.Format, path));
        }

        /// <summary>Puts a project in the place of another one, which closes, and what is unsaved in it goes. Where that one is closed already, the new one closes.</summary>
        internal void Replace(OpenProject project, OpenProject with)
        {
            lock (_gate)
            {
                int at = _all.IndexOf(project);
                if (at >= 0) _all.Insert(at, with);
                else project = with;
            }
            if (project == with) with.Close();
            else Close(project);
        }

        /// <summary>Closes every project. A file on its way in is not opened any more. The copies of unsaved work stay for the next time.</summary>
        public void Dispose()
        {
            List<OpenProject> all;
            lock (_gate)
            {
                _disposed = true;
                all = _all.ToList();
                _all.Clear();
            }
            foreach (OpenProject project in all) project.Close();
        }

        // Under the lock: the project whose file this is, or is about to be.
        private OpenProject HolderOf(string path) =>
            _all.FirstOrDefault(p => FilePaths.AreSame(p.Path, path)) ?? _going.Where(g => FilePaths.AreSame(g.Path, path)).Select(g => g.Project).FirstOrDefault(_all.Contains);

        private void Tell()
        {
            try
            {
                Changed?.Invoke();
            }
            catch (Exception exception) when (!(exception is OutOfMemoryException))
            {
                _log.Error("A view of the projects failed; the projects themselves are as they were.", exception);
            }
        }
    }
}
