using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using mbi.gallery;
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
                        if (path != null) Assert.NotNull(projects.OpenAsync(path).Result.Project);
                        using var window = WebProduct.OpenProjects("clay.dark", engine, new ShellSettingsFile(root, log), log, owner, projects, host).Window;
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
                    Wait(page, "document.querySelector('.table-grid tr[data-row] [data-at=\"1\"]')?.textContent === '1400'");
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
            Wait(page, "[...document.querySelectorAll('button')].some(b => b.innerText.trim() === 'Save' && !b.disabled && b.getAttribute('aria-disabled') !== 'true')");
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
