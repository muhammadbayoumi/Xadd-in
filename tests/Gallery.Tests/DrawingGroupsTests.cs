using System;
using System.Drawing;
using System.IO;
using System.Linq;
using mbi.platform.designsystem;
using mbi.platform.hosting;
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
    public class DrawingGroupsTests
    {
        [RealBrowserTheory]
        [InlineData("clay.light")]
        [InlineData("clay.dark")]
        [InlineData("supabase.light")]
        [InlineData("supabase.dark")]
        public void Pictures(string look)
        {
            var pack = PackRegistry.All.Single(p => p.Id == look);
            var names = new[] { "Plan", "Elevation", "Sections", "Head and toe" };
            var paths = new[]
            {
                "M20 18H158V96H20Z M30 28H148V86H30Z M89 28V86 M30 57H148",
                "M20 88H158V44L89 12L20 44Z M20 44H158 M78 88V54H100V88 M38 54H60V74H38Z M118 54H140V74H118Z",
                "M24 20H76V94H24Z M32 28H68V86H32Z M108 20H148V94H108Z M116 28H140V86H116Z",
                "M36 16H142V28H95V86H142V98H36V86H83V28H36Z"
            };
            var parts = names.Select((caption, i) => new
            {
                caption, groupId = i.ToString(), groupTitle = caption, secondColumn = i >= 2,
                height = 0, ratio = "178 / 114", hidden = "",
                svg = $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 178 114\"><path fill=\"none\" stroke=\"var(--drawing-ink)\" stroke-width=\"0.6\" d=\"{paths[i]}\"/></svg>"
            }).ToArray();
            var frame = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "../../../../Web.Tests/js/frame.data.js"));
            var root = Path.Combine(Path.GetTempPath(), "mbi-groups-" + Guid.NewGuid().ToString("N"));
            Sta.Run(() =>
            {
                var log = new WebLog();
                IShellWindowApi api = NativeShellWindowApi.Instance;
                using var engine = new WebEngine(root, HoldWatch.Instance);
                using var window = WebWindow.Create(api, NativeDpiApi.Instance, log, "Drawings", api.Foreground(), null);
                var page = new WebPage(window, engine, log);
                bool ready = false;
                page.Received += message => { if (message.Name == WebMessages.Ready) ready = true; };
                window.Open();
                page.Open();
                Until(() => ready);
                window.ClientSize = new Size(1100 * window.PageDpi / 96, 720 * window.PageDpi / 96);
                page.Send(WebMessages.ThemeText(look, pack.Appearance == "dark", false, PackVariables.Of(pack)));
                page.Send(frame.Substring(frame.IndexOf('{')).Trim().TrimEnd(';'));
                foreach (int width in new[] { 332, 900 })
                {
                    page.Send(JsonConvert.SerializeObject(new { t = "widths", v = 1,
                        sidebar = new { width = 0, over = false }, pane = new { width, expanded = width == 900, left = false } }));
                    page.Send("""{"t":"pane","v":1,"room":"side","tab":"drawing","choice":null,"views":[],"view":"all","notes":[],"none":null}""");
                    page.Send(JsonConvert.SerializeObject(new { t = "drawing", v = 1, room = "side", parts }));
                    Until(() => Script(window, "document.querySelectorAll('.drawing > svg').length === 4 && " +
                        "document.querySelectorAll('[aria-label=\"Go to\"] [role=radio]').length === 4 && " +
                        "!document.querySelector('[role=radiogroup][aria-label=\"Go to\"]').inert && " +
                        $"(document.querySelector('.drawing-column').clientWidth > 0) === {(width == 900 ? "true" : "false")}") == "true");
                    var folder = Environment.GetEnvironmentVariable("MBI_WRITE_PICTURES");
                    if (string.IsNullOrEmpty(folder)) continue;
                    using var file = new MemoryStream();
                    var capture = Core(window).CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, file);
                    Until(() => capture.IsCompleted);
                    capture.GetAwaiter().GetResult();
                    File.WriteAllBytes(Path.Combine(Directory.CreateDirectory(folder).FullName, $"groups-{look}-{width}.png"), file.ToArray());
                }
                window.Close();
            }, TimeSpan.FromMinutes(3));
        }
    }
}
