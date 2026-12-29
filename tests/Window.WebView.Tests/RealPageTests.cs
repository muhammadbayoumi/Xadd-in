using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbi.window.web;
using mbi.window.webview;
using mbiXaddin.PlatformBridge;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Xunit;

namespace Window.WebView.Tests
{
    /// <summary>A test with the real browser. It is skipped where the browser is missing, and on GitHub, where no required test may depend on it.</summary>
    public sealed class RealBrowserFactAttribute : FactAttribute
    {
        public RealBrowserFactAttribute()
        {
            Skip = Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true" ? "The real browser is tested on a developer's computer." : WebRuntime.Problem();
        }
    }

    public class RealPageTests
    {
        private static readonly string[] Off =
        {
            "AreHostObjectsAllowed", "AreDefaultScriptDialogsEnabled", "AreDevToolsEnabled", "AreDefaultContextMenusEnabled", "AreBrowserAcceleratorKeysEnabled",
            "IsStatusBarEnabled", "IsBuiltInErrorPageEnabled", "IsZoomControlEnabled", "IsPinchZoomEnabled", "IsSwipeNavigationEnabled", "IsGeneralAutofillEnabled",
            "IsPasswordAutosaveEnabled",
        };

        private readonly RecordingLog _log = new RecordingLog();
        private WebEngine _engine;
        private string _root;

        [RealBrowserFact]
        public void It_shows_the_page_over_the_whole_window_sharp_and_locked()
        {
            Run(() =>
            {
                using (var shown = new Shown(this))
                {
                    shown.Page.Send(WebMessages.WordsText("Hello"));
                    Until(() => Script(shown.Core, "document.getElementById('words').textContent") == "\"Hello\"");
                    Assert.Equal("true", Script(shown.Core, "document.hasFocus()"));
                    // WebView2 draws the page at the screen's scale times Windows' text size: the page's own scale, whatever
                    // this computer is set to (#2336).
                    double ratio = shown.Window.PageDpi / 96.0;
                    Assert.Equal("true", Script(shown.Core, "Math.abs(devicePixelRatio - " + ratio.ToString(System.Globalization.CultureInfo.InvariantCulture) + ") < 0.01"));
                    Assert.InRange(int.Parse(Script(shown.Core, "innerWidth")) * ratio, shown.Window.ClientSize.Width - 2, shown.Window.ClientSize.Width + 2);
                    Assert.InRange(int.Parse(Script(shown.Core, "innerHeight")) * ratio, shown.Window.ClientSize.Height - 2, shown.Window.ClientSize.Height + 2);

                    var inside = new List<bool>();
                    EnumChildWindows(shown.Window.Handle, (child, _) =>
                    {
                        inside.Add(AreDpiAwarenessContextsEqual(GetWindowDpiAwarenessContext(child), new IntPtr(-4)));
                        return true;
                    }, IntPtr.Zero);
                    Assert.True(inside.Count > 1, "The browser made no window of its own.");
                    Assert.DoesNotContain(false, inside);
                    foreach (string name in Off) Assert.False((bool)typeof(CoreWebView2Settings).GetProperty(name).GetValue(shown.Core.Settings), name);

                    // A message that breaks its handler in the page is told: WebView2 gives the error to the page's own error event.
                    shown.Page.Send("{\"t\":\"theme\",\"v\":1}");
                    Until(() => _log.Warnings.Count == 1);
                    Assert.StartsWith("The page failed at \"https://mbi-window.invalid/main.js:", _log.Warnings[0]);
                }
            });
        }

        [RealBrowserFact]
        public void The_page_cannot_leave_open_or_fetch_anything()
        {
            Run(() =>
            {
                using (var shown = new Shown(this))
                {
                    var seen = new List<string>();
                    CoreWebView2 core = shown.Core;
                    core.NavigationStarting += (s, e) => seen.Add("page " + e.Cancel);
                    core.FrameNavigationStarting += (s, e) => seen.Add("frame " + e.Cancel);
                    core.NewWindowRequested += (s, e) => seen.Add("window " + e.Handled);
                    core.DownloadStarting += (s, e) => seen.Add("download " + e.Cancel);
                    core.PermissionRequested += (s, e) => seen.Add("permission " + e.State);
                    foreach (string script in new[]
                    {
                        "location.href = 'https://example.com/'",
                        "location.href = 'main.css'",
                        "document.body.append(document.createElement('iframe'))",
                        "window.open('https://example.com/')",
                        "a = document.createElement('a'), a.href = 'main.js', a.download = 'x.js', a.click()",
                        "Notification.requestPermission()",
                    })
                    {
                        int before = seen.Count;
                        Script(core, "void (" + script + ")");
                        Until(() => seen.Count > before);
                    }

                    Assert.Equal(new[] { "page True", "page True", "frame True", "window True", "download True", "permission Deny" }, seen);
                    Assert.Equal(new[] { "The page was kept from opening another address.", "The page was kept from opening another address." }, _log.Warnings);
                    Script(core, "fetch('https://example.com/', { mode: 'no-cors' }).then(() => window.got = 'it', () => window.got = 'nothing')");
                    Until(() => Script(core, "window.got") == "\"nothing\"");
                    Assert.Equal("https://mbi-window.invalid/index.html", core.Source);

                    // A connection with no request, which neither the policy nor the window's answer sees.
                    var listener = new TcpListener(IPAddress.Loopback, 0);
                    listener.Start();
                    try
                    {
                        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
                        Script(core, "l = document.createElement('link'), l.rel = 'preconnect', l.href = 'http://localhost:" + port + "/', void document.head.append(l)");
                        Held(() => listener.Pending(), 3000);
                        Assert.False(listener.Pending(), "The page opened a connection.");
                    }
                    finally
                    {
                        listener.Stop();
                    }

                    // WebRTC asks a server for the way out by UDP, also at a bare address, where no name is looked up.
                    using (var udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
                    {
                        int port = ((IPEndPoint)udp.Client.LocalEndPoint).Port;
                        Script(core, "(async () => { c = new RTCPeerConnection({ iceServers: [{ urls: 'stun:127.0.0.1:" + port + "' }] });"
                                     + " c.createDataChannel('x'); await c.setLocalDescription(await c.createOffer()); window.offered = 'yes'; })(); 0");
                        Until(() => Script(core, "window.offered") == "\"yes\"");
                        Held(() => udp.Available > 0, 3000);
                        Assert.True(udp.Available == 0, "The page sent a packet.");
                    }

                    // Without the page's own policy, only the window's answer keeps a request from the network.
                    var asked = new List<string>();
                    core.WebResourceRequested += (s, e) => asked.Add(e.Request.Uri + " " + e.Response?.StatusCode);
                    Task<string> off = core.CallDevToolsProtocolMethodAsync("Page.setBypassCSP", "{\"enabled\":true}");
                    Until(() => off.IsCompleted);
                    core.Reload();
                    Until(() => shown.Ready == 2);
                    Script(core, "void (new Image().src = 'https://example.com/a.png')");
                    Until(() => asked.Contains("https://example.com/a.png 404"));
                }
            });
        }

        [RealBrowserFact]
        public void It_comes_back_after_its_page_and_its_browser_end_and_a_second_window_joins()
        {
            Run(() =>
            {
                using (var shown = new Shown(this))
                {
                    Task<CoreWebView2Environment> first = _engine.EnvironmentAsync();
                    Assert.Same(first, _engine.EnvironmentAsync());
                    shown.Core.CallDevToolsProtocolMethodAsync("Page.crash", "{}");
                    Until(() => shown.Ready == 2);
                    Assert.Contains("WebView2 reports RenderProcessExited, Crashed.", _log.Warnings);
                    Process.GetProcessById((int)shown.Core.BrowserProcessId).Kill();
                    Until(() => shown.Ready == 3);
                    Assert.Contains("A process of the page's browser ended: NewBrowser.", _log.Warnings);
                    using (var second = new Shown(this)) Assert.Equal(shown.Core.BrowserProcessId, second.Core.BrowserProcessId);
                    Assert.Empty(_log.Errors);
                    Task<CoreWebView2Environment> next = _engine.EnvironmentAsync();
                    Assert.NotSame(first, next);

                    // A browser that could not open leaves no environment behind for the next one.
                    var failed = new WebViewBrowser(shown.Window, _engine, _log);
                    failed.Dispose();
                    Task opened = failed.OpenAsync();
                    Until(() => opened.IsCompleted);
                    Assert.NotNull(opened.Exception);
                    Assert.NotSame(next, _engine.EnvironmentAsync());
                }
            });
        }

        [RealBrowserFact]
        public void A_browser_that_does_not_answer_is_ended_and_does_not_hold_the_thread()
        {
            const string ended = "The page's browser does not answer and is ended.";
            // Given up at the end of the wait: the next window of the same engine opens at its first start, in the next folder.
            Run(() =>
            {
                using (WebWindow window = Waiting(out int[] ready))
                {
                    Suspended(window, ready, () =>
                    {
                        long held = Held(() => window.Controls.OfType<Label>().Any(), 10000);
                        Assert.Single(window.Controls.OfType<Label>());
                        return held;
                    });
                    Assert.Single(_log.Warnings, ended);
                }

                using (var next = new Shown(this)) Assert.Equal(Path.Combine(_root, "2"), next.Core.Environment.UserDataFolder.TrimEnd('\\'));
                Assert.Empty(_log.Errors);
            });

            // Closed by the user during the wait: so does a window of a new engine on the same root.
            _log.Warnings.Clear();
            Run(() =>
            {
                using (WebWindow window = Waiting(out int[] ready))
                {
                    Suspended(window, ready, () =>
                    {
                        long held = Held(() => false, 2000);
                        var clock = Stopwatch.StartNew();
                        window.Close();
                        return Math.Max(held, clock.ElapsedMilliseconds);
                    });
                    Assert.Single(_log.Warnings, ended);
                }

                _engine.Dispose();
                using (_engine = new WebEngine(_root, HoldWatch.Instance))
                using (var next = new Shown(this)) Assert.Equal(Path.Combine(_root, "2"), next.Core.Environment.UserDataFolder.TrimEnd('\\'));
                Assert.Empty(_log.Errors);
            });

            // Closed by the user after the page was shown: the browser hangs then, and the closing has to know it.
            _log.Warnings.Clear();
            Run(() =>
            {
                using (WebWindow window = Waiting(out int[] ready))
                {
                    Until(() => ready[0] == 1);
                    using (Process browser = Process.GetProcessById((int)window.Controls.OfType<WebView2>().Single().CoreWebView2.BrowserProcessId))
                    {
                        Assert.Equal(0, NtSuspendProcess(browser.Handle));
                        long held = Held(() => false, 3000);
                        var clock = Stopwatch.StartNew();
                        window.Close();
                        Assert.InRange(Math.Max(held, clock.ElapsedMilliseconds), 0, 1000);
                        Assert.Single(_log.Warnings, ended);
                        Until(() => browser.HasExited);
                    }
                }

                Assert.Empty(_log.Errors);
            });

            // The X in the same moment as the hang: the window goes at once, the thread stays free, and the browser is ended.
            _log.Warnings.Clear();
            Run(() =>
            {
                using (WebWindow window = Waiting(out int[] ready))
                {
                    Until(() => ready[0] == 1);
                    window.WindowState = FormWindowState.Maximized;
                    bool maximized = false;
                    window.FormClosing += (s, e) => maximized = window.CapturePlacement().Maximized;
                    using (Process browser = Process.GetProcessById((int)window.Controls.OfType<WebView2>().Single().CoreWebView2.BrowserProcessId))
                    {
                        Assert.Equal(0, NtSuspendProcess(browser.Handle));
                        var clock = Stopwatch.StartNew();
                        SendMessage(window.Handle, 0x0112, new IntPtr(0xF060), IntPtr.Zero);
                        Assert.InRange(clock.ElapsedMilliseconds, 0, 1000);
                        Assert.Equal(0, window.Opacity);
                        Assert.InRange(Held(() => window.IsDisposed, 30000), 0, 1000);
                        Assert.True(window.IsDisposed);
                        Assert.True(maximized, "The place was read wrong from the hidden window.");
                        Assert.Single(_log.Warnings, ended);
                        Until(() => browser.HasExited);
                    }
                }

                Assert.Empty(_log.Errors);
            });

            // The X with a browser that answers: closed soon, and the browser is not ended.
            _log.Warnings.Clear();
            Run(() =>
            {
                using (var shown = new Shown(this))
                {
                    var clock = Stopwatch.StartNew();
                    SendMessage(shown.Window.Handle, 0x0112, new IntPtr(0xF060), IntPtr.Zero);
                    Until(() => shown.Window.IsDisposed);
                    Assert.InRange(clock.ElapsedMilliseconds, 0, 4000);
                    Assert.Empty(_log.Warnings);
                }
            });

            // A page that is never ready in a browser that answers: the browser is left alone, and another window goes on in it.
            _log.Warnings.Clear();
            Run(() =>
            {
                using (var second = new Shown(this))
                {
                    uint process = second.Core.BrowserProcessId;
                    using (WebWindow window = Waiting(out int[] ready))
                    {
                        window.Controls.OfType<WebView2>().Single().CoreWebView2InitializationCompleted +=
                            (s, e) => ((WebView2)s).CoreWebView2.NavigationStarting += (o, n) => n.Cancel = true;
                        Until(() => window.Controls.OfType<Label>().Any());
                        Assert.Equal(0, ready[0]);
                    }

                    Assert.DoesNotContain(ended, _log.Warnings);
                    Assert.Equal("1", Script(second.Core, "1"));
                    Assert.Equal(process, second.Core.BrowserProcessId);
                    Assert.Equal(1, second.Ready);
                }
            });
        }

        // The browser had answered an older question just before it hung, and the answer was still under way at the X. It was taken for the
        // answer to that moment, and the closing then waited for the browser for good.
        [RealBrowserFact]
        public void An_answer_from_before_the_X_does_not_count_for_it()
        {
            Run(() =>
            {
                // The page's own turns, which ask again, are 20 s apart here. The watch takes them to come each second, so it follows nothing.
                _engine.Dispose();
                _engine = new WebEngine(_root, new Told { Follows = false });
                using (WebWindow window = Waiting(out int[] ready, out Func<WebViewBrowser> held, 600000))
                {
                    Until(() => ready[0] == 1);
                    using (Process browser = BrowserOf(window))
                    using (Rescue(browser, out Func<bool> rescued))
                    {
                        // Asked and answered, with no message read meanwhile: the answer comes to the thread after the X.
                        Until(() => held().Answered);
                        held().Ask();
                        Thread.Sleep(1000);
                        Assert.Equal(0, NtSuspendProcess(browser.Handle));
                        var clock = Stopwatch.StartNew();
                        SendMessage(window.Handle, 0x0112, new IntPtr(0xF060), IntPtr.Zero);
                        Assert.InRange(clock.ElapsedMilliseconds, 0, 1000);
                        Assert.InRange(Held(() => window.IsDisposed, 30000), 0, 1000);
                        Assert.True(window.IsDisposed);
                        Assert.False(rescued());
                        Assert.Single(_log.Warnings, "The page's browser does not answer and is ended.");
                    }
                }

                Assert.Empty(_log.Errors);
            });
        }

        // A hang that no question has shown yet, and a closing that cannot be put off, as at Excel's end.
        [RealBrowserFact]
        public void A_close_ends_also_where_nothing_has_told_that_the_browser_hangs() => EndsUntold(window => window.Close());

        [RealBrowserFact]
        public void A_window_disposed_without_a_close_ends_too() => EndsUntold(window => window.Dispose());

        private void EndsUntold(Action<WebWindow> end)
        {
            Run(() =>
            {
                // A busy computer can take longer than the usual six seconds to answer: the page must not be given up before the browser is stopped.
                using (WebWindow window = Waiting(out int[] ready, out Func<WebViewBrowser> held, 60000))
                {
                    Until(() => ready[0] == 1);
                    using (Process browser = BrowserOf(window))
                    using (Rescue(browser, out Func<bool> rescued))
                    {
                        Until(() => held().Answered);
                        Assert.Equal(0, NtSuspendProcess(browser.Handle));
                        var clock = Stopwatch.StartNew();
                        end(window);
                        Assert.False(rescued(), "The closing waited for the browser.");
                        // Not sooner: a browser that is only slow is left alone.
                        Assert.InRange(clock.ElapsedMilliseconds, 4500, 8000);
                        Assert.True(window.IsDisposed);
                        Assert.Single(_log.Warnings, "The page's browser held the closing and was ended.");
                    }
                }

                // Its folder is not used again.
                using (var next = new Shown(this)) Assert.Equal(Path.Combine(_root, "2"), next.Core.Environment.UserDataFolder.TrimEnd('\\'));
                Assert.Empty(_log.Errors);
            });
        }

        // Windows takes the keyboard from the browser's window as another window of the thread comes to the front, and waits for it. Excel's
        // own window is on that thread; a plain one stands for it here.
        [RealBrowserFact]
        public void Going_back_to_the_program_ends_while_the_browser_hangs() => Freed((window, program) => ShowWindow(program, 9), closes: false);

        [RealBrowserFact]
        public void Going_back_to_the_program_ends_after_the_X_too() => Freed((window, program) =>
        {
            SendMessage(window, 0x0112, new IntPtr(0xF060), IntPtr.Zero);
            ShowWindow(program, 9);
        }, closes: true);

        // A new size is told to the browser's window too, whoever gives it: the taskbar, or Windows' own keys (#2556).
        [RealBrowserFact]
        public void A_size_that_Windows_gives_ends_too() => Freed((window, program) => ShowWindow(window, 6), closes: false);

        [RealBrowserFact]
        public void A_busy_program_does_not_end_a_browser_that_answers()
        {
            Run(() =>
            {
                using (var shown = new Shown(this))
                {
                    uint browser = shown.Core.BrowserProcessId;
                    // As in a long calculation: no message is read, and the watch asks several times.
                    Thread.Sleep(9000);
                    Held(() => false, 1500);
                    Assert.Equal(browser, shown.Core.BrowserProcessId);
                    Assert.Equal("1", Script(shown.Core, "1"));
                    Assert.Equal(1, shown.Ready);
                    Assert.Empty(_log.Warnings);
                }
            });
        }

        // Nobody is held where the thread has its turns, whatever the browser does.
        [RealBrowserFact]
        public void A_browser_that_hangs_while_the_program_goes_on_is_not_ended()
        {
            Run(() =>
            {
                using (var shown = new Shown(this))
                using (Process browser = BrowserOf(shown.Window))
                {
                    Assert.Equal(0, NtSuspendProcess(browser.Handle));
                    try
                    {
                        // Long enough without a turn that the browser is asked, and turns again before its time to answer is over.
                        Thread.Sleep(3000);
                        Held(() => false, 9000);
                    }
                    finally
                    {
                        NtResumeProcess(browser.Handle);
                    }

                    Held(() => false, 1000);
                    Assert.False(browser.HasExited);
                    Assert.Equal("1", Script(shown.Core, "1"));
                    Assert.Empty(_log.Warnings);
                }
            });
        }

        // A script that never ends: the browser answers, and the page does not. Closing the window then waits for nobody.
        [RealBrowserFact]
        public void A_page_that_hangs_is_told_from_its_browser_and_holds_no_closing()
        {
            Run(() =>
            {
                using (var shown = new Shown(this))
                {
                    int silent = 0;
                    shown.Page.WhenSilent(() => silent++);
                    Held(() => false, 7000);
                    Assert.Equal(0, silent);

                    _ = shown.Core.ExecuteScriptAsync("while (true) { }");
                    shown.Page.WhenSilent(() => silent++);
                    shown.Page.WhenSilent(() => silent++);
                    Assert.InRange(Held(() => silent > 0, 20000), 0, 1000);
                    Assert.Equal(1, silent);
                    var clock = Stopwatch.StartNew();
                    SendMessage(shown.Window.Handle, 0x0112, new IntPtr(0xF060), IntPtr.Zero);
                    Until(() => shown.Window.IsDisposed);
                    Assert.InRange(clock.ElapsedMilliseconds, 0, 4000);
                    Assert.Empty(_log.Warnings);
                    Assert.Empty(_log.Errors);
                }
            });
        }

        // As the taskbar minimizes it, once the hang is known: the thread is never held, the browser is ended, and the page comes back (#2556).
        [RealBrowserFact]
        public void A_new_size_ends_a_browser_that_hangs_and_holds_nobody()
        {
            Run(() =>
            {
                using (WebWindow window = Waiting(out int[] ready, out _, 30000))
                {
                    Until(() => ready[0] == 1);
                    using (Process browser = BrowserOf(window))
                    using (Rescue(browser, out Func<bool> rescued))
                    {
                        Held(() => false, 1500);
                        Assert.Equal(0, NtSuspendProcess(browser.Handle));
                        Assert.InRange(Held(() => false, 3200), 0, 500);
                        var clock = Stopwatch.StartNew();
                        SendMessage(window.Handle, 0x0112, new IntPtr(0xF020), IntPtr.Zero);
                        Assert.InRange(clock.ElapsedMilliseconds, 0, 500);
                        Assert.Equal(FormWindowState.Normal, window.WindowState);
                        Assert.InRange(Held(() => window.WindowState == FormWindowState.Minimized, 10000), 0, 1500);
                        Assert.Equal(FormWindowState.Minimized, window.WindowState);
                        Assert.InRange(clock.ElapsedMilliseconds, 0, 6000);
                        Assert.False(rescued());
                        Until(() => ready[0] == 2);
                    }
                }
            });
        }

        // The same press while the window stands behind the program, and not minimized.
        [RealBrowserFact]
        public void Coming_in_front_holds_nobody_while_the_browser_hangs()
        {
            Run(() =>
            {
                using (var program = new Form { Text = "Program", StartPosition = FormStartPosition.Manual, Location = new Point(900, 40) })
                using (WebWindow window = Waiting(out int[] ready, out _, 30000))
                {
                    Until(() => ready[0] == 1);
                    WebView2 view = window.Controls.OfType<WebView2>().Single();
                    window.ComeInSight();
                    view.Focus();
                    Until(() => Script(view.CoreWebView2, "document.hasFocus()") == "true");
                    program.Show();
                    program.Activate();
                    Held(() => false, 1500);
                    Assert.Equal(program.Handle, GetActiveWindow());
                    using (Process browser = BrowserOf(window))
                    using (Rescue(browser, out Func<bool> rescued))
                    {
                        Assert.Equal(0, NtSuspendProcess(browser.Handle));
                        Assert.InRange(Held(() => false, 3200), 0, 500);
                        var clock = Stopwatch.StartNew();
                        window.ComeInSight();
                        Assert.InRange(clock.ElapsedMilliseconds, 0, 500);
                        Assert.InRange(Held(() => ready[0] == 2, 30000), 0, 1500);
                        Assert.Equal(2, ready[0]);
                        // Ended for the window that waits, and not by this test.
                        Assert.False(rescued());
                        Assert.False(window.WaitsForBrowser);
                    }
                }
            });
        }

        // Windows makes the window the active one as another goes, or the user goes to it. That waits for the browser before any message
        // reaches the window, so only the browser's end shortens it (#2924): it was 6.1 s.
        [RealBrowserFact]
        public void Windows_making_it_active_holds_the_thread_no_longer_than_a_silent_browser_has_left()
        {
            Run(() =>
            {
                using (var program = new Form { Text = "Program", StartPosition = FormStartPosition.Manual, Location = new Point(900, 40) })
                using (WebWindow window = Waiting(out int[] ready, out _, 30000))
                {
                    Until(() => ready[0] == 1);
                    program.Show();
                    program.Activate();
                    Held(() => false, 1500);
                    using (Process browser = BrowserOf(window))
                    using (Rescue(browser, out Func<bool> rescued))
                    {
                        Assert.Equal(0, NtSuspendProcess(browser.Handle));
                        Assert.InRange(Held(() => false, 3200), 0, 500);
                        var clock = Stopwatch.StartNew();
                        SetActiveWindow(window.Handle);
                        Assert.InRange(clock.ElapsedMilliseconds, 0, 4500);
                        Assert.Equal(window.Handle, GetActiveWindow());
                        Held(() => ready[0] == 2, 30000);
                        Assert.Equal(2, ready[0]);
                        Assert.False(rescued());
                    }
                }
            });
        }

        // Another window goes while this one waits to come in front, and Windows gives the front to the next one by itself. The thread was
        // held until the browser answered or was ended (#2924).
        [RealBrowserFact]
        public void A_window_that_waits_to_come_in_front_holds_nobody_as_the_program_is_minimized() => GoesWhileItWaits(true);

        [RealBrowserFact]
        public void A_window_that_waits_to_come_in_front_holds_nobody_as_it_is_minimized_itself() => GoesWhileItWaits(false);

        private void GoesWhileItWaits(bool program)
        {
            Run(() =>
            {
                using (var other = new Form { Text = "Program", StartPosition = FormStartPosition.Manual, Location = new Point(900, 40) })
                using (WebWindow window = Waiting(out int[] ready, out _, 30000))
                {
                    Until(() => ready[0] == 1);
                    WebView2 view = window.Controls.OfType<WebView2>().Single();
                    window.ComeInSight();
                    view.Focus();
                    Until(() => Script(view.CoreWebView2, "document.hasFocus()") == "true");
                    other.Show();
                    other.Activate();
                    Held(() => false, 1500);
                    using (Process browser = BrowserOf(window))
                    using (Rescue(browser, out Func<bool> rescued))
                    {
                        Assert.Equal(0, NtSuspendProcess(browser.Handle));
                        Assert.InRange(Held(() => false, 3200), 0, 500);
                        window.ComeInSight();
                        // The user's hand goes from the one press to the other.
                        long before = Held(() => false, 400);
                        var clock = Stopwatch.StartNew();
                        if (program) other.WindowState = FormWindowState.Minimized;
                        else SendMessage(window.Handle, 0x0112, new IntPtr(0xF020), IntPtr.Zero);
                        long most = Math.Max(before, Math.Max(clock.ElapsedMilliseconds, Held(() => ready[0] == 2, 30000)));
                        Assert.Equal(2, ready[0]);
                        Assert.False(rescued());
                        Assert.False(window.WaitsForBrowser);
                        Assert.Equal(program ? FormWindowState.Normal : FormWindowState.Minimized, window.WindowState);
                        Assert.Equal(0, GetWindowLong(window.Handle, -20) & 0x08000000);
                        Assert.InRange(most, 0, 1000);
                    }
                }
            });
        }

        /// <summary>The host's watch, and what it was told last.</summary>
        private sealed class Told : IHoldWatch, IThreadTurns
        {
            private IThreadTurns _turns;
            public TimeSpan Silent;
            public bool Follows = true;
            public IDisposable Start(TimeSpan most, Action late) => HoldWatch.Instance.Start(most, late);

            public IThreadTurns Follow(int browser, TimeSpan most, TimeSpan answer, Action hangs)
            {
                if (Follows) _turns = HoldWatch.Instance.Follow(browser, most, answer, hangs);
                return this;
            }

            public void Turn(IntPtr control, TimeSpan silent)
            {
                Silent = silent;
                _turns?.Turn(control, silent);
            }

            public void Dispose() => _turns?.Dispose();
        }

        // The watch hears what the browser owes: a second for each turn it missed, as the close asks it anew too, and nothing from the moment
        // it answers.
        [RealBrowserFact]
        public void The_watch_is_told_what_the_browser_owes_and_of_its_answer_as_it_comes()
        {
            Run(() =>
            {
                var watch = new Told { Follows = false };
                _engine.Dispose();
                _engine = new WebEngine(_root, watch);
                // The page's own turns are 20 s apart here, so each of these is the test's.
                using (WebWindow window = Waiting(out int[] ready, out Func<WebViewBrowser> held, 600000))
                {
                    Until(() => ready[0] == 1);
                    using (Process browser = BrowserOf(window))
                    using (Rescue(browser, out Func<bool> rescued))
                    {
                        Until(() => held().Answered);
                        held().Ask();
                        Until(() => held().Answered);
                        Assert.Equal(0, NtSuspendProcess(browser.Handle));
                        for (int missed = 0; missed < 3; missed++)
                        {
                            held().Ask();
                            Assert.Equal(TimeSpan.FromSeconds(missed), watch.Silent);
                        }

                        watch.Silent = TimeSpan.Zero;
                        held().AskAnew();
                        Assert.Equal(TimeSpan.FromSeconds(2), watch.Silent);
                        NtResumeProcess(browser.Handle);
                        Until(() => held().Answered);
                        Assert.Equal(TimeSpan.Zero, watch.Silent);
                        watch.Silent = TimeSpan.FromSeconds(9);
                        held().AskAnew();
                        Assert.Equal(TimeSpan.Zero, watch.Silent);
                        Assert.False(rescued());
                    }
                }
            });
        }

        // RebarX pressed in Excel, or the question before closing, while the window is minimized (#2853).
        [RealBrowserFact]
        public void Coming_in_sight_holds_nobody_while_the_browser_hangs()
        {
            Run(() =>
            {
                using (WebWindow window = Waiting(out int[] ready, out _, 30000))
                {
                    Until(() => ready[0] == 1);
                    window.WindowState = FormWindowState.Maximized;
                    Held(() => false, 500);
                    window.WindowState = FormWindowState.Minimized;
                    Held(() => false, 1500);
                    // With a browser that answers it is there at once, as it was.
                    window.ComeInSight();
                    Assert.Equal(FormWindowState.Maximized, window.WindowState);
                    window.WindowState = FormWindowState.Minimized;
                    Held(() => false, 1500);
                    using (Process browser = BrowserOf(window))
                    using (Rescue(browser, out Func<bool> rescued))
                    {
                        Assert.Equal(0, NtSuspendProcess(browser.Handle));
                        Assert.InRange(Held(() => false, 3200), 0, 500);
                        var clock = Stopwatch.StartNew();
                        window.ComeInSight();
                        Assert.InRange(clock.ElapsedMilliseconds, 0, 500);
                        Assert.InRange(Held(() => window.WindowState != FormWindowState.Minimized, 10000), 0, 1500);
                        Assert.Equal(FormWindowState.Maximized, window.WindowState);
                        Assert.False(rescued());
                        Until(() => ready[0] == 2);
                    }
                }
            });
        }

        // The turns that a question missed are its own: one asked as the browser answers again is new, and no size may end the browser for it.
        [RealBrowserFact]
        public void A_browser_that_answered_again_does_not_count_as_one_that_hangs()
        {
            Run(() =>
            {
                // Its own turns come every 100 s, so the test gives them.
                using (WebWindow window = Waiting(out int[] ready, out Func<WebViewBrowser> held, 3000000))
                {
                    Until(() => ready[0] == 1);
                    using (Process browser = BrowserOf(window))
                    {
                        Assert.Equal(0, NtSuspendProcess(browser.Handle));
                        try
                        {
                            for (int turn = 0; turn < 5; turn++) held().Ask();
                            Assert.True(held().Hangs);
                        }
                        finally
                        {
                            NtResumeProcess(browser.Handle);
                        }

                        Until(() => held().Answered);
                        held().AskAnew();
                        Assert.False(held().Hangs);
                    }
                }
            });
        }

        // The page has not run it, so nothing says that it lives.
        [RealBrowserFact]
        public void A_question_to_the_page_that_fails_is_no_answer()
        {
            Run(() =>
            {
                WebViewBrowser asked;
                using (WebWindow window = Waiting(out int[] ready, out Func<WebViewBrowser> held, 30000))
                {
                    Until(() => ready[0] == 1);
                    asked = held();
                    asked.AskPage();
                    Until(() => asked.PageAnswered);
                }

                asked.AskPage();
                Held(() => false, 500);
                Assert.False(asked.PageAnswered);
            });
        }

        // The window sees it before Windows has let the folder go, and before WebView2 tells it (#2773).
        [RealBrowserFact]
        public void The_folder_of_a_browser_that_has_just_gone_is_not_used_again()
        {
            Run(() =>
            {
                using (WebWindow window = Waiting(out int[] ready, out Func<WebViewBrowser> held, 30000))
                {
                    Until(() => ready[0] == 1);
                    Assert.False(held().HasGone);
                    using (Process browser = BrowserOf(window))
                    {
                        browser.Kill();
                        browser.WaitForExit();
                    }

                    // No message is read since, so nobody has told it.
                    Assert.True(held().HasGone);
                    held().Dispose();
                    Assert.DoesNotContain(_log.Warnings, line => line.StartsWith("WebView2 reports"));
                    using (var next = new Shown(this)) Assert.Equal(Path.Combine(_root, "2"), next.Core.Environment.UserDataFolder.TrimEnd('\\'));
                }
            });
        }

        // All windows of an engine share a browser, and any of them can hear of its end first.
        [RealBrowserFact]
        public void The_folder_of_a_browser_that_was_ended_is_not_used_again_whoever_tells_it()
        {
            Run(() =>
            {
                Task<CoreWebView2Environment> first = _engine.EnvironmentAsync();
                Until(() => first.IsCompleted);
                _engine.IsEnded(first);
                _engine.Forget(first);
                _engine.Forget(first);
                Task<CoreWebView2Environment> next = _engine.EnvironmentAsync();
                Until(() => next.IsCompleted);
                Assert.Equal(Path.Combine(_root, "2"), next.Result.UserDataFolder.TrimEnd('\\'));
            });
        }

        private void Freed(Action<IntPtr, IntPtr> holds, bool closes)
        {
            Run(() =>
            {
                using (var program = new Form { Text = "Program", StartPosition = FormStartPosition.Manual, Location = new Point(900, 40) })
                using (WebWindow window = Waiting(out int[] ready, out Func<WebViewBrowser> held, 30000))
                {
                    Until(() => ready[0] == 1);
                    // As in Excel: the program is minimized while the web window is open.
                    program.Show();
                    program.WindowState = FormWindowState.Minimized;
                    WebView2 view = window.Controls.OfType<WebView2>().Single();
                    Until(() =>
                    {
                        window.Activate();
                        view.Focus();
                        Held(() => false, 200);
                        return Script(view.CoreWebView2, "document.hasFocus()") == "true";
                    });
                    using (Process browser = BrowserOf(window))
                    using (Rescue(browser, out Func<bool> rescued))
                    {
                        Assert.Equal(0, NtSuspendProcess(browser.Handle));
                        var clock = Stopwatch.StartNew();
                        holds(window.Handle, program.Handle);
                        long gone = clock.ElapsedMilliseconds;
                        long longest = Held(() => browser.HasExited, 12000);
                        Assert.False(rescued(), "The thread waited for the browser: " + gone + " ms.");
                        Assert.InRange(Math.Max(gone, longest), 0, 10000);
                        // The page comes back by itself, in another folder.
                        Until(() => closes ? window.IsDisposed : ready[0] == 2);
                        if (!closes) Assert.Equal(Path.Combine(_root, "2"), window.Controls.OfType<WebView2>().Single().CoreWebView2.Environment.UserDataFolder.TrimEnd('\\'));
                        Assert.Single(_log.Warnings, "The page's browser held the window's thread and was ended.");
                    }
                }
            });
        }

        private static Process BrowserOf(WebWindow window)
        {
            Process browser = Process.GetProcessById((int)window.Controls.OfType<WebView2>().Single().CoreWebView2.BrowserProcessId);
            _ = browser.Handle;
            return browser;
        }

        // A closing that waits for the browser would never end, and the run with it: after 20 s it is let go, and the test fails.
        private static IDisposable Rescue(Process browser, out Func<bool> rescued)
        {
            bool did = false;
            var timer = new System.Threading.Timer(_ =>
            {
                try
                {
                    if (browser.HasExited) return;
                    did = true;
                    browser.Kill();
                }
                catch (InvalidOperationException)
                {
                    // The test is over.
                }
            }, null, 20000, Timeout.Infinite);
            rescued = () => Volatile.Read(ref did);
            return timer;
        }

        // Suspends the browser of a window once it has opened, before its page is ready. Then nothing may hold the thread for
        // more than a second, and the browser ends.
        private static void Suspended(WebWindow window, int[] ready, Func<long> then)
        {
            Until(() => window.Controls.OfType<WebView2>().SingleOrDefault()?.CoreWebView2 != null);
            Assert.Equal(0, ready[0]);
            using (Process browser = Process.GetProcessById((int)window.Controls.OfType<WebView2>().Single().CoreWebView2.BrowserProcessId))
            {
                Assert.Equal(0, NtSuspendProcess(browser.Handle));
                Assert.InRange(then(), 0, 1000);
                Until(() => browser.HasExited);
            }
        }

        // A window whose page has six seconds to be ready: on a full computer a browser alone can take three to start.
        private WebWindow Waiting(out int[] ready) => Waiting(out ready, out _);

        private WebWindow Waiting(out int[] ready, out Func<WebViewBrowser> held, int patience = 6000)
        {
            WebViewBrowser made = null;
            held = () => made;
            var count = new int[1];
            ready = count;
            WebWindow window = WebWindow.Create(NativeShellWindowApi.Instance, NativeDpiApi.Instance, _log, "Title", IntPtr.Zero, null);
            var page = new WebPage(window, _log, () => made = new WebViewBrowser(window, _engine, _log), () => Task.Delay(1000), patience);
            page.Received += message => count[0]++;
            page.Open();
            window.Open();
            return window;
        }

        // Reads messages until it is done or the time is over, and gives the longest that one round held the thread, ms.
        private static long Held(Func<bool> done, int most)
        {
            long longest = 0;
            var all = Stopwatch.StartNew();
            while (!done() && all.ElapsedMilliseconds < most)
            {
                var one = Stopwatch.StartNew();
                Application.DoEvents();
                longest = Math.Max(longest, one.ElapsedMilliseconds);
                Thread.Sleep(5);
            }

            return longest;
        }

        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr window, int index);
        [DllImport("user32.dll")] private static extern IntPtr SetActiveWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int how);
        [DllImport("ntdll.dll")] private static extern int NtSuspendProcess(IntPtr process);
        [DllImport("ntdll.dll")] private static extern int NtResumeProcess(IntPtr process);

        /// <summary>A window with its page, shown and ready.</summary>
        // Windows closes the browser's process some time after its last window. Opened again meanwhile, a window took the same folder, and
        // its new browser waited there for the old one's end: 13 to 24 s where that took 8.
        [RealBrowserFact]
        public void A_window_opened_while_the_last_browser_still_ends_does_not_wait_for_it()
        {
            Run(() =>
            {
                string Folder(Shown shown) => Path.GetFileName(shown.Core.Environment.UserDataFolder.TrimEnd('\\'));
                void Again()
                {
                    _engine.Dispose();
                    _engine = new WebEngine(_root, HoldWatch.Instance);
                }

                Process old;
                using (var first = new Shown(this))
                {
                    Assert.Equal("1", Folder(first));
                    old = Process.GetProcessById((int)first.Core.BrowserProcessId);
                    _ = old.Handle;
                }

                using (old)
                {
                    Assert.False(old.HasExited, "The browser ended before it could be held.");
                    Assert.Equal(0, NtSuspendProcess(old.Handle));
                    try
                    {
                        Again();
                        using (var second = new Shown(this)) Assert.Equal("2", Folder(second));
                        Assert.False(old.HasExited);
                    }
                    finally
                    {
                        NtResumeProcess(old.Handle);
                    }

                    // The first folder is used again once its browser is gone.
                    Assert.True(old.WaitForExit(30000));
                }

                Again();
                using (var third = new Shown(this)) Assert.Equal("1", Folder(third));
                Assert.Empty(_log.Warnings.Concat(_log.Errors));
            });
        }

        private sealed class Shown : IDisposable
        {
            public readonly WebWindow Window;
            public readonly WebPage Page;
            public int Ready;

            public Shown(RealPageTests test)
            {
                Window = WebWindow.Create(NativeShellWindowApi.Instance, NativeDpiApi.Instance, test._log, "Title", IntPtr.Zero, null);
                Page = new WebPage(Window, test._engine, test._log);
                Page.Received += message => Ready++;
                Page.Open();
                Window.Open();
                try { Until(() => Ready == 1); }
                catch { Dispose(); throw; }
            }

            public CoreWebView2 Core => Window.Controls.OfType<WebView2>().Single().CoreWebView2;

            public void Dispose() => Window.Dispose();
        }

        // WebView2 needs a thread of the kind Excel's is, with a message loop.
        private void Run(Action body)
        {
            string root = _root = Path.Combine(Path.GetTempPath(), "mbi-webview-" + Guid.NewGuid().ToString("N"));
            ExceptionDispatchInfo problem = null;
            var thread = new Thread(() =>
            {
                try
                {
                    _engine = new WebEngine(root, HoldWatch.Instance);
                    // The one that is held then: a test can have made another.
                    try { body(); }
                    finally { _engine.Dispose(); }
                }
                catch (Exception caught)
                {
                    problem = ExceptionDispatchInfo.Capture(caught);
                }

                WebEngine.ReleaseAbandoned();
                try
                {
                    // The browser ends a little after its last window has closed, and only while messages are read. A test that
                    // did not wait for it here would leave its processes running, and dotnet test would never end.
                    Until(() =>
                    {
                        if (!Directory.Exists(root)) return true;
                        try { Directory.Delete(root, true); }
                        catch (Exception wait) when (wait is IOException || wait is UnauthorizedAccessException) { return false; }
                        return true;
                    });
                }
                catch (Exception caught)
                {
                    // The test's own failure is the one to read.
                    if (problem == null) problem = ExceptionDispatchInfo.Capture(caught);
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            problem?.Throw();
        }

        private static void Until(Func<bool> done)
        {
            var clock = Stopwatch.StartNew();
            while (!done())
            {
                Assert.True(clock.Elapsed.TotalSeconds < 120, "It did not happen within 120 seconds.");
                Application.DoEvents();
                Thread.Sleep(5);
            }
        }

        private static string Script(CoreWebView2 core, string script)
        {
            Task<string> answer = core.ExecuteScriptAsync(script);
            var clock = Stopwatch.StartNew();
            // A browser that has been ended never answers: no text then, and whoever waits asks again.
            Until(() => answer.IsCompleted || clock.Elapsed.TotalSeconds > 5);
            return answer.IsCompleted ? answer.Result : "";
        }

        private delegate bool EachWindow(IntPtr window, IntPtr data);
        [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, EachWindow each, IntPtr data);
        [DllImport("user32.dll")] private static extern IntPtr GetWindowDpiAwarenessContext(IntPtr window);
        [DllImport("user32.dll")] private static extern bool AreDpiAwarenessContextsEqual(IntPtr one, IntPtr other);
    }
}
