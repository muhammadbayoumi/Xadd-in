using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Xml.Linq;
using mbi.gallery;
using mbi.platform.projects;
using mbi.project.file;
using mbi.window.web;
using mbi.window.webview;
using mbiXaddin.PlatformBridge;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;
using static Gallery.Tests.WebRunTests;

namespace Gallery.Tests
{
    [Collection(RealBrowserTests.Name)]
    public class ProjectsWalkTests
    {
        [Fact]
        public void Pictures_stand_beside_the_approved_ones()
        {
            string folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "../../../../..", "docs/platform/pages/2026-12-28-web-projects");
            string comparison = File.ReadAllText(Path.Combine(folder, "README.md"));
            var files = Directory.GetFiles(Path.Combine(folder, "shots"), "*.png");
            Assert.Equal(46, files.Length);
            foreach (string file in files) Assert.Contains("shots/" + Path.GetFileName(file), comparison);
        }

        private sealed class Host : IWindowHost
        {
            public string File;
            public readonly List<string> Asked = new();
            public void AskWhere(string name, string path, Action<string, bool> chosen)
            {
                Asked.Add(name);
                chosen(File, false);
            }
            public void AskWhatToOpen(Action<string> chosen) => chosen(File);
            public void Minimize() { }
            public void ComeInSight() { }
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr command, IntPtr data);

        private const string Cell = "document.querySelector('tr[data-row] [data-at=\"1\"]')";
        private const string State = "document.querySelector('button.status-item[data-key=\"Ctrl+S\"]')";
        private const string Long = "Northern interchange, ramp C, west approach and retaining walls";
        private const string Loss = "If you don't save them, they are lost.";
        private readonly List<string> faults = new();
        private readonly Xunit.Abstractions.ITestOutputHelper output;
        private double minimum = 21;
        public ProjectsWalkTests(Xunit.Abstractions.ITestOutputHelper output) => this.output = output;

        [RealBrowserTheory]
        [InlineData("clay.light")]
        [InlineData("clay.dark")]
        [InlineData("supabase.light")]
        [InlineData("supabase.dark")]
        [InlineData("mbi.light")]
        [InlineData("mbi.dark")]
        public void Projects_and_saving(string look) => Sta.Run(() => Walk(look), TimeSpan.FromMinutes(8));

        private void Walk(string look)
        {
            string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            string FileAt(string folder, string name) => Path.Combine(Directory.CreateDirectory(Path.Combine(root, folder)).FullName, name + ".xlsx");
            string tower = FileAt("Zone 1", "Tower A"), bridge = FileAt("Bridge", "Bridge piers"), ramp = FileAt("South", "Ramp");
            var host = new Host { File = FileAt("First", "Tower A") };
            var log = new WebLog();
            var owner = WebProduct.RebarX(log);
            try
            {
                using var engine = new WebEngine(root, HoldWatch.Instance);
                using var sample = WebProduct.ProjectsFor(owner, log);
                string source = FileAt("Case", "Tower A");
                using (var from = GetType().Assembly.GetManifestResourceStream("Cases/12-three-types.xlsx"))
                using (var to = File.Create(source)) from.CopyTo(to);
                var seed = WebProduct.OpenFile(sample, source);
                Assert.Equal(FileProblem.None, sample.SaveAsAsync(seed, tower, false).Result.Problem);
                File.Copy(tower, bridge);
                File.Copy(tower, ramp);

                Projects projects = null;
                PilesPage page = null;
                void Run(Action walk, string first = null)
                {
                    using var copies = new RecoveryFolder(Path.Combine(root, "copies"), log);
                    projects = WebProduct.ProjectsFor(owner, log, copies);
                    try
                    {
                        var open = first == null ? null : WebProduct.OpenFile(projects, first);
                        using var window = WebProduct.OpenProjects(look, engine, new ShellSettingsFile(root, log), log, owner, projects, open, host).Window;
                        page = new PilesPage(window, open ?? seed);
                        Wait("!!document.querySelector('.top-title')");
                        page.Size(1100, 640);
                        walk();
                    }
                    finally { WebProduct.End(projects); }
                }

                void Wait(string js)
                {
                    var clock = Stopwatch.StartNew();
                    Until(() => Core(page.Window) != null && page.Is(js) || clock.Elapsed.TotalSeconds > 30);
                    Assert.True(Core(page.Window) != null, string.Join("\n",log.Lines));
                    Assert.True(page.Is(js), js + "\n" + page.Read<string>("document.body.innerText").Replace(root, "Jobs"));
                }
                void See(params string[] words) => Wait(JsonConvert.SerializeObject(words) + ".every(w=>document.body.innerText.includes(w) || document.querySelector('.top-title')?.textContent===w)");
                void Open(string path)
                {
                    host.File = path;
                    page.Press("Ctrl+o");
                    See(Path.GetFileNameWithoutExtension(path) + " / Pile types");
                }
                void Tooltip(string selector)
                {
                    var point = page.Read<double[]>($"(() => {{const r=({selector}).getBoundingClientRect();return [r.left+12,r.y+r.height/2]}})()");
                    var move = Core(page.Window).CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",
                        JsonConvert.SerializeObject(new { type = "mouseMoved", x = point[0], y = point[1] }));
                    Until(() => move.IsCompleted);
                    move.GetAwaiter().GetResult();
                    Wait($"document.querySelector('[role=tooltip]')?.textContent.includes(({selector}).textContent)");
                    page.Press("Escape");
                    Wait("!document.querySelector('[role=tooltip]')");
                }
                void Fold(string name)
                {
                    string row = $"[...document.querySelectorAll('.nav-fold .nav-row')].find(e=>e.innerText==='{name}')";
                    page.Read(row + ".scrollIntoView({block:'center'})");
                    page.Paint();
                    page.Click(row);
                    Wait(row + ".ariaExpanded==='false'");
                }
                void Change(string digits)
                {
                    Wait("!!" + Cell);
                    page.Click(Cell);
                    page.Press(digits.Select(c => c.ToString()).Append("Enter").ToArray());
                    See("Unsaved changes");
                    Wait(Cell + ".textContent === '" + digits + "'");
                }
                void Shot(string id, string project = "Tower A")
                {
                    foreach (int width in new[] { 1100, 600 })
                    {
                        page.Size(width, width == 600 ? 400 : 640);
                        if (id == "07")
                        {
                            page.Click("document.querySelector('.top-more button')");
                            See("Save as…", "Close project", "Open this type's cage");
                            Assert.Equal(width == 600, page.Is("[...document.querySelectorAll(':popover-open [role=menuitem] span')].some(e=>e.textContent==='Save')"));
                        }
                        if (project != null)
                        {
                            Wait("document.querySelector('.top-project')?.getBoundingClientRect().width > 0 && document.querySelector('.top-project').innerText === " + JsonConvert.SerializeObject(project));
                        }
                        var current = projects.All.FirstOrDefault(p => projects.TitleOf(p) == project) ?? seed;
                        Check(new PilesPage(page.Window, current), root, id, look, width);
                        if (id == "07") page.Press("Escape");
                    }
                    if (id != "04") page.Size(1100, 640);
                }
                void Ask(bool both)
                {
                    SendMessage(page.Window.Handle, 0x0112, new IntPtr(0xF060), IntPtr.Zero);
                    string title = "Save the changes to " + (both ? "2 projects" : "Tower A") + "?";
                    string message = (both ? "Tower A and Ramp have changes that are not saved. " : "") + Loss;
                    See(title, message);
                    Wait("document.activeElement.dataset.answer === 'cancel'");
                    var tree = Core(page.Window).CallDevToolsProtocolMethodAsync("Accessibility.getFullAXTree", "{}");
                    Until(() => tree.IsCompleted);
                    var nodes = JObject.Parse(tree.Result)["nodes"].Where(n => !(bool)n["ignored"]).ToList();
                    var dialog = nodes.Single(n => (string)n["role"]["value"] == "alertdialog");
                    Assert.Equal(title, (string)dialog["name"]["value"]);
                    Assert.Equal(message, (string)dialog["description"]["value"]);
                    Assert.Equal(new[] { "Cancel", "Don't save", both ? "Save both" : "Save" },
                        nodes.Where(n => (string)n["role"]["value"] == "button").Select(n => (string)n["name"]["value"]));
                }

                Run(() =>
                {
                    See("Start or open a project", "Each project is saved as one .xlsx file. Anything else you add to that file is not kept.", "New project", "Open…");
                    Shot("03", null);
                    string[] first = { "Ctrl+n", "Ctrl+s" };
                    output.WriteLine($"First save {first.Length + 2} including name and acceptance by Host");
                    page.Press(first[0]);
                    See("Project 1", "Not saved yet");
                    Shot("04", "Project 1");
                    page.Press(first[1]);
                    See("Tower A", "Saved ");
                    Assert.Equal("Project 1", Assert.Single(host.Asked));
                    Assert.True(File.Exists(host.File));
                    page.Click("document.querySelector('.table-new [data-at=\"0\"]')");
                    page.Press("P", "1", "Enter");
                    See("Unsaved changes");
                    string[] again = { "Ctrl+s" };
                    output.WriteLine($"Next save {again.Length}");
                    page.Press(again);
                    See("Saved ");
                    Assert.Single(host.Asked);
                    Change("1200");
                    page.Click(State);
                    See("Saved ");
                });

                Run(() =>
                {
                    See("Tower A / Pile types");
                    Change("1300");
                    Shot("05");
                    page.Press("Ctrl+s");
                    See("Saved ");
                    Shot("06");
                    Wait(State + "?.matches('[aria-disabled=true][aria-description=\"Tower A has no changes to save.\"]')");
                    var stamp = File.GetLastWriteTimeUtc(tower);
                    page.Press("Ctrl+s");
                    page.Paint();
                    Assert.Single(host.Asked);
                    Assert.Equal(stamp, File.GetLastWriteTimeUtc(tower));
                    Change("1400");
                    Shot("07");
                    using (File.Open(tower, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    {
                        page.Press("Ctrl+s");
                        See("'Tower A.xlsx' is open in another program, such as Excel. Close it there, then save again.", "Save again", "Save as…");
                        Shot("08");
                    }
                    Ask(false);
                    Shot("13");
                    page.Press("Enter");
                    Wait("!document.querySelector('dialog[open]')");
                }, tower);

                Run(() =>
                {
                    Wait(@"/Tower A has unsaved changes from \d\d:\d\d\./.test(document.body.innerText)");
                    See("Discard…", "Unsaved changes");
                    Shot("16");
                    Open(bridge);
                    Open(ramp);
                    Change("1500");
                    Fold("Tower A");
                    Fold("Bridge piers");
                    Fold("Ramp");
                    const string list = "[...document.querySelectorAll('.nav-row')].find(b=>b.innerText==='Projects')";
                    page.Read(list + ".scrollIntoView()");
                    page.Paint();
                    page.Click(list);
                    Wait("document.querySelectorAll('.projects tbody tr').length===3");
                    Assert.Equal(new[] { "Project", "Product", "File", "State" }, page.Read<string[]>("[...document.querySelectorAll('.projects th')].map(e=>e.innerText)"));
                    Assert.Equal(new[] { "Tower A", "Bridge piers", "Ramp" }, page.Read<string[]>("[...document.querySelectorAll('.projects td:first-child')].map(e=>e.innerText)"));
                    See("RebarX", "Unsaved changes", "Saved");
                    if (page.Is("document.activeElement.matches('.nav-row')")) page.Press("F6"); // Leave the sidebar for the Projects grid.
                    Wait("document.activeElement.matches('.projects .table-grid')");
                    Shot("18", null);
                    Tooltip("document.querySelector('.projects td[data-at=\"2\"] span')");
                    string empty = FileAt("Other", "Budget");
                    Rewrite(bridge, empty, false);
                    host.File = empty;
                    page.Press("Ctrl+o");
                    See("'Budget.xlsx' holds no RebarX tables, so there is no project to open in it.");
                    Shot("19", null);
                    Wait("document.activeElement.matches('.projects .table-grid')");
                    string[] second = { "ArrowDown", "Enter" };
                    output.WriteLine($"Second project {second.Length}");
                    page.Press(second);
                    See("Bridge piers / Pile types");
                    Shot("12", "Bridge piers");
                    Ask(true);
                    Shot("14", "Bridge piers");
                    page.Press("Enter");
                    Wait("!document.querySelector('dialog[open]')");
                    Assert.Equal(3, projects.All.Count);
                    Assert.Equal(2, projects.All.Count(p => p.HasUnsavedWork));
                    Ask(true);
                    page.Press("Tab", "Tab", "Enter");
                    Until(() => page.Window.IsDisposed);
                });
                using var disk = WebProduct.ProjectsFor(owner, log);
                foreach (var pair in new[] { (tower, 1400), (ramp, 1500) })
                {
                    var table = WebProduct.OpenFile(disk, pair.Item1).Edits.Current.Tables["PileTypes"];
                    Assert.Equal(pair.Item2, table.Rows[0][table.Headers[1]].Number);
                }

                string newer = FileAt("Later", "Tower A");
                Rewrite(tower, newer, true);
                Run(() =>
                {
                    See("Start or open a project");
                    Open(newer);
                    See("A newer version of RebarX saved this file, so it is read-only here. Update RebarX to change it.", "Read-only");
                    Shot("17");
                });
                Run(() =>
                {
                    string second = FileAt("Zone 2", "Tower A"), other = FileAt("West", Long);
                    File.Copy(tower, second);
                    File.Copy(tower, other);
                    Open(other);
                    host.File = second;
                    page.Press("Ctrl+o");
                    See("Tower A (Zone 1)", "Tower A (Zone 2) / Pile types", Long);
                    // Two files with the same base name must stay distinguishable even when the drawing hides the status line.
                    if (page.Is("!document.querySelector('.pane [role=tab]')"))
                        page.Click("document.querySelector('.top [aria-label=\"Side pane\"]')");
                    const string drawing = "[...document.querySelectorAll('.pane [role=tab]')].find(t=>t.textContent==='Drawing')";
                    Wait("!!" + drawing);
                    page.Click(drawing);
                    void Expand()
                    {
                        page.Click("document.querySelector('.pane [aria-label=Move]')");
                        Wait("!!document.querySelector('.pane [role=menu]:popover-open')");
                        page.Click("document.querySelector('.pane [role=menuitemcheckbox]')");
                    }
                    Expand();
                    Wait("!!document.querySelector('.frame[data-expanded]')");
                    page.Size(600, 400);
                    page.Press("Ctrl+b");
                    Wait("document.querySelector('.frame[data-over] .side')?.getAnimations().length === 0");
                    const string firstPage = "document.querySelector('[aria-label=\"Tower A (Zone 1)\"] .nav-row[data-level=\"3\"]')";
                    if (!page.Is("!!" + firstPage))
                        page.Click("[...document.querySelectorAll('.nav-fold .nav-row')].find(e=>e.innerText==='Tower A (Zone 1)')");
                    Wait("!!" + firstPage);
                    page.Read(firstPage + ".scrollIntoView({block:'center'})");
                    page.Paint();
                    page.Click(firstPage);
                    Wait("document.querySelector('.top-project')?.innerText==='Tower A (Zone 1)' && !document.querySelector('.frame[data-over]')");
                    page.Click("document.querySelector('.top-side [aria-label=Back]')");
                    Wait("document.querySelector('.top-project')?.innerText==='Tower A (Zone 2)'");
                    page.Size(1100, 640);
                    if (page.Is("document.querySelector('.side').hidden")) page.Press("Ctrl+b");
                    Wait("!document.querySelector('.side').hidden && !document.querySelector('.frame[data-expanded]')");
                    Fold("Tower A (Zone 1)");
                    Fold(Long);
                    Change("1600");
                    // Check the short status with the drawing still visible, then return to the full-page audit below.
                    page.Size(600, 400);
                    Wait("document.querySelector('.pane').offsetWidth>0 && [...document.querySelectorAll('.status .cut')].every(e=>e.scrollWidth<=e.clientWidth)");
                    page.Click("document.querySelector('.top [aria-label=\"Side pane\"]')");
                    Wait("document.querySelector('.pane').hidden");
                    Shot("22", "Tower A (Zone 2)");
                    Tooltip("[...document.querySelectorAll('.nav-row .fade')].find(e=>e.textContent==='" + Long + "')");
                    page.Click(Cell);
                    page.Press("a", "Enter", "Ctrl+s");
                    See("Go to cell");
                    Assert.True(projects.All.Single(p => p.Path == second).HasUnsavedWork);
                    Assert.Equal(File.ReadAllBytes(tower), File.ReadAllBytes(second));
                }, tower);
                output.WriteLine($"{look} lowest text contrast {minimum:F3}");
                Assert.True(faults.Count == 0, string.Join("\n", faults.Distinct()));
                Assert.InRange(minimum, 4.5, 21);
            }
            finally
            {
                WebEngine.ReleaseAbandoned();
                Until(() =>
                {
                    try { Directory.Delete(root, true); return true; }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return false; }
                });
                Assert.False(Directory.Exists(root));
            }
        }

        private static void Rewrite(string source, string path, bool newer)
        {
            File.Copy(source, path);
            using var zip = new ZipArchive(File.Open(path, FileMode.Open), ZipArchiveMode.Update);
            foreach (var part in zip.Entries.Where(e => newer ? e.FullName == "docProps/custom.xml" : e.FullName.StartsWith("xl/tables/")))
            {
                using var stream = part.Open();
                var xml = XDocument.Load(stream);
                if (newer) xml.Root.Elements().Single(e => (string)e.Attribute("name") == "RebarX.FileFormat").Elements().Single().Value = "999";
                else foreach (var name in xml.Root.Attributes().Where(a => a.Name == "name" || a.Name == "displayName")) name.Value = "Other" + name.Value;
                stream.SetLength(0);
                stream.Position = 0;
                xml.Save(stream);
            }
        }

        private void Check(PilesPage page, string root, string id, string look, int width)
        {
            string name = $"{id}-{look.Replace('.', '-')}-{width}";
            string folder = Environment.GetEnvironmentVariable("MBI_WRITE_PICTURES");
            bool keep = !string.IsNullOrEmpty(folder) && (look == "clay.light" || id == "03" || id == "14" || id == "18");
            Until(() => page.Is("document.fonts.status==='loaded' && document.getAnimations().every(a=>a.timeline!==document.timeline)"));
            faults.AddRange(page.Read<string[]>(Audit).Select(f => name + " " + f));
            minimum = Math.Min(minimum, page.Read<double>("window.lowest"));
            if (!keep) return;
            // Only the capture uses Jobs. Layout and tooltip checks use the original path.
            string prefix = JsonConvert.SerializeObject(root);
            page.Read($"document.querySelectorAll('.projects td[data-at=\"2\"] span').forEach(s=>s.firstChild && (s.firstChild.data=s.dataset.tip.replace({prefix},'Jobs')))");
            Assert.False(page.Is($"document.body.innerText.includes({prefix})"));
            File.WriteAllBytes(Path.Combine(Directory.CreateDirectory(folder).FullName, name + ".png"), page.Picture());
            page.Read("document.querySelectorAll('.projects td[data-at=\"2\"] span').forEach(s=>s.firstChild && (s.firstChild.data=s.dataset.tip))");
        }

        // Read the actual ink and composite the backgrounds from the window inwards.
        private const string Audit = @"(() => {
            const bad = [], ctx = new OffscreenCanvas(1,1).getContext('2d',{willReadFrequently:true});
            const paint = colour => {ctx.fillStyle=colour; ctx.fillRect(0,0,1,1)};
            function light() {
                const [r,g,b]=[...ctx.getImageData(0,0,1,1).data].map(v=>v/255).map(v=>v<=.04045?v/12.92:((v+.055)/1.055)**2.4);
                return .2126*r+.7152*g+.0722*b+.05;
            }
            if (document.documentElement.scrollWidth>innerWidth || [...document.querySelectorAll('*')].some(e=>
                e.clientWidth && e.scrollWidth>e.clientWidth+1 && /auto|scroll/.test(getComputedStyle(e).overflowX) && !e.closest('.table-card'))) bad.push('horizontal scroll');
            for(const b of document.querySelectorAll('.banner button,.empty button,.card button,.projects button,.status button,:popover-open button')) {
                const r=b.getBoundingClientRect();
                if (r.width && (r.left<0 || r.right>innerWidth || r.top<0 || r.bottom>innerHeight)) bad.push('button outside '+b.innerText);
            }
            const walk=document.createTreeWalker(document.querySelector('dialog[open]')||document.body,NodeFilter.SHOW_TEXT);
            let count=0, min=22;
            while(walk.nextNode()) {
                const e=walk.currentNode.parentElement, text=walk.currentNode.data.trim(), range=new Range();
                if(!text || !e.checkVisibility({opacityProperty:true,visibilityProperty:true}) || e.closest('.page-said,.table-status,svg title')) continue;
                range.selectNodeContents(walk.currentNode);
                const r=range.getBoundingClientRect(), layers=[];
                if(!r.width || !r.height) continue;
                let alpha=1;
                for(let a=e;a;a=a.parentElement) {
                    const s=getComputedStyle(a);
                    // The primary button paints its fill behind its label on ::before.
                    if(a.matches('.button[data-kind=main]')) {
                        const fill=getComputedStyle(a,'::before');
                        layers.unshift([fill.backgroundColor,Number(fill.opacity)]);
                    }
                    layers.unshift([s.backgroundColor,1]);
                    alpha*=s.opacity;
                    if(a.clientWidth && a.scrollWidth>a.clientWidth+1 && /hidden|clip/.test(s.overflowX) &&
                        !a.closest('.table-card:not(.projects .table-card)') && !(a.closest('.projects td[data-at=""2""]') && a.dataset.tip===a.textContent || a.matches('.nav-row .fade') && text.startsWith('Northern')))
                        bad.push('cut '+text.slice(0,24));
                }
                if(!e.closest('.table-card,.navigation') && (r.left< -1||r.right>innerWidth+1||r.top< -1||r.bottom>innerHeight+1)) bad.push('outside '+text);
                const off=e.closest('[aria-disabled=true],:disabled');
                ctx.clearRect(0,0,1,1);
                for(const [colour,opacity] of layers) { ctx.globalAlpha=opacity; paint(colour); }
                const bg=light();
                ctx.globalAlpha=alpha;
                paint(getComputedStyle(e).color);
                ctx.globalAlpha=1;
                const fg=light(), ratio=Math.max(bg,fg)/Math.min(bg,fg);
                if(ratio<4.5) bad.push((off?'off ':'contrast ')+ratio.toFixed(2)+' '+text.slice(0,30));
                min=Math.min(min,ratio); count++;
            }
            if(!count) bad.push('no text');
            window.lowest=min;
            return bad;
        })()";

    }
}
