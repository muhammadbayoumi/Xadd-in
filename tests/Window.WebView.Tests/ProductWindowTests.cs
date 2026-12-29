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
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.samples;
using mbi.window.core;
using mbi.window.pages;
using mbi.window.web;
using mbi.window.webview;
using mbiXaddin.PlatformBridge;
using Xunit;

namespace Window.WebView.Tests
{
    /// <summary>A whole window with DuctX in it and a browser of the tests' own (#2217).</summary>
    [Collection(ActiveWindowTests.Name)]
    public sealed class ProductWindowTests : IDisposable, IValidationScheduler
    {
        private readonly FakeWindows _windows = new FakeWindows();
        private readonly FakeFrame _frame = new FakeFrame();
        // The window made last.
        private WebWindow _shown;
        private readonly RecordingLog _log = new RecordingLog();
        private Func<WindowSettings, WindowTheme> _theme = settings => WindowTheme.ForSettings(settings.Look, settings.Theme, false, 4, true);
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
            public bool Held;
            public Action Keeping = () => { };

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
            public void ChangeWindowSettings(Func<WindowSettings, WindowSettings> change)
            {
                Keeping();
                if (!Held) Settings = change(Settings ?? WindowSettings.Install);
            }
            public WindowPlacementRecord ReadPlacement(string moduleId, string layoutKey) => throw new NotSupportedException();
            public void WritePlacement(string moduleId, WindowPlacementRecord record) => throw new NotSupportedException();
        }

        private ProductWindow Make(IWindowClipboard clipboard = null)
        {
            var window = new ProductWindow(_windows, _windows, _frame, w => new WebPage(w, _log, () =>
            {
                var made = new FakeBrowser(_windows);
                _made.Add(made);
                return made;
            }, () => Task.CompletedTask, 30000), _store, _log, "DuctX", FakeWindows.Near, "web", settings => _theme(settings), "DuctX", "1.2.3", CultureInfo.InvariantCulture.NumberFormat,
                File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")), clipboard: clipboard);
            _ends.Add(window.Window);
            _shown = window.Window;
            return window;
        }

        // The inside grows by Windows' title bar as the page is ready, and the page hears of that size and no other. The page gone, by
        // a new browser or a reload, Windows' title bar is there until the next one is ready.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void The_page_has_the_title_bar_for_as_long_as_it_is_there(bool newBrowser)
        {
            ProductWindow window = Make();
            Ducts(window);
            window.Open();
            // FakeWindows places nothing, and the form's own size is under the smallest: it would grow as the title bar goes.
            window.Window.Size = new Size(1000, 700);
            Rectangle outside = window.Window.Bounds;
            int windows = window.Window.ClientSize.Height;
            Assert.Null(window.Window.Caption);

            string[] first = Got(true).Where(m => m[0] == '{').ToArray();
            int page = window.Window.ClientSize.Height;
            Assert.True(page > windows + 20, page + " and " + windows);
            Assert.Equal(new[] { "theme", "widths", "caption" }, first.Take(3).Select(m => m.Split('"')[3]));
            Assert.Single(first, m => m.Contains("\"widths\""));
            Assert.Equal(new[] { _theme(WindowSettings.Install).Edge }, _frame.Edges.Distinct());

            SendMessage(window.Window.Controls.OfType<TitleBarButtons>().Single().Handle, 0xA0, new IntPtr(20), IntPtr.Zero);
            Got();
            _made.Last().End(newBrowser ? PageRepair.NewBrowser : PageRepair.LoadAgain);
            Pump(() => window.Window.Caption == null);
            Assert.Null(window.Window.Caption);
            Assert.Equal(windows, window.Window.ClientSize.Height);
            Assert.Equal(outside, window.Window.Bounds);
            if (newBrowser) Pump(() => _made.Count == 2);

            // The button that was under the pointer is not: what the new page hears first is its look.
            string[] again = Got(true).Where(m => m[0] == '{').ToArray();
            Assert.NotNull(window.Window.Caption);
            Assert.Equal(page, window.Window.ClientSize.Height);
            Assert.Equal(new[] { "theme", "widths", "caption" }, again.Take(3).Select(m => m.Split('"')[3]));
            Assert.Single(again, m => m.Contains("\"caption\",\"v\""));
            Assert.Empty(_log.Errors);
        }

        [Fact]
        public void The_hidden_window_already_has_its_taskbar_identity()
        {
            Make();
            Assert.False(_shown.Visible);
            Assert.Equal("mbi.window", Assert.Single(_frame.Identities));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_detached_tab_has_its_own_window_but_only_the_main_window_owns_the_project(bool browserFails)
        {
            _store.Settings = WindowSettings.Install.WithSidePaneAtStart(true);
            ProductWindow main = Make();
            main.ShowMark("rebarx");
            SampleProject project = Ducts(main);
            main.Open();
            Got(true);
            FakeBrowser parent = _made[0];
            WebWindow Detach()
            {
                int count = _made.Count;
                parent.Send(new JsonText().Add("t", "detach").Add("v", 1).Add("project", project.Key).Add("tab", DuctX.DrawingTab).ToString());
                Pump(() => _made.Count > count);
                Assert.Equal(count + 1, _made.Count);
                var tab = Assert.IsType<WebWindow>(_made.Last().Control.FindForm());
                Assert.NotSame(main.Window, tab);
                Assert.Null(tab.Owner);
                Assert.True(tab.ShowInTaskbar);
                Assert.Contains("Drawing", tab.Text);
                Assert.Null(tab.Caption);
                // Its mark, and the host gives the keyboard back from it too.
                Assert.Throws<InvalidOperationException>(() => tab.ShowMark("rebarx"));
                Assert.True(main.Owns(tab.Handle));
                return tab;
            }

            Assert.True(main.Owns(main.Window.Handle));
            Assert.False(main.Owns(IntPtr.Zero));
            WebWindow first = Detach();
            IntPtr gone = first.Handle;
            Assert.False(main.Owns(new IntPtr(1)));
            var messages = Kinds(Got(true, first));
            Assert.Contains("theme", messages);
            Assert.Contains("standalone", messages);
            Assert.Contains("drawing", messages);
            Assert.DoesNotContain("table", messages);
            if (browserFails)
            {
                // Once the page has exhausted its retries the tab must not be stranded in a failed window.
                for (int i = 0; i < 5 && !first.IsDisposed; i++)
                {
                    _made.Last().End(PageRepair.LoadAgain);
                    Pump();
                }
            }
            else first.Close();
            Pump(() => first.IsDisposed);
            Assert.True(first.IsDisposed);
            Assert.False(main.Owns(gone));
            Assert.False(main.Window.IsDisposed);
            Assert.Equal(0, _store.Written);

            WebWindow second = Detach();
            if (browserFails) Assert.True(main.Remove(project.Key));
            else main.Window.Close();
            Pump(() => second.IsDisposed);
            Assert.True(second.IsDisposed);
            Assert.Empty(_log.Errors);
        }

        [Fact]
        public void A_detached_tabs_window_tells_its_size_comes_in_sight_and_follows_the_look()
        {
            _store.Settings = WindowSettings.Install.WithSidePaneAtStart(true);
            ProductWindow main = Make();
            SampleProject project = Ducts(main);
            main.Open();
            Got(true);
            void Detach() => _made[0].Send(new JsonText().Add("t", "detach").Add("v", 1).Add("project", project.Key).Add("tab", DuctX.DrawingTab).ToString());
            Detach();
            Pump(() => _made.Count == 2);
            var tab = Assert.IsType<WebWindow>(_made[1].Control.FindForm());
            Got(true, tab);

            tab.ClientSize = new Size(tab.ClientSize.Width + 90, tab.ClientSize.Height + 60);
            string widths = Got(window: tab).Last(m => m.StartsWith("{\"t\":\"widths\"", StringComparison.Ordinal));
            Assert.Contains("\"width\":" + DpiScale.ToLogical(tab.ClientSize.Width, tab.PageDpi), widths);

            tab.WindowState = FormWindowState.Minimized;
            Detach();
            Pump(() => tab.WindowState == FormWindowState.Normal);
            Assert.Equal((FormWindowState.Normal, 2), (tab.WindowState, _made.Count));

            _frame.Edges.Clear();
            _theme = settings => WindowTheme.ForSettings(settings.Look, settings.Theme, false, 5, true);
            InFront(tab);
            Assert.Equal(_theme(WindowSettings.Install).Edge, _frame.Edges.Last());
            Assert.Empty(_log.Errors);
        }

        private void InFront(ProductWindow window) => InFront(window.Window);

        private static void InFront(WebWindow window)
        {
            SendMessage(window.Handle, 0x0006, IntPtr.Zero, null);
            SendMessage(window.Handle, 0x0006, new IntPtr(1), null);
            Pump();
        }

        [Fact]
        public void Brought_in_front_before_its_page_is_ready_it_keeps_Windows_title_bar()
        {
            ProductWindow window = Make();
            Ducts(window);
            window.Open();
            InFront(window);
            Assert.Null(window.Window.Caption);
        }

        [Fact]
        public void A_bad_message_of_a_page_that_is_there_leaves_it_the_title_bar()
        {
            ProductWindow window = Make();
            Ducts(window);
            window.Open();
            Got(true);
            _made.Last().Send(@"{""t"":""drag"",""v"":1}");
            Pump();
            Assert.NotEmpty(_log.Errors.Concat(_log.Warnings));
            Assert.NotNull(window.Window.Caption);
        }

        [Fact]
        public void A_window_at_its_smallest_is_as_high_with_its_page_as_without()
        {
            ProductWindow window = Make();
            Ducts(window);
            window.Open();
            window.Window.Size = new Size(10, 10);
            int opening = window.Window.Height;
            Got(true);
            window.Window.Size = new Size(10, 10);
            Assert.Equal(opening, window.Window.Height);
        }

        [Fact]
        public void The_page_is_told_what_is_under_the_pointer_and_that_it_is_maximized()
        {
            ProductWindow window = Make();
            Ducts(window);
            window.Open();
            Got(true);
            SendMessage(window.Window.Controls.OfType<TitleBarButtons>().Single().Handle, 0xA0, new IntPtr(20), IntPtr.Zero);
            Assert.Contains(Got(), m => m.Contains(@"""over"":""close"""));
            SendMessage(window.Window.Controls.OfType<TitleBarButtons>().Single().Handle, 0x2A2, IntPtr.Zero, IntPtr.Zero);
            Got();
            _frame.Maximized = true;
            window.Window.Height += 10;
            Assert.Contains(Got(), m => m.Contains(@"""maximized"":true"));
        }

        [Fact]
        public void The_edge_follows_a_new_look()
        {
            ProductWindow window = Make();
            Ducts(window);
            window.Open();
            Got(true);
            _frame.Edges.Clear();
            _theme = settings => WindowTheme.ForSettings(settings.Look, settings.Theme, false, 5, true);
            InFront(window);
            Assert.Equal(_theme(WindowSettings.Install).Edge, _frame.Edges.Last());
        }

        [Fact]
        public void A_page_that_cannot_be_told_its_look_leaves_Windows_its_title_bar()
        {
            ProductWindow window = Make();
            Ducts(window);
            window.Open();
            Func<WindowSettings, WindowTheme> usual = _theme;
            _theme = settings => throw new InvalidOperationException("no look");
            Got(true);
            Assert.Null(window.Window.Caption);
            Assert.NotEmpty(_log.Errors);
            Assert.All(_log.Errors, error => Assert.EndsWith(" no look", error));

            _theme = usual;
            Got(true);
            Assert.NotNull(window.Window.Caption);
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
            // Finish the window's queued sends even if DoEvents returned before their wake-up message: a late one was taken for the next (#2551).
            window = window ?? _shown;
            if (window?.IsHandleCreated == true) window.EndInvoke(window.BeginInvoke(new Action(() => { })));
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
            var engine = new WebEngine(Path.Combine(Path.GetTempPath(), "mbi-no-browser"), HoldWatch.Instance);
            _ends.Add(engine);
            var window = new ProductWindow(_windows, _windows, _frame, engine, _store, _log, "DuctX", FakeWindows.Near, "web", settings => _theme(settings), "DuctX", "1.2.3", CultureInfo.InvariantCulture.NumberFormat,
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
            var all = new[] { "theme", "widths", "caption", "frame", "table", "table" };
            Assert.Equal(all, Kinds(Got(true)));
            _made[0].End(PageRepair.NewBrowser);
            Pump();
            Assert.Equal(2, _made.Count);
            Assert.Equal(all, Kinds(Got(true)));
            Assert.Empty(_log.Errors);
            Assert.Empty(_windows.Outside);
        }

        private void Choose(string id, string value) => _made.Last().Send(@"{""t"":""setting"",""v"":1,""id"":""" + id + @""",""value"":""" + value + @"""}");

        private static string Theme(IEnumerable<string> messages) => messages.Where(m => m.StartsWith(@"{""t"":""theme""", StringComparison.Ordinal)).Select(m => m.Substring(0, m.IndexOf(@",""values""", StringComparison.Ordinal))).SingleOrDefault();

        private static string Pack(string id, bool dark, bool contrast = false) => @"{""t"":""theme"",""v"":1,""id"":""" + id + @""",""dark"":" + (dark ? "true" : "false") + @",""contrast"":" + (contrast ? "true" : "false");

        [Fact]
        public void It_opens_in_the_kept_look_and_a_choice_changes_only_what_was_chosen()
        {
            _store.Settings = WindowSettings.Install.WithLook(WindowLook.Mint).WithTheme(WindowThemeChoice.Dark).WithSidebarAtStart(false);
            ProductWindow window = Make();
            Ducts(window);
            window.Open();
            string[] all = Got(true);
            Assert.Equal(Pack("supabase.dark", true), Theme(all));
            Assert.Contains(all, m => m.Contains(@"""sidebar"":{""width"":0,"));

            // Another Excel's window has changed another row meanwhile.
            _store.Settings = _store.Settings.WithSidebarAtStart(true);
            // The file can keep its writer waiting, so the page has the look by then.
            int shown = 0;
            _store.Keeping = () => shown = _made[0].Did.Count;
            Choose("look", "clay");
            Assert.Equal(Pack("clay.dark", true), Theme(Got()));
            Assert.Equal(2, shown);
            _store.Keeping = () => { };
            Choose("look", "clay");
            Assert.Contains("Version 1.2.3", Assert.Single(Got()));
            Assert.Equal(WindowSettings.Install.WithTheme(WindowThemeChoice.Dark), _store.Settings);

            // The drawing's colours come with the look, dark in the pane and light on the white sheet, and nothing is drawn anew.
            Choose("bar-colour", "ochre");
            string[] coloured = Got();
            Assert.Equal(new[] { "theme", "settings" }, Kinds(coloured));
            Assert.Contains(@"""--drawing-bar-1"":""#e0b040""", coloured[0]);
            Assert.Contains(@"""--sheet-bar-1"":""#80600a""", coloured[0]);
            Assert.Equal(DrawingColour.Ochre, _store.Settings.Drawing.Bars);
            Choose("bar-colour", "standard");
            Got();

            // It cannot be kept, as where another program holds the file: the window shows the choice all the same.
            _store.Held = true;
            Choose("theme", "light");
            Assert.Equal(Pack("clay.light", false), Theme(Got()));
            Assert.Equal(WindowThemeChoice.Dark, _store.Settings.Theme);
            Assert.Empty(_log.Errors);
        }

        [Fact]
        public void Offices_new_colours_come_when_the_user_is_back_in_the_window()
        {
            ProductWindow window = Make();
            Ducts(window);
            window.Open();
            Assert.Equal(Pack("clay.dark", true), Theme(Got(true)));
            _theme = settings => WindowTheme.ForSettings(settings.Look, settings.Theme, false, 5, true);
            Assert.Empty(Got());
            void Activate()
            {
                SendMessage(window.Window.Handle, 0x0006, IntPtr.Zero, null);
                SendMessage(window.Window.Handle, 0x0006, new IntPtr(1), null);
            }
            Activate();
            string[] all = Got();
            Assert.Equal(new[] { "theme" }, Kinds(all));
            Assert.Equal(Pack("clay.light", false), Theme(all));
            Activate();
            Assert.Empty(Got());
        }

        private delegate bool EachWindow(IntPtr window, IntPtr state);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EachWindow each, IntPtr state);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out int process);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, System.Text.StringBuilder name, int length);

        // As when the user changes Windows' colours, but told to this program's own listener alone: nothing of the computer changes.
        private static void WindowsColoursChanged()
        {
            int here = System.Diagnostics.Process.GetCurrentProcess().Id;
            var found = new List<IntPtr>();
            EnumWindows((window, state) =>
            {
                var name = new System.Text.StringBuilder(256);
                GetClassName(window, name, name.Capacity);
                GetWindowThreadProcessId(window, out int process);
                if (process == here && name.ToString().StartsWith(".NET-BroadcastEventWindow", StringComparison.Ordinal)) found.Add(window);
                return true;
            }, IntPtr.Zero);
            Assert.NotEmpty(found);
            foreach (IntPtr window in found) SendMessage(window, 0x001A, IntPtr.Zero, IntPtr.Zero);
        }

        [Fact]
        public void A_contrast_theme_of_Windows_comes_at_once_and_a_closed_window_asks_no_more()
        {
            // The first look is asked for before the window listens: .NET's own listener, which forgets Windows' old answer, is put on by
            // that and has to run first.
            Func<WindowSettings, WindowTheme> usual = _theme;
            int before = -1;
            _theme = settings =>
            {
                if (before < 0) before = Listeners();
                return usual(settings);
            };
            ProductWindow window = Make();
            Assert.Equal(0, before);
            Assert.Equal(1, Listeners());
            Ducts(window);
            window.Open();
            Got(true);
            int here = Thread.CurrentThread.ManagedThreadId;
            var asked = new List<int>();
            _theme = settings =>
            {
                lock (asked) asked.Add(Thread.CurrentThread.ManagedThreadId);
                return WindowTheme.Contrast();
            };
            WindowsColoursChanged();
            Pump(() => asked.Count > 0);
            string[] all = Got();
            Assert.Equal(Pack("contrast", false, true), Theme(all));
            Assert.All(asked, thread => Assert.Equal(here, thread));

            int listeners = Listeners();
            window.Window.Close();
            Assert.Equal(listeners - 1, Listeners());
            asked.Clear();
            WindowsColoursChanged();
            Thread.Sleep(100);
            Pump();
            Assert.Empty(asked);
            Assert.Empty(_log.Errors);
        }

        // How many of ProductWindow's own listeners the program's event holds: one left there would keep a closed window alive.
        private static int Listeners()
        {
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var handlers = (System.Collections.IDictionary)typeof(Microsoft.Win32.SystemEvents).GetField("_handlers", any).GetValue(null);
            return handlers.Values.Cast<System.Collections.IEnumerable>().SelectMany(list => list.Cast<object>())
                .Select(info => ((Delegate)info.GetType().GetField("_delegate", any).GetValue(info)).Target)
                .Count(target => target != null && target.GetType().FullName.StartsWith("mbi.window.webview.ProductWindow", StringComparison.Ordinal));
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
            public PagePlace PlaceOf(string tableId, RowSnapshot row) => _pages.PlaceOf(tableId, row);
            void IProductPages.Opened(string pageId) { }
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

            // But for the title bar: where the desktop is a live one, a minimized window is no longer in front.
            window.Window.WindowState = FormWindowState.Minimized;
            Assert.DoesNotContain(Kinds(Got()), kind => kind != "caption");
            window.Window.WindowState = FormWindowState.Normal;
            Assert.DoesNotContain(Kinds(Got()), kind => kind != "caption");
        }

        // A screen whose work area holds less than the smallest window at Windows' text of 200 %, which is 1200 × 800 inside
        // (#2336). The window can then be 1100 × 640 inside, as the widest one on 1920 at 150 % with a text of 225 % is under 600.
        private static readonly MonitorInfo Small = new MonitorInfo(new Rectangle(0, 0, 1024, 640), new Rectangle(0, 0, 1024, 600), 96, true);

        [Fact]
        public void The_page_hears_its_width_at_the_scale_it_is_drawn_with_and_again_once_Windows_text_size_changes()
        {
            _windows.Screen = Small;
            _windows.Text = 200;
            _store.Settings = WindowSettings.Install.WithSidePaneAtStart(true);
            ProductWindow window = Make();
            Ducts(window);
            window.Open();
            Got(true);
            window.Window.ClientSize = new Size(1100, 640);
            Assert.Equal(new Size(1100, 640), window.Window.ClientSize);

            // 1100 pixels are 550 on the page: under 600, where the open pane has the page's room.
            Assert.Contains(@"""sidebar"":{""width"":0,""over"":false,""edge"":null},""pane"":{""width"":550,""left"":false,""expanded"":true,""edge"":null}",
                Got().Last(m => m.Contains("\"widths\"")));

            // The user made the text smaller in Settings and comes back to the window.
            _windows.Text = 100;
            SendMessage(window.Window.Handle, 0x0006, IntPtr.Zero, null);
            SendMessage(window.Window.Handle, 0x0006, new IntPtr(1), null);
            Assert.Contains(@"""sidebar"":{""width"":320,""over"":false,""edge"":{""least"":216,""most"":420}}," +
                            @"""pane"":{""width"":332,""left"":false,""expanded"":false,""edge"":{""least"":332,""most"":460}}",
                Got().First(m => m.Contains("\"widths\"")));
            // The window itself stays where it was.
            Assert.Equal(new Size(1100, 640), window.Window.ClientSize);
            Assert.Empty(_log.Errors);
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
            const string mark = """{"t":"marked","v":1,"room":"side","entities":["row:ducts/D-01"]}""";
            var opening = Read(true);
            Assert.Equal(new[] { "theme", "widths", "caption", "frame", "table", "table", "pane", "drawing", "marked" }, Kinds(opening));
            Assert.Equal(mark, opening.Last());
            void Redrawn()
            {
                var messages = Read();
                Assert.Equal(new[] { "drawing", "marked" }, Kinds(messages));
                Assert.Equal(mark, messages.Last());
            }
            SendMessage(window.Window.Handle, 0x0231, IntPtr.Zero, null);
            SendMessage(window.Window.Handle, 0x0232, IntPtr.Zero, null);
            Assert.Empty(Read());

            // WM_ENTERSIZEMOVE and WM_EXITSIZEMOVE.
            SendMessage(window.Window.Handle, 0x0231, IntPtr.Zero, null);
            // The outside: .NET counts Windows' title bar in where a program gives the inside.
            window.Window.Height -= 40;
            window.Window.Height -= 40;
            Assert.Empty(Read());
            SendMessage(window.Window.Handle, 0x0232, IntPtr.Zero, null);
            Redrawn();
            // With no hand on the edge, as when it is maximized, at once.
            window.Window.Height += 80;
            Redrawn();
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
            var losses = new ResultTable("DuctX_Losses", new[] { new ResultColumn("Mark", ResultColumnKind.Text) }, new CellValue[0][]);
            var sheets = new ResultSheetSet(new ResultStamp("DuctX results", new DateTimeOffset(2026, 12, 28, 9, 0, 0, TimeSpan.Zero), "1.0", 1, "Ducts", "Made up."),
                                            new[] { new ResultSheet("Losses", new[] { new ResultBlock("Pressure loss", table: losses) }) });
            project.Results = new ProjectFileResults(sheets, new string('a', 64), project);
            using (var shown = new WindowProject(project, (Validator)project.Findings, window.Window, _log))
            {
                Assert.Equal(project.Key, shown.Key);
                Assert.Equal(project.Name, shown.Name);
                Assert.Same(project.Edits, shown.Edits);
                Assert.Same(project.Hasher, shown.Hasher);
                Assert.Equal(project.ReadOnlyReason, shown.ReadOnlyReason);
                Assert.NotNull(shown.Results);
                Assert.Same(project.Results, shown.Results);
                Assert.False(shown.ReadResults(DuctX.Losses).Found);
                Assert.Throws<NotSupportedException>(() => shown.WriteResults(null, null));
            }
        }
    }
}
