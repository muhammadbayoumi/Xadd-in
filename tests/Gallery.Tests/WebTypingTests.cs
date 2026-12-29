using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using mbi.gallery;
using mbi.platform.designsystem;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.samples;
using mbi.window.web;
using mbi.window.webview;
using mbiXaddin.PlatformBridge;
using Microsoft.Web.WebView2.Core;
using Newtonsoft.Json;
using Oxygen.Tokens;
using Xunit;
using static Gallery.Tests.WebRunTests;

namespace Gallery.Tests
{
    [Collection(RealBrowserTests.Name)]
    public class WebTypingTests
    {
        [RealBrowserFact]
        public void Keys_in_the_window_change_the_project_and_the_cells_together()
        {
            string root = Path.Combine(Path.GetTempPath(), "mbi-webview-" + Guid.NewGuid().ToString("N"));
            var log = new WebLog();
            Sta.Run(() =>
            {
                try
                {
                    using var engine = new WebEngine(root, HoldWatch.Instance);
                    var pack = PackRegistry.All.Single(p => p.Id == "clay.dark");
                    var api = NativeShellWindowApi.Instance;
                    var product = new ProductWindow(api, NativeDpiApi.Instance, NativeWindowFrameApi.Instance, engine, new ShellSettingsFile(root, log), log,
                        "DuctX", api.Foreground(), WebRun.PlaceId, settings => WindowTheme.From(pack), "DuctX", "1",
                        NumberFormatInfo.InvariantInfo, File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
                    using var sample = DuctX.Sample(new ValidationScheduler(e => log.Error("Checking the project failed.", e)));
                    using var project = new WindowProject(sample, (Validator)sample.Findings, product.Window, log);
                    using var pages = new DuctX().CreatePages(project, sample.Open);
                    using var window = product.Window;
                    product.Add(new FrameProject(project, pages, LucideIcons.ShapesOf("layers-2")));
                    product.Open();
                    Until(() => Core(window) != null && Script(window, "document.body.innerText.includes('D-02')") == "true");
                    Edit(window, sample);
                    window.Close();
                    Assert.Empty(log.Lines);
                }
                finally
                {
                    WebEngine.ReleaseAbandoned();
                    Until(() =>
                    {
                        if (!Directory.Exists(root)) return true;
                        try { Directory.Delete(root, true); }
                        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return false; }
                        return true;
                    });
                }
            }, TimeSpan.FromSeconds(400));
        }

        private static void Edit(WebWindow window, SampleProject sample)
        {
            // Ducts is the first grid. Its row ids start at one, its columns at zero.
            string Cell(int row, int at) => $"document.querySelector('.table-grid').querySelector('[data-row=\"{row}\"] [data-at=\"{at}\"]')";
            string Read(string expression) => Script(window, expression).Trim('"');
            double Length(int index) => sample.Edits.Current.Tables["ducts"].Rows[index]["Length"].Number;
            string first = Cell(1, 2), second = Cell(2, 2);
            var core = Core(window);
            var point = JsonConvert.DeserializeAnonymousType(Script(window,
                $"(() => {{ const r = {first}.getBoundingClientRect(); return {{x:r.x+r.width/2,y:r.y+r.height/2}}; }})()"), new { x = 0d, y = 0d });
            foreach (string type in new[] { "mousePressed", "mouseReleased" })
                Wait(core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",
                    JsonConvert.SerializeObject(new { type, point.x, point.y, button = "left", clickCount = 1 })));

            Keys(core, "4", "5", "0", "0", "Enter");
            Until(() => Read(Cell(1, 3) + ".textContent") == "0.81");
            Capture(core, "4500");
            Assert.Equal(4500, Length(0));
            Assert.Equal("4,500", Read(first + ".textContent"));
            Assert.Equal("true", Read(second + ".hasAttribute('data-cursor')"));

            Keys(core, "x", "Enter");
            Until(() => Read(second + ".dataset.state") == "refused");
            Assert.Equal("x", Read(second + ".textContent"));
            const string reason = "'Length' needs a number, not the text 'x'.";
            Assert.Equal(reason, Read(second + ".dataset.tip"));
            Assert.Equal(3100, Length(1));

            // Enter moved to New duct. Return to the refused cell to read its reason and cancel it.
            Keys(core, "ArrowUp");
            Assert.Equal("true", Read(second + ".hasAttribute('data-cursor')"));
            Assert.Equal(reason, Read("document.querySelector('.table-words').innerText"));
            Capture(core, "refused");
            Keys(core, "F2", "Escape");
            Until(() => Read(second + ".textContent") == "3,100");
            Assert.NotEqual("refused", Read(second + ".dataset.state"));
            Assert.NotEqual(reason, Read(second + ".dataset.tip"));
            // The clipped live region remembers the last announcement. Check the words shown under Ducts.
            Assert.Equal("", Read("document.querySelector('.table-words').textContent"));
            Assert.Equal(3100, Length(1));

            // Tab skips Volume and wraps to the second duct's Mark. Queue both edits before pumping the host.
            Keys(core, "ArrowUp", "5", "0", "0", "0", "Tab", "a", "b", "Enter");
            Until(() => sample.Edits.Current.Tables["ducts"].Rows[1].Key == "ab");
            Assert.Equal(5000, Length(0));
            Assert.Equal("5,000", Read(first + ".textContent"));
            Assert.Equal("ab", Read(Cell(2, 0) + ".textContent"));

            // The product's own way on: the keys go on in the new fitting's first typed cell, with no press on it (#2492).
            int fittings = sample.Edits.Current.Tables["fittings"].Rows.Count;
            Script(window, "[...document.querySelectorAll('button')].find(b => b.innerText.trim() === 'Add fitting').click()");
            Until(() => Read("document.querySelector('.table-grid [data-cursor]')?.dataset.at") == "2"
                && Read("document.querySelector('.table-grid').contains(document.activeElement)") == "true");
            Keys(core, "T", "e", "e", "Enter");
            Until(() => sample.Edits.Current.Tables["fittings"].Rows.Count == fittings + 1);
            Assert.Equal("Tee", sample.Edits.Current.Tables["fittings"].Rows.Last()["Kind"].Text);
        }

        private static void Keys(CoreWebView2 core, params string[] keys)
        {
            Task Send(string key)
            {
                int windowsVirtualKeyCode = key.Length == 1 ? char.ToUpperInvariant(key[0]) :
                    (int)Enum.Parse(typeof(System.Windows.Forms.Keys), key == "ArrowUp" ? "Up" : key);
                string code = key.Length > 1 ? key : char.IsDigit(key[0]) ? "Digit" + key : "Key" + key.ToUpperInvariant();
                string text = key.Length == 1 ? key : key == "Enter" ? "\r" : null;
                Task Dispatch(string type, string value) => core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",
                    JsonConvert.SerializeObject(new { type, key, code, windowsVirtualKeyCode, text = value }, new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore }));
                return Task.WhenAll(Dispatch(text == null ? "rawKeyDown" : "keyDown", text), Dispatch("keyUp", null));
            }
            Wait(Task.WhenAll(keys.Select(Send)));
        }

        private static void Wait(Task task)
        {
            Until(() => task.IsCompleted);
            task.GetAwaiter().GetResult();
        }

        private static void Capture(CoreWebView2 core, string name)
        {
            string folder = Environment.GetEnvironmentVariable("MBI_TYPING_PICTURES");
            if (string.IsNullOrEmpty(folder)) return;
            Directory.CreateDirectory(folder);
            using var file = File.Create(Path.Combine(folder, name + ".png"));
            Wait(core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, file));
        }
    }
}
