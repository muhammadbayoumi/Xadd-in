using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbi.gallery;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.project.file;
using mbi.rebarx.ui;
using mbi.window.web;
using mbi.window.webview;
using mbiXaddin.PlatformBridge;
using Xunit;
using Xunit.Abstractions;
using static Gallery.Tests.WebRunTests;

namespace Gallery.Tests
{
    [Collection(RealBrowserTests.Name)]
    public class WebProjectsTests
    {
        private readonly ITestOutputHelper output;
        public WebProjectsTests(ITestOutputHelper output) => this.output = output;

        private sealed class Log : IModuleLog
        {
            private readonly ITestOutputHelper output;
            internal readonly ConcurrentQueue<string> Problems = new ConcurrentQueue<string>();
            internal Log(ITestOutputHelper output) => this.output = output;
            public void Info(string message) => output.WriteLine(message);
            public void Warning(string message) => Problems.Enqueue(message);
            public void Error(string message, Exception exception) => Problems.Enqueue(message + " " + exception);
        }

        private sealed class Host : IWindowHost
        {
            internal string File;
            public void AskWhere(string name, string path, Action<string, bool> chosen) => chosen(File, false);
            public void AskWhatToOpen(Action<string> chosen) => chosen(File);
            public void Minimize() { }
            public void ComeInSight() { }
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr command, IntPtr data);

        [RealBrowserFact]
        public void Save_retry_recover_discard_and_close() => Sta.Run(() =>
        {
            string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            var host = new Host { File = Path.Combine(root, PilesPage.Tower) };
            var log = new Log(output);
            var owner = WebProduct.RebarX(log);
            string folder = Path.Combine(root, "projects");
            try
            {
                using var engine = new WebEngine(root, HoldWatch.Instance);
                void Run(Action<WebWindow, Projects> walk, string path = null)
                {
                    using var copies = new RecoveryFolder(folder, log);
                    var projects = WebProduct.ProjectsFor(owner, log, copies);
                    try
                    {
                        var first = path == null ? null : WebProduct.OpenFile(projects, path);
                        using var window = WebProduct.OpenProjects("clay.dark", engine, new ShellSettingsFile(root, log), log, owner, projects, first, host).Window;
                        Until(() => Core(window) != null);
                        walk(window, projects);
                        if (!window.IsDisposed) window.Close();
                    }
                    finally { WebProduct.End(projects); }
                }

                void OnDisk(int diameter)
                {
                    using var fresh = WebProduct.ProjectsFor(owner, log);
                    Check(fresh.OpenAsync(host.File).Result.Project, diameter);
                }

                Run((window, projects) =>
                {
                    var start = new PilesPage(window, null);
                    Wait(start, "document.body.innerText.includes('Start or open a project')");
                    start.Paint();
                    start.Press("Ctrl+n");
                    Wait(start, "!!document.querySelector('.table-new')");
                    var page = new PilesPage(window, projects.All.Single());
                    page.Click("document.querySelector('.table-new [data-at=\"0\"]')");
                    page.Press("P", "1", "Tab", "1", "2", "0", "0", "Tab", "Tab", "1", "8", "0", "0", "0", "Enter");
                    page.Press("Ctrl+s");
                    Saved(page);
                    OnDisk(1200);

                    var saved = page.Project.SavedAt;
                    Change(page, "1300");
                    page.Press("Ctrl+s");
                    Until(() => page.Project.SavedAt != saved);
                    Saved(page);
                    OnDisk(1300);

                    using (File.Open(host.File, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    {
                        Change(page, "1400");
                        page.Press("Ctrl+s");
                        Wait(page, "document.body.innerText.includes(\"'Tower A.xlsx' is open in another program, such as Excel. Close it there, then save again.\")");
                        Assert.Contains("Save as…", page.Read<string>("document.body.innerText"));
                    }
                    Button(page, "Save again");
                    Saved(page);
                    OnDisk(1400);
                    Change(page, "1500");
                    page.Press("Enter");
                    Wait(page, "document.body.innerText.includes('Unsaved changes')");
                    Check(page.Project, 1500);
                });

                Run((window, projects) =>
                {
                    Until(() => projects.All.Count == 1);
                    var back = new PilesPage(window, projects.All.Single());
                    Wait(back, @"/Tower A has unsaved changes from \d\d:\d\d\./.test(document.body.innerText)");
                    Check(back.Project, 1500);
                    Button(back, "Discard…");
                    Button(back, "Discard");
                    Until(() => projects.All.Count == 1 && projects.All.Single() != back.Project);
                    var page = new PilesPage(window, projects.All.Single());
                    Check(page.Project, 1400);
                    Wait(page, "document.querySelector('.table-grid tr[data-row] [data-at=\"1\"]')?.textContent === '1,400'");
                    Change(page, "1600");
                    page.Press("Enter");
                    Wait(page, "document.body.innerText.includes('Unsaved changes')");
                    Check(page.Project, 1600);
                    SendMessage(window.Handle, 0x112, new IntPtr(0xF060), IntPtr.Zero);
                    Button(page, "Don't save");
                    Until(() => window.IsDisposed);
                });

                using var store = new RecoveryFolder(folder, log);
                using var list = WebProduct.ProjectsFor(owner, log, store);
                Assert.Empty(list.BringBackAsync().Result);
                Run((window, projects) =>
                {
                    var page = new PilesPage(window, projects.All.Single());
                    Wait(page, "document.querySelector('.top-title')?.textContent === 'Tower A / Pile types'");
                    Check(page.Project, 1400);
                    Assert.DoesNotContain("This is a copy", page.Read<string>("document.body.innerText"));
                }, host.File);
                Assert.Empty(log.Problems);
            }
            finally
            {
                WebEngine.ReleaseAbandoned();
                Until(() =>
                {
                    try { Directory.Delete(root, true); return true; }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return false; }
                });
            }
        }, TimeSpan.FromSeconds(400));

        // As the program does it: on the window's thread, before its first message, where the forms have made that thread's context already.
        [Fact]
        public void A_workbook_on_the_command_line_comes_with_its_unsaved_work_and_one_that_cannot_be_opened_says_why() => Sta.Run(() =>
        {
            string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName, file = Path.Combine(root, PilesPage.Tower);
            var log = new Log(output);
            var owner = WebProduct.RebarX(log);
            using var form = new Form();
            Assert.IsType<WindowsFormsSynchronizationContext>(SynchronizationContext.Current);
            try
            {
                using (var copies = new RecoveryFolder(Path.Combine(root, "projects"), log))
                {
                    var projects = WebProduct.ProjectsFor(owner, log, copies);
                    OpenProject made = projects.New(owner.Product);
                    Assert.Equal(FileProblem.None, projects.SaveAsAsync(made, file, false).Result.Problem);
                    TypeP7(made);
                    WebProduct.End(projects);
                }

                using (var copies = new RecoveryFolder(Path.Combine(root, "projects"), log))
                {
                    var projects = WebProduct.ProjectsFor(owner, log, copies);
                    OpenProject first = WebProduct.OpenFile(projects, file);
                    var types = first.Edits.Current.Tables[RebarXTables.PileTypes.TableId];
                    Assert.Equal("P7", Assert.Single(types.Rows)[types.Headers[0]].Text);
                    Assert.True(first.HasUnsavedWork);

                    var refused = Assert.Throws<InvalidOperationException>(() => WebProduct.OpenFile(projects, Path.Combine(root, "None.xlsx")));
                    Assert.Contains("'None.xlsx'", refused.Message);
                    Assert.Same(first, Assert.Single(projects.All));
                    WebProduct.End(projects);
                }
                Assert.Empty(log.Problems);
            }
            finally { Directory.Delete(root, true); }
        });

        // A disk that never answers: the program ends all the same, and nothing is thrown over the user's closed window.
        [Fact]
        public void The_end_waits_five_seconds_for_a_copy_and_no_longer()
        {
            var log = new Log(output);
            var owner = WebProduct.RebarX(log);
            var projects = WebProduct.ProjectsFor(owner, log, new SilentCopies());
            TypeP7(projects.New(owner.Product));
            var clock = Stopwatch.StartNew();
            WebProduct.End(projects);
            Assert.InRange(clock.Elapsed.TotalSeconds, 4.9, 15);
            Assert.Throws<ObjectDisposedException>(() => projects.New(owner.Product));
        }

        private static void TypeP7(OpenProject project)
        {
            string table = RebarXTables.PileTypes.TableId;
            var cells = new Dictionary<string, CellValue> { [project.Edits.Current.Tables[table].Headers[0]] = CellValue.FromText("P7") };
            Assert.Equal(EditStatus.Written, project.Edits.Submit(new EditBatch("Type").InsertRow(table, 0, cells)).Status);
        }

        private sealed class SilentCopies : IRecoveryCopies
        {
            private readonly TaskCompletionSource<string> _never = new TaskCompletionSource<string>();
            public Task<string> KeepAsync(string id, RecoveryCopy copy) => _never.Task;
            public Task<string> ForgetAsync(string id) => _never.Task;
            public Task<IReadOnlyList<KeyValuePair<string, RecoveryCopy>>> TakeOverAsync() => throw new NotSupportedException();
        }

        private static void Check(OpenProject project, int diameter)
        {
            var table = project.Edits.Current.Tables[RebarXTables.PileTypes.TableId];
            var row = Assert.Single(table.Rows);
            Assert.Equal("P1", row[table.Headers[0]].Text);
            Assert.Equal(diameter, row[table.Headers[1]].Number);
            Assert.Equal(18000, row[table.Headers[3]].Number);
        }

        private static void Change(PilesPage page, string diameter)
        {
            const string cell = "document.querySelector('.table-grid tr[data-row] [data-at=\"1\"]')";
            Wait(page, "!!" + cell);
            page.Click(cell);
            page.Press(diameter.Select(c => c.ToString()).ToArray());
            Wait(page, $"document.querySelector('.table-editor input')?.value === '{diameter}'");
            Wait(page, "[...document.querySelectorAll('button')].some(b => (b.ariaLabel ?? b.innerText.trim()) === 'Save' && !b.disabled && b.getAttribute('aria-disabled') !== 'true')");
        }

        private static void Saved(PilesPage page)
        {
            Wait(page, "document.querySelector('.top-title')?.textContent === 'Tower A / Pile types' && document.body.innerText.includes('Saved ')");
            Assert.DoesNotContain("This is a copy", page.Read<string>("document.body.innerText"));
        }

        private static void Button(PilesPage page, string text)
        {
            string button = $"[...document.querySelectorAll('button')].find(b => b.innerText.trim() === \"{text}\" && b.getClientRects().length)";
            Wait(page, "!!" + button);
            page.Click(button);
        }

        private static void Wait(PilesPage page, string condition)
        {
            var clock = Stopwatch.StartNew();
            Until(() => Core(page.Window) != null && page.Is(condition) || clock.Elapsed.TotalSeconds > 20);
            Assert.True(page.Is(condition), condition + Environment.NewLine + page.Read<string>("document.body.innerText"));
        }
    }
}
