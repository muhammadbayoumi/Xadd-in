using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Windows.Forms;
using mbi.gallery;
using mbi.window.webview;
using mbiXaddin.PlatformBridge;
using Xunit;
using static Gallery.Tests.WebRunTests;

namespace Gallery.Tests
{
    /// <summary>The whole web window with DuctX and PumpX, in the real browser (#2217).</summary>
    [Collection(RealBrowserTests.Name)]
    public class WebProductTests
    {
        // The page's own lists of what came to it, by name, and the last answer.
        private const string Listen = "window.got = []; window.answer = ''; chrome.webview.addEventListener('message', e => { got.push(e.data.t); if (e.data.t === 'answer') answer = JSON.stringify(e.data); }); 0";

        private const string Colour = "getComputedStyle(document.querySelector('.frame')).getPropertyValue('--color-background') + getComputedStyle(document.body).backgroundColor";

        private const string Look = "document.documentElement.dataset.theme";

        [RealBrowserFact]
        public void It_shows_the_product_writes_what_is_typed_and_comes_back_whole()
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
                        // On a computer with a contrast theme no choice changes that.
                        string chosen = SystemInformation.HighContrast ? "\"contrast\"" : "\"supabase.light\"";
                        using (WebWindow window = Open(engine, root, log))
                        {
                            Assert.Equal("DuctX", window.Text);
                            Until(() => Text(window).Contains("D-02") && Text(window).Contains("Duct sizes"));
                            foreach (string word in new[] { "Level 3 ducts", "Pressure loss", "Sample user", "4,200", "0.756" }) Assert.Contains(word, Text(window));
                            // A value typed in the page is written, and the page hears its cell and the volume that follows from it.
                            Script(window, Listen);
                            Type(window, 1, "5000");
                            Until(() => Script(window, "answer") != "\"\"");
                            string answer = Script(window, "answer");
                            Assert.Contains("5,000", answer);
                            Assert.Contains("0.9", answer);
                            Assert.DoesNotContain("refused", answer);
                            // A choice in Settings gives the page another look, which is kept.
                            string before = Script(window, Colour);
                            Script(window, "got.length = 0");
                            Script(window, "chrome.webview.postMessage({ t: 'setting', v: 1, id: 'look', value: 'mint' }); chrome.webview.postMessage({ t: 'setting', v: 1, id: 'theme', value: 'light' }); 0");
                            Until(() => Script(window, Look) == chosen);
                            if (!SystemInformation.HighContrast) Assert.NotEqual(before, Script(window, Colour));
                            // The project's check ends in its own time, and its rows can come between the two.
                            // How many of each depends on this computer's Office: the same look is not sent again.
                            Assert.Equal("\"\"", Script(window, "got.filter(name => name !== 'rows' && name !== 'theme' && name !== 'settings').join()"));
                            string light = Script(window, Colour);

                            Assert.Equal("2", Script(window, "document.querySelectorAll('[data-project]').length"));
                            Assert.Contains("West station", Text(window));
                            ClickRow(window, "West station");
                            ClickRow(window, "Pumps");
                            Until(() => Text(window).Contains("P-1"));
                            Assert.Equal("1", Script(window, "document.querySelectorAll('.tables table').length"));
                            Script(window, "answer = ''; const key = document.querySelectorAll('[data-project]')[1].dataset.project;"
                                + " chrome.webview.postMessage({ t: 'typed', v: 1, page: key.length + ':' + key + 'pumps', table: 'sizes',"
                                + " row: 1, column: 'Flow', edit: 2, text: '20', back: false }); 0");
                            Until(() => Script(window, "answer") != "\"\"");
                            Assert.Contains("20.0", Script(window, "answer"));
                            // Read the stored value from a fresh table, independently of the answer.
                            Core(window).Reload();
                            Until(() => Script(window, "document.querySelector('.tables tr[data-row=\"1\"] [data-at=\"1\"]')?.textContent") == "\"20.0\"");
                            Script(window, "document.querySelector('[aria-label=\"Back\"]').click()");
                            Until(() => Text(window).Contains("Duct sizes"));
                            Assert.Equal("\"A,600,300\"", Script(window, "[...document.querySelectorAll('.tables table')[1].querySelectorAll('tr[data-row=\"1\"] td:not(.table-action)')].map(c => c.textContent).join()"));
                            Assert.True(log.Lines.Count == 0, string.Join(Environment.NewLine, log.Lines));

                            window.Bounds = new Rectangle(90, 80, 1000, 700);
                            place = window.Bounds;
                            uint first = Core(window).BrowserProcessId;
                            Process.GetProcessById((int)first).Kill();
                            Until(() => Core(window) != null && Core(window).BrowserProcessId != first && Text(window).Contains("Duct sizes"));
                            // All of it is there again: the value, both tables, the look and the sidebar's width.
                            Assert.Contains("5,000", Text(window));
                            Assert.Equal("2", Script(window, "document.querySelectorAll('.tables table').length"));
                            Assert.Equal(light, Script(window, Colour));
                            Assert.Equal("320", Script(window, "Math.round(document.querySelector('.side').getBoundingClientRect().width)"));
                            window.Close();
                        }

                        using (WebWindow window = Open(engine, root, log))
                        {
                            Assert.Equal(place, window.Bounds);
                            Until(() => Core(window) != null && Script(window, Look) == chosen);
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
        public void A_look_that_does_not_exist_is_refused_with_words() =>
            Assert.Equal("There is no look pink.", Assert.Throws<ArgumentException>(() => WebProduct.Open("pink", null, null, new WebLog())).Message);

        private static WebWindow Open(WebEngine engine, string root, WebLog log) => WebProduct.Open(null, engine, new ShellSettingsFile(root, log), log).Window;

        // As the page sends it: the place is the project's key and the page's id.
        private static void Type(WebWindow window, int edit, string text) => Script(window, "(() => { const key = document.querySelector('[data-project]').dataset.project;"
            + " chrome.webview.postMessage({ t: 'typed', v: 1, page: key.length + ':' + key + 'ducts', table: 'ducts', row: 1, column: 'Length', edit: " + edit + ", text: '" + text + "', back: false }); return 0; })()");

        private static void ClickRow(WebWindow window, string title) =>
            Script(window, "[...document.querySelectorAll('.nav-row')].find(row => row.querySelector('.fade').textContent === '" + title + "').click()");

        private static string Text(WebWindow window) => Core(window) == null ? "" : Script(window, "document.body.innerText");
    }
}
