using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbi.gallery;
using mbi.window.web;
using mbi.window.webview;
using mbiXaddin.PlatformBridge;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Xunit;

namespace Gallery.Tests
{
    public sealed class RealBrowserFactAttribute : FactAttribute
    {
        public RealBrowserFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true")
            {
                Skip = "The real browser is tested on a developer's computer.";
                return;
            }
            // The press sets the loader path. Do that before discovery's first check loads it.
            WebRuntime.UseLoader(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "runtimes", IntPtr.Size == 8 ? "win-x64" : "win-x86", "native"));
            Skip = WebRuntime.Problem();
        }
    }

    /// <summary>
    /// Tests with the real browser run one after the other: each ends by letting go of the abandoned folders of the whole process,
    /// and one that has just lost its browser would start again in a folder that Windows still holds.
    /// </summary>
    [CollectionDefinition(Name)]
    public class RealBrowserTests
    {
        public const string Name = "The real browser";
    }

    [Collection(RealBrowserTests.Name)]
    public class WebRunTests
    {
        [RealBrowserFact]
        public void It_shows_the_sheets_changes_them_by_key_and_opens_where_it_was()
        {
            string root = Path.Combine(Path.GetTempPath(), "mbi-webview-" + Guid.NewGuid().ToString("N"));
            var log = new WebLog();
            Sta.Run(() =>
            {
                ExceptionDispatchInfo problem = null;
                try
                {
                    using (var engine = new WebEngine(root, HoldWatch.Instance))
                    {
                        Rectangle place;
                        using (WebWindow window = Open(engine, root, log))
                        {
                            Assert.Equal("P2, clay.dark", window.Text);
                            Until(() => Shown(window) == "P2 rgb(38, 38, 36)");
                            Until(() => window.Text.StartsWith("P2, clay.dark. FITS: window ") && window.Text.EndsWith(". F8 type, F9 look"));
                            // A minimized window has no inside, so its title is left alone.
                            string title = window.Text;
                            window.WindowState = FormWindowState.Minimized;
                            var clock = Stopwatch.StartNew();
                            Until(() => clock.ElapsedMilliseconds > 1200);
                            Assert.Equal(title, window.Text);
                            window.WindowState = FormWindowState.Normal;
                            // F9 sends the look alone, and F8 the sheet alone: the page is asked what came.
                            Script(window, "window.got = []; chrome.webview.addEventListener('message', e => got.push(e.data.t)); 0");
                            Press(window, Keys.F9);
                            Until(() => Shown(window) == "P2 rgb(250, 249, 245)");
                            Press(window, Keys.F8);
                            Until(() => Shown(window) == "P3 rgb(250, 249, 245)");
                            Assert.Equal("\"theme,drawing\"", Script(window, "got.join()"));
                            // A page that comes back is sent both again, and a key still goes one step.
                            Core(window).Reload();
                            Until(() => Script(window, "typeof window.got + document.readyState") == "\"undefinedcomplete\"" && Shown(window) == "P3 rgb(250, 249, 245)");
                            Press(window, Keys.F8);
                            Until(() => Shown(window) == "P4 rgb(250, 249, 245)");
                            Until(() => window.Text.StartsWith("P4, clay.light. FITS"));
                            Assert.Equal(string.Empty, string.Join("\n", log.Lines));
                            // This thread is not in a Per Monitor v2 block, so Windows scales what is asked for: read it back.
                            window.Bounds = new Rectangle(90, 80, 900, 700);
                            place = window.Bounds;
                            window.Close();
                        }

                        using (WebWindow window = Open(engine, root, log))
                        {
                            Assert.Equal(place, window.Bounds);
                            Until(() => Shown(window) == "P2 rgb(38, 38, 36)");
                            // A new browser has a control of its own, and the keys work there too.
                            uint first = Core(window).BrowserProcessId;
                            Process.GetProcessById((int)first).Kill();
                            Until(() => Core(window) != null && Core(window).BrowserProcessId != first && Shown(window) == "P2 rgb(38, 38, 36)");
                            Press(window, Keys.F8);
                            Until(() => Shown(window) == "P3 rgb(38, 38, 36)");
                        }
                    }
                }
                catch (Exception caught)
                {
                    problem = ExceptionDispatchInfo.Capture(caught);
                }

                WebEngine.ReleaseAbandoned();
                try
                {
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

                problem?.Throw();
            }, TimeSpan.FromSeconds(400));
        }

        [Fact]
        public void A_sheet_that_cannot_be_written_sends_words_in_its_place()
        {
            // Half an emoji, as Excel's LEFT can leave.
            string mark = "P4" + (char)0xd83d;
            WebSheets sheets = RebarXScenarios.SampleSheets("clay.dark", mark, new WebLog(), mark);
            var sent = new List<string>();
            Assert.ThrowsAny<Exception>(() => WebRun.SendSheet(sheets, sent.Add));
            Assert.Equal(new[] { WebMessages.WordsText("This sheet cannot be drawn. The log says why.") }, sent);
        }

        [Theory]
        [InlineData(120, 1100, 640, "\"1.25 880 512\"", "FITS: window 120 DPI, 1100 x 640; page 1.25, 880 x 512")]
        [InlineData(120, 1102, 642, "\"1.25 880 512\"", "FITS: window 120 DPI, 1102 x 642; page 1.25, 880 x 512")]
        [InlineData(120, 1103, 640, "\"1.25 880 512\"", "DOES NOT FIT: window 120 DPI, 1103 x 640; page 1.25, 880 x 512")]
        [InlineData(120, 1100, 637, "\"1.25 880 512\"", "DOES NOT FIT: window 120 DPI, 1100 x 637; page 1.25, 880 x 512")]
        [InlineData(96, 1100, 640, "\"1.25 880 512\"", "DOES NOT FIT: window 96 DPI, 1100 x 640; page 1.25, 880 x 512")]
        [InlineData(128, 1200, 800, "\"1.3333333730697632 900 600\"", "FITS: window 128 DPI, 1200 x 800; page 1.333, 900 x 600")]
        [InlineData(96, 1100, 640, null, "NO PAGE")]
        [InlineData(96, 1100, 640, "null", "NO PAGE")]
        public void The_numbers_say_whether_the_page_fits(int dpi, int width, int height, string page, string expected)
        {
            CultureInfo before = CultureInfo.CurrentCulture;
            // In German a comma stands before the decimals.
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            try { Assert.Equal(expected, WebRun.Numbers(dpi, new Size(width, height), page)); }
            finally { CultureInfo.CurrentCulture = before; }
        }

        [Fact]
        public void The_log_is_a_text_file_with_a_line_for_each_message()
        {
            string folder = Path.Combine(Path.GetTempPath(), "mbi-weblog-" + Guid.NewGuid().ToString("N"));
            try
            {
                var log = new FileLog(Path.Combine(folder, "web.log"));
                log.Info("one");
                log.Warning("two");
                log.Error("three", new InvalidOperationException("why"));
                // One that was thrown has its stack with it, and stays on one line.
                try { throw new InvalidOperationException("four"); }
                catch (InvalidOperationException thrown) { log.Error("thrown", thrown); }
                // A file that cannot be written does not stop the window.
                using (new FileStream(Path.Combine(folder, "web.log"), FileMode.Open, FileAccess.ReadWrite, FileShare.None)) log.Info("lost");
                string[] lines = File.ReadAllLines(Path.Combine(folder, "web.log"));
                Assert.Equal(new[] { "Info: one", "Warning: two", "Error: three System.InvalidOperationException: why" }, lines.Take(3).Select(l => l.Substring("2026-12-26T16:30:00 ".Length)));
                Assert.Equal(4, lines.Length);
                Assert.Contains("Error: thrown System.InvalidOperationException: four", lines[3]);
            }
            finally { Directory.Delete(folder, true); }
        }

        private static WebWindow Open(WebEngine engine, string root, WebLog log) =>
            WebRun.Open(RebarXScenarios.SampleSheets("clay.dark", null, log), engine, new ShellSettingsFile(root, log), log);

        internal static CoreWebView2 Core(WebWindow window) => window.Controls.OfType<WebView2>().FirstOrDefault()?.CoreWebView2;

        // The type whose elevation the page shows, and the colour of its paper.
        private static string Shown(WebWindow window) => Core(window) == null ? null : Script(window,
            "[...document.querySelectorAll('.drawing > svg text')].map(t => t.textContent).filter(t => t.startsWith('ELEVATION ')).map(t => t.split(' ')[1]).join()"
            + " + ' ' + getComputedStyle(document.querySelector('.drawing') ?? document.body).backgroundColor").Trim('"');

        internal static string Script(WebWindow window, string script)
        {
            Task<string> answer = Core(window).ExecuteScriptAsync(script);
            var clock = Stopwatch.StartNew();
            // A browser that has been ended never answers: no text then, and whoever waits asks again.
            Until(() => answer.IsCompleted || clock.Elapsed.TotalSeconds > 5);
            return answer.IsCompleted ? answer.Result : "";
        }

        // The browser's own window takes the key, as it does when the page has the keyboard.
        internal static void Press(WebWindow window, Keys key)
        {
            IntPtr control = window.Controls.OfType<WebView2>().Single().Handle;
            IntPtr browser = FindWindowEx(FindWindowEx(control, IntPtr.Zero, "Chrome_WidgetWin_0", null), IntPtr.Zero, "Chrome_WidgetWin_1", null);
            Assert.NotEqual(IntPtr.Zero, browser);
            PostMessage(browser, 0x0100, new IntPtr((int)key), new IntPtr(1));
            PostMessage(browser, 0x0101, new IntPtr((int)key), new IntPtr(unchecked((int)0xC0000001)));
        }

        internal static void Until(Func<bool> done)
        {
            var clock = Stopwatch.StartNew();
            while (!done())
            {
                Assert.True(clock.Elapsed.TotalSeconds < 120, "It did not happen within 120 seconds.");
                Application.DoEvents();
                Thread.Sleep(5);
            }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string kind, string title);
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
    }
}
