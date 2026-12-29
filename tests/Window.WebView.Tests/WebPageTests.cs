using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.window.web;
using mbi.window.webview;
using Microsoft.Web.WebView2.Core;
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
        private Func<Task> _rest = () => Task.CompletedTask;
        private int _rests;
        private Exception _refusal;

        public WebPageTests()
        {
            _window = WebWindowTests.Create(_windows);
            _page = Page(30000);
            _page.Received += message => _received.Add(message.Name);
            // Without this, an exception that no guard caught opens a dialog of WinForms, which waits on the hidden desktop
            // where nobody sees it: the test then hangs and never fails.
            Application.ThreadException += Unguarded;
        }

        private WebPage Page(int patience) => new WebPage(_window, _log, () =>
        {
            var made = new FakeBrowser(_windows, () => _opening(), () => _refusal);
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

        // The posts run; with a condition, again every 10 ms until it holds, 5 seconds at most.
        private static void Pump(Func<bool> until = null)
        {
            Application.DoEvents();
            for (int i = 0; until != null && !until() && i < 500; i++)
            {
                Thread.Sleep(10);
                Application.DoEvents();
            }
        }

        // The posts and the timer's turns run for that long. A sleep with one pump after it gives the timer one turn alone.
        private static void PumpFor(int milliseconds)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (clock.ElapsedMilliseconds < milliseconds)
            {
                Application.DoEvents();
                Thread.Sleep(5);
            }
        }

        // The words in the window once the page is given up.
        private string Said() => Assert.IsType<Label>(Assert.Single(_window.Controls.Cast<Control>())).Text;

        // As a press that opens a dialog does. Kept until it ends, the second press of a double click would open the dialog again.
        [Theory]
        [InlineData(false, "press, select, select ended, press ended")]
        [InlineData(true, "press, press ended, select, select ended")]
        public void Only_a_clipboard_that_is_read_keeps_the_next_message_waiting(bool clipboard, string expected)
        {
            var order = new List<string>();
            _page.Received += message =>
            {
                if (message.Name == "ready") return;
                order.Add(message.Name);
                int Wait()
                {
                    if (message.Name == "press") _made[0].Send("{\"t\":\"select\",\"v\":1}");
                    Pump();
                    return 0;
                }
                if (clipboard) _page.Alone(Wait);
                else Wait();
                order.Add(message.Name + " ended");
            };
            _page.Open();
            Pump();
            _made[0].Send(Ready);
            _made[0].Send("{\"t\":\"press\",\"v\":1}");
            Pump();

            Assert.Equal(expected, string.Join(", ", order));
            Assert.Empty(_log.Errors);
        }

        [Theory]
        [InlineData(false, "select, select ended, press, press, press ended, undo, undo ended, press ended")]
        [InlineData(true, "select, select ended, press, press, press ended, press ended")]
        public void What_waited_for_the_clipboard_does_not_wait_for_a_dialog_too(bool closes, string expected)
        {
            var order = new List<string>();
            _page.Received += message =>
            {
                if (message.Name == "ready") return;
                bool first = !order.Contains(message.Name);
                order.Add(message.Name);
                if (message.Name == "select") _page.Alone(() =>
                {
                    _made[0].Send("{\"t\":\"press\",\"v\":1}");
                    _made[0].Send("{\"t\":\"press\",\"v\":1}");
                    if (closes) CloseAsTheUser();
                    Pump();
                    return 0;
                });
                else if (message.Name == "press" && first)
                {
                    if (!closes) _made[0].Send("{\"t\":\"undo\",\"v\":1}");
                    PumpFor(300);
                }
                order.Add(message.Name + " ended");
            };
            _page.Open();
            Pump();
            _made[0].Send(Ready);
            _made[0].Send("{\"t\":\"select\",\"v\":1}");
            Pump();

            Assert.Equal(expected, string.Join(", ", order));
            Assert.Equal(closes, _window.IsDisposed);
            Assert.Empty(_log.Errors);
        }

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
            Assert.Equal(Enumerable.Repeat("Reading the page's message failed. Oh.", 2), _log.Errors);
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
            Assert.Equal(new[] { "open", "2" }, _made[0].Did);
            Assert.Throws<ArgumentNullException>(() => _page.Send(null));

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

                // Form.Activate() does nothing on the hidden desktop.
                SetActiveWindow(_window.Handle);
                Assert.True(_made[1].Control.Focused);
            }
        }

        [Fact]
        public void A_browser_that_ended_is_replaced_and_no_longer_heard()
        {
            _window.Open();
            _page.Open();
            _made[0].Send(Ready);
            Pump();
            _made[0].End(PageRepair.NewBrowser);
            _made[0].End(PageRepair.NewBrowser); // late, from a browser that is let go by then
            _made[0].Send(Ready);
            _page.Send("1");
            Pump();

            Assert.Equal(new[] { "ready" }, _received);
            Assert.Equal(new[] { "open", "dispose" }, _made[0].Did);
            Assert.Equal(new[] { "open" }, _made[1].Did);
            Assert.Same(_made[1].Control, Assert.Single(_window.Controls.Cast<Control>()));
            Assert.Equal(new[] { "A process of the page's browser ended: NewBrowser." }, _log.Warnings);
        }

        [Fact]
        public void Nothing_of_the_page_before_is_received_until_the_next_one_is_ready()
        {
            const string picked = "{\"t\":\"picked\",\"v\":1,\"entity\":\"\"}";
            _page.Open();
            _made[0].Send(Ready);
            _made[0].End(PageRepair.LoadAgain);
            _made[0].Send(picked);
            _made[0].Send(Ready);
            _made[0].Send(picked);
            Pump();

            Assert.Equal(new[] { "ready", "ready", "picked" }, _received);
            Assert.Equal(new[] { "The page sent \"picked\" before it was ready." }, _log.Infos);
        }

        [Fact]
        public void A_page_that_does_not_open_is_started_five_times()
        {
            _opening = () => Task.FromException(new InvalidOperationException("No browser."));
            _page.Open();
            Pump(() => _made.Count == 5);

            Assert.Equal(5, _made.Count);
            Assert.Equal(4, _rests);
            Assert.All(_made, made => Assert.Equal(new[] { "open", "dispose" }, made.Did));
            Assert.Equal(Enumerable.Range(1, 5).Select(n => "The page did not open, start " + n + " of 5. No browser."), _log.Errors);
            Assert.Equal("The page cannot be shown: its browser did not start (No browser.).\nClose this window and open it again.", Said());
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

            // The starts: the first, a reload, a new browser, a reload, a new browser.
            Assert.Equal(3, _made.Count);
            Assert.Equal(new[] { "open", "dispose" }, _made[2].Did);
            Assert.Equal("The page cannot be shown: it was started 5 times and did not stay open.\nClose this window and open it again.", Said());
        }

        [Fact]
        public void The_browser_is_asked_at_each_turn_and_a_page_that_is_ready_is_never_given_up()
        {
            Page(300).Open();
            // At least: on a slow computer one pump can run two turns, so the count need never be three.
            Pump(() => _made[0].Asked >= 3);
            Assert.InRange(_made[0].Asked, 3, 29);
            _made[0].Send(Ready);
            Pump();
            // Many more turns than a page has to be ready in.
            int asked = _made[0].Asked;
            Pump(() => _made[0].Asked >= asked + 40);
            Assert.True(_made[0].Asked >= asked + 40);
            Assert.Equal(new[] { "open" }, _made[0].Did);
            Assert.Empty(_log.Warnings);

            // One that is not ready: to the last turn.
            Page(50).Open();
            Pump(() => _made[1].Did.Count == 2);
            Assert.Equal(30, _made[1].Asked);
        }

        [Fact]
        public void A_page_that_never_says_it_is_ready_is_given_up()
        {
            Page(300).Open();
            _made[0].Send(Ready);
            Pump();
            PumpFor(900);
            Assert.Equal(new[] { "open" }, _made[0].Did);

            _made[0].End(PageRepair.LoadAgain);
            Pump(() => _made[0].Did.Count == 3);
            Assert.Equal(new[] { "open", "reload", "dispose" }, _made[0].Did);
            Assert.Single(_made);
            Assert.Equal("The page did not say that it is ready.", _log.Warnings.Last());
            Assert.Empty(_log.Errors);
            Assert.Equal("The page cannot be shown: it did not start within 30 seconds.\nClose this window and open it again.", Said());
        }

        [Fact]
        public void A_first_page_that_is_never_ready_is_given_up_too()
        {
            Page(50).Open();
            Pump(() => _made[0].Did.Count == 2);
            Assert.Equal(new[] { "open", "dispose" }, _made[0].Did);
            Assert.IsType<Label>(Assert.Single(_window.Controls.Cast<Control>()));

            // The wait stopped with the browser.
            PumpFor(900);
            Assert.Single(_log.Warnings);
        }

        [Fact]
        public void A_page_that_cannot_be_loaded_again_is_given_up_too()
        {
            Page(50).Open();
            _made[0].Send(Ready);
            Pump();
            _refusal = new InvalidOperationException("Oh.");
            _made[0].End(PageRepair.LoadAgain);
            Pump(() => _log.Errors.Count > 0);
            _refusal = null;
            Pump(() => _window.Controls.OfType<Label>().Any());
            Assert.Equal(new[] { "Bringing the page back failed. Oh." }, _log.Errors);
            Assert.StartsWith("The page cannot be shown: ", Said());
        }

        [Fact]
        public void A_browser_that_never_opens_is_given_up_too()
        {
            var opening = new TaskCompletionSource<bool>();
            _opening = () => opening.Task;
            try
            {
                Page(50).Open();
                Pump(() => _made[0].Did.Count == 2);
                Assert.Equal(new[] { "open", "dispose" }, _made[0].Did);
                Assert.StartsWith("The page cannot be shown: ", Said());
            }
            finally
            {
                // The test runner waits for the opening's async void.
                opening.SetResult(true);
                Pump();
            }

            Assert.Single(_made);
            Assert.Empty(_log.Errors);
        }

        [Fact]
        public void Time_in_which_the_thread_is_busy_does_not_count_against_the_page()
        {
            Page(300).Open();
            Thread.Sleep(1500); // as while Excel calculates
            Pump();
            Assert.Equal(new[] { "open" }, _made[0].Did);
            _made[0].Send(Ready);
            Pump();
            Assert.Empty(_log.Warnings);
        }

        [Fact]
        public void The_wait_begins_again_with_each_load()
        {
            Page(2000).Open();
            PumpFor(1400);
            _made[0].End(PageRepair.LoadAgain);
            PumpFor(1400);
            Assert.Equal(new[] { "open", "reload" }, _made[0].Did);
        }

        [Fact]
        public void A_page_that_is_ready_before_its_opening_ends_is_not_waited_for()
        {
            var opening = new TaskCompletionSource<bool>();
            _opening = () => opening.Task;
            Page(50).Open();
            _made[0].Send(Ready);
            Pump();
            opening.SetResult(true);
            Pump();
            PumpFor(900);
            Assert.Equal(new[] { "open" }, _made[0].Did);
        }

        [Fact]
        public void A_window_closed_before_the_opening_ends_is_not_waited_for()
        {
            var opening = new TaskCompletionSource<bool>();
            _opening = () => opening.Task;
            Page(50).Open();
            _window.Close();
            opening.SetResult(true);
            Pump();
            PumpFor(900);
            Assert.Empty(_log.Warnings);
            Assert.Empty(_log.Errors);
        }

        [Fact]
        public void An_opening_that_ends_inside_the_windows_closing_is_no_error()
        {
            SynchronizationContext before = SynchronizationContext.Current;
            try
            {
                SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
                var opening = new TaskCompletionSource<bool>();
                _opening = () => opening.Task;
                _window.Open();
                _page.Open();
                // As WebView2 does: its window goes before the page's window says that it is disposed.
                _made[0].Control.HandleDestroyed += (s, e) => opening.TrySetException(new InvalidOperationException("Closed."));
                _window.Close();
                Pump();
                Assert.True(opening.Task.IsFaulted);
                Assert.Empty(_log.Errors);
                Assert.Equal(0, _rests);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(before);
            }
        }

        [Fact]
        public void A_window_closed_while_the_page_opens_starts_nothing_more()
        {
            var opening = new TaskCompletionSource<bool>();
            _opening = () => opening.Task;
            _page.Open();
            // The page waits outside the block: the thread is Excel's again at once.
            Assert.Equal(DpiAwareness.SystemAware, _windows.Thread);
            _window.Close();
            Assert.Equal(new[] { "open", "dispose" }, _made[0].Did);

            opening.SetException(new InvalidOperationException("Closed."));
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
            opening.SetException(new InvalidOperationException("Replaced."));
            Pump();

            Assert.Equal(2, _made.Count);
            Assert.Equal(new[] { "open" }, _made[1].Did);
            Assert.Empty(_log.Errors);
        }

        [Fact]
        public void A_window_closed_between_two_starts_starts_nothing_more()
        {
            var rest = new TaskCompletionSource<bool>();
            _rest = () => rest.Task;
            _opening = () => Task.FromException(new InvalidOperationException("No browser."));
            _page.Open();
            Assert.Equal(1, _rests);
            Assert.Throws<InvalidOperationException>(() => _page.Open());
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
                var here = new List<bool>();
                _opening = async () =>
                {
                    here.Add(_window.IsUiThread);
                    await Task.Delay(20).ConfigureAwait(false);
                    throw new InvalidOperationException("No browser.");
                };
                _rest = () => Task.Delay(20);

                _page.Open();
                Assert.Null(SynchronizationContext.Current);
                Pump(() => here.Count == 5);
                Assert.Equal(Enumerable.Repeat(true, 5), here);
                Assert.Empty(_windows.Outside);
            }
            finally
            {
                WindowsFormsSynchronizationContext.AutoInstall = auto;
                SynchronizationContext.SetSynchronizationContext(before);
            }
        }

        [Fact]
        public void Only_an_ended_browser_and_an_ended_page_need_a_repair()
        {
            foreach (CoreWebView2ProcessFailedKind kind in Enum.GetValues(typeof(CoreWebView2ProcessFailedKind)))
            {
                PageRepair expected = kind == CoreWebView2ProcessFailedKind.RenderProcessExited ? PageRepair.LoadAgain
                                    : kind == CoreWebView2ProcessFailedKind.BrowserProcessExited ? PageRepair.NewBrowser
                                    : PageRepair.None;
                Assert.Equal(expected, PageRepairs.After(kind));
            }
        }

        // The X, Alt+F4 and the window's own menu.
        private void CloseAsTheUser() => SendMessage(_window.Handle, 0x0112, new IntPtr(0xF060), IntPtr.Zero);

        [Fact]
        public void The_users_close_waits_unseen_for_the_browsers_answer()
        {
            _window.Open();
            _page.Open();
            _made[0].Answered = false;
            CloseAsTheUser();
            PumpFor(300);
            Assert.False(_window.IsDisposed);
            Assert.Equal(0, _window.Opacity);
            Assert.Equal(new[] { "open" }, _made[0].Did);

            _made[0].Answered = true;
            Pump(() => _window.IsDisposed);
            Assert.Equal(new[] { "open", "dispose" }, _made[0].Did);
        }

        [Fact]
        public void The_users_close_ends_a_browser_that_does_not_answer()
        {
            _window.Open();
            _page.Open();
            _made[0].Answered = false;
            CloseAsTheUser();
            for (int i = 0; i < 4 && !_window.IsDisposed; i++) Pump(() => _window.IsDisposed);
            Assert.True(_window.IsDisposed);
            Assert.Equal(new[] { "open", "hung", "dispose" }, _made[0].Did);
        }

        // One that loads has no script yet to answer with, and is not a page that hangs.
        [Fact]
        public void A_page_that_is_not_ready_is_not_asked_whether_it_lives()
        {
            _window.Open();
            _page.Open();
            bool silent = false;
            _page.WhenSilent(() => silent = true);
            Assert.Equal(0, _made[0].PageAsked);
            PumpFor(6000);
            Assert.False(silent);
            _made[0].Send(Ready);
            Pump();
            _page.WhenSilent(() => silent = true);
            Assert.Equal(1, _made[0].PageAsked);
        }

        // WebView2 tells it late on a busy computer, as late as a minute after (#2773). What it says then is of a browser nobody has.
        [Fact]
        public void A_browser_that_has_gone_is_replaced_before_anybody_tells_it()
        {
            OpenAskingQuickly();
            FakeBrowser gone = _made[0];
            gone.HasGone = true;
            Pump(() => _made.Count == 2);
            Assert.Equal(2, _made.Count);
            Assert.Equal("dispose", gone.Did.Last());
            _made[1].Send(Ready);
            Pump();
            gone.End(PageRepair.NewBrowser);
            PumpFor(300);
            Assert.Equal(2, _made.Count);
            Assert.DoesNotContain("dispose", _made[1].Did);
        }

        // A browser that hangs is left alone until the user wants something that waits for it. Then it is ended, and the page comes back.
        [Fact]
        public void A_browser_that_hangs_is_replaced_only_where_a_new_size_waits_for_it()
        {
            OpenAskingQuickly();
            _made[0].Hangs = true;
            _window.BrowserSilent = () => !_made[0].Did.Contains("dispose");
            Turns(3);
            Assert.Single(_made);
            SendMessage(_window.Handle, 0x0112, new IntPtr(0xF020), IntPtr.Zero);
            Assert.Equal(FormWindowState.Normal, _window.WindowState);
            Pump(() => _made.Count == 2);
            Assert.Equal(2, _made.Count);
            Assert.Contains("dispose", _made[0].Did);
            Assert.Equal(FormWindowState.Minimized, _window.WindowState);
        }

        [Fact]
        public void A_browser_that_is_only_slow_is_not_ended_for_a_new_size()
        {
            OpenAskingQuickly();
            bool silent = true;
            _window.BrowserSilent = () => silent;
            SendMessage(_window.Handle, 0x0112, new IntPtr(0xF020), IntPtr.Zero);
            Turns(3);
            Assert.Equal(FormWindowState.Normal, _window.WindowState);
            silent = false;
            Pump(() => _window.WindowState == FormWindowState.Minimized);
            Assert.Equal(FormWindowState.Minimized, _window.WindowState);
            Assert.Single(_made);
            Assert.DoesNotContain("dispose", _made[0].Did);
        }

        // The fifth browser hangs too: no page comes back, and the size is taken all the same.
        [Fact]
        public void A_size_that_waits_is_taken_as_the_last_browser_is_ended()
        {
            OpenAskingQuickly();
            _window.BrowserSilent = () => !_made.Last().Did.Contains("dispose");
            for (int start = 1; start <= 5; start++)
            {
                Pump(() => _made.Count == start);
                _made[start - 1].Hangs = true;
                SendMessage(_window.Handle, 0x0112, new IntPtr(start % 2 == 0 ? 0xF120 : 0xF020), IntPtr.Zero);
                Pump(() => _made[start - 1].Did.Contains("dispose"));
            }

            Assert.Equal(5, _made.Count);
            Assert.Single(_window.Controls.OfType<Label>());
            Assert.Equal(FormWindowState.Minimized, _window.WindowState);
        }

        // A page that is ready, and that asks its browser every 10 ms in place of every second.
        private void OpenAskingQuickly()
        {
            _window.Open();
            Page(300).Open();
            _made[0].Send(Ready);
        }

        private void Turns(int count)
        {
            int before = _made[0].Asked;
            Pump(() => _made[0].Asked >= before + count);
            Assert.True(_made[0].Asked >= before + count);
        }

        // Nobody asks a browser that has gone, so nobody else would take it.
        [Fact]
        public void A_size_that_waits_is_taken_as_the_page_is_given_up()
        {
            _window.Open();
            Page(300).Open();
            _window.BrowserSilent = () => !_made[0].Did.Contains("dispose");
            SendMessage(_window.Handle, 0x0112, new IntPtr(0xF020), IntPtr.Zero);
            Pump(() => _window.Controls.OfType<Label>().Any());
            Assert.Single(_window.Controls.OfType<Label>());
            Assert.Equal(FormWindowState.Minimized, _window.WindowState);
        }

        // #2630: the answer to a question from before the X said nothing about a browser that had hung since.
        [Fact]
        public void The_users_close_waits_for_the_answer_to_a_question_of_its_own()
        {
            _window.Open();
            _page.Open();
            _made[0].HungSince = true;
            Assert.True(_made[0].Answered);
            CloseAsTheUser();
            PumpFor(300);
            Assert.False(_window.IsDisposed);
            for (int i = 0; i < 4 && !_window.IsDisposed; i++) Pump(() => _window.IsDisposed);
            Assert.Equal(new[] { "open", "hung", "dispose" }, _made[0].Did);
        }

        [Fact]
        public void A_browser_that_ends_while_the_user_closes_is_not_replaced()
        {
            _window.Open();
            _page.Open();
            _made[0].Answered = false;
            CloseAsTheUser();
            _made[0].End(PageRepair.NewBrowser);
            Pump();
            Assert.True(_window.IsDisposed);
            Assert.Single(_made);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_close_that_is_refused_after_the_wait_shows_the_window_again(bool ends)
        {
            _window.Open();
            _page.Open();
            bool refuse = true;
            _window.FormClosing += (s, e) => e.Cancel = refuse;
            _made[0].Answered = false;
            CloseAsTheUser();
            Assert.Equal(0, _window.Opacity);
            if (ends) _made[0].End(PageRepair.NewBrowser);
            else _made[0].Answered = true;
            Pump(() => _window.Opacity == 1);
            Assert.False(_window.IsDisposed);
            Assert.Equal(1, _window.Opacity);
            // The page lives on in it, in a new browser where the old one has ended.
            Pump(() => _made.Count == (ends ? 2 : 1));
            Assert.Equal(ends ? 2 : 1, _made.Count);

            refuse = false;
            CloseAsTheUser();
            Pump(() => _window.IsDisposed);
            Assert.True(_window.IsDisposed);
        }

        [Fact]
        public void The_users_second_close_does_not_make_the_wait_longer()
        {
            _window.Open();
            _page.Open();
            _made[0].Answered = false;
            CloseAsTheUser();
            int asked = _made[0].Asked;
            CloseAsTheUser();
            Assert.Equal(asked, _made[0].Asked);
            Assert.False(_window.IsDisposed);
        }

        [Fact]
        public void A_programs_close_inside_the_users_wait_does_not_wait_for_the_browser()
        {
            _window.Open();
            _page.Open();
            _made[0].Answered = false;
            CloseAsTheUser();
            Assert.Equal(0, _window.Opacity);

            // As at Excel's end.
            _window.Close();

            Assert.True(_window.IsDisposed);
            Assert.Equal(new[] { "open", "hung", "dispose" }, _made[0].Did);
        }

        [Fact]
        public void A_browser_that_answers_and_a_programs_close_wait_for_nothing()
        {
            _window.Open();
            _page.Open();
            CloseAsTheUser();
            Assert.True(_window.IsDisposed);

            using (WebWindow window = WebWindowTests.Create(new FakeWindows()))
            {
                window.PutOffClosing = () => true;
                window.Open();
                window.Close();
                Assert.True(window.IsDisposed);
            }
        }

        [Fact]
        public void The_browser_ends_with_its_window()
        {
            _page.Open();
            _window.Dispose();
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
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern IntPtr SetActiveWindow(IntPtr window);

        /// <summary>A browser that notes what it was told. Its control can have the focus.</summary>
    }
}
