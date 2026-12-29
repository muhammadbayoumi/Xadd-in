using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using mbi.gallery;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.rebarx.ui;
using mbi.window.web;
using mbi.window.webview;
using mbiXaddin.PlatformBridge;
using Microsoft.Web.WebView2.Core;
using Newtonsoft.Json;
using Xunit;
using static Gallery.Tests.WebRunTests;
using static mbi.platform.editing.CellValue;

namespace Gallery.Tests
{
    /// <summary>One gallery window on a fresh copy of a real project, shared by the walks and the pictures.</summary>
    internal sealed class PilesPage
    {
        internal const string Entry = "Entry.xlsx", Tower = "Tower A.xlsx", Many = "Five hundred.xlsx";
        internal readonly WebWindow Window;
        internal readonly OpenProject Project;
        internal TableSnapshot Piles => Project.Edits.Current.Tables["Piles"];
        internal bool Checking => ((Validator)Project.Findings).Pending;

        internal PilesPage(WebWindow window, OpenProject project)
        {
            Window = window;
            Project = project;
        }

        internal static void Run(string name, Action<PilesPage> walk, string look = "clay.light")
        {
            Sta.Run(() =>
            {
                string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
                var log = new WebLog();
                try
                {
                    var owner = WebProduct.RebarX(log);
                    using var projects = WebProduct.ProjectsFor(owner, log);
                    // Null starts an unsaved project, before even the first save has calculated results.
                    string path = name == null ? null : Path.Combine(root, name);
                    bool example = name != null && char.IsDigit(name[0]);
                    if (example)
                    {
                        using var from = typeof(PilesPage).Assembly.GetManifestResourceStream("Cases/" + name);
                        using var to = File.Create(path);
                        from.CopyTo(to);
                    }
                    else if (name == Entry)
                    {
                        string source = Path.Combine(root, "01-simple-pile.xlsx");
                        using (var from = typeof(PilesPage).Assembly.GetManifestResourceStream("Cases/01-simple-pile.xlsx"))
                        using (var to = File.Create(source)) from.CopyTo(to);
                        Save(projects, projects.OpenAsync(source).Result.Project, path, name);
                    }
                    else if (name != null) Save(projects, projects.New(owner.Product), path, name);

                    var bytes = path == null ? null : File.ReadAllBytes(path);
                    // As the file has it: with nothing to undo.
                    foreach (var open in projects.All) projects.Close(open);
                    var project = path == null ? projects.New(owner.Product) : WebProduct.OpenFile(projects, path);
                    using var engine = new WebEngine(root, HoldWatch.Instance);
                    using var window = WebProduct.Open(look, engine, new ShellSettingsFile(root, log), log, owner, project).Window;
                    var page = new PilesPage(window, project);
                    if (example || path == null) WaitForTables(window);
                    else OpenPiles(window);
                    Until(() => !page.Checking);
                    page.Size(1100, 640);
                    walk(page);
                    Until(() => !page.Checking);
                    window.Close();
                    if (path != null) Assert.Equal(bytes, File.ReadAllBytes(path));
                    Assert.True(log.Lines.Count == 0, string.Join(Environment.NewLine, log.Lines));
                }
                finally
                {
                    WebEngine.ReleaseAbandoned();
                    Until(() =>
                    {
                        try { Directory.Delete(root, true); return true; }
                        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return false; }
                    });
                }
            }, TimeSpan.FromSeconds(400));
        }

        private static void WaitForTables(WebWindow window) =>
            Until(() => Core(window) != null && Script(window, "!!document.querySelector('.tables table')") == "true");

        internal static void OpenPiles(WebWindow window)
        {
            WaitForTables(window);
            Script(window, "[...document.querySelectorAll('.nav-row[data-level=\"3\"] .fade')].find(e => e.textContent === 'Piles').click()");
            Until(() => Script(window, "document.querySelector('.tables table')?.textContent.includes('Easting')") == "true");
        }

        private static void Save(Projects projects, OpenProject project, string path, string name)
        {
            var batch = new EditBatch("Prepare " + name);
            void Fill(TableSchema schema, IEnumerable<CellValue[]> rows)
            {
                var table = project.Edits.Current.Tables[schema.TableId];
                foreach (var row in table.Rows) batch.DeleteRow(schema.TableId, new RowRef(row.Key, row.SheetRow));
                foreach (var values in rows)
                {
                    // A trailing optional column stays blank when the concept has no value for it.
                    var cells = table.Headers.Zip(values, (h, v) => (h, v)).ToDictionary(p => p.h, p => p.v);
                    batch.InsertRow(schema.TableId, table.BodyRowCount, cells);
                }
            }
            if (name == Entry) Fill(RebarXTables.Piles, Array.Empty<CellValue[]>());
            else
            {
                // v26, lines 276-278. Each type takes its cover from Settings.
                CellValue[] Type(string mark, int diameter, int cage) =>
                    new[] { FromText(mark), FromNumber(diameter), Empty, FromNumber(cage), Empty, Empty };
                CellValue[] Zone(string type, int no, int length, int first, int second) =>
                    new[] { FromText(type), FromNumber(no), FromNumber(length), FromNumber(first), FromNumber(second) };
                Fill(RebarXTables.Settings, TableEditorSamples.SettingsRows());
                Fill(RebarXTables.PileTypes, new[] { Type("P1", 1200, 18000), Type("P2", 900, 14000), Type("P3", 600, 10000) });
                // The last two values are count and diameter for longitudinal bars, diameter and spacing otherwise.
                Fill(RebarXTables.LongitudinalZones, new[] {
                    Zone("P1", 1, 10000, 20, 25), Zone("P1", 2, 8000, 10, 25),
                    Zone("P2", 1, 8000, 14, 20), Zone("P2", 2, 6000, 8, 20), Zone("P3", 1, 10000, 8, 16) });
                Fill(RebarXTables.SpiralZones, new[] {
                    Zone("P1", 1, 3000, 12, 100), Zone("P1", 2, 15000, 12, 150),
                    Zone("P2", 1, 2500, 10, 100), Zone("P2", 2, 3500, 10, 150), Zone("P2", 3, 7500, 10, 150),
                    Zone("P3", 1, 10000, 8, 150) });
                Fill(RebarXTables.RingZones, new[] {
                    Zone("P1", 1, 18000, 20, 2000), Zone("P2", 1, 14000, 16, 2000), Zone("P3", 1, 10000, 12, 2000) });
                Fill(RebarXTables.Piles, name == Tower ? TableEditorSamples.PilesRows() : FiveHundred());
            }
            Assert.Equal(EditStatus.Written, project.Edits.Submit(batch).Status);
            Assert.Equal(FileProblem.None, projects.SaveAsAsync(project, path, false).Result.Problem);
            projects.Close(project);
        }

        private static IEnumerable<CellValue[]> FiveHundred()
        {
            var samples = TableEditorSamples.ManyPilesRows();
            for (int i = 0; i < 500; i++)
            {
                var row = samples[i % 3].ToArray();
                row[0] = FromText($"P-{i + 1:000}");
                row[2] = FromNumber(Math.Round(512340.20 + 3.60 * (i % 25), 2));
                row[3] = FromNumber(Math.Round(2731118.45 + 3.60 * (i / 25), 2));
                if (i % 10 == 9) row[5] = Empty;
                yield return row;
            }
        }

        internal string Read(string expression) => Script(Window, expression);
        internal T Read<T>(string expression) => JsonConvert.DeserializeObject<T>(Read(expression));
        internal bool Is(string expression) => Read(expression) == "true";

        // The page is drawn at the screen's scale times Windows' text size.
        private Size Pixels(int width, int height) => new Size((int)Math.Round(width * Window.PageDpi / 96d), (int)Math.Round(height * Window.PageDpi / 96d));

        internal void Size(int width, int height)
        {
            using (DpiContext.Enter(DpiAwareness.PerMonitorV2, NativeDpiApi.Instance))
                // By the outside: .NET counts Windows' title bar in where a program gives the inside.
                Window.Size += Pixels(width, height) - Window.ClientSize;
            Until(() => Is($"innerWidth === {width} && innerHeight === {height}"));
            Paint();
        }

        internal void Paint()
        {
            Read("window.painted = false; requestAnimationFrame(() => requestAnimationFrame(() => window.painted = true))");
            Until(() => Is("window.painted"));
        }

        internal void Click(string element, bool edge = false, string button = "left") => Mouse(element, edge, button, "mousePressed", "mouseReleased");

        private void Mouse(string element, bool edge, string button, params string[] types)
        {
            string x = edge ? "r.right" : "r.x+r.width/2";
            var point = Read<double[]>($"(() => {{const r=({element}).getBoundingClientRect(); return [{x},r.y+r.height/2]}})()");
            foreach (string type in types)
                Wait(Core(Window).CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",
                    JsonConvert.SerializeObject(new { type, x = point[0], y = point[1], button, clickCount = 1 })));
        }

        /// <summary>The window's inside as it stands: checked, still, with the pointer on nothing, and the same twice.</summary>
        internal byte[] Picture()
        {
            Mouse("document.querySelector('.top-drag')", false, "none", "mouseMoved");
            // A blinking caret would make two pictures of one page. The page's own sheets stay: one holds the drawing's colours.
            Read("if (!window.still) { window.still = new CSSStyleSheet(); still.replaceSync('input { caret-animation: manual }'); document.adoptedStyleSheets.push(still); }");
            // The faded end of a name is an animation too, by its scrolling and not by the clock: it is there always, and still.
            Until(() => !Checking && Is("document.fonts.status === 'loaded' && document.getAnimations().every(a => a.timeline !== document.timeline)"));
            byte[] before, now = null;
            var clock = Stopwatch.StartNew();
            do
            {
                Assert.True(clock.Elapsed.TotalSeconds < 60, Checking ? "The checks have not ended within 60 seconds." : "Two pictures in a row still differ after 60 seconds.");
                Paint();
                before = now;
                using var file = new MemoryStream();
                Wait(Core(Window).CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, file));
                now = file.ToArray();
            }
            while (before == null || Checking || !now.SequenceEqual(before));
            using var picture = new Bitmap(new MemoryStream(now));
            using (DpiContext.Enter(DpiAwareness.PerMonitorV2, NativeDpiApi.Instance)) Assert.Equal(Window.ClientSize, picture.Size);
            return now;
        }

        // Enqueue the whole walk before pumping the host. A delayed reply must not eat the next key.
        internal void Press(params string[] keys)
        {
            Task Send(string name)
            {
                string key = name.Split('+').Last();
                int modifiers = name.StartsWith("Ctrl+") ? 2 : name.StartsWith("Shift+") ? 8 : 0;
                string code = key == "-" ? "Minus" : key == "." ? "Period" : key == "," ? "Comma" : key.Length > 1 ? key :
                    char.IsDigit(key[0]) ? "Digit" + key : "Key" + key.ToUpperInvariant();
                int windowsVirtualKeyCode = key == "-" ? 189 : key == "." ? 190 : key == "," ? 188 : key.Length == 1 ? char.ToUpperInvariant(key[0]) :
                    (int)Enum.Parse(typeof(System.Windows.Forms.Keys), key.Replace("Arrow", ""));
                string text = modifiers == 2 ? null : key.Length == 1 ? key : key == "Enter" ? "\r" : null;
                Task Dispatch(string type, string value) => Core(Window).CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",
                    JsonConvert.SerializeObject(new { type, key, code, windowsVirtualKeyCode, modifiers, text = value },
                        new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore }));
                return Task.WhenAll(Dispatch(text == null ? "rawKeyDown" : "keyDown", text), Dispatch("keyUp", null));
            }
            Wait(Task.WhenAll(keys.Select(Send)));
        }

        private static void Wait(Task task)
        {
            Until(() => task.IsCompleted);
            task.GetAwaiter().GetResult();
        }
    }
}
