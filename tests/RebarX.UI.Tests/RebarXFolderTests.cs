using System;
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
                workbook: new mbi.project.file.ResultWorkbook(), hasher: new Hash());
            Assert.Null(await export.Folder(Sheets(), null, "Bridge", false, null, default));
            Assert.Same(error, logger.Cause);
            Assert.Contains(nameof(IndexOutOfRangeException), logger.Text);
            Assert.Equal("RebarX could not export the files. Open Log Viewer for details.", Assert.Single(dialogs.Errors).Item2);
        }

        // The window's thread. What escapes a callback posted to it ends Excel.
        private sealed class WindowThread : SynchronizationContext
        {
            internal readonly ConcurrentQueue<Exception> Escaped = new ConcurrentQueue<Exception>();

            /// <inheritdoc/>
            public override void Post(SendOrPostCallback run, object state)
            {
                try { run(state); }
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
                workbook: new mbi.project.file.ResultWorkbook(), hasher: new Hash());
            var before = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(window);
            Task<FolderResult> task;
            try { task = export.Folder(Sheets(), "P1", "Bridge", false, _ => throw error, default); }
            finally { SynchronizationContext.SetSynchronizationContext(before); }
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
            internal Func<IOException> Failure;

            /// <inheritdoc/>
            public IDisposable After(TimeSpan delay, Action action) => throw new NotSupportedException();

            /// <inheritdoc/>
            public Task<T> Background<T>(Func<Task<T>> work) => Task.FromException<T>(Failure());
        }

        /// <summary>A concurrent stop must not hide the only path to the earlier copy.</summary>
        [Fact]
        public async Task RecoveryAfterStop()
        {
            using var stop = new CancellationTokenSource();
            var dialogs = new RebarXExportTests.Dialogs { Folder = folder };
            var scheduler = new Interrupted { Failure = () => { stop.Cancel(); return FailedRestore(); } };
            var export = new RebarXExport(dialogs, null, () => scheduler, workbook: new mbi.project.file.ResultWorkbook(), hasher: new Hash());
            Assert.Null(await export.Folder(Sheets(), null, "Bridge", false, null, stop.Token));
            Assert.Contains(Assert.Single(Directory.GetFiles(folder, "*.bak")), Assert.Single(dialogs.Errors).Item2);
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
            using var context = new System.Windows.Forms.WindowsFormsSynchronizationContext();
            SynchronizationContext.SetSynchronizationContext(context);
            var rows = Example.Rows()[PileTables.Piles].Append(Sheet.Row("New")).ToArray();
            var page = Sheets(Sheet.Read(RebarXTables.Piles, rows));
            var typed = new mbi.rebarx.ui.results.TypedRow(PileTables.Piles, page.Read.Snapshot.Tables[PileTables.Piles].Rows.Last().SheetRow);
            var dialogs = new RebarXExportTests.Dialogs { Folder = folder, Choosing = () => page.Read.Typed = typed };
            var export = new RebarXExport(dialogs, null, () => new RebarXExportTests.Pool(),
                workbook: new mbi.project.file.ResultWorkbook(), hasher: new Hash());
            var task = export.Folder(page, null, "Bridge", false, null, default);
            var watch = Stopwatch.StartNew();
            while (!task.IsCompleted && watch.Elapsed.TotalSeconds < 90) { System.Windows.Forms.Application.DoEvents(); Thread.Sleep(1); }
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

        /// <summary>The folder holds every picture its DWG and DXF files name, and only those.</summary>
        [Fact]
        public void LogosAreSavedBesideTheDrawings()
        {
            var book = Example.Workbook(Sheet.Read(RebarXTables.Parties, Sheet.Row("Owner", "Sample"), Sheet.Row("Contractor", "Sample")));
            var read = RebarXRead.Of(RebarXTables.All.ToDictionary(s => s, s => ReadResult.Of(book.Tables[s.TableId])), new Hash());
            using var bitmap = new System.Drawing.Bitmap(20, 20);
            using var png = new MemoryStream();
            bitmap.Save(png, System.Drawing.Imaging.ImageFormat.Png);
            // One company in two roles.
            var logo = new[] { new ImageData(png.ToArray()) };
            var page = RebarXSheets.Of(read, data: PartyLogos.Write(new Dictionary<PartyRole, IReadOnlyList<ImageData>>
                { [PartyRole.Owner] = logo, [PartyRole.Contractor] = logo }));
            for (int run = 0; run < 2; run++)
            {
                var plan = RebarXFolder.Of(page, folder, "Bridge", null, true, default);
                FileSet.Write("RebarX", plan.Targets(new mbi.project.file.ResultWorkbook(), new Hash(), default).ToArray(), default);
            }
            var named = new List<string>();
            foreach (string path in Directory.GetFiles(folder, "*.dxf"))
            {
                var dxf = ACadSharp.IO.DxfReader.Read(path, null).Entities.OfType<ACadSharp.Entities.RasterImage>().ToArray();
                var dwg = ACadSharp.IO.DwgReader.Read(Path.ChangeExtension(path, ".dwg"), null).Entities.OfType<ACadSharp.Entities.RasterImage>().ToArray();
                Assert.Equal(2, dxf.Length);
                string name = Assert.Single(dxf.Concat(dwg).Select(i => Path.GetFileName(i.Definition.FileName)).Distinct());
                named.Add(name);
                Assert.Equal(png.ToArray(), File.ReadAllBytes(Path.Combine(folder, name)));
            }
            Assert.NotEmpty(named);
            Assert.Equal(named.OrderBy(n => n), Directory.GetFiles(folder, "*.png").Select(Path.GetFileName).OrderBy(n => n));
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
            using var context = new System.Windows.Forms.WindowsFormsSynchronizationContext();
            SynchronizationContext.SetSynchronizationContext(context);
            using var process = Process.GetCurrentProcess();
            var page = Sheets(RebarXSheetsTests.Copies(30));
            var dialogs = new RebarXExportTests.Dialogs { Folder = folder, Replace = () => true };
            var export = new RebarXExport(dialogs, null, () => new RebarXExportTests.Pool(),
                workbook: new mbi.project.file.ResultWorkbook(), hasher: new Hash());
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
                    System.Windows.Forms.Application.DoEvents();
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
            using var context = new System.Windows.Forms.WindowsFormsSynchronizationContext();
            SynchronizationContext.SetSynchronizationContext(context);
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
                workbook: new mbi.project.file.ResultWorkbook(), hasher: new Hash());
            var path = Path.Combine(folder, "Bridge - Drawings.pdf");
            File.WriteAllText(path, "before");
            var task = export.Folder(Sheets(), null, "Bridge", false, s =>
            {
                Assert.Equal(thread, Environment.CurrentManagedThreadId);
                last = s;
            }, stop.Token);
            Assert.False(task.IsCompleted);
            var watch = Stopwatch.StartNew();
            while (!task.IsCompleted && watch.Elapsed.TotalSeconds < 90) { System.Windows.Forms.Application.DoEvents(); Thread.Sleep(1); }
            Assert.True(task.IsCompleted);
            var message = task.GetAwaiter().GetResult();
            Assert.Empty(dialogs.Errors);
            Assert.Equal(1, asked);
            Assert.NotNull(last);
            if (close)
            {
                Assert.True(cleanedWhileOpen);
                Assert.Null(message);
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
            Assert.Equal(4, count);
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
                s => ReadResult.Of(book.Tables[s.TableId])), TextHasher.Instance));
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
                    : ReadResult.Fail(WriteOutcome.Missing, null)), TextHasher.Instance));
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
                string sheet = "Bridge - A_1 - Sheet " + (refused ? 1 : 3);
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
                    if (file.Value.Format != RebarXFolder.Kind.Warnings) File.WriteAllText(file.Key, "first");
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
        [InlineData(null, false, 15)]
        [InlineData(null, true, 22)]
        [InlineData("P2", false, 7)]
        [InlineData("P2", true, 8)]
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
                foreach (int n in new[] { 2 * i - 1, 2 * i })
                {
                    string sheet = type + "Sheet " + n;
                    Assert.Contains(sheet + ".dwg", names);
                    Assert.Contains(sheet + ".dxf", names);
                    if (apart) Assert.Contains(sheet + ".pdf", names);
                }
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
            Assert.EndsWith("Bridge - P1 - Drawings.pdf and 2 more. Delete them if you no longer need them.", plan.EarlierFiles());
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
            "RebarX left out the drawings for P1 (its Cage length, 9 mm, is too short to draw) but kept its bars in the Excel schedule.",
            RebarXFolder.Reason("P1", "P1 has no Sheet 1: its Cage length, 9 mm, is too short to draw. Lengths are in mm.", true));

        /// <summary>The BBS keeps calculated bars even when a collision prevents a drawing.</summary>
        [Fact]
        public void RetainedBars()
        {
            var tables = RebarXSheetsTests.Copies(2);
            tables[2] = Sheet.Read(RebarXTables.SpiralZones, Sheet.Row("P1", 1, 18000, 12, 12),
                Sheet.Row("P2", 1, 18000, 12, 150));
            var page = Sheets(tables);
            File.WriteAllText(Path.Combine(folder, "Bridge - P1 - Sheet 1.dwg"), "the drawing before its bars ran into each other");
            var plan = RebarXFolder.Of(page, folder, "Bridge", null, true, default);
            Assert.Equal(new[] { "Bridge - P1 - Sheet 1.dwg" }, plan.Left());
            var skipped = page.Schedule.Types.Single(t => t.Mark == "P1");
            Assert.NotEmpty(skipped.Bars);
            Assert.True(page.Read.IsWritten(skipped));
            Assert.Contains(plan.Files, f => f.Value.Format == RebarXFolder.Kind.Workbook);
            Assert.Equal("RebarX left out the drawings for P1 (bars run into each other) but kept its bars in the Excel schedule.", plan.Skipped);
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
