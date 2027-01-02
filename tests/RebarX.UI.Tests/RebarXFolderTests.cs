using System;
using mbi.platform;
using mbi.platform.projects;
using mbi.platform.modules;
using mbi.project.file;
using mbi.window.core;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.editing;
using mbi.platform.files;
using mbi.platform.hosting;
using mbi.rebarx.core;
using mbi.rebarx.pages;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using Xunit;
using Target = System.Collections.Generic.KeyValuePair<string, System.Action<System.IO.Stream>>;

namespace RebarX.UI.Tests
{
    /// <summary>The files of one frozen read, before any destination is changed.</summary>
    public class RebarXFolderTests : IDisposable
    {
        private readonly string folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;

        /// <summary>Use the same font as the preview.</summary>
        public RebarXFolderTests(Xunit.Abstractions.ITestOutputHelper output)
        {
            log = output;
            SheetFont.From(SheetFontFile.Read);
        }

        private readonly Xunit.Abstractions.ITestOutputHelper log;


        internal sealed class QueueUi : IShellDispatcher
        {
            private readonly int _thread = Environment.CurrentManagedThreadId;
            private readonly ConcurrentQueue<Action> _calls = new ConcurrentQueue<Action>();
            public bool IsUiThread => _thread == Environment.CurrentManagedThreadId;
            public void Post(Action run) => _calls.Enqueue(run);
            internal void Finish(Task task)
            {
                Assert.True(task.Wait(TimeSpan.FromSeconds(60)), "The task finished without waiting for the window");
                Pump();
            }
            internal T Finish<T>(Task<T> task)
            {
                Finish((Task)task);
                return task.GetAwaiter().GetResult();
            }
            internal void Pump()
            {
                while (_calls.TryDequeue(out var action)) action();
            }
        }

        private sealed class Host : IModuleHost
        {
            public IModuleLog Log { get; set; }
            public IDialogs Dialogs { get; set; }
            public IUiDispatcher Ui { get; set; }
            public IShell Shell => null;
            public CancellationToken ShutdownToken => default;
            public Version HostVersion => new Version(1, 0);
            public bool TryGetService<T>(out T service) where T : class
            {
                service = new object[] { new Hash(), new ResultWorkbook(), new RebarXExportTests.Pool() }.OfType<T>().FirstOrDefault();
                return service != null;
            }
        }

        private sealed class Reader : ITableReader
        {
            public ReadResult Read(TableSchema schema) => RebarXTables.All.Contains(schema)
                ? ReadResult.Of(Example.Table(schema.TableId)) : ReadResult.Fail(WriteOutcome.Missing, null);
        }

        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public void PressWithoutMessageLoop(bool web, bool basic) => DrawingTabTests.OnSta(() =>
        {
            var ui = new QueueUi();
            var dialogs = new RebarXExportTests.Dialogs { Folder = Directory.CreateDirectory(Path.Combine(folder, "Out")).FullName };
            var context = new EditingContext(null) { Window = ui, Dialogs = dialogs, Scheduler = new RebarXExportTests.Pool() };
            using var native = new RebarXContent(context, new Reader(), hasher: new Hash(), results: new ResultWorkbook());
            var services = new NoHost();
            var product = new RebarXModule();
            product.Initialize(new Host { Ui = ui, Dialogs = dialogs, Log = context });
            using var projects = new Projects(new[] { product.Product }, new ProjectFiles(), new Hash(),
                services, services, () => DateTimeOffset.Now, TimeSpan.Zero);
            var path = Path.Combine(folder, "Bridge.xlsx");
            using (var from = GetType().Assembly.GetManifestResourceStream("Cases/01-simple-pile.xlsx"))
            using (var to = File.Create(path)) from.CopyTo(to);
            var project = projects.OpenAsync(path).Result.Project;
            using var pages = product.CreatePages(project, project.Work);
            pages.Opened("drawing");
            _ = pages.Body("drawing");
            WindowContent Current() => web ? pages.Content : native.Content;
            bool wrong = false, progress = false, asked = false, finished = false;
            void Draw()
            {
                wrong |= !ui.IsUiThread;
                progress |= Current().StatusItems.Any(i => i.Text.EndsWith(" files"));
                finished |= Current().Status("rebarx.saved") != null;
            }
            context.Redrawn = Draw;
            pages.ContentChanged += Draw;
            pages.StatusChanged += Draw;
            dialogs.Replace = () => { wrong |= !ui.IsUiThread; asked = true; return true; };
            void Press()
            {
                var action = Current().Page(web ? "drawing" : RebarXContent.PilesPage).Export;
                SynchronizationContext.SetSynchronizationContext(basic ? new SynchronizationContext() : null);
                Assert.True(new ButtonSlot(ButtonScope.Fixed, action.Id, null, action.Action).Press());
                var clock = Stopwatch.StartNew();
                do { ui.Pump(); Thread.Sleep(1); } while (Current().Status("rebarx.stop") != null && clock.Elapsed.TotalSeconds < 45);
                Assert.Null(Current().Status("rebarx.stop"));
            }
            Press();
            Assert.Empty(dialogs.Errors);
            int count = Directory.GetFiles(dialogs.Folder).Length;
            Assert.True(count > 0);
            Assert.Equal(SheetExport.Saved(count, "Out"), Current().Status("rebarx.saved").Text);
            Press();
            Assert.True(asked);
            Assert.True(progress);
            Assert.True(finished);
            Assert.False(wrong);
            dialogs.Replace = () => false;
            Press();
            Assert.Equal("Nothing was exported. The files in Out are unchanged.", Current().Status("rebarx.saved").Text);
            dialogs.Replace = () => { Current().Status("rebarx.stop").Place.Press(); return true; };
            Press();
            Assert.Equal("Nothing was exported. The files in Out are unchanged.", Current().Status("rebarx.saved").Text);
            dialogs.Replace = () => true;
            Press();
            Assert.Equal(SheetExport.Saved(count, "Out"), Current().Status("rebarx.saved").Text);
        });

        // A sheet looks up the fit for its mark as it composes, even with the project's numbers already cached.
        private sealed class FitLookup : IEqualityComparer<string>
        {
            internal Action<string> Lookup;
            public bool Equals(string x, string y) => PileMarks.Comparer.Equals(x, y);
            public int GetHashCode(string mark)
            {
                Lookup?.Invoke(mark);
                return PileMarks.Comparer.GetHashCode(mark);
            }

            internal FitLookup(ProjectSheets numbers)
            {
                var field = typeof(ProjectSheets).GetField("_fits", BindingFlags.Instance | BindingFlags.NonPublic);
                var fits = (Dictionary<string, RebarXListsSheet>)field.GetValue(numbers);
                field.SetValue(numbers, new Dictionary<string, RebarXListsSheet>(fits, this));
            }
        }

        [Theory]
        [InlineData("pdf", "save")]
        [InlineData("cad", "save")]
        [InlineData("cad", "stop")]
        [InlineData("pdf", "close")]
        [InlineData("pdf", "late")]
        [InlineData("cad", "retry")]
        public void SaveFromPageWithoutContext(string format, string end) => DrawingTabTests.OnSta(() =>
        {
            var ui = new QueueUi();
            var dialogs = new RebarXExportTests.Dialogs();
            var log = new EditingContext(null);
            var module = new RebarXModule();
            module.Initialize(new Host { Ui = ui, Dialogs = dialogs, Log = log });
            var services = new NoHost();
            using var projects = new Projects(new[] { module.Product }, new ProjectFiles(), new Hash(),
                services, services, () => DateTimeOffset.Now, TimeSpan.Zero);
            var path = Path.Combine(folder, "Bridge.xlsx");
            using (var from = GetType().Assembly.GetManifestResourceStream("Cases/12-three-types.xlsx"))
            using (var to = File.Create(path)) from.CopyTo(to);
            var project = ui.Finish(projects.OpenAsync(path)).Project;
            using var pages = (RebarXProductPages)module.CreatePages(project, project.Work);
            pages.Opened("drawing");
            var original = (mbi.window.pages.DrawingBody)pages.Body("drawing");
            var page = pages.Content.Page("drawing");
            ButtonSlot Slot(PageAction a) => new ButtonSlot(ButtonScope.Fixed, a.Id, null, a.Action);
            var button = Slot(page.Export.Alternatives.Single(a => a.Id == "rebarx.export-" + format));
            var sheets = pages.Sheets;
            int made = sheets.Made;
            var lookup = new FitLookup(sheets.Numbers);
            var composingTypes = new HashSet<string>();
            using var composing = new ManualResetEventSlim();
            using var resume = new ManualResetEventSlim();
            int worker = 0, changes = 0;
            bool wrong = false;
            void Changed() { wrong |= !ui.IsUiThread; changes++; }
            pages.ContentChanged += Changed;
            pages.StatusChanged += Changed;
            var drawError = new InvalidOperationException("no page");
            if (end == "save") pages.StatusChanged += () => throw drawError;
            dialogs.ErrorShown = Changed;
            string file = Path.Combine(folder, format == "cad" ? "Mine.dwg" : "Mine.pdf");
            string pair = Path.ChangeExtension(file, ".dxf");
            File.WriteAllText(file, "old");
            dialogs.Answer = _ =>
            {
                wrong |= !ui.IsUiThread;
                lookup.Lookup = mark =>
                {
                    if (ui.IsUiThread) return;
                    composingTypes.Add(mark);
                    if (composing.IsSet) return;
                    worker = Environment.CurrentManagedThreadId;
                    composing.Set();
                    if (!resume.Wait(TimeSpan.FromSeconds(30))) throw new TimeoutException();
                };
                return format == "cad" ? Path.ChangeExtension(file, ".DXF") : file;
            };
            using (end == "retry" ? File.Create(pair) : null)
            {
                SynchronizationContext.SetSynchronizationContext(null);
                Assert.True(button.Press());
                int before;
                try
                {
                    Assert.NotNull(button.Running);
                    Assert.True(composing.Wait(TimeSpan.FromSeconds(30)));
                    Assert.NotEqual(Environment.CurrentManagedThreadId, worker);
                    Assert.Equal(made, sheets.Made);
                    Assert.Equal("old", File.ReadAllText(file));
                    Assert.Equal("Preparing files…", pages.Content.Status("rebarx.progress").Text);
                    var stop = pages.Content.Status("rebarx.stop");
                    Assert.Equal("Stop", stop.Text);
                    before = changes;
                    Assert.False(Slot(page.Export).Press());
                    Assert.All(page.Export.Alternatives, a => Assert.False(Slot(a).Press()));
                    Assert.Single(dialogs.Asked);
                    Assert.Equal(before, changes);
                    if (end == "stop") Assert.True(stop.Place.Press());
                    if (end == "close") pages.Dispose();
                    if (end == "late")
                    {
                        var row = project.Edits.Current.Tables[PileTables.Settings].Rows.Single();
                        var edit = new EditBatch("Project").Set(PileTables.Settings, new RowRef(row.Key, row.SheetRow),
                            RebarXTables.HeaderOf(PileTables.Settings, RebarXTables.ProjectName), CellValue.FromText("Changed"));
                        Assert.Equal(EditStatus.Written, project.Edits.Submit(edit).Status);
                        _ = pages.Body("drawing");
                        Assert.Equal("Changed", pages.Sheets.Name);
                        Assert.Same(stop, pages.Content.Status("rebarx.stop"));
                    }
                }
                finally { resume.Set(); }
                // No window callbacks run while the worker finishes writing.
                Assert.True(button.Running.Task.Wait(TimeSpan.FromSeconds(60)));
                if (end == "save")
                {
                    Assert.True(new FileInfo(file).Length > 3);
                    if (format == "cad") Assert.True(new FileInfo(pair).Length > 0);
                    Assert.Null(pages.Content.Status("rebarx.saved"));
                }
                if (end == "late")
                {
                    Assert.Equal(SheetPdf.Write(original.Shown.Sheet, SheetFont.Read(out _)), File.ReadAllBytes(file));
                    Assert.True(pages.Content.Status("rebarx.stop").Place.Press());
                }
                ui.Pump();
                Assert.Equal(made, sheets.Made);
                Assert.False(wrong);
                if (end == "close") Assert.Equal(before, changes);
                else
                {
                    Assert.Null(pages.Content.Status("rebarx.stop"));
                    Assert.Null(pages.Content.Status("rebarx.progress"));
                    Assert.Equal(ButtonState.Active, Slot(page.Export).State);
                    Assert.All(page.Export.Alternatives, a => Assert.Equal(ButtonState.Active, Slot(a).State));
                }
                if (end == "retry")
                {
                    Assert.Contains("Mine.dxf", Assert.Single(dialogs.Errors).Item2);
                    Assert.Equal("old", File.ReadAllText(file));
                    Assert.Null(pages.Content.Status("rebarx.saved"));
                }
                else Assert.Empty(dialogs.Errors);
            }
            if (end == "stop" || end == "close")
            {
                Assert.Single(composingTypes);
                Assert.Equal("old", File.ReadAllText(file));
                Assert.Equal(new[] { file, path }.OrderBy(p => p), Directory.GetFiles(folder).OrderBy(p => p));
                Assert.Null(pages.Content.Status("rebarx.saved"));
                return;
            }
            if (end == "retry")
            {
                Assert.True(button.Press());
                ui.Finish(button.Running.Task);
                Assert.Single(dialogs.Errors);
                Assert.Equal(ButtonState.Active, button.State);
            }
            Assert.Equal(sheets.Schedule.Types.Count, composingTypes.Count);
            Assert.StartsWith("Saved " + Path.GetFileName(file), pages.Content.Status("rebarx.saved").Text);
            if (end == "save") Assert.Contains(drawError, log.Errors);
            Assert.True(new FileInfo(file).Length > 3);
            if (format == "cad") Assert.True(new FileInfo(pair).Length > 0);
            Assert.False(wrong);
        });

        [Fact]
        public void ErrorThread() => DrawingTabTests.OnSta(() =>
        {
            var ui = new QueueUi();
            bool onWindow = false;
            var dialogs = new RebarXExportTests.Dialogs { Folder = Path.Combine(folder, "missing"), ErrorShown = () => onWindow = ui.IsUiThread };
            var export = new RebarXExport(dialogs, null, () => new RebarXExportTests.Pool(),
                workbook: new ResultWorkbook(), hasher: new Hash(), ui: ui);
            var task = export.Folder(Sheets(), "P1", "Bridge", false, null, default);
            var clock = Stopwatch.StartNew();
            while (!task.IsCompleted && clock.Elapsed.TotalSeconds < 45) { ui.Pump(); Thread.Sleep(1); }
            Assert.True(task.IsCompleted);
            ui.Pump();
            Assert.Null(task.GetAwaiter().GetResult());
            Assert.Contains("cannot find", Assert.Single(dialogs.Errors).Item2);
            Assert.True(onWindow);
        });

        [Fact]
        public void WorkbookFirst()
        {
            var plan = RebarXFolder.Of(Sheets(RebarXSheetsTests.Copies(3)), folder, "Bridge", null, false, default);
            var paths = plan.Files.Select(f => f.Key).ToArray();
            Assert.Same(paths, plan.Approved((_, message, __) =>
            {
                var lines = message.Split(new[] { Environment.NewLine }, StringSplitOptions.None);
                Assert.Equal("Bridge - Bar schedule.xlsx", lines[1]);
                Assert.Equal("Bridge - Drawings.pdf", lines[2]);
                Assert.Equal("Bridge - Bar schedule.pdf", lines[3]);
                return true;
            }, paths));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void OtherProjects(bool apart)
        {
            var page = Sheets(RebarXSheetsTests.Copies(2));
            foreach (bool split in new[] { true, false })
                foreach (var file in RebarXFolder.Of(page, folder, "Bridge - North", null, split, default).Files)
                    File.WriteAllText(file.Key, "other");
            var project = RebarXFolder.Of(page, folder, "Bridge", null, false, default);
            Assert.Empty(project.EarlierFiles());
            var plan = RebarXFolder.Of(page, folder, "Bridge", "P2", apart, default);
            foreach (string name in new[] { "Drawings.pdf", "Bar schedule.pdf", "Bar schedule.xlsx" })
            {
                File.WriteAllText(Path.Combine(folder, "bridge - " + name), "old");
                Assert.Contains("older P2. Export all pile types to update", plan.EarlierFiles());
                Assert.DoesNotContain("Delete", plan.EarlierFiles());
            }
            Assert.Equal("bridge - Drawings.pdf, bridge - Bar schedule.pdf and bridge - Bar schedule.xlsx hold an older P2. Export all pile types to update them.", plan.EarlierFiles());
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void AllThenSecond(bool apart)
        {
            var page = Sheets(RebarXSheetsTests.Copies(2));
            var all = RebarXFolder.Of(page, folder, "Bridge", null, apart, default);
            foreach (var file in all.Files) File.WriteAllText(file.Key, "all");
            var second = RebarXFolder.Of(page, folder, "Bridge", "P2", apart, default);
            Assert.Equal(apart
                ? "Bridge - Bar schedule.xlsx holds an older P2. Export all pile types to update it."
                : "Bridge - Drawings.pdf, Bridge - Bar schedule.pdf and Bridge - Bar schedule.xlsx hold an older P2. Export all pile types to update them.",
                second.EarlierFiles());
        }

        [Theory]
        [InlineData("p1")]
        [InlineData(" P1 ")]
        public void DuplicateMark(string other)
        {
            var row = Example.Rows()[PileTables.Types][0];
            var page = Sheets(Sheet.Read(RebarXTables.PileTypes, row, new object[] { other }.Concat(row.Skip(1)).ToArray()));
            var plan = RebarXFolder.Of(page, folder, "Bridge", null, true, default);
            // V-03 schedules only the first row and reports the repeated mark.
            Assert.Equal("P1", Assert.Single(page.Schedule.Types).Mark);
            Assert.Single(plan.Files, file => file.Value.Format == RebarXFolder.Kind.Schedule);
            Assert.Contains(plan.Files, file => file.Value.Format == RebarXFolder.Kind.Warnings);
        }

        [Fact]
        public async Task MissingDispatcher()
        {
            var dialogs = new RebarXExportTests.Dialogs { Folder = folder };
            var export = new RebarXExport(dialogs, null, () => new RebarXExportTests.Pool(),
                workbook: new ResultWorkbook(), hasher: new Hash());
            Assert.Null(await export.Folder(Sheets(), "P1", "Bridge", false, null, default));
            Assert.Equal("Background export is unavailable. Reopen the project and export again.", Assert.Single(dialogs.Errors).Item2);
        }

        [Fact]
        public void DashedMark()
        {
            var rows = Example.Rows();
            TableSnapshot Rename(TableSchema table, string key) => Sheet.Read(table, rows[key].Select(row =>
                new object[] { "P1 - North" }.Concat(row.Skip(1)).ToArray()).ToArray());
            var page = Sheets(Rename(RebarXTables.PileTypes, PileTables.Types), Rename(RebarXTables.LongitudinalZones, PileTables.Longitudinal),
                Rename(RebarXTables.SpiralZones, PileTables.Spiral), Rename(RebarXTables.RingZones, PileTables.Rings));
            File.WriteAllText(Path.Combine(folder, "Bridge - p1 - NORTH - Sheet 9.dwg"), "old");
            var text = RebarXFolder.Of(page, folder, "Bridge", null, false, default).EarlierFiles();
            Assert.Contains("p1 - NORTH", text);
            Assert.DoesNotContain("does not have", text);
        }

        [Fact]
        public void RemovedMark()
        {
            File.WriteAllText(Path.Combine(folder, "Bridge. - P7 - Sheet 3.dwg"), "old");
            string text = RebarXFolder.Of(Sheets(), folder, "Bridge.", null, false, default).EarlierFiles();
            Assert.Contains("P7", text);
            Assert.DoesNotContain("Delete", text);
        }

        private sealed class Log : mbi.platform.modules.IModuleLog
        {
            internal Exception Cause;
            internal string Text;

            /// <inheritdoc/>
            public void Info(string message) => throw new NotSupportedException();

            /// <inheritdoc/>
            public void Warning(string message) => throw new NotSupportedException();

            /// <inheritdoc/>
            public void Error(string message, Exception exception) { Text = message; Cause = exception; }
        }

        /// <summary>The user gets an action and the log gets the original exception.</summary>
        [Fact]
        public async Task UnexpectedFailure()
        {
            var dialogs = new RebarXExportTests.Dialogs { Folder = folder };
            var error = new IndexOutOfRangeException("~private.tmp");
            var logger = new Log();
            var export = new RebarXExport(dialogs, logger, () => throw error,
                workbook: new mbi.project.file.ResultWorkbook(), hasher: new Hash(), ui: new WindowThread());
            Assert.Null(await export.Folder(Sheets(), null, "Bridge", false, null, default));
            Assert.Same(error, logger.Cause);
            Assert.Contains(nameof(IndexOutOfRangeException), logger.Text);
            Assert.Equal("RebarX could not export the files. Open Log Viewer for details.", Assert.Single(dialogs.Errors).Item2);
        }

        // The window's thread. What escapes a callback posted to it ends Excel.
        internal sealed class WindowThread : mbi.platform.modules.IUiDispatcher
        {
            internal readonly ConcurrentQueue<Exception> Escaped = new ConcurrentQueue<Exception>();

            /// <inheritdoc/>
            public bool IsUiThread => true;
            public void Post(Action run)
            {
                try { run(); }
                catch (Exception error) { Escaped.Enqueue(error); }
            }
        }

        /// <summary>A progress line that cannot be drawn is logged: the files are still written, and nothing reaches Excel.</summary>
        [Fact]
        public async Task ProgressFails()
        {
            var window = new WindowThread();
            var logger = new Log();
            var error = new InvalidOperationException("no page");
            var export = new RebarXExport(new RebarXExportTests.Dialogs { Folder = folder }, logger, () => new RebarXExportTests.Pool(),
                workbook: new mbi.project.file.ResultWorkbook(), hasher: new Hash(), ui: window);
            var task = export.Folder(Sheets(), "P1", "Bridge", false, _ => throw error, default);
            Assert.True((await task).Saved > 0);
            Assert.Empty(window.Escaped);
            Assert.Same(error, logger.Cause);
        }

        // Cancel at the first lookup, after Of's own cancellation check and before the value factory runs.
        private sealed class CancelOnLookup : IEqualityComparer<SheetSize>
        {
            internal readonly CancellationTokenSource Stop = new CancellationTokenSource();

            /// <inheritdoc/>
            public bool Equals(SheetSize x, SheetSize y) => object.Equals(x, y);

            /// <inheritdoc/>
            public int GetHashCode(SheetSize size)
            {
                Stop.Cancel();
                return size.GetHashCode();
            }
        }

        /// <summary>The folder passes its token to numbering. A later stop would leave a cached result.</summary>
        [Fact]
        public void FolderCancelsNumbering()
        {
            var page = Sheets();
            var lookup = new CancelOnLookup();
            using var stop = lookup.Stop;
            var numbers = new ConcurrentDictionary<SheetSize, ProjectSheets>(lookup);
            typeof(RebarXRead).GetField("_numbers", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(page.Read, numbers);
            Assert.Throws<OperationCanceledException>(() =>
                RebarXFolder.Of(page, folder, "Bridge", null, false, stop.Token));
            Assert.Empty(numbers);
        }

        /// <summary>Cancellation during the fit pass must leave the cache empty for the next caller.</summary>
        [Fact]
        public void CancelNumbers()
        {
            using var stop = new CancellationTokenSource();
            var page = Sheets(RebarXSheetsTests.Copies(2));
            int calls = 0;
            Assert.Throws<OperationCanceledException>(() => page.Read.NumberSheets(page.Size, (size, type, schedule, input, width, first, digits) =>
            {
                calls++;
                stop.Cancel();
                return RebarXListsSheet.ForProject(size, type, schedule, input, width, first, digits);
            }, stop.Token));
            Assert.Equal(1, calls);
            Assert.Equal(4, page.Numbers.Total);
        }

        /// <summary>The count includes only the files written.</summary>
        [Fact]
        public void SavedCount()
        {
            Assert.Equal("Saved 1 file to Bridge.", SheetExport.Saved(1, RebarXFolder.NameOf(@"C:\Jobs\Bridge\")));
            Assert.Equal("Saved 123 files to C:\\.", SheetExport.Saved(123, RebarXFolder.NameOf(@"C:\")));
        }

        /// <summary>System messages, including staging names, stay out of the dialog.</summary>
        [Fact]
        public void StagingFailure()
        {
            const string temp = "Access denied to ~private.tmp";
            string Message(Exception error) => RebarXFolder.Failure(folder, error);
            string denied = $"RebarX cannot write to {folder}. Check your permissions or choose another folder.";
            Assert.Equal(denied, Message(new UnauthorizedAccessException(temp)));
            Assert.Equal(denied, Message(new IOException(temp)));
            Assert.Equal($"RebarX cannot find {folder}. Choose an existing folder.", Message(new DirectoryNotFoundException(temp)));
            Assert.Equal($"There is not enough disk space to export to {folder}. Free up space or choose another drive.",
                Message(new IOException(temp, new IOException(temp, unchecked((int)0x80070070)))));
            Assert.Equal($"There is not enough memory to export to {folder}. Close other programs and export again.",
                Message(new OutOfMemoryException(temp)));
            foreach (var ex in new Exception[] { new NullReferenceException(temp), new IndexOutOfRangeException(temp) })
                Assert.Equal("RebarX could not export the files. Open Log Viewer for details.", Message(ex));
        }

        /// <summary>When rollback cannot restore a file, the message leads to the original bytes.</summary>
        [Fact]
        public void RecoveryNamesEarlierCopy() => FailedRestore();

        private IOException FailedRestore()
        {
            string path = Path.Combine(folder, "Bridge.pdf");
            File.WriteAllText(path, "earlier");
            var files = new[] { new Target(path, s => s.WriteByte(1)) };
            FileStream held = null;
            void Replace(string temp, string destination, string backup)
            {
                File.Replace(temp, destination, backup);
                held = File.OpenRead(destination);
                throw new IOException("Interrupted after replacement.");
            }
            // The platform's replacement hook is internal to its own test assembly.
            var write = typeof(FileSet).GetMethod("Write", BindingFlags.NonPublic | BindingFlags.Static);
            try
            {
                var thrown = Assert.Throws<TargetInvocationException>(() => write.Invoke(null, new object[]
                {
                    "RebarX", files, CancellationToken.None, (Action<string, string, string>)Replace, null, FileSet.Replaced(files)
                }));
                var error = Assert.IsType<IOException>(thrown.InnerException);
                string backup = Assert.Single(Directory.GetFiles(folder, "*.bak"));
                Assert.Equal("earlier", File.ReadAllText(backup));
                Assert.EndsWith("Bridge.pdf was not put back. Your earlier copy is here: " + backup,
                    RebarXFolder.Failure(folder, error));
                return error;
            }
            finally { held?.Dispose(); }
        }

        private sealed class Interrupted : mbi.platform.validation.IValidationScheduler
        {
            internal Func<Exception> Failure;

            /// <inheritdoc/>
            public IDisposable After(TimeSpan delay, Action action) => throw new NotSupportedException();

            /// <inheritdoc/>
            public Task<T> Background<T>(Func<Task<T>> work) => Task.FromException<T>(Failure());
        }

        [Fact]
        public void FaultedSaveTaskIsLoggedAndShown()
        {
            var error = new InvalidOperationException("private value");
            var scheduler = new Interrupted { Failure = () => error };
            var log = new Log();
            var dialogs = new RebarXExportTests.Dialogs { Answer = _ => Path.Combine(folder, "Private.pdf") };
            var ui = new QueueUi();
            var export = new RebarXExport(dialogs, log, () => scheduler, ui: ui);
            var task = export.Run(false, Sheets(), "P1", "Private", null, default);
            Assert.Null(ui.Finish(task));
            Assert.Same(error, log.Cause);
            Assert.Contains(nameof(InvalidOperationException), log.Text);
            Assert.DoesNotContain("private", log.Text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(folder, log.Text);
            Assert.Equal(("Export PDF", "RebarX could not export the files. Open Log Viewer for details."), Assert.Single(dialogs.Errors));
            Assert.Empty(Directory.GetFiles(folder));
        }

        /// <summary>A concurrent stop must not hide the only path to the earlier copy.</summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task RecoveryAfterStop(bool all)
        {
            using var stop = new CancellationTokenSource();
            var dialogs = new RebarXExportTests.Dialogs { Folder = folder, Answer = name => Path.Combine(folder, name) };
            var scheduler = new Interrupted { Failure = () => { stop.Cancel(); return FailedRestore(); } };
            var logger = new Log();
            var export = new RebarXExport(dialogs, logger, () => scheduler, workbook: new mbi.project.file.ResultWorkbook(), hasher: new Hash(), ui: new WindowThread());
            if (all) Assert.Null(await export.Folder(Sheets(), null, "Bridge", false, null, stop.Token));
            else Assert.Null(await export.Run(false, Sheets(), "P1", "Bridge", null, stop.Token));
            string copy = Assert.Single(Directory.GetFiles(folder, "*.bak"));
            Assert.Contains(copy, Assert.Single(dialogs.Errors).Item2);
            // The exception keeps the path for the log on this machine. The line leaves the machine, so it names no folder.
            Assert.Contains(copy, logger.Cause.Message);
            Assert.DoesNotContain(RebarXFolder.NameOf(folder), logger.Text);
        }

        /// <summary>Give the remedy for the cause of a replacement failure.</summary>
        [Fact]
        public void ReplacementCause()
        {
            string Message(Exception cause) => RebarXFolder.Failure(folder, new IOException(
                "RebarX could not replace Bridge.pdf. If it is open in another program, close it there, then export again. Nothing was written.", cause));
            Assert.Contains("disk space", Message(new IOException("Full", unchecked((int)0x80070070))));
            Assert.Contains("permissions", Message(new UnauthorizedAccessException()));
        }

        /// <summary>The lock's retry advice reaches the window.</summary>
        [Fact]
        public void BusyFolder()
        {
            string message = "Another export is writing to " + folder + ". Wait until it finishes, then export again.";
            Assert.Equal(message, RebarXFolder.Failure(folder, new IOException(message)));
        }

        /// <summary>Preserve messages that already describe the problem and recovery.</summary>
        [Fact]
        public void KnownMessages()
        {
            string path = Path.Combine(folder, "Bridge.pdf");
            File.WriteAllText(path, "original");
            var files = new[] { new Target(path, s => s.WriteByte(1)) };
            void Check(string expected, IReadOnlyList<string> approved)
            {
                var error = Assert.Throws<IOException>(() => FileSet.Write("RebarX", files, approved, default));
                Assert.Equal(expected, error.Message);
                Assert.Equal(expected, RebarXFolder.Failure(folder, error));
            }
            Check("Bridge.pdf appeared during export. Nothing changed. Export again.", Array.Empty<string>());
            using (File.OpenRead(path))
                Check("RebarX could not replace Bridge.pdf. If it is open in another program, close it there, then export again. Nothing was written.",
                    FileSet.Replaced(files));
            Assert.Equal("original", File.ReadAllText(path));

            const string font = "RebarX could not read Segoe UI. Check the font installation and export again.";
            Assert.Equal(font, RebarXFolder.Failure(folder, new IOException(font)));
            const string longPath = "The folder path is too long. Choose a folder with a shorter path.";
            Assert.Equal(longPath, RebarXFolder.Failure(folder, new PathTooLongException(longPath)));
        }

        /// <summary>Race the first cache fills on a fresh read, then compare the warnings with the page.</summary>
        [Fact]
        public async Task SharedRead()
        {
            int failures = 0;
            Exception first = null;
            for (int turn = 0; turn < 50; turn++)
            {
                var page = Sheets(Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 18000, null)));
                var read = page.Read;
                var table = read.Snapshot.Tables[PileTables.Types];
                var row = table.Rows[0];
                using var barrier = new Barrier(2);
                string Check(bool export)
                {
                    barrier.SignalAndWait();
                    Assert.Contains(row, read.RowsOf(table, row.Key));
                    Assert.True(read.TryRead(RebarXTables.PileTypes, row.SheetRow, h => row[h], out _, out _));
                    if (export) RebarXExport.Warnings(RebarXSheets.Of(read), null);
                    read.Findings("P1", out int errors, out int warnings, out bool noZones);
                    return (errors, warnings, noZones, read.IsWritten(read.Schedule.Types[0]), read.Letters(page.Size).Count).ToString();
                }
                var worker = Task.Run(() => Check(true));
                try
                {
                    string result = null;
                    try { result = Check(false); }
                    finally { var background = await worker; if (result != null) Assert.Equal(background, result); }
                }
                catch (Exception ex) { failures++; first ??= ex; }
            }
            Assert.True(failures == 0, $"{failures} races in 50 turns. {first}");
        }

        /// <summary>The saved warnings reflect the row before the folder dialog opened.</summary>
        [Fact]
        public void TypingDuringFolderDialog() => DrawingTabTests.OnSta(() =>
        {
            var context = new QueueUi();
            var rows = Example.Rows()[PileTables.Piles].Append(Sheet.Row("New")).ToArray();
            var page = Sheets(Sheet.Read(RebarXTables.Piles, rows));
            var typed = new mbi.rebarx.ui.results.TypedRow(PileTables.Piles, page.Read.Snapshot.Tables[PileTables.Piles].Rows.Last().SheetRow);
            var dialogs = new RebarXExportTests.Dialogs { Folder = folder, Choosing = () => page.Read.Typed = typed };
            var export = new RebarXExport(dialogs, null, () => new RebarXExportTests.Pool(),
                workbook: new mbi.project.file.ResultWorkbook(), hasher: new Hash(), ui: context);
            var task = export.Folder(page, null, "Bridge", false, null, default);
            var watch = Stopwatch.StartNew();
            while (!task.IsCompleted && watch.Elapsed.TotalSeconds < 90) { context.Pump(); Thread.Sleep(1); }
            Assert.True(task.IsCompleted);
            Assert.NotNull(task.GetAwaiter().GetResult());
            Assert.Empty(dialogs.Errors);
            Assert.Same(typed, page.Read.Typed);
            using var pdf = UglyToad.PdfPig.PdfDocument.Open(Path.Combine(folder, "Bridge - Warnings.pdf"));
            Assert.Contains("Type is empty", string.Concat(pdf.GetPages().Select(p => p.Text)));
        });

        /// <summary>Editing the new row during planning must not change exported findings.</summary>
        [Fact]
        public void FrozenTyped()
        {
            var rows = Example.Rows()[PileTables.Piles].Append(Sheet.Row("New")).ToArray();
            var page = Sheets(Sheet.Read(RebarXTables.Piles, rows));
            var read = page.Read;
            var typed = new mbi.rebarx.ui.results.TypedRow(PileTables.Piles, read.Snapshot.Tables[PileTables.Piles].Rows.Last().SheetRow);
            read.Typed = typed;
            var expected = RebarXFolder.Of(page, folder, "Bridge", null, false, default);
            var actual = RebarXFolder.Of(page, folder, "Bridge", null, false, default, (_, _) => read.Typed = null);
            Assert.Equal(expected.Warnings.Count, actual.Warnings.Count);
            Assert.Same(typed, actual.Sheets.Read.Typed);
            Assert.NotEqual(actual.Warnings.Count, RebarXFolder.Of(page, folder, "Bridge", null, false, default).Warnings.Count);
        }

        /// <summary>Bound the question without shortening the list of approved paths.</summary>
        [Theory]
        [InlineData(1)]
        [InlineData(10)]
        [InlineData(11)]
        [InlineData(123)]
        public void ShortQuestion(int count)
        {
            var plan = RebarXFolder.Of(Sheets(), folder, "Bridge", null, false, default);
            var paths = Enumerable.Range(1, count).Select(i => Path.Combine(folder, i + ".pdf")).ToArray();
            Assert.Equal(paths, plan.Approved((title, question, action) =>
            {
                var lines = question.Split(new[] { Environment.NewLine }, StringSplitOptions.None);
                Assert.Equal(count == 1 ? "Replace 1.pdf?" : "Replace " + count + " files?", lines[0]);
                if (count > 1) Assert.Equal(paths.Take(10).Select(Path.GetFileName), lines.Skip(1).Take(10));
                if (count > 10) Assert.Equal("and " + (count - 10) + " more", lines.Last());
                Assert.Equal(count == 1 ? 1 : Math.Min(12, count + 1), lines.Length);
                return true;
            }, paths));
        }

        /// <summary>Cancellation between the PDF passes must stop drawing.</summary>
        [Fact]
        public void StopDuringPdf()
        {
            using var stop = new CancellationTokenSource();
            var page = Sheets();
            var plan = RebarXFolder.Of(page, folder, "Bridge", null, false, default);
            int draws = 0;
            var drawing = new RebarXFolder.Item(RebarXFolder.Kind.Drawing, page.Schedule.Types[0], () =>
            {
                draws++;
                stop.Cancel();
                return page.SheetOf("P1", out _);
            });
            Assert.Throws<OperationCanceledException>(() => plan.Pdf(drawing, stop.Token));
            Assert.Equal(1, draws);
        }

        /// <summary>The next sheet is never composed after cancellation.</summary>
        [Fact]
        public void StopBeforeSheet()
        {
            var page = Sheets();
            Assert.Throws<OperationCanceledException>(() => RebarXExport.Refusal(page, "P1", new CancellationToken(true)));
            Assert.Equal(0, page.Made);
        }

        /// <summary>Cold and repeat exports, including message dispatch and the repeat confirmation.</summary>
        [Fact]
        public void MeasureThirtyExports() => DrawingTabTests.OnSta(() =>
        {
            var context = new QueueUi();
            using var process = Process.GetCurrentProcess();
            var page = Sheets(RebarXSheetsTests.Copies(30));
            var dialogs = new RebarXExportTests.Dialogs { Folder = folder, Replace = () => true };
            var export = new RebarXExport(dialogs, null, () => new RebarXExportTests.Pool(),
                workbook: new mbi.project.file.ResultWorkbook(), hasher: new Hash(), ui: context);
            for (int i = 1; i <= 2; i++)
            {
                GC.Collect();
                process.Refresh();
                long start = process.PrivateMemorySize64, peak = start, next = 0;
                var watch = Stopwatch.StartNew();
                var task = export.Folder(page, null, "Bridge", false, _ => { }, default);
                long longest = watch.ElapsedTicks;
                while (!task.IsCompleted && watch.Elapsed.TotalMinutes < 6)
                {
                    long before = watch.ElapsedTicks;
                    context.Pump();
                    longest = Math.Max(longest, watch.ElapsedTicks - before);
                    if (watch.ElapsedMilliseconds >= next)
                    {
                        process.Refresh();
                        peak = Math.Max(peak, process.PrivateMemorySize64);
                        next = watch.ElapsedMilliseconds + 50;
                    }
                    Thread.Sleep(1);
                }
                Assert.True(task.IsCompleted);
                Assert.Empty(dialogs.Errors);
                Assert.True(task.GetAwaiter().GetResult().Saved > 0);
                log.WriteLine($"Export run {i}: {watch.ElapsedMilliseconds} ms, peak private {peak} bytes, growth {peak-start}, UI {1000.0 * longest / Stopwatch.Frequency:F2} ms, {Directory.GetFiles(folder).Length} files.");
            }
        });

        /// <summary>The caller's message loop handles progress and confirmation, including closing inside it.</summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void WindowQuestion(bool close) => DrawingTabTests.OnSta(() =>
        {
            var context = new QueueUi();
            using var stop = new CancellationTokenSource();
            int thread = Environment.CurrentManagedThreadId, asked = 0;
            bool cleanedWhileOpen = false;
            string last = null;
            var dialogs = new RebarXExportTests.Dialogs { Folder = folder, Replace = () =>
            {
                Assert.Equal(thread, Environment.CurrentManagedThreadId);
                asked++;
                if (close)
                {
                    stop.Cancel();
                    // Keep the question open. The worker must clean up without a reply or a UI continuation.
                    cleanedWhileOpen = SpinWait.SpinUntil(() => Directory.GetFileSystemEntries(folder).Length == 1, 5000);
                }
                return true;
            }};
            var export = new RebarXExport(dialogs, null, () => new RebarXExportTests.Pool(),
                workbook: new mbi.project.file.ResultWorkbook(), hasher: new Hash(), ui: context);
            var path = Path.Combine(folder, "Bridge - Drawings.pdf");
            File.WriteAllText(path, "before");
            var task = export.Folder(Sheets(), null, "Bridge", false, s =>
            {
                Assert.Equal(thread, Environment.CurrentManagedThreadId);
                last = s;
            }, stop.Token);
            Assert.False(task.IsCompleted);
            var watch = Stopwatch.StartNew();
            while (!task.IsCompleted && watch.Elapsed.TotalSeconds < 90) { context.Pump(); Thread.Sleep(1); }
            Assert.True(task.IsCompleted);
            context.Pump();
            var message = task.GetAwaiter().GetResult();
            Assert.Empty(dialogs.Errors);
            Assert.Equal(1, asked);
            Assert.NotNull(last);
            if (close)
            {
                Assert.True(cleanedWhileOpen);
                Assert.Equal(0, message.Saved);
                Assert.Equal(RebarXFolder.NameOf(folder), message.Folder);
                Assert.Equal("before", File.ReadAllText(Assert.Single(Directory.GetFileSystemEntries(folder))));
            }
            else
            {
                Assert.Empty(message.Skipped);
                using var pdf = UglyToad.PdfPig.PdfDocument.Open(path);
                Assert.True(pdf.NumberOfPages >= 2);
                int count = Directory.GetFiles(folder).Length;
                Assert.Equal(count + " of " + count + " files", last);
                Assert.Equal(count, message.Saved);
                Assert.Empty(message.Kept);
                Assert.DoesNotContain(Directory.GetFiles(folder), f => f.EndsWith(".tmp"));
            }
        });

        /// <summary>A missing writer prevents every file.</summary>
        [Fact]
        public async Task MissingWorkbook()
        {
            var dialogs = new RebarXExportTests.Dialogs { Folder = folder };
            mbi.rebarx.pages.ISheetExport export = new RebarXExport(dialogs, null, () => new RebarXExportTests.Pool());
            Assert.Null(await export.Folder(Sheets(), null, "Bridge", false, null, default));
            Assert.Contains("Excel", Assert.Single(dialogs.Errors).Item2);
            Assert.Empty(Directory.GetFileSystemEntries(folder));
        }

        /// <summary>The two raw reason names are expanded for the reader.</summary>
        [Theory]
        [InlineData("Error", "an error in the cage prevents drawing")]
        [InlineData("Proportion", "the cage is too long or too short to draw")]
        public void ReadableReasons(string reason, string text) => Assert.Contains(text, RebarXFolder.Reason("P1", reason));

        /// <summary>A short reason has a single sentence ending.</summary>
        [Fact]
        public void ReasonPunctuation() => Assert.Equal("RebarX skipped P1 (bars run into each other). Check the pile type and export again.",
            RebarXFolder.Reason("P1", "bars run into each other."));

        /// <summary>Every CAD pair reopens and has drawing entities.</summary>
        [Fact]
        public void CadPairs()
        {
            var plan = RebarXFolder.Of(Sheets(), folder, "Bridge", null, false, default);
            int count = 0;
            foreach (var file in plan.Targets(new mbi.project.file.ResultWorkbook(), new Hash(), default))
            {
                using var bytes = new MemoryStream();
                if (!file.Key.EndsWith(".dwg") && !file.Key.EndsWith(".dxf")) continue;
                file.Value(bytes);
                bytes.Position = 0;
                Assert.NotEmpty((file.Key.EndsWith(".dwg") ? ACadSharp.IO.DwgReader.Read(bytes, null)
                    : ACadSharp.IO.DxfReader.Read(bytes, null)).Entities);
                count++;
            }
            Assert.Equal(3, count); // A drawing in two formats, and its frame.
        }

        /// <summary>Failure while making any file, or replacing the last, keeps the original set.</summary>
        [Theory]
        [InlineData(0)]
        [InlineData(2)]
        [InlineData(4)]
        [InlineData(-1)]
        public async Task CleanAfterFailure(int fail)
        {
            var files = Enumerable.Range(0, 5).Select(i => new System.Collections.Generic.KeyValuePair<string, Action<Stream>>(
                Path.Combine(folder, i + ".pdf"), stream =>
                {
                    stream.WriteByte(7);
                    if (i == fail) throw new IOException("Full");
                })).ToArray();
            File.WriteAllText(files[0].Key, "before");
            File.WriteAllText(files[4].Key, "last");
            using (var held = fail < 0 ? File.OpenRead(files[4].Key) : null)
            {
                var error = await Assert.ThrowsAsync<IOException>(() => RebarXFolder.Write(files, () => Task.FromResult(mbi.platform.files.FileSet.Replaced(files)), default));
                if (fail < 0) Assert.Contains("4.pdf", error.Message);
            }
            Assert.Equal(2, Directory.GetFileSystemEntries(folder).Length);
            Assert.Equal("before", File.ReadAllText(files[0].Key));
            Assert.Equal("last", File.ReadAllText(files[4].Key));
        }

        /// <summary>Confirmation follows all generation and cancellation there wins even over Replace.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task CloseAtQuestion(bool close)
        {
            using var stop = new CancellationTokenSource();
            int made = 0, asked = 0;
            var files = Enumerable.Range(0, 3).Select(i => new System.Collections.Generic.KeyValuePair<string, Action<Stream>>(
                Path.Combine(folder, i + ".pdf"), stream => stream.WriteByte((byte)++made))).ToArray();
            File.WriteAllText(files[0].Key, "before");
            Task<bool> Run() => RebarXFolder.Write(files, () =>
            {
                Assert.Equal(3, made);
                asked++;
                if (!close) return Task.FromResult<System.Collections.Generic.IReadOnlyList<string>>(null);
                stop.Cancel();
                return Task.FromResult(mbi.platform.files.FileSet.Replaced(files));
            }, stop.Token);
            if (close) await Assert.ThrowsAsync<OperationCanceledException>(Run);
            else Assert.False(await Run());
            Assert.Equal(1, asked);
            Assert.Equal("before", File.ReadAllText(Assert.Single(Directory.GetFileSystemEntries(folder))));
        }

        private sealed class Hash : mbi.platform.hosting.IContentHasher
        {
            /// <summary>Hash the fixture as the host would.</summary>
            public string Sha256Hex(string text)
            {
                using var hash = System.Security.Cryptography.SHA256.Create();
                return string.Concat(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text)).Select(b => b.ToString("x2")));
            }
        }

        /// <summary>Read back the ordered drawings and forms in both PDF modes.</summary>
        [Fact]
        public void JoinedPages()
        {
            var page = Sheets(RebarXSheetsTests.Copies(2));
            var plan = RebarXFolder.Of(page, folder, "Bridge", null, false, default);
            using var pdf = UglyToad.PdfPig.PdfDocument.Open(plan.Pdf(plan.Files.First().Value, default));
            int index = 0;
            foreach (var item in plan.Pages.Where(p => p.Draw != null))
            {
                using var single = UglyToad.PdfPig.PdfDocument.Open(plan.Pdf(item, default));
                foreach (var one in single.GetPages())
                {
                    Assert.NotEmpty(one.Text);
                    Assert.Equal(one.Text, pdf.GetPage(++index).Text);
                }
            }
            Assert.Equal(pdf.NumberOfPages, index);
            Assert.Equal(4, pdf.NumberOfPages);
            var schedules = plan.Files.Single(f => f.Key.EndsWith("Bridge - Bar schedule.pdf"));
            using var bars = UglyToad.PdfPig.PdfDocument.Open(plan.Pdf(schedules.Value, default));
            Assert.Equal(2, bars.NumberOfPages);
            Assert.All(bars.GetPages(), p => Assert.InRange((double)p.Width, 594, 596));
            for (int n = 1; n <= 4; n++)
                Assert.Contains(n + "OF4", pdf.GetPage(n).Text.Replace(" ", ""));
            Assert.Contains("MEMBER:PILETYPEP1", bars.GetPage(1).Text.Replace(" ", ""));
            Assert.Contains("MEMBER:PILETYPEP2", bars.GetPage(2).Text.Replace(" ", ""));
        }

        /// <summary>The package contains only the requested schedules and no personal properties.</summary>
        [Theory]
        [InlineData(null)]
        [InlineData("P2")]
        public void WorkbookWithoutInputs(string mark)
        {
            var tables = RebarXSheetsTests.Copies(2).Append(Sheet.Read(RebarXTables.References,
                Sheet.Row("PrivateInput2972", "PrivateCode2972"))).ToArray();
            var plan = RebarXFolder.Of(Sheets(tables), folder, "Bridge", mark, false, default);
            var item = plan.Files.Single(f => f.Value.Format == RebarXFolder.Kind.Workbook);
            var bytes = plan.Excel(item.Value, new mbi.project.file.ResultWorkbook(), new Hash(), default);
            using var zip = new System.IO.Compression.ZipArchive(new MemoryStream(bytes));
            string Read(string path)
            {
                using var reader = new StreamReader(zip.GetEntry(path).Open());
                return reader.ReadToEnd();
            }
            var names = System.Xml.Linq.XElement.Parse(Read("xl/workbook.xml")).Descendants()
                .Where(e => e.Name.LocalName == "sheet").Select(e => (string)e.Attribute("name")).ToArray();
            Assert.Equal(mark == null ? new[] { "RebarX BBS", "P1 bar schedule", "P2 bar schedule" } : new[] { "P2 bar schedule" }, names);
            foreach (var part in zip.Entries.Where(e => e.FullName.StartsWith("docProps/")))
                Assert.Empty(System.Xml.Linq.XElement.Parse(Read(part.FullName)).Elements());
            string xml = string.Concat(zip.Entries.Where(e => e.FullName.EndsWith(".xml")).Select(e => Read(e.FullName)));
            foreach (string word in new[] { "rewritten whole", "PrivateInput2972", "PrivateCode2972" }) Assert.DoesNotContain(word, xml);
        }

        /// <summary>Remove only the test's files.</summary>
        public void Dispose() => Directory.Delete(folder, true);

        private static RebarXSheets Sheets(params TableSnapshot[] tables)
        {
            var book = Example.Workbook(tables);
            return RebarXSheets.Of(RebarXRead.Of(RebarXTables.All.ToDictionary(s => s,
                s => ReadResult.Of(book.Tables[s.TableId])), new Hash()));
        }

        /// <summary>Closing during planning stops the next type.</summary>
        [Fact]
        public void CloseDuringPlanning()
        {
            using var stop = new CancellationTokenSource();
            int calls = 0;
            Assert.Throws<OperationCanceledException>(() => RebarXFolder.Of(Sheets(RebarXSheetsTests.Copies(3)),
                folder, "Bridge", null, false, stop.Token, (done, total) =>
                {
                    Assert.Equal(3, total);
                    calls++;
                    stop.Cancel();
                }));
            Assert.Equal(1, calls);
            Assert.Empty(Directory.GetFiles(folder));
        }

        /// <summary>Only one question covers all existing destinations.</summary>
        [Fact]
        public void AskOnce()
        {
            var sheets = Sheets();
            var plan = RebarXFolder.Of(sheets, folder, "Bridge", null, false, default);
            int calls = 0;
            bool Cancel(string title, string question, string action)
            {
                calls++;
                Assert.Equal("Replace", action);
                Assert.Contains("Bridge - Drawings.pdf", question);
                Assert.Contains("Bridge - Bar schedule.pdf", question);
                Assert.Contains("Bridge - Bar schedule.xlsx", question);
                return false;
            }
            Assert.Empty(plan.Approved(Cancel));
            File.WriteAllText(Path.Combine(folder, "Bridge - Drawings.pdf"), "first");
            File.WriteAllText(Path.Combine(folder, "Bridge - Bar schedule.pdf"), "bars");
            File.WriteAllText(Path.Combine(folder, "Bridge - Bar schedule.xlsx"), "second");
            plan = RebarXFolder.Of(sheets, folder, "Bridge", null, false, default);
            Assert.Null(plan.Approved(Cancel));
            Assert.Equal(1, calls);
            Assert.Equal(3, plan.Approved((_, _, _) => true).Count);
        }

        /// <summary>The page and the plan share the read but compose their own sheets.</summary>
        [Fact]
        public async Task ConcurrentPreview()
        {
            var read = await Drawing.ProjectPaperTests.TwoTypes();
            var font = SheetFont.Read(out _);
            for (int i = 0; i < 10; i++)
            {
                var page = RebarXSheets.Of(read, size: SheetSize.A3);
                using var start = new Barrier(2);
                var worker = Task.Run(() =>
                {
                    start.SignalAndWait();
                    var plan = RebarXFolder.Of(page, folder, "Bridge", null, true, default);
                    Assert.NotSame(page, plan.Sheets);
                    var sheet = plan.Files.Single(f => f.Key.EndsWith("P2 - " + plan.Sheets.SectionsView("P2", 1) + ".pdf"));
                    return SheetPdf.Write(sheet.Value.Draw(), font);
                });
                start.SignalAndWait();
                var expected = SheetPdf.Write(page.SectionsSheetOf("P2", out _, 1), font);
                Assert.Equal(expected, await worker);
            }
        }

        /// <summary>Measure only planning, excluding the page's read and the later writers.</summary>
        [Fact]
        public void ThirtyTypes()
        {
            var page = Sheets(RebarXSheetsTests.Copies(30));
            long before = GC.GetTotalMemory(true), peak = before, gap = 0, last = 0;
            var watch = Stopwatch.StartNew();
            void Sample()
            {
                peak = Math.Max(peak, GC.GetTotalMemory(false));
                long now = watch.ElapsedMilliseconds;
                gap = Math.Max(gap, now - last);
                last = now;
            }
            var plan = RebarXFolder.Of(page, folder, "Bridge", null, false, default, (_, _) => Sample());
            Sample();
            log.WriteLine($"Planning {last} ms, longest interval {gap} ms, sampled managed growth {peak - before} bytes.");
            Assert.Equal(60, plan.Pages.Count(p => p.Format == RebarXFolder.Kind.Drawing));
            Assert.Equal(30, plan.Pages.Count(p => p.Format == RebarXFolder.Kind.Schedule));
        }

        /// <summary>Joined and separate exports use identical page order, with the forms at the end.</summary>
        [Theory]
        [InlineData(1)]
        [InlineData(12)]
        [InlineData(13)]
        public async Task SampleProjects(int number)
        {
            var book = await Drawing.SheetTextFitTests.Book(number);
            var page = RebarXSheets.Of(RebarXRead.Of(RebarXTables.All.ToDictionary(s => s,
                s => book.Tables.TryGetValue(s.TableId, out var table) ? ReadResult.Of(table)
                    : ReadResult.Fail(WriteOutcome.Missing, null)), new Hash()));
            var joined = RebarXFolder.Of(page, folder, "Bridge", null, false, default);
            var apart = RebarXFolder.Of(page, folder, "Bridge", null, true, default);
            if (number == 13)
            {
                Assert.Empty(joined.Files);
                Assert.Empty(apart.Files);
                Assert.Equal("P1 has no Sheet 1: its Cage length, 9 mm, is too short to draw. Lengths are in mm.", joined.Skipped);
                return;
            }
            Assert.NotEmpty(joined.Pages);
            Assert.Equal(joined.Pages.Select(p => (p.Format, p.Type.Mark)), apart.Pages.Select(p => (p.Format, p.Type.Mark)));
            Assert.Equal(apart.Pages, apart.Files.Where(f => f.Key.EndsWith(".pdf") && f.Value.Format != RebarXFolder.Kind.Warnings)
                .Select(f => f.Value));
            var drawings = apart.Pages.TakeWhile(p => p.Draw != null).ToArray();
            Assert.All(apart.Pages.Skip(drawings.Length), p => Assert.Equal(RebarXFolder.Kind.Schedule, p.Format));
            Assert.Equal(Enumerable.Range(1, drawings.Length), drawings.Select(p =>
                int.Parse(Path.GetFileNameWithoutExtension(apart.Files.Single(f => f.Value == p && f.Key.EndsWith(".pdf")).Key).Split(' ').Last())));
        }

        /// <summary>Drawings can exist without a form.</summary>
        [Fact]
        public void NoBars()
        {
            var page = Sheets(Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 18000, 12, null)),
                Sheet.Read(RebarXTables.SpiralZones), Sheet.Read(RebarXTables.RingZones));
            var plan = RebarXFolder.Of(page, folder, "Bridge", "P1", true, default);
            Assert.Equal(2, plan.Pages.Count);
            Assert.DoesNotContain(plan.Files, f => f.Key.Contains("Bar schedule"));
            foreach (string ext in new[] { ".pdf", ".xlsx" })
                File.WriteAllText(Path.Combine(folder, "Bridge - P1 - Bar schedule" + ext), "old");
            Assert.Equal(new[] { "Bridge - P1 - Bar schedule.pdf", "Bridge - P1 - Bar schedule.xlsx" }, plan.Left());
            var warnings = plan.Files.Single(f => f.Value.Format == RebarXFolder.Kind.Warnings);
            using var pdf = UglyToad.PdfPig.PdfDocument.Open(plan.Pdf(warnings.Value, default));
            Assert.Contains("P1", string.Concat(pdf.GetPages().Select(p => p.Text)));
        }

        /// <summary>Different marks that clean to one name keep both forms and distinct numbered sheets.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void CollidingTypes(bool refused)
        {
            var rows = Example.Rows();
            TableSnapshot Types(TableSchema schema, string key) => Sheet.Read(schema,
                new[] { "A/1", "A:1", "Warnings" }.SelectMany(mark => rows[key].Select(row =>
                    refused && mark == "A/1" && key == PileTables.Types ? Sheet.Row(mark, 1200, 75, null, 4) :
                    new object[] { mark }.Concat(row.Skip(1)).ToArray())).ToArray());
            var page = Sheets(Types(RebarXTables.PileTypes, PileTables.Types),
                Types(RebarXTables.LongitudinalZones, PileTables.Longitudinal),
                Types(RebarXTables.SpiralZones, PileTables.Spiral), Types(RebarXTables.RingZones, PileTables.Rings));
            var plan = RebarXFolder.Of(page, folder, "Bridge", null, true, default);
            var files = plan.Files.Select(f => Path.GetFileName(f.Key)).ToArray();
            Assert.Equal(!refused, files.Contains("Bridge - A_1 - Bar schedule.pdf"));
            Assert.Contains("Bridge - A_1 - Bar schedule (2).pdf", files);
            foreach (string ext in new[] { ".dwg", ".dxf", ".pdf" })
            {
                string sheet = "Bridge - A_1" + (ext == ".pdf" ? " - Sheet " + (refused ? 1 : 3) : "");
                Assert.Contains(sheet + " (2)" + ext, files);
                if (refused) Assert.DoesNotContain(sheet + ext, files);
            }
            Assert.Contains("Bridge - Warnings - Bar schedule.pdf", files);
            Assert.Equal(files.Length, files.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            var second = RebarXFolder.Of(page, folder, "Bridge", "A:1", true, default);
            Assert.Equal(plan.Files.Where(f => f.Value.Type?.Mark == "A:1").Select(f => f.Key),
                second.Files.Where(f => f.Value.Type?.Mark == "A:1" && f.Value.Format != RebarXFolder.Kind.Workbook).Select(f => f.Key));
            foreach (bool apart in new[] { true, false })
                foreach (var file in RebarXFolder.Of(page, folder, "Bridge", "A/1", apart, default).Files)
                    // Both types read the project's frame, so the second export replaces it.
                    if (file.Value.Format != RebarXFolder.Kind.Warnings && !file.Key.EndsWith("Frame A1.dwg")) File.WriteAllText(file.Key, "first");
            var joined = RebarXFolder.Of(page, folder, "Bridge", "A:1", false, default);
            Assert.Contains(joined.Files, f => f.Key.EndsWith("A_1 - Drawings (2).pdf"));
            Assert.Contains(joined.Files, f => f.Key.EndsWith("A_1 - Bar schedule (2).xlsx"));
            Assert.Empty(joined.Left());
            Assert.Empty(joined.Approved((_, _, _) => throw new InvalidOperationException()));
        }

        /// <summary>Windows treats superscript device numbers as digits.</summary>
        [Fact]
        public void SuperscriptDevices()
        {
            var names = new RebarXFolder.Names(folder);
            foreach (var prefix in new[] { "com", "LPT" })
                foreach (char digit in "\u00b9\u00b2\u00b3")
                    Assert.Equal("_" + prefix + digit + ".pdf", Path.GetFileName(names.Take(prefix + digit, ".pdf")));
        }

        /// <summary>Removing half a pair can expose trailing punctuation.</summary>
        [Fact]
        public void TrimAfterCut()
        {
            var names = new RebarXFolder.Names(Path.GetPathRoot(folder));
            var stem = new string('A', 231);
            Assert.Equal(stem + ".pdf", Path.GetFileName(names.Take(stem + ".\U0001F600", ".pdf")));
            Assert.Equal(stem + ".dwg", Path.GetFileName(names.Take(stem + " \U0001F600", ".dwg")));
        }

        /// <summary>Stop before reserving the next form.</summary>
        [Fact]
        public void StopBetweenSchedules()
        {
            using var stop = new CancellationTokenSource();
            var names = new RebarXFolder.Names(folder);
            using var forms = names.Schedules(Sheets(RebarXSheetsTests.Copies(2)).Schedule.Types, stop.Token).GetEnumerator();
            Assert.True(forms.MoveNext());
            stop.Cancel();
            Assert.Throws<OperationCanceledException>(() => forms.MoveNext());
        }

        /// <summary>Settings and the window can both be blank.</summary>
        [Theory]
        [InlineData(null, null, "RebarX.pdf")]
        [InlineData(null, "P1", "P1.pdf")]
        [InlineData("\u062c\u0633\u0631", "P1", "\u062c\u0633\u0631 - P1.pdf")]
        public void Fallback(string project, string mark, string expected)
        {
            var plan = RebarXFolder.Of(Sheets(), folder, project, mark, false, default);
            Assert.Contains(Path.Combine(folder, expected.Replace(".pdf", " - Drawings.pdf")), plan.Files.Select(f => f.Key));
        }

        /// <summary>Long lists show three names and the remaining count.</summary>
        [Fact]
        public void ThreeEarlierNames()
        {
            var page = Sheets(RebarXSheetsTests.Copies(2));
            var apart = RebarXFolder.Of(page, folder, "Bridge", null, true, default);
            foreach (var file in apart.Files) File.WriteAllText(file.Key, "old");
            var joined = RebarXFolder.Of(page, folder, "Bridge", null, false, default);
            Assert.Equal(6, joined.Left().Length);
            foreach (var file in joined.Files) File.WriteAllText(file.Key, "new");
            Assert.Contains("Bridge - Bar schedule.pdf", apart.Left());
            Assert.Contains("Bridge - Drawings.pdf", apart.Left());
            Assert.Equal("6 files from an earlier export are still in the folder: Bridge - P1 - Bar schedule.pdf, Bridge - P1 - Sheet 1.pdf, " +
                "Bridge - P1 - Sheet 2.pdf and 3 more. Delete them if you no longer need them.", joined.EarlierFiles());
        }

        /// <summary>One type retains its project numbers.</summary>
        [Theory]
        [InlineData(null, false, 10)]
        [InlineData(null, true, 17)]
        [InlineData("P2", false, 6)]
        [InlineData("P2", true, 7)]
        public void FileList(string mark, bool apart, int count)
        {
            var plan = RebarXFolder.Of(Sheets(RebarXSheetsTests.Copies(3)), folder, "Bridge", mark, apart, default);
            var names = plan.Files.Select(f => Path.GetFileName(f.Key)).Where(n => !n.EndsWith("Warnings.pdf")).ToArray();
            Assert.Equal(count, names.Length);
            var prefix = mark == null ? "Bridge" : "Bridge - P2";
            Assert.Contains(prefix + " - Bar schedule.xlsx", names);
            if (!apart)
            {
                Assert.Contains(prefix + " - Drawings.pdf", names);
                Assert.Contains(prefix + " - Bar schedule.pdf", names);
            }
            foreach (int i in mark == null ? new[] { 1, 2, 3 } : new[] { 2 })
            {
                string type = "Bridge - P" + i + " - ";
                if (apart) Assert.Contains(type + "Bar schedule.pdf", names);
                if (apart) foreach (int n in new[] { 2 * i - 1, 2 * i }) Assert.Contains(type + "Sheet " + n + ".pdf", names);
            }
        }

        /// <summary>Names collide after cleaning and shortening, across all destinations.</summary>
        [Fact]
        public void EqualNames()
        {
            var names = new RebarXFolder.Names(folder);
            string FileName(string stem, string ending) => Path.GetFileName(names.Take(stem, ending));
            Assert.Equal("A_1.pdf", FileName("A/1", ".pdf"));
            Assert.Equal("a_1 (2).pdf", FileName("a:1", ".pdf"));
            Assert.Equal("A_1.dwg", FileName("A:1", ".dwg"));
            Assert.Equal("Bridge - Warnings.pdf", FileName("Bridge - Warnings", ".pdf"));
            Assert.Equal("Bridge - Warnings (2).pdf", FileName("Bridge", " - Warnings.pdf"));
            Assert.Equal("___.pdf", FileName("/:*", ".pdf"));
            Assert.Equal("Pier.pdf", FileName("Pier. ", ".pdf"));
            foreach (var device in new[] { "con", "PRN", "AUX", "nul", "COM1", "COM9", "LPT1", "LPT9", "CON.txt" })
                Assert.Equal("_" + device + ".pdf", FileName(device, ".pdf"));
            var longName = new string('\u0628', 300);
            var first = names.Take(longName, " - Bar schedule.xlsx");
            var second = names.Take(longName, " - Bar schedule.xlsx");
            Assert.True(first.Length <= 240 && second.Length <= 240);
            Assert.EndsWith(" - Bar schedule (2).xlsx", second);
        }

        /// <summary>
        /// One type's earlier files are its sheets under any number, and the project's own files, which hold an older copy of it.
        /// Another type's, another project's and the user's own are not named.
        /// </summary>
        [Fact]
        public void EarlierFiles()
        {
            foreach (string name in new[] { "P1 - Sheet 1", "P10 - Sheet 1", "P1 - Sheet 111", "P1 - Sheet 1 (2)", "P1 - Notes", "Warnings", "P1 - Bar schedule", "Drawings" })
                File.WriteAllText(Path.Combine(folder, "Bridge - " + name + ".pdf"), "old");
            File.WriteAllText(Path.Combine(folder, "Old Bridge - Warnings.pdf"), "another project's");
            var plan = RebarXFolder.Of(Sheets(), folder, "Bridge", "P1", false, default);
            Assert.Equal(new[] { "Bridge - Drawings.pdf", "Bridge - P1 - Sheet 1.pdf", "Bridge - P1 - Sheet 111.pdf", "Bridge - Warnings.pdf" }, plan.Left());
        }

        /// <summary>
        /// The project's export names the sheets that an earlier one left under other numbers or a removed type's mark, and the files of
        /// a type exported alone.
        /// </summary>
        [Fact]
        public void EarlierSheets()
        {
            string[] old = { "Bridge - North (pier) - Sheet 3.dwg", "Bridge - P1 - Bar schedule.xlsx", "Bridge - P1 - Drawings.pdf",
                "Bridge - P1 - Sheet 9.dxf", "Bridge - P2 - Sheet 3 (2).dwg" };
            string[] others = { "Bridge North - P1 - Sheet 9.dwg", "Old Bridge - P1 - Sheet 9.dwg", "Bridge - P1 - Notes.pdf",
                "Bridge - P1 - Sheet 9.txt", "Bridge - P1 - Sheet A.dwg", "P1 - Sheet 9.dwg" };
            foreach (string name in old.Concat(others)) File.WriteAllText(Path.Combine(folder, name), "old");
            var plan = RebarXFolder.Of(Sheets(), folder, "Bridge", null, false, default);
            Assert.Equal(old, plan.Left());
            Assert.StartsWith("3 files from an earlier export", plan.EarlierFiles());
            Assert.EndsWith("Bridge - North (pier) - Sheet 3.dwg and 1 more name a pile type that this project does not have. Check them before you send the folder.", plan.EarlierFiles());
            // With no project name, only the project's own types are known.
            Assert.Equal(new[] { "P1 - Sheet 9.dwg" }, RebarXFolder.Of(Sheets(), folder, null, null, false, default).Left());
        }

        /// <summary>One earlier file is told in the singular.</summary>
        [Fact]
        public void OneEarlierFile()
        {
            File.WriteAllText(Path.Combine(folder, "Bridge - Warnings.pdf"), "old");
            Assert.Equal("1 file from an earlier export is still in the folder: Bridge - Warnings.pdf. Delete it if you no longer need it.",
                RebarXFolder.Of(Sheets(), folder, "Bridge", null, false, default).EarlierFiles());
        }

        /// <summary>Keep the reason in one sentence when a refusal includes a reminder about units.</summary>
        [Fact]
        public void RetainedShortCage() => Assert.Equal(
            "RebarX left out the drawings for P1 (its Cage length, 9 mm, is too short to draw) but kept its bars in the PDF and Excel bar schedules.",
            RebarXFolder.Reason("P1", "P1 has no Sheet 1: its Cage length, 9 mm, is too short to draw. Lengths are in mm.", true));

        /// <summary>The BBS keeps calculated bars even when a collision prevents a drawing.</summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void RetainedBars(bool apart)
        {
            var tables = RebarXSheetsTests.Copies(2);
            tables[2] = Sheet.Read(RebarXTables.SpiralZones, Sheet.Row("P1", 1, 18000, 12, 12),
                Sheet.Row("P2", 1, 18000, 12, 150));
            var page = Sheets(tables);
            File.WriteAllText(Path.Combine(folder, "Bridge - P1 - Sheet 1.dwg"), "the drawing before its bars ran into each other");
            var plan = RebarXFolder.Of(page, folder, "Bridge", null, apart, default);
            var byName = plan.Files.ToDictionary(f => Path.GetFileName(f.Key), f => f.Value);
            var form = byName[apart ? "Bridge - P1 - Bar schedule.pdf" : "Bridge - Bar schedule.pdf"];
            using var pdf = UglyToad.PdfPig.PdfDocument.Open(plan.Pdf(form, default));
            var text = pdf.GetPage(1).Text.Replace(" ", "");
            Assert.Contains("MEMBER:PILETYPEP1", text);
            Assert.Contains("DRAWINGNO:P1", text);
            Assert.Equal(apart ? 1 : 2, pdf.NumberOfPages);
            foreach (string ext in new[] { ".dwg", ".dxf", ".pdf" })
                Assert.DoesNotContain(byName.Keys, n => n.StartsWith("Bridge - P1 - Sheet ") && n.EndsWith(ext));
            Assert.All(plan.Pages.Where(p => p.Draw != null), p => Assert.Equal("P2", p.Type.Mark));
            Assert.Contains(apart ? "Bridge - P2 - Sheet 1.pdf" : "Bridge - Drawings.pdf", byName.Keys);
            var workbook = plan.Excel(byName["Bridge - Bar schedule.xlsx"], new ResultWorkbook(), new Hash(), default);
            using var zip = new System.IO.Compression.ZipArchive(new MemoryStream(workbook));
            using var reader = new StreamReader(zip.GetEntry("xl/workbook.xml").Open());
            Assert.Contains("P1 bar schedule", reader.ReadToEnd());
            Assert.Equal(new[] { "Bridge - P1 - Sheet 1.dwg" }, plan.Left());
            var skipped = page.Schedule.Types.Single(t => t.Mark == "P1");
            Assert.NotEmpty(skipped.Bars);
            Assert.True(page.Read.IsWritten(skipped));
            Assert.Contains(plan.Files, f => f.Value.Format == RebarXFolder.Kind.Workbook);
            Assert.Equal("RebarX left out the drawings for P1 (bars run into each other) but kept its bars in the PDF and Excel bar schedules.", plan.Skipped);
        }

        /// <summary>A refused pile is identified even when no files can be made.</summary>
        [Theory]
        [InlineData(null)]
        [InlineData("P4")]
        public void NamesSkippedType(string mark)
        {
            var sheets = Sheets(Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P4", 1200, 75, null, 4), Example.Rows()[PileTables.Types][0]));
            var plan = RebarXFolder.Of(sheets, folder, "Bridge", mark, false, default);
            Assert.Contains("P4", plan.Skipped);
            Assert.Contains(Assert.Single(sheets.Drawings.LeftOut).Why, plan.Skipped);
            Assert.Equal(mark != null, plan.Files.Count == 0);
        }
    }
}
