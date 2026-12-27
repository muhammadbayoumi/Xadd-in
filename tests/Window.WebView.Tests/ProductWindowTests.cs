using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.samples;
using mbi.window.core;
using mbi.window.pages;
using mbi.window.web;
using mbi.window.webview;
using Xunit;

namespace Window.WebView.Tests
{
    /// <summary>A whole window with DuctX in it and a browser of the tests' own (#2217).</summary>
    [Collection(ActiveWindowTests.Name)]
    public sealed class ProductWindowTests : IDisposable, IValidationScheduler
    {
        private const string Look = @"{""t"":""theme"",""v"":1}";

        private readonly FakeWindows _windows = new FakeWindows();
        private readonly RecordingLog _log = new RecordingLog();
        private readonly Store _store = new Store();
        private readonly List<FakeBrowser> _made = new List<FakeBrowser>();
        private readonly List<IDisposable> _ends = new List<IDisposable>();
        private Func<Func<Task>, Task> _background = work => work();

        // Without this, an exception that no guard caught opens a dialog that nobody sees.
        public ProductWindowTests() => Application.ThreadException += Unguarded;

        public void Dispose()
        {
            foreach (IDisposable end in Enumerable.Reverse(_ends)) end.Dispose();
            Application.ThreadException -= Unguarded;
        }

        private void Unguarded(object sender, ThreadExceptionEventArgs e) => _log.Errors.Add("Unguarded: " + e.Exception.Message);

        public IDisposable After(TimeSpan delay, Action action) => new Idle();
        private sealed class Idle : IDisposable { public void Dispose() { } }
        public async Task<T> Background<T>(Func<Task<T>> work)
        {
            T result = default(T);
            await _background(async () => result = await work().ConfigureAwait(false)).ConfigureAwait(false);
            return result;
        }

        private sealed class Store : IShellSettingsStore
        {
            public WindowPlacementRecord Place;
            public WindowSettings Settings;
            public KeptParts Parts;
            public readonly List<string> Asked = new List<string>();
            public int Written;

            public WindowPlacementRecord ReadWindowPlacement(string layoutKey, string oldModuleId)
            {
                Asked.Add(layoutKey + "|" + oldModuleId);
                return Place;
            }

            public void WriteWindowPlacement(WindowPlacementRecord record)
            {
                Place = record;
                Written++;
            }

            public WindowSettings ReadWindowSettings() => Settings;
            public KeptParts ReadParts() => Parts;
            public void ChangeParts(Func<KeptParts, KeptParts> change) => Parts = change(Parts ?? KeptParts.Install);
            public void ChangeWindowSettings(Func<WindowSettings, WindowSettings> change) => throw new NotSupportedException();
            public WindowPlacementRecord ReadPlacement(string moduleId, string layoutKey) => throw new NotSupportedException();
            public void WritePlacement(string moduleId, WindowPlacementRecord record) => throw new NotSupportedException();
        }

        private ProductWindow Make(IWindowClipboard clipboard = null)
        {
            var window = new ProductWindow(_windows, _windows, w => new WebPage(w, _log, () =>
            {
                var made = new FakeBrowser(_windows);
                _made.Add(made);
                return made;
            }, () => Task.CompletedTask, 30000), _store, _log, "DuctX", FakeWindows.Near, "web", () => Look, CultureInfo.InvariantCulture.NumberFormat,
                File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")), clipboard: clipboard);
            _ends.Add(window.Window);
            return window;
        }

        private SampleProject Ducts(ProductWindow window, Func<IProductPages, IProductPages> with = null)
        {
            SampleProject sample = DuctX.Sample(this);
            _ends.Insert(0, sample);
            var project = new WindowProject(sample, (Validator)sample.Findings, window.Window, _log);
            IProductPages pages = new DuctX().CreatePages(project, sample.Open);
            window.Add(new FrameProject(project, with == null ? pages : with(pages), new string[0]));
            return sample;
        }

        private static void Pump(Func<bool> until = null)
        {
            Application.DoEvents();
            for (int i = 0; until != null && !until() && i < 500; i++)
            {
                Thread.Sleep(10);
                Application.DoEvents();
            }
        }

        // The names of what the newest browser got since the last time.
        private string[] Got(bool ready = false, WebWindow window = null)
        {
            FakeBrowser browser = _made.Last();
            if (ready) browser.Send(@"{""t"":""ready"",""v"":1,""protocol"":1}");
            Pump();
            // Finish this window's queued sends even if DoEvents returned before their wake-up message.
            if (window != null) window.EndInvoke(window.BeginInvoke(new Action(() => { })));
            string[] got = browser.Did.ToArray();
            browser.Did.Clear();
            return got;
        }

        private static string[] Kinds(IEnumerable<string> messages) => messages.Where(m => m[0] == '{').Select(m => m.Substring(6, m.IndexOf('"', 6) - 6)).ToArray();

        private static void Set(SampleProject project, string column, CellValue value)
        {
            RowSnapshot row = project.Edits.Current.Tables["ducts"].Rows.First();
            Assert.Equal(EditStatus.Written, project.Edits.Submit(new EditBatch(column).Set("ducts", new RowRef(row.Key, row.SheetRow), column, value)).Status);
        }

        [Theory]
        [InlineData(false, false, 12.123456, null)]
        [InlineData(false, true, 12.12, "The numbers were pasted as Excel shows them")]
        [InlineData(true, false, 4200, "Another program is using the clipboard, so nothing was pasted. Try again.")]
        public void Paste_reads_on_the_window_thread_and_reports_failures(bool busy, bool failed, double expected, string words)
        {
            int thread = Environment.CurrentManagedThreadId;
            string Text()
            {
                Assert.Equal(thread, Environment.CurrentManagedThreadId);
                if (busy) throw new ExternalException();
                return "12.12";
            }
            string Spreadsheet(string text, out bool readFailed)
            {
                Assert.Equal(thread, Environment.CurrentManagedThreadId);
                Assert.Equal("12.12", text);
                readFailed = failed;
                const string ns = "urn:schemas-microsoft-com:office:spreadsheet";
                return failed ? null : $"<Workbook xmlns=\"{ns}\" xmlns:ss=\"{ns}\"><Worksheet><Table><Row><Cell>" +
                    "<Data ss:Type=\"Number\">12.123456</Data></Cell></Row></Table></Worksheet></Workbook>";
            }

            ProductWindow window = Make(new WindowClipboard(Text, Spreadsheet));
            SampleProject project = Ducts(window);
            window.Open();
            Got(true);
            string page = FormattableString.Invariant($"{project.Key.Length}:{project.Key}ducts");
            _made[0].Send(new JsonText().Add("t", "paste").Add("v", 1).Add("page", page).Add("table", "ducts")
                .Add("rows", "1").Add("columns", "6:Length").Add("edit", 1).ToString());
            string answer = Assert.Single(Got(), m => m.Contains("\"t\":\"answer\""));
            if (words != null) Assert.Contains(words, answer);
            Assert.Equal(CellValue.FromNumber(expected), project.Edits.Current.Tables["ducts"].Rows.Single(r => r.Key == "D-01")["Length"]);
            Assert.Empty(_log.Errors);
        }

        // The program that copied is slow, and Windows goes on running what the window has posted to itself.
        [Theory]
        [InlineData("")]
        [InlineData("the page loads again")]
        [InlineData("a new browser")]
        [InlineData("the user closes the window")]
        public void What_the_page_sends_while_the_clipboard_is_slow_comes_after_the_paste(string then)
        {
            ProductWindow window = null;
            string page = null;
            void Say(JsonText message, int edit) => _made[0].Send(message.Add("page", page).Add("table", "ducts").Add("edit", edit).ToString());
            JsonText Message(string name) => new JsonText().Add("t", name).Add("v", 1);
            string Text()
            {
                Say(Message("typed").Add("row", 1).Add("column", "Length").Add("text", "7").Add("back", false), 2);
                Say(Message("typed").Add("row", 1).Add("column", "Length").Add("text", "8").Add("back", false), 3);
                if (then == "the page loads again") _made[0].End(PageRepair.LoadAgain);
                if (then == "a new browser") _made[0].End(PageRepair.NewBrowser);
                if (then == "the user closes the window") SendMessage(window.Window.Handle, 0x0112, new IntPtr(0xF060), IntPtr.Zero);
                // Long enough for some turns of the timer that closes the window.
                for (int i = 0; i < 20; i++, Thread.Sleep(10)) Pump();
                Assert.Equal(new[] { 1, 0 }, new[] { _made.Count, _made[0].Did.Count(done => done == "reload") });
                Assert.False(window.Window.IsDisposed);
                return "5";
            }
            string None(string text, out bool failed)
            {
                failed = false;
                return null;
            }

            window = Make(new WindowClipboard(Text, None));
            SampleProject project = Ducts(window);
            window.Open();
            Got(true);
            page = FormattableString.Invariant($"{project.Key.Length}:{project.Key}ducts");
            Say(Message("paste").Add("rows", "1").Add("columns", "6:Length"), 1);
            Pump(() => then != "the user closes the window" || window.Window.IsDisposed);

            Assert.Empty(_log.Errors);
            Assert.Equal(CellValue.FromNumber(8), project.Edits.Current.Tables["ducts"].Rows.Single(r => r.Key == "D-01")["Length"]);
            Assert.Equal(then == "the user closes the window", window.Window.IsDisposed);
            Assert.Equal(then == "a new browser" ? 2 : 1, _made.Count);
            Assert.Equal(then == "the page loads again", _made[0].Did.Contains("reload"));
            if (then == "")
                Assert.Equal(new[] { 1, 2, 3 }, _made[0].Did.Where(m => m.Contains("\"t\":\"answer\"")).Select(m => int.Parse(Regex.Match(m, "\"edit\":(\\d+)").Groups[1].Value)));
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

        // Only that it is there: reading it would read the clipboard of whoever runs the tests. Without it a paste does nothing and says nothing.
        [Fact]
        public void The_window_a_product_makes_has_Windows_own_clipboard()
        {
            var engine = new WebEngine(Path.Combine(Path.GetTempPath(), "mbi-no-browser"));
            _ends.Add(engine);
            var window = new ProductWindow(_windows, _windows, engine, _store, _log, "DuctX", FakeWindows.Near, "web", () => Look, CultureInfo.InvariantCulture.NumberFormat,
                File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            _ends.Add(window.Window);
            object Held(object by, string field) => by.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(by);
            var quiet = Assert.IsType<QuietClipboard>(Held(Held(Held(window, "_talk"), "_tables"), "clipboard"));
            var clipboard = Assert.IsType<WindowClipboard>(Held(quiet, "_clipboard"));
            Assert.Equal((Func<string>)ExcelClipboard.ReadText, Held(clipboard, "_text"));
            Assert.Equal((WindowClipboard.SpreadsheetReader)ExcelClipboard.ReadSpreadsheet, Held(clipboard, "_spreadsheet"));
        }

        [Fact]
        public void The_page_gets_everything_when_it_is_ready_and_again_in_a_new_browser()
        {
            ProductWindow window = Make();
            Ducts(window);
            window.Open();
            var all = new[] { "theme", "widths", "frame", "table", "table" };
            Assert.Equal(all, Kinds(Got(true)));
            _made[0].End(PageRepair.NewBrowser);
            Pump();
            Assert.Equal(2, _made.Count);
            Assert.Equal(all, Kinds(Got(true)));
            window.SendLook();
            Assert.Equal(new[] { Look }, Got());
            Assert.Empty(_log.Errors);
            Assert.Empty(_windows.Outside);
        }

        [Fact]
        public void What_one_edit_changes_goes_once_and_after_it()
        {
            ProductWindow window = Make();
            SampleProject project = Ducts(window);
            window.Open();
            Got(true);
            // The status line and the pages both change with it.
            Set(project, "Size", CellValue.Empty);
            Assert.Empty(_made[0].Did);
            Assert.Single(Kinds(Got()), "frame");
        }

        private sealed class Fragile : IProductPages
        {
            private readonly IProductPages _pages;
            public bool Fails;
            public Fragile(IProductPages pages) => _pages = pages;
            public WindowContent Content => _pages.Content;
            public int Listeners;
            public event Action ContentChanged { add { _pages.ContentChanged += value; Listeners++; } remove { _pages.ContentChanged -= value; Listeners--; } }
            public event Action StatusChanged { add => _pages.StatusChanged += value; remove => _pages.StatusChanged -= value; }
            public event Action<PagePlace> Going { add => _pages.Going += value; remove => _pages.Going -= value; }
            public event Action<string> BodyChanged { add => _pages.BodyChanged += value; remove => _pages.BodyChanged -= value; }
            public PageData Body(string id) => Fails ? throw new InvalidOperationException("No body.") : _pages.Body(id);
            void IProductPages.Typing(TypedRow row) { }
            public void Dispose() => _pages.Dispose();
        }

        [Fact]
        public void A_page_that_cannot_be_made_is_logged_and_the_next_edit_shows_it()
        {
            ProductWindow window = Make();
            Fragile pages = null;
            SampleProject project = Ducts(window, real => pages = new Fragile(real) { Fails = true });
            Pump();
            Assert.Equal(new[] { "Bringing the window up to date failed. No body." }, _log.Errors);
            window.Open();
            _log.Errors.Clear();
            Got(true);
            _log.Errors.Clear();
            pages.Fails = false;
            Set(project, "Length", CellValue.FromNumber(5000));
            Assert.Contains("table", Kinds(Got()));
            Assert.Empty(_log.Errors);
        }

        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, int[] lParam);

        [Fact]
        public void The_page_hears_the_width_in_logical_pixels_also_when_only_the_scale_changes()
        {
            _windows.Dpi = 144;
            ProductWindow window = Make();
            Ducts(window);
            window.Open();
            Got(true);
            // 1000 pixels at 144 DPI are 667, where there is no room for the sidebar.
            window.Window.ClientSize = new Size(1000, 640);
            Assert.Equal(1000, window.Window.ClientSize.Width);
            Assert.DoesNotContain(Got(), m => m.Contains(@"""sidebar"":{""width"":320"));

            _windows.Dpi = 96;
            SendMessage(window.Window.Handle, 0x02E0, new IntPtr((96 << 16) | 96), new[] { 0, 0, 1000, 640 });
            Assert.Equal(1000, window.Window.ClientSize.Width);
            Assert.Contains(@"""sidebar"":{""width"":320", Got().First());

            window.Window.WindowState = FormWindowState.Minimized;
            Assert.Empty(Got());
            window.Window.WindowState = FormWindowState.Normal;
            Assert.Empty(Got());
        }

        [Fact]
        public void The_drawing_waits_until_the_windows_edge_is_let_go()
        {
            _store.Settings = WindowSettings.Install.WithSidePaneAtStart(true);
            ProductWindow window = Make();
            Ducts(window);
            // FakeWindows records placement without applying it. The default form can be below the minimum,
            // so even applying the same bounds again after the first drawing can resize it (#2379).
            window.Window.ClientSize = new Size(1000, 640);
            window.Open();
            string[] Read(bool ready = false) => Got(ready, window.Window);

            // A hand on the edge that changes nothing draws nothing.
            Assert.Contains("drawing", Kinds(Read(true)));
            SendMessage(window.Window.Handle, 0x0231, IntPtr.Zero, null);
            SendMessage(window.Window.Handle, 0x0232, IntPtr.Zero, null);
            Assert.Empty(Read());

            // WM_ENTERSIZEMOVE and WM_EXITSIZEMOVE.
            SendMessage(window.Window.Handle, 0x0231, IntPtr.Zero, null);
            window.Window.ClientSize = new Size(1000, 600);
            window.Window.ClientSize = new Size(1000, 560);
            Assert.Empty(Read());
            SendMessage(window.Window.Handle, 0x0232, IntPtr.Zero, null);
            Assert.Equal(new[] { "drawing" }, Kinds(Read()));
            // With no hand on the edge, as when it is maximized, at once.
            window.Window.ClientSize = new Size(1000, 640);
            Assert.Equal(new[] { "drawing" }, Kinds(Read()));
        }

        [Fact]
        public void It_opens_where_and_how_it_was_left_and_keeps_that_once()
        {
            string layout = MonitorLayout.KeyOf(new[] { FakeWindows.First, FakeWindows.Second });
            _store.Place = new WindowPlacementRecord(layout, new Rectangle(200, 100, 900, 700), false, 96);
            _store.Parts = new KeptParts(280, null, true);
            _store.Settings = WindowSettings.Install.WithSidePaneAtStart(true);
            ProductWindow window = Make();
            Assert.Equal(new[] { layout + "|web" }, _store.Asked);
            Assert.Equal(new Rectangle(200, 100, 900, 700), _windows.Placed.Last());
            Ducts(window);
            window.Open();
            window.Window.ClientSize = new Size(1000, 640);
            string widths = Got(true).Last(m => m.Contains("\"widths\""));
            Assert.Contains(@"""left"":true", widths);
            Assert.Contains(@"""sidebar"":{""width"":280,", widths);
            Assert.DoesNotContain(@"""pane"":{""width"":0", widths);

            _made[0].Send(@"{""t"":""drag"",""v"":1,""edge"":""sidebar"",""state"":""done"",""width"":300}");
            Pump();
            Assert.Equal(300, _store.Parts.SidebarWidth);
            window.Window.Close();
            Assert.Equal(1, _store.Written);
            Assert.Equal(new Rectangle(10, 20, 800, 600), _store.Place.Normal);

            ProductWindow again = Make();
            Ducts(again);
            again.Open();
            again.Window.ClientSize = new Size(1000, 640);
            Assert.Contains(Got(true), m => m.Contains(@"""sidebar"":{""width"":300,"));
            Assert.Equal(new Rectangle(10, 20, 800, 600), _windows.Placed.Last());
            Assert.Empty(_log.Errors);
        }

        [Fact]
        public void A_place_that_Windows_does_not_give_is_not_written()
        {
            ProductWindow window = Make();
            window.Open();
            _windows.Reads = false;
            window.Window.Close();
            Assert.Equal(0, _store.Written);
        }

        [Fact]
        public void A_check_that_ends_on_another_thread_is_told_on_the_windows_and_not_after_its_end()
        {
            ProductWindow window = Make();
            SampleProject project = DuctX.Sample(this);
            _ends.Insert(0, project);
            var gate = new ManualResetEventSlim();
            _background = work => Task.Run(async () =>
            {
                gate.Wait(5000);
                await work();
            });
            var shown = new WindowProject(project, (Validator)project.Findings, window.Window, _log);
            int here = Thread.CurrentThread.ManagedThreadId;
            var told = new List<int>();
            shown.Findings.Changed += (s, e) => told.Add(Thread.CurrentThread.ManagedThreadId);
            shown.Check();
            Pump();
            Assert.Empty(told);
            gate.Set();
            Pump(() => told.Count > 0);
            Assert.Equal(new[] { here }, told);
            Assert.Single(shown.Findings.Current.Findings);

            // One that ends after the window let the project go, and one that ends while the window closes.
            foreach (bool closed in new[] { false, true })
            {
                gate.Reset();
                WindowProject other = closed ? new WindowProject(project, (Validator)project.Findings, window.Window, _log) : shown;
                other.Findings.Changed += (s, e) => told.Add(0);
                Set(project, "Size", closed ? CellValue.FromText("A") : CellValue.Empty);
                other.Check();
                if (closed) window.Window.Close();
                else other.Dispose();
                gate.Set();
                Pump(() => !((Validator)project.Findings).Pending);
                Assert.False(((Validator)project.Findings).Pending);
                Pump();
                Assert.Single(told);
                other.Dispose();
            }
            Assert.Empty(_log.Errors);
        }

        [Fact]
        public void A_listener_to_the_checks_that_throws_is_logged()
        {
            ProductWindow window = Make();
            SampleProject project = DuctX.Sample(this);
            _ends.Insert(0, project);
            using (var shown = new WindowProject(project, (Validator)project.Findings, window.Window, _log))
            {
                // As a table does, whose product works out a column with a fault.
                shown.Findings.Changed += (s, e) => throw new InvalidOperationException("Oh.");
                shown.Check();
                Pump(() => _log.Errors.Count > 0);
                Assert.Equal(new[] { "Telling what the checks found failed. Oh." }, _log.Errors);
            }
        }

        [Fact]
        public void A_closed_window_hears_no_edit()
        {
            ProductWindow window = Make();
            Fragile pages = null;
            SampleProject project = Ducts(window, real => pages = new Fragile(real));
            window.Open();
            Got(true);
            Assert.Equal(1, pages.Listeners);
            window.Window.Close();
            Assert.Equal(0, pages.Listeners);
            _made[0].Did.Clear();
            Set(project, "Length", CellValue.FromNumber(5000));
            Assert.Empty(Got());
            Assert.Empty(_log.Errors);
        }

        [Fact]
        public void What_it_passes_on_is_the_projects_own()
        {
            ProductWindow window = Make();
            SampleProject project = DuctX.Sample(this);
            _ends.Insert(0, project);
            using (var shown = new WindowProject(project, (Validator)project.Findings, window.Window, _log))
            {
                Assert.Equal(project.Key, shown.Key);
                Assert.Equal(project.Name, shown.Name);
                Assert.Same(project.Edits, shown.Edits);
                Assert.Same(project.Hasher, shown.Hasher);
                Assert.Equal(project.ReadOnlyReason, shown.ReadOnlyReason);
                Assert.False(shown.ReadResults(DuctX.Losses).Found);
                Assert.Throws<NotSupportedException>(() => shown.WriteResults(null, null));
            }
        }
    }
}
