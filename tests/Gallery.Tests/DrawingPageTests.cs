using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using ACadSharp.IO;
using mbi.gallery;
using mbi.platform;
using mbi.platform.designsystem;
using mbi.platform.drawing.pdf;
using mbi.platform.drawing.svg;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.window.webview;
using mbiXaddin.PlatformBridge;
using mbi.window.core;
using mbi.window.pages;
using Newtonsoft.Json;
using Xunit;
using Xunit.Abstractions;
using static Gallery.Tests.PilesPage;
using static Gallery.Tests.WebRunTests;

namespace Gallery.Tests
{
    [Collection(RealBrowserTests.Name)]
    public class DrawingPageTests
    {
        private readonly ITestOutputHelper output;
        public DrawingPageTests(ITestOutputHelper output) => this.output = output;
        private const string Four = "11-four-sections.xlsx";
        private const string Sheet = "document.querySelector('.page svg.sheet')";
        private static string Nav(string name) => "[...document.querySelectorAll('.nav-row[data-level=\"3\"]')].find(e=>e.querySelector('.fade')?.textContent==='" + name + "')";
        private static string Drawing => Nav("Drawing");
        private const string Options = "document.querySelector('[aria-label=\"Export options\"]')";
        private static string Folder => Environment.GetEnvironmentVariable("MBI_WRITE_PICTURES");

        [RealBrowserTheory]
        [InlineData("clay.light")]
        [InlineData("clay.dark")]
        [InlineData("supabase.light")]
        [InlineData("supabase.dark")]
        public void Pile_drawings(string look) => Run("01-simple-pile.xlsx", p =>
        {
            void Save(string state)
            {
                p.Paint();
                if (!string.IsNullOrEmpty(Folder))
                    File.WriteAllBytes(Path.Combine(Directory.CreateDirectory(Folder).FullName, $"{look}-{state}.png"), p.Picture());
            }
            p.Size(1100, 720);
            OpenPiles(p.Window);
            p.Click("document.querySelector('.top [aria-label=\"Side pane\"]')");
            Until(() => p.Is("!!document.querySelector('.pane .drawing svg')"));
            Assert.Equal(332, p.Read<int>("document.querySelector('.pane').getBoundingClientRect().width"));
            const string jumps = "[...document.querySelectorAll('.drawing-jumps [role=radio]')]";
            Assert.Equal("Plan,Elevation,Sections,Head and toe", p.Read<string>(jumps + ".map(b=>b.textContent).join()"));
            Assert.True(p.Is(jumps + "[0].ariaChecked==='true'"));
            Save("piles");
            p.Click(Nav("Cage"));
            Until(() => p.Is(jumps + "[1].ariaChecked==='true'"));
            Save("cage");
            p.Click(jumps + "[3]");
            Until(() => p.Is(jumps + "[3].ariaChecked==='true'"));
            Assert.Equal(2, p.Read<int>("document.querySelectorAll('.pane [data-print] svg').length"));
            Save("ends");
            p.Click("document.querySelector('.pane [aria-label=Move]')");
            Until(() => p.Is("!!document.querySelector('.menu:popover-open')"));
            p.Click("document.querySelector('.pane [role=menuitemcheckbox]')");
            Until(() => p.Is("document.querySelector('.drawing-column').clientWidth > 0"));
            Save("expanded");
        }, look);

        [RealBrowserTheory]
        [InlineData("clay.light")]
        [InlineData("clay.dark")]
        public void Omitted_type(string look)
        {
            Run("01-simple-pile.xlsx", p =>
            {
                var type = p.Project.Edits.Current.Tables["PileTypes"].Rows.First();
                Assert.Equal(EditStatus.Written, p.Project.Edits.Submit(new EditBatch("Bars collide")
                    .Set("PileTypes", new RowRef(type.Key, type.SheetRow), "Diameter", CellValue.FromNumber(200))).Status);
                Until(() => !p.Checking);
                p.Click(Drawing);
                Until(() => p.Is("!!document.querySelector('.page .pane-none')"));
                if (!string.IsNullOrEmpty(Folder))
                    foreach (var size in new[] { (1100, 640), (1200, 720) })
                    {
                        p.Size(size.Item1, size.Item2);
                        File.WriteAllBytes(Path.Combine(Directory.CreateDirectory(Folder).FullName,
                            $"{look.Replace('.', '-')}-{size.Item1}x{size.Item2}.png"), p.Picture());
                    }
                Assert.Equal("P1 isn't drawn: its bars run into each other. Issues says what to change.",
                    p.Read<string>("document.querySelector('.page .pane-none').innerText"));
                Assert.True(p.Is("document.querySelector('.button-split button').getAttribute('aria-disabled') === 'true'"));
                Assert.Equal("P1 has 1 error.", p.Read<string>("document.querySelector('.page .pane-notes').lastElementChild.innerText"));
            }, look);
        }

        [RealBrowserFact]
        public void Press_to_sheet()
        {
            var times = new double[3];
            for (int i = 0; i < 3; i++) Run(Four, p =>
            {
                p.Read(Drawing + ".addEventListener('pointerdown',()=>{const start=performance.now();" +
                    "function frame(){if(document.querySelector('.page svg.sheet text')?.getBoundingClientRect().height)" +
                    "requestAnimationFrame(()=>window.elapsed=performance.now()-start);else requestAnimationFrame(frame)}" +
                    "requestAnimationFrame(frame)},{once:true})");
                p.Click(Drawing);
                Until(() => p.Is("window.elapsed>0"));
                times[i] = p.Read<double>("window.elapsed");
                output.WriteLine(times[i] + " ms");
            });
            Assert.All(times, t => Assert.True(t > 0 && t < 1000));
        }

        [RealBrowserTheory]
        [InlineData("clay.light")]
        [InlineData("clay.dark")]
        [InlineData("mint.light")]
        [InlineData("mint.dark")]
        public void Pictures(string look)
        {
            var theme = look.Replace("mint.", "supabase.");
            void See(PilesPage p, string state)
            {
                foreach (int width in new[] { 1100, 600 })
                {
                    p.Size(width, width == 600 ? 400 : 640);
                    if (state == "head" && width == 600) p.Press("Ctrl+ArrowDown", "Ctrl+ArrowDown");
                    if (state == "menu")
                    {
                        p.Click(Options);
                        p.Paint();
                        Assert.Contains("Export CAD", p.Read("document.body.innerText"));
                    }
                    var png = p.Picture();
                    if (state == "menu") p.Press("Escape");
                    if (!string.IsNullOrEmpty(Folder))
                        File.WriteAllBytes(Path.Combine(Directory.CreateDirectory(Folder).FullName, $"{state}-{look.Replace('.', '-')}-{width}.png"), png);
                }
                p.Size(1100, 640);
            }
            Run(Four, p =>
            {
                p.Click(Drawing);
                Until(() => p.Is("!!" + Sheet));
                See(p, "rest");
                // The sheet is white paper in every look, so its concrete takes the light value, in the pictures too.
                Assert.Equal("rgb(147, 142, 129)", p.Read<string>("getComputedStyle(" + Sheet + ".querySelector('[fill*=\"concrete-area\"]')).fill"));
                output.WriteLine(p.Read("[devicePixelRatio,Math.min(...[...document.querySelectorAll('.page svg.sheet text')].map(t=>parseFloat(getComputedStyle(t).fontSize)*Math.hypot(t.getScreenCTM().a,t.getScreenCTM().b)))]"));
                See(p, "menu");
                p.Click("document.querySelector('.top [aria-label=\"Side pane\"]')");
                p.Paint();
                See(p, "pane");
                p.Click("document.querySelector('.top [aria-label=\"Side pane\"]')");
                p.Paint();
                p.Read("document.querySelector('.page .drawing').focus()");
                p.Press(Enumerable.Repeat("=", 10).ToArray());
                p.Paint();
                p.Press("Ctrl+ArrowLeft", "Ctrl+ArrowLeft", "Ctrl+ArrowLeft", "Ctrl+ArrowUp");
                See(p, "head");
                p.Press("Home");
                p.Click("document.querySelector('.page .pane-tools [value=\"Sections\"]')");
                Until(() => p.Is("document.querySelector('.page .drawing').ariaLabel==='Sheet 2'"));
                See(p, "three");
            }, theme);
            Run("01-simple-pile.xlsx", p =>
            {
                void Change(EditBatch batch)
                {
                    Assert.Equal(EditStatus.Written, p.Project.Edits.Submit(batch).Status);
                    Until(() => !p.Checking);
                    p.Paint();
                }
                var tables = p.Project.Edits.Current.Tables;
                var spiral = tables["SpiralZones"].Rows.First();
                Change(new EditBatch("Pitch").Set("SpiralZones", new RowRef(spiral.Key, spiral.SheetRow), "Pitch", CellValue.FromNumber(148)));
                p.Click(Drawing);
                Until(() => p.Is("!!document.querySelector('.page .pane-notes button')"));
                See(p, "warning");
                if (look == "clay.light")
                {
                    var type = tables["PileTypes"].Rows.First();
                    var row = new RowRef(type.Key, type.SheetRow);
                    Change(new EditBatch("Bars collide").Set("PileTypes", row, "Diameter", CellValue.FromNumber(200)));
                    Assert.Contains("P1 isn't drawn", p.Read("document.querySelector('.page').innerText"));
                    See(p, "omitted");
                    Change(new EditBatch("Restore diameter").Set("PileTypes", row, "Diameter", CellValue.FromNumber(1200)));
                }
                var clear = new EditBatch("No cage");
                foreach (var table in new[] { "LongitudinalZones", "SpiralZones", "RingZones" })
                    foreach (var row in tables[table].Rows) clear.DeleteRow(table, new RowRef(row.Key, row.SheetRow));
                Change(clear);
                Assert.Contains("no elevation sheet", p.Read("document.querySelector('.page').innerText"));
                See(p, "none");
            }, theme);
        }

        [RealBrowserFact]
        public void Keys() => Sta.Run(() =>
        {
            var root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            try
            {
                var log = new WebLog();
                var owner = WebProduct.RebarX(log);
                Destination.For(owner, out var picker, hasWindow: true);
                picker.Folder = root;
                using var projects = WebProduct.ProjectsFor(owner, log);
                var path = Path.Combine(root, "12-three-types.xlsx");
                File.Copy(Path.Combine(Cases, "12-three-types", Path.GetFileName(path)), path);
                var project = WebProduct.OpenFile(projects, path);
                using var engine = new WebEngine(root, HoldWatch.Instance);
                using var window = WebProduct.Open("clay.light", engine, new ShellSettingsFile(root, log), log, owner, project).Window;
                var p = new PilesPage(window, project);
                Until(() => Core(window) != null && p.Is("!!document.querySelector('.tables table')"));
                p.Size(1100, 640);
                Walk(p);
                // The main button exports the chosen type to a folder, its sheets in one PDF.
                Until(() => p.Is("document.body.innerText.includes('Saved ')"));
                Assert.Single(Directory.GetFiles(root, "* - P2 - Drawings.pdf"));
                window.Close();
                Assert.Empty(log.Lines);
            }
            finally
            {
                WebEngine.ReleaseAbandoned();
                Until(() =>
                {
                    try { Directory.Delete(root, true); return true; }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return false; }
                });
            }
        }, TimeSpan.FromSeconds(400));

        private void Walk(PilesPage p)
        {
            void Reach(string selector, string key = "Tab")
            {
                for (int n = 0; n < 90; n++)
                {
                    if (p.Is("document.activeElement===" + selector)) { output.WriteLine(n + " " + key + " " + selector); return; }
                    p.Press(key);
                }
                Assert.Fail(selector + p.Read("document.activeElement.outerHTML.slice(0,200)"));
            }
            Reach(Nav("Cage"));
            p.Press("Enter");
            p.Paint();
            Reach("document.querySelector('.page [role=radio][aria-checked=true]')");
            const string chosen = "document.querySelector('.page [role=radio][aria-checked=true]').value";
            output.WriteLine("Started on " + p.Read(chosen));
            p.Press("Home");
            p.Paint();
            Assert.Equal("P1", p.Read<string>(chosen));
            p.Press("ArrowRight");
            p.Paint();
            Assert.Equal("P2", p.Read<string>(chosen));
            Reach(Drawing, "Shift+Tab");
            p.Press("Enter");
            Until(() => p.Is("!!" + Sheet));
            Assert.Equal("P2", p.Read<string>(chosen));
            Assert.Contains("ELEVATION P2", p.Read(Sheet + ".textContent"));
            Reach("document.querySelector('.page .drawing')");
            var fit = p.Read(Sheet + ".getAttribute('viewBox')");
            p.Press("=");
            Assert.NotEqual(fit, p.Read(Sheet + ".getAttribute('viewBox')"));
            p.Press("Home");
            Assert.Equal(fit, p.Read(Sheet + ".getAttribute('viewBox')"));
            Reach("document.querySelector('.top [aria-label=Back]')");
            p.Press("Enter");
            Until(() => p.Is("!!document.querySelector('.page .tables')"));
            Reach("document.querySelector('.top [aria-label=Forward]')");
            p.Press("Enter");
            Until(() => p.Is("!!" + Sheet));
            Reach("document.querySelector('.button-split button')");
            p.Press("Enter");
        }

        private static string Cases => Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "../../../../../docs/rebarx/cases"));

        // Both windows ask the same internal writer. Replace only its file picker, before creating the pages.
        private sealed class Destination : IDialogs, mbi.platform.modules.IUiDispatcher
        {
            public static object For(object owner, out Destination picker, bool hasWindow = false)
            {
                const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
                var writer = owner.GetType().GetField("_export", hidden).GetValue(owner);
                picker = new Destination();
                writer.GetType().GetField("_dialogs", hidden).SetValue(writer, picker);
                // Without a window, this thread runs what the export posts to one.
                if (!hasWindow) writer.GetType().GetField("_ui", hidden).SetValue(writer, picker);
                return writer;
            }

            private readonly int _thread = Environment.CurrentManagedThreadId;
            private readonly System.Collections.Concurrent.ConcurrentQueue<Action> _posted = new System.Collections.Concurrent.ConcurrentQueue<Action>();
            public bool IsUiThread => _thread == Environment.CurrentManagedThreadId;
            public void Post(Action action) => _posted.Enqueue(action);

            public void Finish(Task export)
            {
                Assert.True(export.Wait(TimeSpan.FromMinutes(1)), "The export did not end");
                while (_posted.TryDequeue(out var action)) action();
            }

            public void Press(PageAction action)
            {
                var slot = new ButtonSlot(ButtonScope.Fixed, action.Id, null, action.Action);
                Assert.True(slot.Press());
                Finish(slot.Running.Task);
            }

            public string Folder;
            public string ChooseFolder(string title) => Directory.CreateDirectory(Folder).FullName;
            public string SaveFile(string title, string name, string filter) => Path.Combine(Directory.CreateDirectory(Folder).FullName, name);
            public void Error(string title, string message) => Assert.Fail(message);
            public void Inform(string title, string message) => Assert.Fail(message);
            public void Success(string title, string message) => Assert.Fail(message);
            public void Warn(string title, string message) => Assert.Fail(message);
            public bool Confirm(string title, string message, string label) => throw new NotSupportedException();
            public bool Confirm(string title, string message, string label, ButtonEmphasis emphasis) => throw new NotSupportedException();
        }

        // DWG is compressed. Compare the complete document as text DXF, not just the visible labels.
        private static byte[] Content(string file)
        {
            if (file.EndsWith(".pdf")) return File.ReadAllBytes(file);
            byte[] bytes;
            if (file.EndsWith(".dwg"))
            {
                using var stream = new MemoryStream();
                DxfWriter.Write(stream, DwgReader.Read(file, null), false, null, null);
                bytes = stream.ToArray();
            }
            else bytes = File.ReadAllBytes(file);
            var latin = Encoding.GetEncoding(28591);
            return latin.GetBytes(Regex.Replace(latin.GetString(bytes),
                @"(?m)^(\$TDU?(?:CREATE|UPDATE)\r?\n *40\r?\n)[0-9.]+", "$1"));
        }

        [Fact]
        public void Selecting_a_range_keeps_the_pdf_dwg_and_dxf()
        {
            var root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
            try
            {
                var log = new WebLog();
                var owner = WebProduct.RebarX(log);
                Destination.For(owner, out var picker);
                using var projects = WebProduct.ProjectsFor(owner, log);
                const string name = "05-two-spiral-pitches";
                string copy = Path.Combine(root.FullName, name + ".xlsx");
                File.Copy(Path.Combine(Cases, name, name + ".xlsx"), copy);
                var project = WebProduct.OpenFile(projects, copy);
                using var pages = owner.CreatePages(project, project.Work);
                string[] Export(string folder)
                {
                    pages.Opened("drawing");
                    var drawing = (DrawingBody)pages.Body("drawing");
                    drawing.Choice.Choose("P1");
                    Assert.Null(((DrawingBody)pages.Body("drawing")).Range);
                    picker.Folder = Path.Combine(root.FullName, folder);
                    var split = pages.Content.Page("drawing").Export;
                    foreach (var action in split.Alternatives.Where(a => a.Id == "rebarx.export-pdf" || a.Id == "rebarx.export-cad"))
                        picker.Press(action);
                    return Directory.GetFiles(picker.Folder);
                }

                var before = Export("before");
                pages.Opened("cage");
                var row = project.Edits.Current.Tables["SpiralZones"].Rows[1];
                pages.Content.Page("cage").Selection.Select(new PageSelection("SpiralZones", row.Key, row.SheetRow, "Length"), SelectionSource.Page);
                Assert.NotNull(((DrawingBody)pages.Body("rebarx.drawing")).Range);
                var after = Export("after");
                Assert.Equal(before.Length, after.Length);
                foreach (var extension in new[] { ".pdf", ".dwg", ".dxf" })
                    Assert.Contains(before, path => path.EndsWith(extension));
                foreach (var file in before)
                    Assert.True(Content(file).SequenceEqual(Content(Path.Combine(picker.Folder, Path.GetFileName(file)))), Path.GetFileName(file));
            }
            finally { root.Delete(true); }
        }

        [Fact]
        public void Files()
        {
            var books = Directory.GetDirectories(Cases, "??-*").SelectMany(d => Directory.GetFiles(d, "*.xlsx")).OrderBy(f => f).ToArray();
            Assert.True(books.Length >= 27);
            var log = new WebLog();
            var owner = WebProduct.RebarX(log);
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            var writer = Destination.For(owner, out var picker);
            using var projects = WebProduct.ProjectsFor(owner, log);
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            var root = Path.Combine(string.IsNullOrEmpty(Folder) ? Path.GetTempPath() : Folder, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                File.WriteAllText(Path.Combine(root, "print.json"), JsonConvert.SerializeObject(PackVariables.Print()));
                foreach (var file in books)
                {
                    var id = Path.GetFileName(file).Substring(0, 2);
                    var copy = Path.Combine(root, Path.GetFileName(file));
                    File.Copy(file, copy);
                    var project = WebProduct.OpenFile(projects, copy);
                    using var pages = owner.CreatePages(project, project.Work);
                    pages.Opened("drawing");
                    DrawingBody Body() => (DrawingBody)pages.Body("drawing");
                    foreach (var mark in Body().Choice.Items.Select(item => item.Text))
                    {
                        Body().Choice.Choose(mark);
                        var body = Body();
                        Assert.Equal(mark, body.Choice.Chosen);
                        output.WriteLine(id + " " + mark + " " + string.Join(",", body.Views.Select(v => v.Title + v.WhyNone)));
                        var dir = Directory.CreateDirectory(Path.Combine(root, id, mark)).FullName;
                        Assert.Equal(id == "11" ? 3 : 2, body.Views.Count);
                        foreach (var view in body.Views)
                        {
                            if (view.Sheet == null)
                            {
                                Assert.True((id == "13" || id == "18") && view.Title == "Sheet 1" && view.WhyNone.Contains("9 mm"));
                                continue;
                            }
                            File.WriteAllText(Path.Combine(dir, view.Title + ".svg"), SheetSvg.Write(view.Sheet, font, "page"));
                            File.WriteAllBytes(Path.Combine(dir, view.Title + ".pdf"), SheetPdf.Write(view.Sheet, font));
                        }
                        if (!new[] { "01", "11", "12", "25" }.Contains(id)) continue;
                        var split = pages.Content.Page("drawing").Export;
                        var read = project.Work.GetType().GetProperty("Read", hidden).GetValue(project.Work);
                        var sheets = pages.GetType().GetProperty("Sheets", hidden).PropertyType.GetMethod("Of", BindingFlags.NonPublic | BindingFlags.Static)
                            .Invoke(null, new[] { read, log, null });
                        foreach (var action in split.Alternatives.Where(a => a.Id == "rebarx.export-pdf" || a.Id == "rebarx.export-cad"))
                        {
                            bool cad = action.Id == "rebarx.export-cad";
                            picker.Folder = Path.Combine(dir, "web");
                            picker.Press(action);
                            picker.Folder = Path.Combine(dir, "tab");
                            var run = (Task<string>)writer.GetType().GetMethod("Run").Invoke(writer,
                                new object[] { cad, sheets, mark, project.Name, null, System.Threading.CancellationToken.None });
                            picker.Finish(run);
                            Assert.NotNull(run.Result);
                            foreach (var path in Directory.GetFiles(picker.Folder, "*Warnings.pdf"))
                                Assert.Equal(File.ReadAllBytes(path), File.ReadAllBytes(Path.Combine(dir, "web", Path.GetFileName(path))));
                        }
                        var files = Directory.GetFiles(Path.Combine(dir, "web"));
                        // A PDF for each sheet, the bar schedule and the warnings page; one DWG with its DXF and the frame.
                        Assert.Equal(body.Views.Count + 5, files.Length);
                        Assert.Equal(files.Length, Directory.GetFiles(picker.Folder).Length);
                        foreach (var source in files)
                        {
                            var other = Path.Combine(picker.Folder, Path.GetFileName(source));
                            Assert.True(Content(source).SequenceEqual(Content(other)), Path.GetFileName(source));
                        }
                    }
                    projects.Close(project);
                }
            }
            finally { if (string.IsNullOrEmpty(Folder)) Directory.Delete(root, true); }
        }
    }
}
