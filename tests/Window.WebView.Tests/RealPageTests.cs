using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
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
                    double ratio = shown.Window.Dpi / 96.0;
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
                    Script(core, "fetch('https://example.com/').then(() => window.got = 'it', () => window.got = 'nothing')");
                    Until(() => Script(core, "window.got") == "\"nothing\"");
                    Assert.Equal("https://mbi-window.invalid/index.html", core.Source);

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
                    Assert.Contains(_log.Warnings, line => line.StartsWith("WebView2 reports BrowserProcessExited, "));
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

        /// <summary>A window with its page, shown and ready.</summary>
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
            string root = Path.Combine(Path.GetTempPath(), "mbi-webview-" + Guid.NewGuid().ToString("N"));
            ExceptionDispatchInfo problem = null;
            var thread = new Thread(() =>
            {
                try
                {
                    using (_engine = new WebEngine(root)) body();
                }
                catch (Exception caught)
                {
                    problem = ExceptionDispatchInfo.Capture(caught);
                }

                try
                {
                    // The browser ends a little after its last window has closed, and only while messages are read. A test that
                    // did not wait for it here would leave its processes running, and dotnet test would never end.
                    Until(() =>
                    {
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
                Assert.True(clock.Elapsed.TotalSeconds < 30, "It did not happen within 30 seconds.");
                Application.DoEvents();
                Thread.Sleep(5);
            }
        }

        private static string Script(CoreWebView2 core, string script)
        {
            Task<string> answer = core.ExecuteScriptAsync(script);
            Until(() => answer.IsCompleted);
            return answer.Result;
        }

        private delegate bool EachWindow(IntPtr window, IntPtr data);
        [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, EachWindow each, IntPtr data);
        [DllImport("user32.dll")] private static extern IntPtr GetWindowDpiAwarenessContext(IntPtr window);
        [DllImport("user32.dll")] private static extern bool AreDpiAwarenessContextsEqual(IntPtr one, IntPtr other);
    }
}
