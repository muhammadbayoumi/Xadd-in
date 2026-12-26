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
using Xunit;

namespace Window.WebView.Tests
{
    /// <summary>
    /// Tests whose window must stay the active one. xunit runs test classes at the same time, and one that shows its own window
    /// on the same desktop takes the activation, as it did on CI in Platform.Tests (ActiveWindowTests). xunit runs this
    /// collection by itself, after the others.
    /// </summary>
    [CollectionDefinition(Name, DisableParallelization = true)]
    public class ActiveWindowTests
    {
        public const string Name = "Needs the active window";
    }

    /// <summary>The page in the web window, with a browser of the tests' own.</summary>
    [Collection(ActiveWindowTests.Name)]
    public class WebPageTests : IDisposable
    {
        private const string Ready = "{\"t\":\"ready\",\"v\":1,\"protocol\":1}";

        private readonly FakeWindows _windows = new FakeWindows();
        private readonly RecordingLog _log = new RecordingLog();
        private readonly WebWindow _window;
        private readonly WebPage _page;
        private readonly List<FakeBrowser> _made = new List<FakeBrowser>();
        private readonly List<string> _received = new List<string>();
        private Func<Task> _opening = () => Task.CompletedTask;
        private Exception _refusal;

        public WebPageTests()
        {
            _window = WebWindowTests.Create(_windows);
            _page = new WebPage(_window, _log, () =>
            {
                var made = new FakeBrowser(this);
                _made.Add(made);
                return made;
            });
            _page.Received += message => _received.Add(message.Name);
            // Without this, an exception that no guard caught opens a dialog of WinForms, which waits on the hidden desktop
            // where nobody sees it: the test then hangs and never fails.
            Application.ThreadException += Unguarded;
        }

        public void Dispose()
        {
            _window.Dispose();
            Application.ThreadException -= Unguarded;
        }

        private void Unguarded(object sender, ThreadExceptionEventArgs e) => _log.Errors.Add("Unguarded: " + e.Exception.Message);

        [Fact]
        public void The_page_and_the_window_hold_the_same_names()
        {
            var root = new DirectoryInfo(AppContext.BaseDirectory);
            while (!File.Exists(Path.Combine(root.FullName, "mbiXaddin.slnx"))) root = root.Parent;
            string host = File.ReadAllText(Path.Combine(root.FullName, "platform/mbi.window.web/app/src/host.ts"));
            string After(string name) => Regex.Match(host, "export const " + name + " = ([^;]*);").Groups[1].Value;
            IEnumerable<string> Names(string name) => Regex.Matches(After(name), "'([^']*)'").Cast<Match>().Select(m => m.Groups[1].Value);

            Assert.Equal(WebMessages.ToWindow, Names("toWindow"));
            Assert.Equal(WebMessages.ToPage, Names("toPage"));
            Assert.Equal(WebMessages.Protocol.ToString(), After("protocol"));
        }

        [Fact]
        public void The_page_opens_once_inside_the_block_and_fills_the_window()
        {
            _window.Open();
            _page.Open();
            Assert.Equal(new[] { "open" }, Assert.Single(_made).Did);
            Assert.Same(_window, _made[0].Control.Parent);
            Assert.Empty(_windows.Outside);
            Assert.Throws<InvalidOperationException>(() => _page.Open());
        }

        [Fact]
        public void A_page_that_does_not_open_is_logged()
        {
            _opening = () => Task.FromException(new InvalidOperationException("No browser."));
            _page.Open();
            Assert.Equal(new[] { "Opening the page failed. No browser." }, _log.Errors);
        }

        [Fact]
        public void A_message_is_received_after_the_browsers_own_call()
        {
            _page.Open();
            _made[0].Send(Ready);
            _made[0].Send("{\"t\":\"picked\",\"v\":1,\"entity\":\"\"}");
            Assert.Empty(_received);
            Application.DoEvents();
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
            Application.DoEvents();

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
            Application.DoEvents();
            Assert.Equal(2, _received.Count);
            Assert.Equal(Enumerable.Repeat("Reading the page's message failed. Oh.", 2), _log.Errors);
        }

        [Fact]
        public void What_is_sent_reaches_only_a_page_that_is_ready()
        {
            _page.Open();
            _page.Send("1");
            Application.DoEvents();
            _made[0].Send(Ready);
            Application.DoEvents();
            _page.Send("2");
            Assert.Equal(new[] { "open" }, _made[0].Did);
            Application.DoEvents();
            Assert.Equal(new[] { "open", "2" }, _made[0].Did);
            Assert.Throws<ArgumentNullException>(() => _page.Send(null));

            _refusal = new InvalidOperationException("Oh.");
            _page.Send("3");
            Application.DoEvents();
            Assert.Equal(new[] { "Sending to the page failed. Oh." }, _log.Errors);
        }

        [Fact]
        public void The_page_has_the_keyboard_when_its_window_has_it()
        {
            _window.Open();
            _page.Open();
            Assert.False(_made[0].Control.Focused);
            _made[0].Send(Ready);
            Application.DoEvents();
            Assert.True(_made[0].Control.Focused);

            using (var other = new Form())
            {
                other.Show();
                _made[0].Send(Ready);
                Application.DoEvents();
                Assert.False(_made[0].Control.Focused); // the user is elsewhere

                // Form.Activate() does nothing on the hidden desktop.
                SetActiveWindow(_window.Handle);
                Assert.True(_made[0].Control.Focused);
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
        public void A_window_that_is_closed_already_gets_no_browser()
        {
            _window.Close();
            _page.Open();
            Assert.Empty(_made);
            Assert.Empty(_log.Errors);
        }

        [Fact]
        public void A_browser_that_fails_to_end_is_logged()
        {
            _page.Open();
            _refusal = new InvalidOperationException("Oh.");
            _window.Close();
            Assert.Equal(new[] { "Closing the page failed. Oh." }, _log.Errors);
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SetActiveWindow(IntPtr window);

        /// <summary>A browser that notes what it was told. Its control can have the focus.</summary>
        private sealed class FakeBrowser : IPageBrowser
        {
            private readonly WebPageTests _test;

            public FakeBrowser(WebPageTests test)
            {
                _test = test;
                test._windows.Ask("Make");
            }

            public List<string> Did { get; } = new List<string>();

            public Control Control { get; } = new TextBox();

            public event Action<string, string> Sent;

            public Task OpenAsync()
            {
                _test._windows.Ask("Open");
                Did.Add("open");
                return _test._opening();
            }

            public void Post(string message)
            {
                if (_test._refusal != null) throw _test._refusal;
                Did.Add(message);
            }

            public void Dispose()
            {
                if (_test._refusal != null) throw _test._refusal;
                Did.Add("dispose");
                Control.Dispose();
            }

            public void Send(string json, string source = "https://mbi-window.invalid/index.html") => Sent(source, json);
        }
    }
}
