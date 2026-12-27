using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.project.file;
using Xunit;

namespace Project.File.Tests
{
    /// <summary>The list of projects on the real disk: made, saved, closed, opened, changed and saved again, with no Excel (#1956, task 6).</summary>
    public sealed class ProjectFilesTests : IDisposable, IValidationScheduler, IContentHasher, IModuleLog, IProduct
    {
        private readonly string _folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "mbi-projects-" + Guid.NewGuid().ToString("N"))).FullName;
        private readonly Projects _projects;

        public ProjectFilesTests()
        {
            _projects = new Projects(new IProduct[] { this }, new ProjectFiles(), this, this, this, () => DateTimeOffset.Now, TimeSpan.Zero);
        }

        [Fact]
        public async Task A_project_is_made_saved_closed_opened_and_saved_again()
        {
            string path = Path.Combine(_folder, "Tower A.xlsx");
            OpenProject project = _projects.New(this);
            Add(project, "K1", 10.25);
            ProjectFileSaved saved = await _projects.SaveAsAsync(project, path, false);
            Assert.Equal((FileProblem.None, null, null), (saved.Problem, saved.Reason, saved.Left));
            Assert.Equal((ProjectState.Saved, "Tower A"), (project.State, project.Name));
            Add(project, "K2", 11);
            Assert.Equal(FileProblem.None, (await _projects.SaveAsync(project)).Problem);
            _projects.Close(project);

            // Any way to write its path is the same file.
            project = (await _projects.OpenAsync(Path.Combine(_folder, "Sub", "..", "tower a.xlsx"))).Project;
            Assert.Equal("K1 10.25, K2 11", Piles(project));
            Assert.Equal((ProjectState.Saved, false), (project.State, project.HasUnsavedWork));
            Assert.Equal((project, true), ((await _projects.OpenAsync(path)).Project, (await _projects.OpenAsync(path)).WasOpen));
            Assert.Equal(75, project.Edits.Current.Tables["settings"].Rows.Single()["Cover"].Number);

            // Another program changes the file: the save joins the two, and the window takes in what came.
            using (var other = new Projects(new IProduct[] { this }, new ProjectFiles(), this, this, this, () => DateTimeOffset.Now, TimeSpan.Zero))
            {
                OpenProject theirs = (await other.OpenAsync(path)).Project;
                Add(theirs, "K3", 12);
                Assert.Equal(FileProblem.None, (await other.SaveAsync(theirs)).Problem);
            }
            Add(project, "K4", 13);
            Assert.Equal(FileProblem.None, (await _projects.SaveAsync(project)).Problem);
            Assert.Equal(("K1 10.25, K2 11, K4 13", ProjectState.Saved), (Piles(project), project.State));
            ProjectNews news = project.TakeIn();
            Assert.Equal(("K1 10.25, K2 11, K3 12, K4 13", ProjectState.Saved), (Piles(project), project.State));
            Assert.Equal(("piles", 1, 0), (news.Arrivals.Single().TableId, news.Arrivals.Single().Added, news.Notes.Count));
            using (var other = new Projects(new IProduct[] { this }, new ProjectFiles(), this, this, this, () => DateTimeOffset.Now, TimeSpan.Zero))
                Assert.Equal("K1 10.25, K2 11, K3 12, K4 13", Piles((await other.OpenAsync(path)).Project));

            // One file, and nothing of the save's own beside it. Its name has the letters it was opened by (#2088).
            Assert.Equal("Tower A.xlsx", Path.GetFileName(Directory.GetFiles(_folder).Single()), ignoreCase: true);
        }

        // The program ends without a word, twice. In between another one saves the file.
        [Fact]
        public async Task Unsaved_work_comes_back_and_its_save_joins_a_file_that_changed_meanwhile()
        {
            string path = Path.Combine(_folder, "Tower A.xlsx"), copies = Path.Combine(_folder, "Unsaved");
            Projects With(RecoveryFolder folder) => new Projects(new IProduct[] { this }, new ProjectFiles(), this, this, this, () => DateTimeOffset.Now, TimeSpan.Zero, folder);
            using (var folder = new RecoveryFolder(copies, this))
            using (Projects first = With(folder))
            {
                OpenProject project = first.New(this);
                Add(project, "K1", 10.25);
                Assert.Equal(FileProblem.None, (await first.SaveAsAsync(project, path, false)).Problem);
                Add(project, "K2", 11);
                await first.KeepUnsavedAsync();
            }
            OpenProject theirs = (await _projects.OpenAsync(path)).Project;
            Add(theirs, "K3", 12);
            Assert.Equal(FileProblem.None, (await _projects.SaveAsync(theirs)).Problem);

            using (var folder = new RecoveryFolder(copies, this))
            using (Projects second = With(folder))
            {
                OpenProject back = (await second.BringBackAsync()).Single();
                Assert.Equal(("K1 10.25, K2 11", "Tower A", ProjectState.UnsavedChanges), (Piles(back), back.Name, back.State));
                Add(back, "K4", 13);
                await second.KeepUnsavedAsync();
            }
            using (var folder = new RecoveryFolder(copies, this))
            using (Projects third = With(folder))
            {
                OpenProject back = (await third.BringBackAsync()).Single();
                Assert.Equal(FileProblem.None, (await third.SaveAsync(back)).Problem);
                back.TakeIn();
                Assert.Equal(("K1 10.25, K3 12, K2 11, K4 13", ProjectState.Saved), (Piles(back), back.State));
                await third.KeepUnsavedAsync();
                Assert.Empty(Directory.GetFiles(copies, "*.copy", SearchOption.AllDirectories));
            }
            // Nothing is left in it.
            Directory.Delete(copies);
        }

        [Fact]
        public async Task The_results_are_in_the_file_under_its_own_name()
        {
            _counts = true;
            string path = Path.Combine(_folder, "Tower A.xlsx");
            OpenProject project = _projects.New(this);
            Add(project, "K1", 10);
            ProjectFileSaved saved = await _projects.SaveAsAsync(project, path, false);
            Assert.Equal((FileProblem.None, null, null), (saved.Problem, saved.Reason, saved.ResultsReason));

            using (var zip = new ZipArchive(System.IO.File.OpenRead(path)))
            {
                string text = string.Concat(zip.Entries.Select(e => { using (var reader = new StreamReader(e.Open())) return reader.ReadToEnd(); }));
                Assert.Contains("DuctX_Count", text);
                Assert.Contains("Tower A", text);
                Assert.DoesNotContain("Project 1", text);
            }
            Assert.Equal(FileProblem.None, (await _projects.SaveAsync(project)).Problem);
        }

        [Fact]
        public async Task A_newer_versions_file_is_never_saved_over()
        {
            string path = Path.Combine(_folder, "Tower A.xlsx");
            ProjectFormat newer = Book.Format(9);
            System.IO.File.WriteAllBytes(path, ProjectFileWriter.Write(newer, new ProjectFileContent(newer.Tables.Select(newer.Starting).ToList())));
            byte[] before = System.IO.File.ReadAllBytes(path);
            OpenProject project = (await _projects.OpenAsync(path)).Project;
            Assert.NotNull(project.ReadOnlyReason);

            Assert.Equal(FileProblem.NewerVersion, (await _projects.SaveAsync(project)).Problem);
            Assert.Equal(FileProblem.NewerVersion, (await _projects.SaveAsAsync(project, path, true)).Problem);
            Assert.Equal(before, System.IO.File.ReadAllBytes(path));

            Assert.Equal(FileProblem.None, (await _projects.SaveAsAsync(project, Path.Combine(_folder, "Tower B.xlsx"), false)).Problem);
            Add(project, "K1", 10);
            Assert.Equal((null, "Tower B", ProjectState.UnsavedChanges), (project.ReadOnlyReason, project.Name, project.State));
        }

        [Fact]
        public async Task A_file_that_is_no_project_says_why()
        {
            string path = Path.Combine(_folder, "Notes.xlsx");
            ProjectOpened gone = await _projects.OpenAsync(path);
            Assert.Equal((FileProblem.FileGone, "'Notes.xlsx' is not there any more. It was moved, renamed or deleted."), (gone.Problem, gone.Reason));

            System.IO.File.WriteAllText(path, "not a workbook");
            Assert.Equal(FileProblem.NotReadable, (await _projects.OpenAsync(path)).Problem);

            // A sound workbook of another product.
            var walls = new ProjectFormat("WallX", 1, new[] { new TableSchema("walls", "WallX_Walls", new[] { "Mark" }, new[] { new ColumnSpec("Mark", ColumnType.Text, required: true) }, new TableSheetLayout("Walls")) });
            System.IO.File.WriteAllBytes(path, ProjectFileWriter.Write(walls, new ProjectFileContent(walls.Tables.Select(walls.Starting).ToList())));
            ProjectOpened others = await _projects.OpenAsync(path);
            Assert.Equal((FileProblem.NoTables, "This workbook holds no DuctX project."), (others.Problem, others.Reason));
            Assert.Empty(_projects.All);
        }

        [Theory]
        [InlineData("Tower A.xlsx")]
        [InlineData(@"C:Tower A.xlsx")]
        [InlineData(@"C:\Jobs\")]
        [InlineData("https://d.docs.live.net/1/Tower A.xlsx")]
        [InlineData(@"C:\Jobs\Tower*.xlsx")]
        public void What_is_no_file_with_its_whole_path_is_refused(string path) => Assert.Throws<ArgumentException>(() => new ProjectFiles().WholePath(path));

        [Fact]
        public void A_path_longer_than_Windows_takes_is_left_for_the_save_to_say()
        {
            string path = Path.Combine(_folder, new string('n', 240), "Tower A.xlsx");
            Assert.Equal(path, new ProjectFiles().WholePath(path));
        }

        [Fact]
        public async Task A_version_of_a_file_kept_elsewhere_is_refused()
        {
            var store = new ProjectFileStore(Format);
            var content = new ProjectFileContent(Format.Tables.Select(Format.Starting).ToList());
            await Assert.ThrowsAsync<ArgumentException>(() => store.SaveAsync(Path.Combine(_folder, "Tower A.xlsx"), content, new Elsewhere()));
            Assert.Empty(Directory.GetFiles(_folder));
        }

        private sealed class Elsewhere : FileVersion
        {
            internal Elsewhere() : base(new Book().Read()) { }
        }

        private static void Add(OpenProject project, string mark, double length)
        {
            var batch = new EditBatch("Add a pile").InsertRow("piles", project.Edits.Current.Tables["piles"].BodyRowCount,
                new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText(mark), ["Length"] = CellValue.FromNumber(length) });
            Assert.Equal(EditStatus.Written, project.Edits.Submit(batch).Status);
        }

        private static string Piles(OpenProject project) => string.Join(", ", project.Edits.Current.Tables["piles"].Rows.Select(r => r.Key + " " + r["Length"].Number.ToString(System.Globalization.CultureInfo.InvariantCulture)));

        public void Dispose()
        {
            _projects.Dispose();
            foreach (string file in Directory.GetFiles(_folder)) System.IO.File.Delete(file);
            Directory.Delete(_folder);
        }

        // The product: the piles and settings of the file's own tests, and the number of piles where a test asks for a result.
        private bool _counts;

        public string Id => "ductx";
        public string Name => "DuctX";
        public string Glyph => "wind";
        public string ResultsName => null;
        public ProjectFormat Format { get; } = Book.Format();
        public string SectionOf(string tableId) => null;
        public IProductProject Open(IProject project, IModuleLog log) => new Opened(this, project);

        private sealed class Opened : IProductProject
        {
            private readonly ProjectFilesTests _product;
            private readonly IProject _project;

            internal Opened(ProjectFilesTests product, IProject project)
            {
                _product = product;
                _project = project;
            }

            public Task<FindingSet> ValidateAsync(WorkbookSnapshot snapshot, CancellationToken cancellation) => Task.FromResult(new FindingSet(new Finding[0], 1, null));

            public string Calculate()
            {
                if (!_product._counts) return null;
                var table = new ResultTable("DuctX_Count", new[] { new ResultColumn("Piles", ResultColumnKind.Number, "0") }, new[] { new[] { CellValue.FromNumber(_project.Edits.Current.Tables["piles"].Rows.Count) } });
                _project.WriteResults(new ResultSheetSet(new ResultStamp("DuctX", DateTimeOffset.Now, "1.0.0.0", 1, _project.Name, "Made up."), new[] { new ResultSheet("Count", new[] { new ResultBlock("Count", null, table) }) }),
                    _project.Edits.Current.Fingerprint);
                return null;
            }

            public void Dispose() { }
        }

        private sealed class Never : IDisposable
        {
            public void Dispose() { }
        }

        IDisposable IValidationScheduler.After(TimeSpan delay, Action action) => new Never();
        Task<T> IValidationScheduler.Background<T>(Func<Task<T>> work) => Task.Run(work);

        string IContentHasher.Sha256Hex(string text)
        {
            using (SHA256 sha = SHA256.Create()) return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(text)).Select(b => b.ToString("x2")));
        }

        void IModuleLog.Info(string message) { }
        void IModuleLog.Warning(string message) { }
        void IModuleLog.Error(string message, Exception exception) => throw new InvalidOperationException(message, exception);
    }
}
