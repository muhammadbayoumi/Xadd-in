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
    /// <summary>The whole web window with DuctX, in the real browser (#2217).</summary>
    [Collection(RealBrowserTests.Name)]
    public class WebProductTests
    {
        // The page's own lists of what came to it, by name, and the last answer.
        private const string Listen = "window.got = []; window.answer = ''; chrome.webview.addEventListener('message', e => { got.push(e.data.t); if (e.data.t === 'answer') answer = JSON.stringify(e.data); }); 0";

        private const string Colour = "getComputedStyle(document.querySelector('.frame')).getPropertyValue('--color-background') + getComputedStyle(document.body).backgroundColor";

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
                    using (var engine = new WebEngine(root))
                    {
                        Rectangle place;
                        using (WebWindow window = Open(engine, root, log))
                        {
                            Assert.Equal("DuctX", window.Text);
                            Until(() => Text(window).Contains("D-02") && Text(window).Contains("Duct sizes"));
                            foreach (string word in new[] { "Level 3 ducts", "Pressure loss", "Sample user", "4200", "0.756" }) Assert.Contains(word, Text(window));
                            // A value typed in the page is written, and the page hears its cell and the volume that follows from it.
                            Script(window, Listen);
                            Type(window, 1, "5000");
                            Until(() => Script(window, "answer") != "\"\"");
                            string answer = Script(window, "answer");
                            Assert.Contains("5000", answer);
                            Assert.Contains("0.9", answer);
                            Assert.DoesNotContain("refused", answer);
                            // F9 sends the look alone, which is another one.
                            string dark = Script(window, Colour);
                            Script(window, "got.length = 0");
                            Press(window, Keys.F9);
                            Until(() => Script(window, "got.includes('theme')") == "true" && Script(window, Colour) != dark);
                            // The project's check ends in its own time, and its rows can come between the two.
                            Assert.Equal("\"theme\"", Script(window, "got.filter(name => name !== 'rows').join()"));
                            string light = Script(window, Colour);
                            // The page has no answer to an answer yet (#2215), and says so.
                            Assert.DoesNotContain(log.Lines, line => !line.StartsWith("The page failed at \"host.ts\": The page knows no "));

                            window.Bounds = new Rectangle(90, 80, 1000, 700);
                            place = window.Bounds;
                            uint first = Core(window).BrowserProcessId;
                            Process.GetProcessById((int)first).Kill();
                            Until(() => Core(window) != null && Core(window).BrowserProcessId != first && Text(window).Contains("Duct sizes"));
                            // All of it is there again: the value, both tables, the look and the sidebar's width.
                            Assert.Contains("5000", Text(window));
                            Assert.Equal("2", Script(window, "document.querySelectorAll('.tables table').length"));
                            Assert.Equal(light, Script(window, Colour));
                            Assert.Equal("320", Script(window, "Math.round(document.querySelector('.side').getBoundingClientRect().width)"));
                            window.Close();
                        }

                        using (WebWindow window = Open(engine, root, log)) Assert.Equal(place, window.Bounds);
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

        private static WebWindow Open(WebEngine engine, string root, WebLog log) => WebProduct.Open("clay.dark", engine, new ShellSettingsFile(root, log), log).Window;

        // As the page sends it: the place is the project's key and the page's id.
        private static void Type(WebWindow window, int edit, string text) => Script(window, "(() => { const key = document.querySelector('[data-project]').dataset.project;"
            + " chrome.webview.postMessage({ t: 'typed', v: 1, page: key.length + ':' + key + 'ducts', table: 'ducts', row: 1, column: 'Length', edit: " + edit + ", text: '" + text + "', back: false }); return 0; })()");

        private static string Text(WebWindow window) => Core(window) == null ? "" : Script(window, "document.body.innerText");
    }
}
