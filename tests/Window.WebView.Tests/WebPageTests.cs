using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbi.window.web;
using mbi.window.webview;
using Microsoft.Web.WebView2.Core;
using Xunit;

namespace Window.WebView.Tests
{
    public class WebPageTests : IDisposable
    {
        private const string Start = "https://mbi-window.invalid/index.html", Ready = "{\"t\":\"ready\",\"v\":1,\"protocol\":1}";

        private sealed class FakeBrowser : IPageBrowser
        {
            private readonly WebPageTests _test;

            public FakeBrowser(WebPageTests test)
            {
                _test = test;
                test._windows.Ask("Make");
            }

            public readonly List<string> Did = new List<string>();

            public Control Control { get; } = new TextBox();
            public event Action<string, string> Sent;
            public event Action<PageRepair> Ended;

            public Task OpenAsync()
            {
                _test._windows.Ask("Open");
                Did.Add("open");
                return _test._opening();
            }

            public void Reload() => Take("reload");
            public void Post(string message) => Take(message);

            private void Take(string what)
            {
                if (_test._refusal != null) throw _test._refusal;
                Did.Add(what);
            }

            public void Dispose()
            {
                Did.Add("dispose");
                Control.Dispose();
            }

            public void Send(string json, string source = Start) => Sent(source, json);
            public void End(PageRepair repair) => Ended(repair);
        }

        private readonly FakeWindows _windows = new FakeWindows();
        private readonly RecordingLog _log = new RecordingLog();
        private readonly WebWindow _window;
        private readonly WebPage _page;
        private readonly List<FakeBrowser> _made = new List<FakeBrowser>();
        private readonly List<string> _received = new List<string>();
        private Func<Task> _opening = () => Task.CompletedTask;
        private Func<Task> _rest = () => Task.CompletedTask;
        private int _rests;
        private Exception _refusal;

        public WebPageTests()
        {
            _window = WebWindowTests.Create(_windows);
            _page = Page(30000);
            _page.Received += message => _received.Add(message.Name);
            // Without this, an exception that no guard caught opens a dialog of WinForms, which waits on the hidden desktop.
            Application.ThreadException += Unguarded;
        }

        private WebPage Page(int patience) => new WebPage(_window, _log, () =>
        {
            var made = new FakeBrowser(this);
            _made.Add(made);
            return made;
        }, () =>
        {
            _rests++;
            return _rest();
        }, patience);

        public void Dispose()
        {
            _window.Dispose();
            Application.ThreadException -= Unguarded;
        }

        private void Unguarded(object sender, ThreadExceptionEventArgs e) => _log.Errors.Add("Unguarded: " + e.Exception.Message);

        private static void Pump(Func<bool> until = null)
        {
            Application.DoEvents();
            for (int i = 0; until != null && !until() && i < 500; i++)
            {
                Thread.Sleep(10);
                Application.DoEvents();
            }
        }

        [Fact]
        public void The_page_opens_once_inside_the_block_and_fills_the_window()
        {
            _window.Open();
            _page.Open();
            Assert.Equal(new[] { "open" }, _made.Single().Did);
            Assert.Same(_window, _made[0].Control.Parent);
            Assert.Empty(_windows.Outside);
            Assert.Throws<InvalidOperationException>(() => _page.Open());
        }

        [Fact]
        public void The_page_and_the_window_hold_the_same_names()
        {
            DirectoryInfo root = new DirectoryInfo(AppContext.BaseDirectory);
            while (!File.Exists(Path.Combine(root.FullName, "mbiXaddin.slnx"))) root = root.Parent;
            string host = File.ReadAllText(Path.Combine(root.FullName, "platform/mbi.window.web/app/src/host.ts"));
            string After(string name) => Regex.Match(host, "export const " + name + " = ([^;]*);").Groups[1].Value;
            IEnumerable<string> Names(string name) => Regex.Matches(After(name), "'([^']*)'").Cast<Match>().Select(m => m.Groups[1].Value);
            Assert.Equal(WebMessages.ToWindow, Names("toWindow"));
            Assert.Equal(WebMessages.ToPage, Names("toPage"));
            Assert.Equal(WebMessages.Protocol.ToString(), After("protocol"));
        }

        [Fact]
        public void A_message_is_received_after_the_browsers_own_call()
        {
            _page.Open();
            _made[0].Send(Ready);
            _made[0].Send("{\"t\":\"picked\",\"v\":1,\"entity\":\"\"}");
            Assert.Empty(_received);
            Pump();
            Assert.Equal(new[] { "ready", "picked" }, _received);
        }

        [Fact]
        public void What_is_not_for_this_window_is_logged_and_not_received()
        {
            _page.Open();
            _made[0].Send(Ready, "https://example.com/");
            _made[0].Send("[]");
            _made[0].Send("{\"t\":\"failed\",\"v\":1,\"text\":\"x\"}");
            _made[0].Send("{\"t\":\"failed\",\"v\":1,\"text\":\"No y\",\"at\":\"main.js:1:2\"}");
            _made[0].Send("{\"t\":\"later\",\"v\":1}");
            Pump();
            Assert.Empty(_received);
            Assert.Equal(new[]
            {
                "A message from another address was refused.",
                "The page's message is not a JSON object.",
                "The page's message \"failed\" has no text in \"at\".",
                "The page failed at \"main.js:1:2\": No y",
            }, _log.Warnings);
            Assert.Equal(new[] { "The page sent \"later\", which this window does not know." }, _log.Infos);
        }

        [Fact]
        public void A_listener_that_fails_is_logged_and_the_next_message_comes()
        {
            _page.Received += message => throw new InvalidOperationException("Oh.");
            _page.Open();
            _made[0].Send(Ready);
            _made[0].Send(Ready);
            Pump();
            Assert.Equal(2, _received.Count);
            Assert.Equal(2, _log.Errors.Count(e => e == "Reading the page's message failed. Oh."));
        }

        [Fact]
        public void What_is_sent_reaches_only_a_page_that_is_ready()
        {
            _page.Open();
            _page.Send("1");
            Pump();
            _made[0].Send(Ready);
            Pump();
            _page.Send("2");
            Assert.Equal(new[] { "open" }, _made[0].Did);
            Pump();
            _made[0].End(PageRepair.LoadAgain);
            _page.Send("3");
            Pump();
            _made[0].Send(Ready);
            _page.Send("4");
            Pump();
            Assert.Equal(new[] { "open", "2", "reload", "4" }, _made[0].Did);
            _refusal = new InvalidOperationException("Oh.");
            _page.Send("5");
            Pump();
            _made[0].End(PageRepair.LoadAgain);
            Pump();
            Assert.Equal(new[] { "Sending to the page failed. Oh.", "Bringing the page back failed. Oh." }, _log.Errors);
            Assert.Throws<ArgumentNullException>(() => _page.Send(null));
        }

        [Fact]
        public void A_browser_that_ended_is_replaced_and_no_longer_heard()
        {
            _window.Open();
            _page.Open();
            _made[0].Send(Ready);
            Pump();
            _made[0].End(PageRepair.NewBrowser);
            _made[0].Send(Ready);
            _page.Send("1");
            Pump();
            Assert.Equal(new[] { "ready" }, _received);
            Assert.Equal(new[] { "open", "dispose" }, _made[0].Did);
            Assert.Equal(new[] { "open" }, _made[1].Did);
            Assert.Equal(new Control[] { _made[1].Control }, _window.Controls.Cast<Control>());
            Assert.Equal(new[] { "A process of the page's browser ended: NewBrowser." }, _log.Warnings);
        }

        [Fact]
        public void A_page_that_does_not_open_is_started_five_times()
        {
            _opening = () => Task.FromException(new InvalidOperationException("No browser."));
            _page.Open();
            Pump(() => _made.Count == 5);
            Assert.Equal(4, _rests);
            Assert.All(_made, made => Assert.Equal(new[] { "open", "dispose" }, made.Did));
            Assert.Equal(Enumerable.Range(1, 5).Select(n => "The page did not open, start " + n + " of 5. No browser."), _log.Errors);
            Assert.Equal("The page cannot be shown: No browser.\nClose this window and open it again.", Assert.IsType<Label>(_window.Controls.Cast<Control>().Single()).Text);
        }

        [Fact]
        public void A_page_that_ends_each_time_is_given_up_after_five_starts()
        {
            _page.Open();
            for (int end = 1; end <= 5; end++)
            {
                _made.Last().Send(Ready);
                _made.Last().End(end % 2 == 0 ? PageRepair.NewBrowser : PageRepair.LoadAgain);
                Pump();
            }

            // Starts: the first, a reload, a new browser, a reload, a new browser.
            Assert.Equal(3, _made.Count);
            Assert.Equal(new[] { "open", "dispose" }, _made[2].Did);
            Assert.Equal("The page cannot be shown: it was started 5 times and did not stay open.\nClose this window and open it again.", Assert.IsType<Label>(_window.Controls.Cast<Control>().Single()).Text);
        }

        [Fact]
        public void A_page_that_never_says_it_is_ready_is_given_up()
        {
            Page(300).Open();
            _made[0].Send(Ready);
            Pump();
            Thread.Sleep(400);
            Pump();
            Assert.Equal(new[] { "open" }, _made[0].Did);

            _made[0].End(PageRepair.LoadAgain);
            Pump();
            Assert.Equal(new[] { "open", "reload" }, _made[0].Did);
            Pump(() => _made[0].Did.Count > 2);
            Assert.Equal(new[] { "open", "reload", "dispose" }, _made[0].Did);
            Assert.Equal("The page cannot be shown: it did not start within 30 seconds.\nClose this window and open it again.", Assert.IsType<Label>(Assert.Single(_window.Controls.Cast<Control>())).Text);
            Assert.Equal("The page did not say that it is ready.", _log.Warnings.Last());
            Assert.Single(_made);
            Assert.Empty(_log.Errors);
        }

        [Fact]
        public void Nothing_of_the_page_before_is_received_until_the_next_one_is_ready()
        {
            _page.Open();
            _made[0].Send(Ready);
            _made[0].End(PageRepair.LoadAgain);
            _made[0].Send("{\"t\":\"picked\",\"v\":1,\"entity\":\"\"}");
            _made[0].Send(Ready);
            _made[0].Send("{\"t\":\"picked\",\"v\":1,\"entity\":\"\"}");
            Pump();
            Assert.Equal(new[] { "ready", "ready", "picked" }, _received);
            Assert.Equal("The page sent \"picked\" before it was ready.", Assert.Single(_log.Infos));
        }

        [Fact]
        public void A_first_page_that_is_never_ready_is_given_up_too()
        {
            Page(50).Open();
            Pump(() => _made[0].Did.Count > 1);
            Assert.Equal(new[] { "open", "dispose" }, _made[0].Did);
            Assert.IsType<Label>(Assert.Single(_window.Controls.Cast<Control>()));
        }

        [Fact]
        public void A_window_closed_while_the_page_opens_starts_nothing_more()
        {
            var opening = new TaskCompletionSource<bool>();
            _opening = () => opening.Task;
            _page.Open();
            _window.Close();
            Assert.Equal(new[] { "open", "dispose" }, _made.Single().Did);
            opening.SetException(new InvalidOperationException());
            Pump();
            Assert.Single(_made);
            Assert.Equal(0, _rests);
            Assert.Empty(_log.Errors);
        }

        [Fact]
        public void A_browser_that_fails_to_open_after_it_was_replaced_changes_nothing()
        {
            var opening = new TaskCompletionSource<bool>();
            _opening = () => opening.Task;
            _page.Open();
            _opening = () => Task.CompletedTask;
            _made[0].End(PageRepair.NewBrowser);
            Pump();
            opening.SetException(new InvalidOperationException());
            Pump();
            Assert.Equal(new[] { "open" }, _made[1].Did);
            Assert.Equal(2, _made.Count);
            Assert.Empty(_log.Errors);
        }

        [Fact]
        public void A_window_closed_between_two_starts_starts_nothing_more()
        {
            var rest = new TaskCompletionSource<bool>();
            _rest = () => rest.Task;
            _opening = () => Task.FromException(new InvalidOperationException());
            _page.Open();
            Assert.Equal(1, _rests);
            _window.Close();
            rest.SetResult(true);
            Pump();
            Assert.Single(_made);
        }

        [Fact]
        public void Without_a_context_as_in_Excel_the_next_start_is_still_on_the_windows_thread()
        {
            bool auto = WindowsFormsSynchronizationContext.AutoInstall;
            SynchronizationContext before = SynchronizationContext.Current;
            try
            {
                WindowsFormsSynchronizationContext.AutoInstall = false;
                SynchronizationContext.SetSynchronizationContext(null);
                var threads = new List<bool>();
                _opening = async () =>
                {
                    threads.Add(_window.IsUiThread);
                    await Task.Delay(20).ConfigureAwait(false);
                    throw new InvalidOperationException();
                };
                _rest = () => Task.Delay(20);
                _page.Open();
                Assert.Null(SynchronizationContext.Current);
                Pump(() => threads.Count == 5);
                Assert.Equal(Enumerable.Repeat(true, 5), threads);
                Assert.Empty(_windows.Outside);
            }
            finally
            {
                WindowsFormsSynchronizationContext.AutoInstall = auto;
                SynchronizationContext.SetSynchronizationContext(before);
            }
        }

        [Fact]
        public void The_page_has_the_keyboard_when_its_window_has_it()
        {
            _window.Open();
            _page.Open();
            Assert.False(_made[0].Control.Focused);
            _made[0].Send(Ready);
            Pump();
            Assert.True(_made[0].Control.Focused);

            using (var other = new Form())
            {
                other.Show();
                _made[0].End(PageRepair.NewBrowser);
                Pump();
                _made[1].Send(Ready);
                Pump();
                Assert.False(_made[1].Control.Focused); // the user is elsewhere
                SetActiveWindow(_window.Handle);
                Assert.True(_made[1].Control.Focused);
            }
        }

        [Fact]
        public void The_browser_ends_with_its_window()
        {
            _page.Open();
            _window.Close();
            Assert.Equal(new[] { "open", "dispose" }, _made[0].Did);
        }

        [Fact]
        public void Only_an_ended_browser_and_an_ended_page_need_a_repair()
        {
            foreach (CoreWebView2ProcessFailedKind kind in Enum.GetValues(typeof(CoreWebView2ProcessFailedKind)))
                Assert.Equal(kind == CoreWebView2ProcessFailedKind.BrowserProcessExited ? PageRepair.NewBrowser
                    : kind == CoreWebView2ProcessFailedKind.RenderProcessExited ? PageRepair.LoadAgain : PageRepair.None, PageRepairs.After(kind));
        }

        [DllImport("user32.dll")] private static extern IntPtr SetActiveWindow(IntPtr window);
    }
}
