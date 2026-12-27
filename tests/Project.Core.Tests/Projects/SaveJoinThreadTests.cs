using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.validation;
using Platform.Tests.Editing;
using Xunit;

namespace Platform.Tests.ProjectList
{
    /// <summary>
    /// The same as <see cref="SaveJoinRandomTests"/> on real threads (#1956, section 4.3): saves run on the pool, another program saves on a thread of its
    /// own, and the window types on. Whatever the threads do, nothing is lost untold, no listener finds a wrong state, and the two end as one.
    /// </summary>
    public class SaveJoinThreadTests
    {
        private sealed class Pool : IValidationScheduler, IModuleLog
        {
            internal readonly List<string> Logged = new List<string>();
            public IDisposable After(TimeSpan delay, Action action) => new Nothing();
            public Task<T> Background<T>(Func<Task<T>> work) => Task.Run(work);
            public void Info(string message) { lock (Logged) Logged.Add(message); }
            public void Warning(string message) { lock (Logged) Logged.Add(message); }
            public void Error(string message, Exception exception) { lock (Logged) Logged.Add(message + " " + exception); }
            private sealed class Nothing : IDisposable { public void Dispose() { } }
        }

        private sealed class Disk : IProjectFiles
        {
            private sealed class V : FileVersion { internal V(ProjectFileRead c) : base(c) { } }
            private readonly Random _random;
            internal readonly object Gate = new object();
            internal readonly Dictionary<string, ProjectFileRead> Now = new Dictionary<string, ProjectFileRead>();
            internal ProjectFileRead Ours;
            internal int Changed;
            internal Disk(int seed) => _random = new Random(seed);
            private void Wait() { int ms; lock (Gate) ms = _random.Next(3); if (ms > 0) Thread.Sleep(ms - 1); }
            public string WholePath(string path) => path;
            public FileVersion Remembered(ProjectFileRead content) => new V(content);
            public Task<ProjectFileOpened> OpenAsync(ProjectFormat format, string path)
            {
                Wait();
                lock (Gate) return Task.FromResult(new ProjectFileOpened(FileProblem.None, null, new V(Now[path])));
            }
            public async Task<ProjectFileSaved> SaveAsync(ProjectFormat format, string path, ProjectFileContent content, FileVersion version, bool over)
            {
                Wait();
                await Task.Yield();
                Wait();
                lock (Gate)
                {
                    if (version != null && !ReferenceEquals(Now[path], version.Content)) { Changed++; return new ProjectFileSaved(FileProblem.Changed, "Changed.", null, null, null); }
                    Now[path] = Ours = ProjectFileRead.Of(content.Tables, new string[0], new UnreadCell[0], null, content.OpenQuestions, content.Date1904);
                    return new ProjectFileSaved(FileProblem.None, null, new V(Now[path]), null, null);
                }
            }
        }

        [Fact]
        public void On_real_threads_nothing_is_lost_and_the_state_is_right()
        {
            int took = 0, changed = 0, savedSeen = 0, inFlightEdits = 0;
            for (int seed = 0; seed < 25; seed++)
            {
                var random = new Random(seed);
                var numbers = new ProjectJoinRandomTests.Numbers(false);
                var pool = new Pool();
                var disk = new Disk(seed);
                const string path = @"C:\Jobs\Tower A.xlsx";
                disk.Now[path] = ProjectFileRead.Of(ProjectJoinRandomTests.Sides.Of(random, numbers, seed % 3 == 0, false).Tables(), new string[0], new UnreadCell[0], null, null, false);
                var projects = new mbi.platform.projects.Projects(new IProduct[] { new PileX(format: SaveJoinRandomTests.Format) }, disk, Sha256Hasher.Instance, pool, pool, () => DateTimeOffset.UtcNow, TimeSpan.Zero);
                int posted = 0;
                var faults = new List<string>();
                OpenProject project = null;
                projects.Changed += () =>
                {
                    Interlocked.Increment(ref posted);
                    OpenProject p = project;
                    if (p == null) return;
                    try
                    {
                        // On whatever thread it is raised.
                        ProjectState state = p.State; bool saving = p.IsSaving, unsaved = p.HasUnsavedWork; string name = p.Name; _ = p.SavedAt; _ = p.ReadOnlyReason; _ = projects.TitleOf(p);
                        _ = p.ReadResults(PileX.Count);
                        if (p.Path != path) lock (faults) faults.Add("path " + p.Path);
                        if (name != "Tower A") lock (faults) faults.Add("name " + name);
                    }
                    catch (Exception e) { lock (faults) faults.Add(e.ToString()); }
                };
                project = projects.OpenAsync(path).GetAwaiter().GetResult().Project;
                IReadOnlyList<TableContent> Window() => project.Tables.TableIds.Select(project.Tables.ContentOf).ToList();
                var typed = new HashSet<double>();
                var told = new HashSet<double>();
                bool stop = false;
                var excelTyped = new HashSet<double>();
                var excelRemoved = new HashSet<double>();
                var hereRemoved = new HashSet<double>();
                int excelSeed = seed * 31 + 7;
                var excelNumbers = new ProjectJoinRandomTests.Numbers(false);
                Exception excelFault = null;
                var excel = new Thread(() =>
                {
                    try
                    {
                        var r = new Random(excelSeed);
                        for (int i = 0; i < 6 && !Volatile.Read(ref stop); i++)
                        {
                            Thread.Sleep(r.Next(4));
                            lock (disk.Gate)
                            {
                                ProjectFileRead file = disk.Now[path];
                                ProjectJoinRandomTests.Sides sides = ProjectJoinRandomTests.Sides.From(file.Tables);
                                HashSet<double> before = Joins.Values(file.Tables);
                                lock (numbers) sides.Step(r, numbers, false);
                                IReadOnlyList<TableContent> after = sides.Tables();
                                HashSet<double> now = Joins.Values(after);
                                excelTyped.UnionWith(now.Except(before));
                                excelRemoved.UnionWith(before.Except(now));
                                disk.Now[path] = ProjectFileRead.Of(after, new string[0], new UnreadCell[0], null, file.OpenQuestions, false);
                            }
                        }
                    }
                    catch (Exception e) { excelFault = e; }
                });
                excel.Start();
                var saves = new List<Task<ProjectFileSaved>>();
                int seenPosts = 0;
                void Pump()
                {
                    if (Volatile.Read(ref posted) == seenPosts) return;
                    seenPosts = Volatile.Read(ref posted);
                    bool quiet = !project.IsSaving;
                    ProjectNews news = project.TakeIn();
                    if (news != null)
                    {
                        took++;
                        told.UnionWith(news.Notes.SelectMany(n => n.Cells).SelectMany(c => new[] { c.Here, c.There }).Where(v => v.Kind == CellKind.Number).Select(v => v.Number));
                    }
                    if (quiet) State();
                }
                void State()
                {
                    ProjectFileRead ours;
                    lock (disk.Gate) ours = disk.Ours;
                    if (ours == null) return;
                    bool same = SaveJoinRandomTests.Same(Window(), ours.Tables);
                    if (project.State == ProjectState.Saved) savedSeen++;
                    Assert.True(project.State != ProjectState.Saved || same, "seed " + seed + ": Saved, and it is not.\n" + Joins.Text(Window()) + "file\n" + Joins.Text(ours.Tables));
                    Assert.True(!same || project.State == ProjectState.Saved || project.Questions.Count > 0 || ours.OpenQuestions != null, "seed " + seed + ": Unsaved, and it is saved.");
                }
                for (int step = 0; step < 40; step++)
                {
                    Pump();
                    if (random.Next(4) == 0) Thread.Sleep(1);
                    if (random.Next(3) == 0) saves.Add(projects.SaveAsync(project));
                    else
                    {
                        if (project.IsSaving) inFlightEdits++;
                        HashSet<double> before = Joins.Values(Window());
                        lock (numbers) SaveJoinRandomTests.Edit(project, random, numbers);
                        HashSet<double> after = Joins.Values(Window());
                        typed.UnionWith(after.Except(before));
                        hereRemoved.UnionWith(before.Except(after));
                        typed.ExceptWith(before.Except(after));
                    }
                }
                excel.Join();
                Assert.Null(excelFault);
                for (int i = 0; i < 20; i++)
                {
                    Assert.True(Task.WaitAll(saves.ToArray(), 20000), "A save does not end.");
                    ProjectNews news = project.TakeIn();
                    if (news != null) took++;
                    if (news != null) told.UnionWith(news.Notes.SelectMany(n => n.Cells).SelectMany(c => new[] { c.Here, c.There }).Where(v => v.Kind == CellKind.Number).Select(v => v.Number));
                    State();
                    if (project.State == ProjectState.Saved && saves.Last().Result.Problem == FileProblem.None) break;
                    saves.Add(projects.SaveAsync(project));
                }
                lock (faults) Assert.True(faults.Count == 0, "seed " + seed + ": " + string.Join("\n", faults));
                lock (pool.Logged) Assert.True(pool.Logged.Count == 0, "seed " + seed + ": " + string.Join("\n", pool.Logged));
                Assert.True(SaveJoinRandomTests.Same(Window(), disk.Now[path].Tables) && project.State == ProjectState.Saved, "seed " + seed + " not one");
                HashSet<double> end = Joins.Values(disk.Now[path].Tables);
                List<double> lost = typed.Union(excelTyped).Except(end).Except(told).Except(excelRemoved).Except(hereRemoved).ToList();
                Assert.True(lost.Count == 0, "seed " + seed + " lost " + string.Join(",", lost));
                changed += disk.Changed;
                projects.Dispose();
            }
            Assert.True(took > 0 && changed > 0 && savedSeen > 0 && inFlightEdits > 0, "too little happened: took in " + took + ", overtaken " + changed + ", Saved seen " + savedSeen + ", edits " + inFlightEdits);
        }
    }
}
