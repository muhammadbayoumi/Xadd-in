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
    /// <summary>A made-up product: pile types, piles that name one, settings that start with a row, and one result table.</summary>
    internal sealed class PileX : IProduct
    {
        internal static readonly TableSchema Types = new TableSchema("types", "PileX_Types", new[] { "Type" }, new[]
        {
            new ColumnSpec("Type", ColumnType.Text, required: true), new ColumnSpec("Diameter", ColumnType.Number, required: false),
        }, new TableSheetLayout("Types"));

        internal static readonly TableSchema Piles = new TableSchema("piles", "PileX_Piles", new[] { "Mark" }, new[]
        {
            new ColumnSpec("Mark", ColumnType.Text, required: true), new ColumnSpec("Type", ColumnType.Text, required: true),
        }, new TableSheetLayout("Piles"));

        internal static readonly TableSchema Settings = new TableSchema("settings", "PileX_Settings", new string[0], new[] { new ColumnSpec("Cover", ColumnType.Number, required: false) },
            new TableSheetLayout("Settings"));

        internal static readonly TableSchema Count = new TableSchema("count", "PileX_Count", new[] { "Type" }, new[]
        {
            new ColumnSpec("Type", ColumnType.Text, required: true), new ColumnSpec("Piles", ColumnType.Integer, required: true),
        }, new TableSheetLayout("Count"));

        internal PileX(string name = "PileX", bool keepsFiles = true, ProjectFormat format = null)
        {
            Name = name;
            Format = !keepsFiles ? null : format ?? new ProjectFormat(name, 1, new[] { Types, Piles, Settings },
                new Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, CellValue>>> { ["settings"] = new[] { new Dictionary<string, CellValue> { ["Cover"] = CellValue.FromNumber(75) } } });
        }

        public string Id => Name.ToLowerInvariant();
        public string Name { get; }
        public string Glyph => "pile";
        public string ResultsName => "the count";
        public ProjectFormat Format { get; }
        public string SectionOf(string tableId) => tableId + "-page";

        /// <summary>What a calculation does in place of counting the piles; null to count them.</summary>
        internal Func<IProject, string> Calculating;

        internal readonly List<Opened> All = new List<Opened>();

        /// <summary>What happens the next time it opens a project, once.</summary>
        internal Action Opening;

        public IProductProject Open(IProject project, IModuleLog log)
        {
            Action opening = Opening;
            Opening = null;
            opening?.Invoke();
            var opened = new Opened(this, project);
            All.Add(opened);
            return opened;
        }

        internal sealed class Opened : IProductProject
        {
            private readonly PileX _product;
            private readonly IProject _project;

            internal Opened(PileX product, IProject project)
            {
                _product = product;
                _project = project;
            }

            internal int Calculated;
            internal bool Disposed;

            public Task<FindingSet> ValidateAsync(WorkbookSnapshot snapshot, CancellationToken cancellation) => Task.FromResult(new FindingSet(new Finding[0], 1, null));

            public string Calculate()
            {
                Calculated++;
                if (_product.Calculating != null) return _product.Calculating(_project);
                Give(_project, _project.Edits.Current.Tables["piles"].Rows.Count);
                return null;
            }

            public void Dispose() => Disposed = true;
        }

        internal static ResultSheetsWrite Give(IProject project, int piles) => project.WriteResults(
            new ResultSheetSet(new ResultStamp("PileX", new DateTimeOffset(2026, 12, 26, 9, 0, 0, TimeSpan.Zero), "1.0.0.0", 1, project.Name, "Made up."), new[]
            {
                new ResultSheet("Count", new[]
                {
                    new ResultBlock("Count", null, new ResultTable("PileX_Count", new[] { new ResultColumn("Type", ResultColumnKind.Text), new ResultColumn("Piles", ResultColumnKind.Number, "0") },
                        new[] { new[] { CellValue.FromText("All"), CellValue.FromNumber(piles) } }, new[] { CellValue.FromText("Total"), CellValue.FromNumber(piles) })),
                }),
            }), project.Edits.Current.Fingerprint);
    }

    /// <summary>Files in memory. A save or an opening can be held, refused, or made to throw.</summary>
    internal sealed class MadeUpFiles : IProjectFiles
    {
        internal sealed class Version : FileVersion
        {
            internal Version(ProjectFileRead content, int number) : base(content) => Number = number;

            internal readonly int Number;
        }

        internal readonly Dictionary<string, ProjectFileRead> Files = new Dictionary<string, ProjectFileRead>(StringComparer.OrdinalIgnoreCase);
        internal readonly Dictionary<string, string> ProductOf = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        internal readonly List<(string Path, ProjectFileContent Content, FileVersion Version, bool Over)> Saves = new List<(string, ProjectFileContent, FileVersion, bool)>();
        internal readonly List<string> Openings = new List<string>();

        /// <summary>The thread of the last opening.</summary>
        internal int OpenedOn;
        internal readonly Queue<TaskCompletionSource<ProjectFileSaved>> HeldSaves = new Queue<TaskCompletionSource<ProjectFileSaved>>();
        internal TaskCompletionSource<bool> HeldOpening;
        internal bool Holds;
        internal ProjectFileSaved Refusal;
        internal Exception Throws;
        internal string Left;
        internal FileProblem OpeningProblem;

        /// <summary>Called as each save begins to write, such as for another program to save at that moment.</summary>
        internal Action Saving;
        private int _versions;

        public string WholePath(string path) => path.Contains(":\\") || path.StartsWith("\\\\", StringComparison.Ordinal) ? path.Replace("\\.\\", "\\") : throw new ArgumentException("whole path", nameof(path));

        public async Task<ProjectFileOpened> OpenAsync(ProjectFormat format, string path)
        {
            Openings.Add(format.Product + " " + path);
            OpenedOn = Thread.CurrentThread.ManagedThreadId;
            if (HeldOpening != null) await HeldOpening.Task.ConfigureAwait(false);
            if (Throws != null) throw Throws;
            if (OpeningProblem != FileProblem.None) return new ProjectFileOpened(OpeningProblem, "It cannot be read.", null);
            if (!Files.TryGetValue(path, out ProjectFileRead read)) return new ProjectFileOpened(FileProblem.FileGone, "It is gone.", null);
            if (ProductOf.TryGetValue(path, out string product) && product != format.Product) return new ProjectFileOpened(FileProblem.NoTables, "This workbook holds no " + format.Product + " project.", null);
            return new ProjectFileOpened(FileProblem.None, null, new Version(read, ++_versions));
        }

        public async Task<ProjectFileSaved> SaveAsync(ProjectFormat format, string path, ProjectFileContent content, FileVersion version, bool over)
        {
            Saves.Add((path, content, version, over));
            if (Holds)
            {
                var held = new TaskCompletionSource<ProjectFileSaved>();
                HeldSaves.Enqueue(held);
                ProjectFileSaved answer = await held.Task.ConfigureAwait(false);
                if (answer != null) return answer;
            }
            Saving?.Invoke();
            if (Throws != null) throw Throws;
            if (Refusal != null) return Refusal;

            // Another program saved it: what it holds is not what the project knows.
            if (version != null && Files.TryGetValue(path, out ProjectFileRead now) && !ReferenceEquals(now, version.Content))
                return new ProjectFileSaved(FileProblem.Changed, "Another program changed it.", null, null, Left);
            Files[path] = ProjectFileRead.Of(content.Tables, new string[0], new UnreadCell[0], null, content.OpenQuestions, content.Date1904, projectData: content.ProjectData);
            return new ProjectFileSaved(FileProblem.None, null, new Version(Files[path], ++_versions), null, null);
        }

        internal void Put(string path, string[] types = null, string readOnly = null, string questions = null, string product = null, params string[] piles)
        {
            Files[path] = ProjectFileRead.Of(new[]
            {
                new TableContent("types", "PileX_Types", 4, new[] { "Type", "Diameter", "Mine" }, (types ?? new[] { "P1", "P2" }).Select((t, i) => new[] { CellValue.FromText(t), CellValue.FromNumber(600 + i), CellValue.FromText("kept") })),
                new TableContent("piles", "PileX_Piles", 4, new[] { "Mark", "Type" }, piles.Select(p => new[] { CellValue.FromText(p), CellValue.FromText("P1") })),
                new TableContent("settings", "PileX_Settings", 4, new[] { "Cover" }, new[] { new[] { CellValue.FromNumber(50) } }),
            }, new string[0], new UnreadCell[0], readOnly, questions, true);
            if (product != null) ProductOf[path] = product;
        }
    }

    /// <summary>Copies of unsaved work in memory. The program that kept them can end, and another one take them over.</summary>
    internal sealed class MadeUpCopies : IRecoveryCopies
    {
        internal readonly Dictionary<string, RecoveryCopy> Kept = new Dictionary<string, RecoveryCopy>(StringComparer.Ordinal);
        internal string Refusal;
        internal Exception Throws;
        internal int Keeps, Forgets;

        /// <summary>How many copies were begun, written by now or not.</summary>
        internal int Begun => Volatile.Read(ref _begun);
        private int _begun;

        /// <summary>What the next calls wait for, such as a disk that is slow.</summary>
        internal Task Slow = Task.CompletedTask;
        private readonly HashSet<string> _owned = new HashSet<string>(StringComparer.Ordinal);

        internal void ProgramEnds() => _owned.Clear();

        public async Task<string> KeepAsync(string id, RecoveryCopy copy)
        {
            Interlocked.Increment(ref _begun);
            await Slow.ConfigureAwait(false);
            if (Throws != null) throw Throws;
            if (Refusal != null) return Refusal;
            Keeps++;
            _owned.Add(id);
            Kept[id] = copy;
            return null;
        }

        public async Task<string> ForgetAsync(string id)
        {
            await Slow.ConfigureAwait(false);
            Forgets++;
            if (Refusal == null) Kept.Remove(id);
            return Refusal;
        }

        public async Task<IReadOnlyList<KeyValuePair<string, RecoveryCopy>>> TakeOverAsync()
        {
            await Slow.ConfigureAwait(false);
            if (Throws != null) throw Throws;
            List<KeyValuePair<string, RecoveryCopy>> found = Kept.Where(k => _owned.Add(k.Key)).OrderByDescending(k => k.Value.KeptAt).ToList();
            return found;
        }
    }

    /// <summary>A list of projects with nothing real around it: work in the background runs where it is asked, and a wait ends when a test says.</summary>
    internal sealed class Rig : IValidationScheduler, IModuleLog
    {
        internal readonly PileX PileX = new PileX();
        internal readonly MadeUpFiles Files;
        internal readonly MadeUpCopies Copies;

        /// <summary>The waits for a copy of unsaved work; <see cref="Waits"/> holds the others.</summary>
        internal readonly List<Action> CopyWaits = new List<Action>();
        internal readonly List<Action> Waits = new List<Action>();
        internal readonly List<string> Logged = new List<string>();
        internal readonly mbi.platform.projects.Projects Projects;
        internal DateTimeOffset Now = new DateTimeOffset(2026, 12, 26, 9, 15, 0, TimeSpan.Zero);
        internal int Told;

        internal Rig(params IProduct[] products) : this(null, products)
        {
        }

        // before: a program that ended, whose files and copies this one finds.
        internal Rig(Rig before, params IProduct[] products)
        {
            Files = before?.Files ?? new MadeUpFiles();
            Copies = before?.Copies ?? new MadeUpCopies();
            Copies.ProgramEnds();
            if (before != null) Now = before.Now;
            Projects = new mbi.platform.projects.Projects(products.Length == 0 ? new IProduct[] { PileX } : products, Files, Sha256Hasher.Instance, this, this, () => Now, TimeSpan.FromMilliseconds(300), Copies);
            Projects.Changed += () => Told++;
            Projects.Wait = (delay, action) =>
            {
                Assert.Equal(RecoveryKeeper.Wait, delay);
                CopyWaits.Add(action);
                return new CopyWait { Ends = () => CopyWaits.Remove(action) };
            };
        }

        internal const string TowerA = @"C:\Jobs\Tower A.xlsx", Ramp = @"C:\Jobs\Ramp.xlsx";

        /// <summary>Opens a file of two types, P1 and P2, and no pile.</summary>
        internal OpenProject Opened(string path = TowerA)
        {
            if (!Files.Files.ContainsKey(path)) Files.Put(path);
            ProjectOpened opened = Projects.OpenAsync(path).Result;
            Told = 0;
            return opened.Project;
        }

        public IDisposable After(TimeSpan delay, Action action)
        {
            Waits.Add(action);
            return new Nothing();
        }

        /// <summary>Two seconds pass.</summary>
        internal void CopyTimePasses()
        {
            foreach (Action wait in CopyWaits.ToList()) wait();
        }

        private sealed class CopyWait : IDisposable
        {
            internal Action Ends;
            public void Dispose() => Ends();
        }

        /// <summary>How much was handed to a background thread.</summary>
        internal int Backgrounds;

        public Task<T> Background<T>(Func<Task<T>> work)
        {
            Interlocked.Increment(ref Backgrounds);
            return IsThreaded ? Task.Run(work) : work();
        }

        /// <summary>Whether that is another thread indeed.</summary>
        internal bool IsThreaded;

        void IModuleLog.Info(string message) => Logged.Add(message);
        void IModuleLog.Warning(string message) => Logged.Add(message);
        void IModuleLog.Error(string message, Exception exception) => Logged.Add(message + " " + exception.Message);

        private sealed class Nothing : IDisposable
        {
            public void Dispose() { }
        }
    }

    /// <summary>What a user does in the window's tables.</summary>
    internal static class Edits
    {
        internal static RowRef Row(this OpenProject project, string tableId, string key)
        {
            RowSnapshot row = project.Edits.Current.Tables[tableId].Rows.Single(r => r.Key == key);
            return new RowRef(row.Key, row.SheetRow);
        }

        internal static void Do(this OpenProject project, Action<EditBatch> gesture)
        {
            var batch = new EditBatch("A gesture");
            gesture(batch);
            EditTicket ticket = project.Edits.Submit(batch);
            if (ticket.Status != EditStatus.Written) throw new InvalidOperationException(ticket.Refusal + ": " + ticket.Detail);
        }

        internal static void Set(this OpenProject project, string tableId, string key, string header, object value) =>
            project.Do(b => b.Set(tableId, project.Row(tableId, key), header, value is string text ? CellValue.FromText(text) : value == null ? CellValue.Empty : CellValue.FromNumber(Convert.ToDouble(value))));

        internal static void Rename(this OpenProject project, string from, string to, string tableId = "types") =>
            project.Set(tableId, from, tableId == "types" ? "Type" : "Mark", to);

        internal static void Add(this OpenProject project, string type, double diameter = 900) =>
            project.Do(b => b.InsertRow("types", project.Edits.Current.Tables["types"].BodyRowCount, new Dictionary<string, CellValue> { ["Type"] = CellValue.FromText(type), ["Diameter"] = CellValue.FromNumber(diameter) }));

        internal static void Delete(this OpenProject project, string type) => project.Do(b => b.DeleteRow("types", project.Row("types", type)));

        internal static string Types(this OpenProject project) => string.Join(",", project.Edits.Current.Tables["types"].Rows.Select(r => r.Key));

        internal static string Types(this ProjectFileContent content) => string.Join(",", content.Tables.Single(t => t.TableId == "types").Rows.Select(r => r[0].Text));

        internal static string Renames(this OpenProject project, string tableId = "types") =>
            string.Join(",", project.RenamedSinceFile(tableId).OrderBy(r => r.Key, StringComparer.Ordinal).Select(r => r.Key + ">" + r.Value));
    }
}
