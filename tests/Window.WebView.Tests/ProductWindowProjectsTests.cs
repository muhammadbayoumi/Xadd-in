using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.project.file;
using mbi.samples;
using mbi.window.core;
using mbi.window.web;
using mbi.window.webview;
using Xunit;

namespace Window.WebView.Tests
{
    [Collection(ActiveWindowTests.Name)]
    public sealed class ProductWindowProjectsTests : IDisposable, IWindowHost, IValidationScheduler, ISpreadsheet
    {
        private readonly string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        private string FileName => Path.Combine(folder, "Tower A.xlsx");
        private readonly RecordingLog log = new();
        private readonly SampleProject sample;
        private readonly Projects projects;
        private readonly ProductWindow product;
        private WebWindow Window => product.Window;
        private FakeBrowser browser;
        private string choice;
        private int read, dialogs, fronts, listeners;
        private Action during;
        private readonly List<string> found = new();
        private string Frame => browser.Did.LastOrDefault(m => m.StartsWith("{\"t\":\"frame\"")) ?? "";
        private bool Asking => Frame.Contains("\"ask\":");

        public ProductWindowProjectsTests()
        {
            Directory.CreateDirectory(folder);
            sample = DuctX.Sample(this);
            projects = List();
            var api = new FakeWindows();
            product = new ProductWindow(api, api, new FakeFrame(),
                w => new WebPage(w, log, () => browser = new FakeBrowser(api), () => Task.CompletedTask, 30000),
                new Store(), log, "DuctX", FakeWindows.Near, "web",
                s => WindowTheme.ForSettings(s.Look, s.Theme, false, 4, true), "DuctX", "1", NumberFormatInfo.InvariantInfo,
                File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
        }

        private Projects List() => new(new[] { new DuctX() }, new ProjectFiles(), sample, this, sample,
            () => DateTimeOffset.Now, TimeSpan.Zero);

        public void Dispose()
        {
            Window.Dispose();
            projects.Dispose();
            sample.Dispose();
            Directory.Delete(folder, true);
            Assert.Empty(log.Errors);
        }

        private static FrameProject Make(OpenProject project)
        {
            var pages = new DuctX().CreatePages(project, project.Work);
            return new FrameProject(project, pages, Array.Empty<string>(), () => "Wrong", pages.Dispose);
        }

        [Fact]
        public void A_windows_project_passes_on_the_projects_document()
        {
            const string text = "<data xmlns='urn:mbi:project' version='1'/>";
            OpenProject project = projects.New(projects.Products.Single());
            using var shown = new WindowProject(project, (Validator)project.Findings, Window, log);
            int told = 0;
            void Told() => told++;
            shown.DataChanged += Told;
            Assert.Null(shown.ProjectData);
            Assert.Equal(EditStatus.Written, shown.ReplaceData("Add", text).Status);
            Assert.Equal((text, text, 1), (project.ProjectData, shown.ProjectData, told));
            shown.DataChanged -= Told;
            project.ReplaceData("Remove", null);
            Assert.Equal((null, 1), (shown.ProjectData, told));

            using var none = new WindowProject(sample, (Validator)sample.Findings, Window, log);
            none.DataChanged += Told;
            none.DataChanged -= Told;
            Assert.Null(none.ProjectData);
            Assert.Throws<NotSupportedException>(() => none.ReplaceData("Add", text));
        }

        private void Start(bool ready = true, bool follow = true)
        {
            if (follow) product.Follow(new WindowProjects(projects, Make, this), this);
            product.Open();
            Pump();
            if (ready) Ready();
        }

        private void Ready()
        {
            read = 0;
            browser.Send("{\"t\":\"ready\",\"v\":1,\"protocol\":1}");
            Pump();
        }

        private void Change()
        {
            if (projects.All.Count == 0 && Frame != "") Press("projects.new");
            var project = projects.All.SingleOrDefault() ?? projects.New(projects.Products.Single());
            if (project.Path == null)
                project.Edits.Submit(new EditBatch("Size").InsertRow("sizes", 0, new Dictionary<string, CellValue>
                {
                    ["Size"] = CellValue.FromText("A"), ["Width"] = CellValue.FromNumber(600), ["Height"] = CellValue.FromNumber(300)
                }));
            project.Edits.Submit(new EditBatch("Insert").InsertRow("ducts", 0, new Dictionary<string, CellValue>
            {
                ["Mark"] = CellValue.FromText(project.Path == null ? "D-01" : "D-02"),
                ["Size"] = CellValue.FromText("A"), ["Length"] = CellValue.FromNumber(4200)
            }));
            Pump();
        }

        private void Pump()
        {
            Application.DoEvents();
            while (!Window.IsDisposed && read < browser.Did.Count)
            {
                string message = browser.Did[read++];
                if (!message.StartsWith("{\"t\":\"finish\"")) continue;
                int turn = PageMessage.Read(message).Number("turn");
                browser.Send("{\"t\":\"finished\",\"v\":1,\"turn\":" + turn + "}");
                Application.DoEvents();
            }
        }

        private void Wait(Func<bool> done) => Assert.True(SpinWait.SpinUntil(() => { Pump(); return done(); }, 10000));

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
        private void CloseByUser() => SendMessage(Window.Handle, 0x112, new IntPtr(0xF060), IntPtr.Zero);

        private void Press(string id)
        {
            var button = Regex.Match(Frame, "\"" + Regex.Escape(id) + "\",\"press\":(\\d+)");
            Assert.True(button.Success, id);
            int before = dialogs;
            browser.Send("{\"t\":\"press\",\"v\":1,\"button\":" + button.Groups[1].Value + ",\"confirmed\":false}");
            // WebPage posts the press. Check at the end of that turn, before a posted dialog or close.
            int? during = null;
            Window.Post(() => during = dialogs);
            Pump();
            Assert.Equal(before, during);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void No_changes_close_without_a_question(bool follow)
        {
            Start(follow: follow);
            CloseByUser();
            if (follow) Assert.False(Window.IsDisposed);
            Pump();
            Assert.True(Window.IsDisposed);
            Assert.DoesNotContain(browser.Did, m => m.Contains("\"ask\":"));
        }

        /// <summary>The host ends Excel's workbooks as the window is disposed (#2681): nothing of the window hears them any more by then.</summary>
        [Fact]
        public void The_list_has_let_go_of_the_program_when_the_host_hears_the_end()
        {
            Start();
            Assert.NotEqual(0, listeners);
            int atEnd = -1;
            Window.Disposed += (s, e) => atEnd = listeners;
            Window.Dispose();
            Assert.Equal(0, atEnd);
        }

        /// <summary>The host says that the product's button was pressed in Excel, and the list looks at the workbook in front there.</summary>
        [Fact]
        public void A_press_in_Excel_reaches_the_list()
        {
            product.Pressed();
            Assert.Equal(0, fronts);
            Start();
            product.Pressed();
            Assert.Equal(1, fronts);
            Assert.Contains("\"page\":\"projects\"", Frame);
        }

        [Fact]
        public void Open_asks_for_a_file_after_the_press()
        {
            product.Follow(new WindowProjects(projects, Make), this);
            Start(follow: false);
            Press("projects.open");
            Assert.Equal(1, dialogs);
            Assert.Empty(projects.All);
        }

        [Fact]
        public void After_the_answer_the_close_still_waits_for_a_hung_browser()
        {
            Start();
            Change();
            CloseByUser();
            Pump();
            Assert.True(Asking);
            browser.HungSince = true;
            Press("second");
            Assert.Empty(projects.All);
            Assert.Equal(0, Window.Opacity);
            Assert.False(Window.IsDisposed);
            browser.Answered = true;
            Wait(() => Window.IsDisposed);
        }

        [Fact]
        public void Repeated_close_asks_once_and_cancel_keeps_the_change()
        {
            Start();
            Change();
            CloseByUser();
            Pump();
            Assert.True(Asking);
            Assert.True(Window.Visible);
            Assert.Equal(1, Window.Opacity);
            int before = browser.Did.Count;
            CloseByUser();
            Pump();
            Assert.DoesNotContain(browser.Did.Skip(before), m => m.Contains("\"ask\":"));
            Press("cancel");
            Assert.False(Asking);
            Assert.True(Window.Visible);
            Assert.True(projects.All.Single().HasUnsavedWork);
        }

        [Fact]
        public void Dont_save_leaves_the_file_alone_and_a_veto_allows_another_question()
        {
            Start();
            Change();
            choice = FileName;
            Press("project.save");
            Wait(() => projects.All.Single().Path != null);
            byte[] saved = File.ReadAllBytes(FileName);
            Change();
            bool refuse = true;
            Window.FormClosing += (_, e) => e.Cancel = refuse;
            CloseByUser();
            Pump();
            Press("second");
            Assert.True(Window.Visible);
            Assert.Empty(projects.All);
            Assert.Equal(saved, File.ReadAllBytes(FileName));
            refuse = false;
            Change();
            CloseByUser();
            Pump();
            Assert.True(Asking);
            Press("second");
            Assert.True(Window.IsDisposed);
            Assert.Empty(projects.All);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task Save_closes_only_after_success(bool success)
        {
            Start();
            Change();
            choice = success ? FileName : Path.Combine(folder, "missing", "Tower A.xlsx");
            CloseByUser();
            Pump();
            Press("action");
            Wait(() => Window.IsDisposed || Frame.Contains("project.not-saved"));
            Assert.Equal(1, dialogs);
            Assert.Equal(success, Window.IsDisposed);
            if (success)
            {
                Assert.Empty(projects.All);
                using var other = List();
                var opening = other.OpenAsync(FileName);
                Wait(() => opening.IsCompleted);
                Assert.Equal(600, (await opening).Project.Edits.Current.Tables["sizes"].Rows.First()["Width"].Number);
            }
            else
            {
                Assert.True(Window.Visible);
                Assert.True(projects.All.Single().HasUnsavedWork);
            }
        }

        [Theory]
        [InlineData("loading")]
        [InlineData("given up")]
        [InlineData("program")]
        [InlineData("silent")]
        [InlineData("waiting")]
        public void Close_without_a_question_preserves_the_project(string how)
        {
            Start(how != "loading");
            Change();
            if (how == "given up")
                for (int i = 0; i < 5; i++) { browser.End(PageRepair.NewBrowser); Pump(); }
            if (how == "waiting")
            {
                CloseByUser();
                Application.DoEvents();
                Assert.Contains(browser.Did, m => m.StartsWith("{\"t\":\"finish\""));
                Assert.True(Window.Visible);
                Assert.Equal(1, Window.Opacity);
            }
            if (how == "silent" || how == "waiting")
            {
                Window.BrowserSilent = () => !browser.Answered;
                browser.Answered = false;
                CloseByUser();
                Assert.Equal(0, Window.Opacity);
                browser.Answered = true;
                Assert.True(SpinWait.SpinUntil(() => { Application.DoEvents(); return Window.IsDisposed; }, 10000));
            }
            else if (how == "program") Window.Close();
            else CloseByUser();
            Assert.True(Window.IsDisposed);
            Assert.DoesNotContain(browser.Did, m => m.Contains("\"ask\":"));
            Assert.True(projects.All.Single().HasUnsavedWork);
        }

        // As the product calls it: with the window's own host.
        [Fact]
        public void With_its_own_host_the_window_asks_in_sight_and_closes()
        {
            product.Follow(new WindowProjects(projects, Make, this));
            Start(follow: false);
            Change();
            Window.WindowState = FormWindowState.Minimized;
            CloseByUser();
            Wait(() => Asking);
            Pump();
            Assert.Equal(FormWindowState.Normal, Window.WindowState);
            Press("second");
            Assert.True(Window.IsDisposed);
            Assert.Empty(projects.All);
        }

        // The taskbar closes a window that is minimized, and nobody would see the question, or why it did not close.
        [Fact]
        public void A_minimized_window_comes_in_sight_with_the_question_and_with_a_save_that_failed()
        {
            Start();
            Change();
            Window.WindowState = FormWindowState.Minimized;
            CloseByUser();
            Wait(() => Asking);
            Pump();
            Assert.Equal(FormWindowState.Normal, Window.WindowState);
            Window.WindowState = FormWindowState.Minimized;
            CloseByUser();
            Pump();
            Assert.Equal(FormWindowState.Normal, Window.WindowState);
            choice = Path.Combine(folder, "missing", "Tower A.xlsx");
            during = () => Window.WindowState = FormWindowState.Minimized;
            Press("action");
            Wait(() => Frame.Contains("project.not-saved"));
            Pump();
            Assert.Equal(FormWindowState.Normal, Window.WindowState);
        }

        [Fact]
        public void A_minimized_window_with_nothing_unsaved_closes_where_it_is()
        {
            Start();
            var states = new List<FormWindowState>();
            Window.WindowState = FormWindowState.Minimized;
            Window.Resize += (_, _) => states.Add(Window.WindowState);
            CloseByUser();
            Pump();
            Assert.True(Window.IsDisposed);
            Assert.DoesNotContain(FormWindowState.Normal, states);
        }

        private bool ClosesIn(int ms) => SpinWait.SpinUntil(() => { Application.DoEvents(); return Window.IsDisposed; }, ms);

        // Its script never ends, and its browser answers all the same. It neither draws the question nor finishes what is typed; or it does
        // that, and hangs then.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_page_that_hangs_does_not_keep_the_window_open(bool finishes)
        {
            Start();
            Change();
            browser.PageHangs = true;
            CloseByUser();
            if (finishes) Pump();
            Assert.Equal(finishes, Asking);
            Assert.False(ClosesIn(3000));
            Assert.True(Window.Visible);
            Assert.True(ClosesIn(8000));
            Assert.True(projects.All.Single().HasUnsavedWork);
            Assert.Single(log.Warnings, "The page does not answer. The window closes without its question.");
        }

        // The window closes first, and the log is told last.
        [Fact]
        public void A_log_that_fails_does_not_keep_the_window_of_a_hung_page_open()
        {
            Start();
            Change();
            log.Refusal = new IOException("The disk is full");
            browser.PageHangs = true;
            CloseByUser();
            Assert.True(ClosesIn(10000));
            Assert.True(projects.All.Single().HasUnsavedWork);
            Assert.Contains("The disk is full", Assert.Single(log.Errors));
            log.Errors.Clear();
        }

        [Fact]
        public void A_user_who_thinks_is_never_closed_out()
        {
            Start();
            Change();
            browser.PageHangs = true;
            CloseByUser();
            Pump();
            Assert.True(Asking);
            // It was only slow.
            browser.PageHangs = false;
            browser.AnswerPage();
            Assert.False(ClosesIn(8000));
            Assert.True(Asking);
            // It hangs with the question in sight: the next X tells.
            browser.PageHangs = true;
            CloseByUser();
            Assert.True(ClosesIn(10000));
            Assert.True(projects.All.Single().HasUnsavedWork);
        }

        // Cancelled, and it hangs just then.
        [Fact]
        public void Cancel_keeps_the_window_open_whatever_the_page_does_then()
        {
            Start();
            Change();
            CloseByUser();
            Pump();
            Assert.True(Asking);
            browser.PageHangs = true;
            CloseByUser();
            Press("cancel");
            Assert.False(ClosesIn(8000));
            Assert.False(Asking);
            Assert.Empty(log.Warnings);
        }

        // The question is of one project that the user closes, and the X came over it.
        [Theory]
        [InlineData("cancel")]
        [InlineData("second")]
        [InlineData(null)]
        public void An_answer_about_one_project_ends_the_wait_of_an_X_too(string answer)
        {
            Start();
            Change();
            Press("project.close");
            Pump();
            Assert.True(Asking);
            browser.PageHangs = true;
            CloseByUser();
            if (answer != null)
            {
                Press(answer);
                Assert.False(Asking);
            }
            Assert.Equal(answer == null, ClosesIn(8000));
        }

        // Loaded again within the wait: the new page is asked, and not the one that has gone.
        [Fact]
        public void A_page_that_comes_back_is_asked_itself()
        {
            Start();
            Change();
            browser.PageHangs = true;
            CloseByUser();
            Pump();
            browser.PageHangs = false;
            Ready();
            Assert.False(ClosesIn(8000));
            Assert.True(Asking);
        }

        // A page that is slow, and says something in between: its five seconds begin again.
        [Fact]
        public void A_page_that_speaks_within_the_wait_has_its_time_again()
        {
            Start();
            Change();
            browser.PageHangs = true;
            CloseByUser();
            Assert.False(ClosesIn(3500));
            Pump();
            Assert.True(Asking);
            Assert.False(ClosesIn(3000));
            Assert.True(ClosesIn(6000));
        }

        // Its process ended within the wait. The one that loads now was not asked, however long it takes, and shows the question.
        [Fact]
        public void A_page_that_loads_again_is_not_a_silent_one()
        {
            Start();
            Change();
            browser.PageHangs = true;
            CloseByUser();
            Pump();
            browser.End(PageRepair.LoadAgain);
            browser.PageHangs = false;
            Assert.False(ClosesIn(7000));
            Ready();
            Assert.True(Asking);
            Assert.False(ClosesIn(1000));
        }

        // The first is answered and not looked at yet, and the page hangs just then. A third X does not begin the wait again.
        [Fact]
        public void Each_X_asks_a_page_that_owes_no_answer()
        {
            Start();
            Change();
            CloseByUser();
            browser.PageHangs = true;
            CloseByUser();
            Assert.Equal(2, browser.PageAsked);
            Assert.False(ClosesIn(3000));
            CloseByUser();
            Assert.Equal(2, browser.PageAsked);
            Assert.True(ClosesIn(5000));
            Assert.True(projects.All.Single().HasUnsavedWork);
        }

        // A fault as the question is prepared, each time: the user can still close, and the work comes back.
        [Fact]
        public void A_question_that_cannot_be_asked_does_not_keep_the_window_open()
        {
            Start();
            Change();
            Window.BrowserSilent = () => throw new InvalidOperationException("No question");
            CloseByUser();
            Pump();
            Assert.True(Window.IsDisposed);
            Assert.True(projects.All.Single().HasUnsavedWork);
            Assert.Contains("No question", Assert.Single(log.Errors));
            log.Errors.Clear();
        }

        [Fact]
        public void A_replacement_page_shows_the_question_again()
        {
            Start();
            Change();
            CloseByUser();
            Pump();
            Assert.True(Asking);
            var old = browser;
            browser.End(PageRepair.NewBrowser);
            Wait(() => old != browser);
            Ready();
            Assert.True(Asking);
            Press("cancel");
            Assert.True(projects.All.Single().HasUnsavedWork);
        }

        [Fact]
        public void Activation_checks_the_file_once_on_the_next_turn()
        {
            Start();
            Change();
            choice = FileName;
            Press("project.save");
            Wait(() => projects.All.Single().Path != null);
            SendMessage(Window.Handle, 6, IntPtr.Zero, IntPtr.Zero);
            found.Clear();
            SendMessage(Window.Handle, 6, new IntPtr(1), IntPtr.Zero);
            Assert.Empty(found);
            Pump();
            Assert.Equal(FileName, Assert.Single(found));
        }

        void IWindowHost.AskWhere(string name, string path, Action<string, bool> chosen) { dialogs++; during?.Invoke(); chosen(choice, false); }
        void IWindowHost.AskWhatToOpen(Action<string> chosen) { dialogs++; chosen(null); }
        void IWindowHost.Minimize() => Window.WindowState = FormWindowState.Minimized;
        void IWindowHost.ComeInSight() => Window.ComeInSight();
        public string Name => "Sheets";
        public string Glyph => null;
        public IOpenBook Find(string path) { found.Add(path); return null; }
        public IReadOnlyList<IOpenBook> All(out bool isWhole) { isWhole = true; return Array.Empty<IOpenBook>(); }
        public IOpenBook Front() { fronts++; return null; }
        public BookOpening Open(string path) => throw new NotSupportedException();
        public event Action<IOpenBook> Saved { add { listeners++; } remove { listeners--; } }
        public event Action<IOpenBook> Closed { add { listeners++; } remove { listeners--; } }
        public IDisposable After(TimeSpan delay, Action action) => new Idle();
        private sealed class Idle : IDisposable { public void Dispose() { } }
        public Task<T> Background<T>(Func<Task<T>> work) => work();

        private sealed class Store : IShellSettingsStore
        {
            public WindowPlacementRecord ReadWindowPlacement(string layout, string old) => null;
            public void WriteWindowPlacement(WindowPlacementRecord record) { }
            public WindowSettings ReadWindowSettings() => null;
            public KeptParts ReadParts() => null;
            public void ChangeParts(Func<KeptParts, KeptParts> change) { }
            public void ChangeWindowSettings(Func<WindowSettings, WindowSettings> change) { }
            public WindowPlacementRecord ReadPlacement(string module, string layout) => null;
            public void WritePlacement(string module, WindowPlacementRecord record) { }
        }
    }
}
