using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using mbi.platform.editing;
using mbiXaddin.PlatformBridge;
using Xunit;
using Xunit.Abstractions;
using static Gallery.Tests.PilesPage;
using static Gallery.Tests.WebRunTests;

namespace Gallery.Tests
{
    [Collection(RealBrowserTests.Name)]
    public class CagePageTests
    {
        private readonly ITestOutputHelper output;
        public CagePageTests(ITestOutputHelper output) => this.output = output;
        private static readonly string[] Zones = { "LongitudinalZones", "SpiralZones", "RingZones" };
        private static string Nav(string name) => $"[...document.querySelectorAll('.nav-row[data-level=\"3\"]')].find(e=>e.querySelector('.fade')?.textContent==='{name}')";
        private static string Table(int i) => $"document.querySelectorAll('.page .tables > div')[{i}]";
        private static string Cell(int i, int at) => Table(i) + $".querySelector('tr[data-row] [data-at=\"{at}\"]')";
        private const string Pane = "document.querySelector('.top [aria-label=\"Side pane\"]')";
        private static void LightBand(PilesPage p) =>
            p.Read("window.chrome.webview.postMessage({t:'setting',v:1,id:'zone',value:'band'})");
        private static void ColouredBars(PilesPage p) =>
            p.Read("window.chrome.webview.postMessage({t:'setting',v:1,id:'zone',value:'bars'})");

        [Fact]
        public void The_band_survives_a_window_restart_and_resets_to_coloured_bars()
        {
            var root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
            try
            {
                var log = new WebLog();
                var store = new ShellSettingsFile(root.FullName, log);
                Assert.Null(store.ReadWindowSettings());
                store.ChangeWindowSettings(s => s.WithColouredBars(false));
                store.ChangeWindowSettings(s => s.WithSidebarAtStart(false));
                Assert.False(new ShellSettingsFile(root.FullName, log).ReadWindowSettings().ColouredBars);
                store.ChangeWindowSettings(s => s.Reset());
                Assert.True(store.ReadWindowSettings().ColouredBars);
            }
            finally { root.Delete(true); }
        }

        [RealBrowserTheory]
        [InlineData("clay.light")]
        [InlineData("clay.dark")]
        [InlineData("supabase.light")]
        [InlineData("supabase.dark")]
        [InlineData("mbi.light")]
        [InlineData("mbi.dark")]
        public void Selected_zone(string theme) => Run("05-two-spiral-pitches.xlsx", p =>
        {
            Open(p);
            p.Click(Pane);
            var target = Cell(1, 2);
            p.Read(target + ".scrollIntoView({block:'center',inline:'nearest'})");
            p.Paint();
            p.Click(target);
            const string First = "document.querySelector('.drawing-first')";
            Until(() => p.Is(First + "?.querySelector('.mark.ink path') != null"));
            foreach (string choice in new[] { "bars", "band" })
            {
                if (choice == "band")
                {
                    LightBand(p);
                    Until(() => p.Is(First + ".querySelector('.band') != null"));
                }
                foreach (var (width, height) in new[] { (1100, 640), (1200, 720) })
                {
                    p.Size(width, height);
                    p.Paint();
                    Assert.True(p.Is(target + ".hasAttribute('data-cursor')"));
                    Assert.Equal(choice == "bars" ? 0 : 1, p.Read<int>("document.querySelectorAll('.band').length"));
                    if (choice == "band")
                    {
                        const string Geometry = @"(() => {
                            const first = document.querySelector('.drawing-first');
                            const band = first.querySelector('.band').getBoundingClientRect();
                            const pile = first.querySelector('path[stroke*=""--drawing-concrete""]').getBoundingClientRect();
                            return [band.left-pile.left,band.right-pile.right,band.top-pile.top,band.height-pile.height/3];
                        })()";
                        Assert.All(p.Read<double[]>(Geometry), n => Assert.InRange(n, -0.1, 0.1));
                        Assert.True(p.Is(First + ".querySelector('.mark') == null"));
                        Assert.True(p.Is(First + ".querySelector('path[fill-opacity] + .band') != null"));
                        output.WriteLine(p.Read(@"(() => {
                            const first = document.querySelector('.drawing-first');
                            const stroke = role => getComputedStyle(first.querySelector('path[stroke*=""--drawing-'+role+'""]')).stroke;
                            return [getComputedStyle(first.querySelector('.drawing')).backgroundColor,
                                getComputedStyle(first.querySelector('.band-ground')).fill,stroke('bar-1'),stroke('spiral'),stroke('ring')];
                        })()"));
                    }
                    if (Environment.GetEnvironmentVariable("MBI_WRITE_PICTURES") != null)
                    {
                        var folder = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "2898"));
                        p.Picture(); // Wait for a still frame and move the pointer clear.
                        var clip = new { x = 0, y = 0, width, height, scale = 1 / p.Read<double>("devicePixelRatio") };
                        var shot = Core(p.Window).CallDevToolsProtocolMethodAsync("Page.captureScreenshot",
                            Newtonsoft.Json.JsonConvert.SerializeObject(new { clip }));
                        Until(() => shot.IsCompleted);
                        string data = (string)Newtonsoft.Json.Linq.JObject.Parse(shot.GetAwaiter().GetResult())["data"];
                        File.WriteAllBytes(Path.Combine(folder.FullName, $"{theme}-{choice}-{width}x{height}.png"), Convert.FromBase64String(data));
                    }
                }
            }
        }, theme);

        // The user's own colours (#2920), chosen as a user does: the pane and the Drawing page take them at once, and what is
        // selected keeps the look's.
        [RealBrowserTheory]
        [InlineData("clay.light")]
        [InlineData("clay.dark")]
        [InlineData("supabase.light")]
        [InlineData("supabase.dark")]
        public void Chosen_colours(string theme) => Run("05-two-spiral-pitches.xlsx", p =>
        {
            bool dark = theme.EndsWith(".dark");
            string[] light = { "rgb(128, 96, 10)", "rgb(11, 110, 120)", "rgb(176, 32, 127)" };
            string[] chosen = dark ? new[] { "rgb(224, 176, 64)", "rgb(76, 195, 207)", "rgb(240, 122, 200)" } : light;
            string[] Strokes(string at) => new[] { "bar", "spiral", "ring" }.Select(role =>
                p.Read<string>("getComputedStyle(" + at + ".querySelector('path[data-entity][stroke*=\"--drawing-" + role + "\"]')).stroke")).ToArray();
            void Shot(string name)
            {
                string folder = Environment.GetEnvironmentVariable("MBI_WRITE_PICTURES");
                if (!string.IsNullOrEmpty(folder))
                    File.WriteAllBytes(Path.Combine(Directory.CreateDirectory(folder).FullName, theme.Replace("supabase", "mint") + "-" + name + ".png"), p.Picture());
            }
            void Choose(int row, string value)
            {
                p.Press("Ctrl+,");
                // A list is placed at its button, so the card has to stand still first.
                Until(() => p.Is("document.querySelector('.settings[open]') != null && document.getAnimations().every(a => a.timeline !== document.timeline)"));
                p.Click($"document.querySelectorAll('.settings .dropdown')[{row}]");
                const string Options = "[...document.querySelectorAll('.settings [role=option]')].filter(e=>e.checkVisibility())";
                Until(() => p.Is(Options + ".length===4"));
                p.Paint();
                Assert.True(p.Is(Options + ".every(e=>{const r=e.getBoundingClientRect();return r.top>=0&&r.bottom<=innerHeight})"));
                Assert.True(p.Is($"Math.abs({Options}[0].closest('.list').getBoundingClientRect().left-document.querySelectorAll('.settings .dropdown')[{row}].getBoundingClientRect().left)<1"));
                if (row == 3) Shot("list");
                p.Click(Options + $".find(e=>e.textContent==='{value}')");
                Until(() => p.Is($"document.querySelectorAll('.settings .dropdown')[{row}].textContent==='{value}'"));
                if (row == 3) Shot("card");
                p.Press("Escape");
                Until(() => p.Is("document.querySelector('.settings') == null"));
            }
            const string First = "document.querySelector('.pane .drawing-first')";
            Open(p);
            p.Click(Pane);
            p.Size(1100, 640);
            p.Click(Cell(0, 2));
            Until(() => p.Is(First + "?.querySelector('.mark.ink path') != null"));
            const string Mark = "getComputedStyle(" + First + ".querySelector('.mark.ink path')).stroke";
            string[] standard = Strokes(First);
            string selected = p.Read<string>(Mark);
            Shot("standard");
            p.Read("window.drawn = " + First + ".querySelector('svg')");
            Choose(1, "Ochre");
            Assert.Equal(new[] { chosen[0], standard[1], standard[2] }, Strokes(First));
            Choose(2, "Teal");
            Choose(3, "Magenta");
            Assert.Equal(chosen, Strokes(First));
            Assert.Equal(selected, p.Read<string>(Mark));
            Assert.True(p.Is("window.drawn.isConnected"));
            Shot("chosen");
            p.Click(Nav("Drawing"));
            Until(() => p.Is("document.querySelector('.page svg.sheet') != null"));
            Assert.Equal(light, Strokes("document.querySelector('.page svg.sheet')"));
            Shot("sheet");
            Choose(1, "Standard");
            string[] back = Strokes("document.querySelector('.page svg.sheet')");
            Assert.NotEqual(light[0], back[0]);
            Assert.Equal(light.Skip(1), back.Skip(1));
        }, theme);

        private const string Add = ".querySelector('[data-kind=add]')";

        [RealBrowserTheory]
        [InlineData("clay.light")]
        [InlineData("clay.dark")]
        [InlineData("supabase.light")]
        [InlineData("supabase.dark")]
        [InlineData("mbi.light")]
        [InlineData("mbi.dark")]
        public void Dense_marks(string theme) => Run(Tower, p =>
        {
            Open(p);
            ColouredBars(p);
            p.Click(Pane);
            Until(() => p.Is("!!document.querySelector('.drawing-first .mark.ink path')"));
            p.Size(1100, 640);
            void Focus(string target, string zone)
            {
                p.Read(target + ".scrollIntoView({block:'center',inline:'nearest'})");
                p.Paint();
                p.Click(target);
                p.Paint();
                Assert.True(p.Is(target + ".hasAttribute('data-cursor')"));
                string folder = Environment.GetEnvironmentVariable("MBI_WRITE_PICTURES");
                if (folder != null && (theme == "clay.light" || theme == "supabase.dark"))
                    File.WriteAllBytes(Path.Combine(Directory.CreateDirectory(folder).FullName,
                        theme.Replace("supabase", "mint") + "-" + zone + ".png"), p.Picture());
            }
            Focus(Table(0) + ".querySelectorAll('tr[data-row]')[1].querySelector('[data-at=\"2\"]')", "long");
            Focus(Cell(1, 2), "spiral");
            string colour = p.Read("getComputedStyle(document.querySelector('.drawing-first .mark.ink path')).stroke");
            foreach (string role in new[] { "spiral", "ring", "bar-1" })
                Assert.NotEqual(colour, p.Read($"getComputedStyle(document.querySelector('.drawing-first path[data-entity][stroke*=\"--drawing-{role}\"]')).stroke"));
            // Skip the tighter end turns. Each turn is a solid path and a dashed return.
            const string Measure = @"(() => {
                const paths = document.querySelectorAll('.drawing-first .mark.ink path');
                const width = e => parseFloat(getComputedStyle(e).strokeWidth)*e.getScreenCTM().a;
                const top = i => paths[i].getBoundingClientRect().top;
                return [top(6)-top(4),paths[4].getScreenCTM().a*Number(paths[4].getAttribute('stroke-width')),
                    width(paths[4]),width(document.querySelectorAll('.drawing-first .mark.halo path')[4]),
                    width(paths[5]),width(document.querySelectorAll('.drawing-first .mark.halo path')[5])];
            })()";
            var fit = p.Read<double[]>(Measure);
            p.Read("document.querySelector('.drawing-first .mark.ink').closest('svg').parentElement.dispatchEvent(new KeyboardEvent('keydown',{key:'+',bubbles:true}))");
            var zoom = p.Read<double[]>(Measure);
            Assert.True(zoom[0] > fit[0]);
            foreach (var widths in new[] { fit, zoom })
            {
                output.WriteLine(string.Join(" ", widths));
                Assert.Equal(widths[1], widths[2], 2);
                Assert.Equal(0, widths[3]);
                Assert.Equal(0, widths[5]);
                Assert.True(widths[2] + widths[4] < widths[0]);
            }
        }, theme);

        [RealBrowserTheory]
        [InlineData(Tower, "clay.light")]
        [InlineData(Tower, "supabase.dark")]
        [InlineData("03-fewer-bars-below.xlsx", "clay.light")]
        [InlineData("03-fewer-bars-below.xlsx", "supabase.dark")]
        [InlineData("16-bundled-bars.xlsx", "clay.light")]
        [InlineData("16-bundled-bars.xlsx", "supabase.dark")]
        [InlineData(Tower, "clay.light", 400)]
        [InlineData(Tower, "supabase.dark", 400)]
        [InlineData(Tower, "clay.light", 640)]
        [InlineData(Tower, "supabase.dark", 640)]
        [InlineData("16-bundled-bars.xlsx", "clay.light", 400)]
        [InlineData("16-bundled-bars.xlsx", "supabase.dark", 400)]
        [InlineData("16-bundled-bars.xlsx", "clay.light", 640)]
        [InlineData("16-bundled-bars.xlsx", "supabase.dark", 640)]
        public void Drawing_room(string name, string theme, int expanded = 0) => Run(name, p =>
        {
            Open(p);
            p.Click(Pane);
            Until(() => p.Is("!!document.querySelector('.pane .drawing svg text')"));
            if (expanded != 0)
            {
                p.Click("document.querySelector('.pane [aria-label=Move]')");
                Until(() => p.Is("!!document.querySelector('.menu:popover-open')"));
                p.Click("document.querySelector('.pane [role=menuitemcheckbox]')");
                Until(() => p.Is("!!document.querySelector('.frame[data-expanded]')"));
            }
            foreach (int height in expanded == 0 ? new[] { 400, 640 } : new[] { expanded })
            {
                p.Size(height == 400 ? 600 : 1100, height);
                string id = name == Tower ? "18" : name.Substring(0, 2);
                SaveDrawing(p, theme, expanded == 0 ? id : "expanded-" + id, height);
                var report = p.Read(@"(() => {
                    const room = document.querySelector('.pane .drawings'), box = room.querySelector('.drawing-first .drawing');
                    const r = box.getBoundingClientRect();
                    const labels = [...box.querySelectorAll('text')].filter(t => !t.closest('.mark'));
                    const problems = [];
                    for (const [i,t] of labels.entries()) {
                        const b = t.getBoundingClientRect();
                        if (!b.height || b.top < r.top || b.bottom > r.bottom || b.left < r.left || b.right > r.right)
                            problems.push(t.textContent);
                        for (const u of labels.slice(0,i)) {
                            const a = u.getBoundingClientRect();
                            if (a.left < b.right && a.right > b.left && a.top < b.bottom && a.bottom > b.top)
                                problems.push(t.textContent + '/' + u.textContent);
                        }
                    }
                    const sizes = labels.map(t => parseFloat(getComputedStyle(t).fontSize) * t.getScreenCTM().a);
                    return [room.clientHeight,box.clientHeight,labels.length,problems,Math.min(...sizes),Math.round(r.top-room.getBoundingClientRect().top)];
                })()");
                output.WriteLine(height + " " + report);
                var values = Newtonsoft.Json.Linq.JArray.Parse(report);
                Assert.Equal(name == Tower ? 19 : name.StartsWith("03") ? 14 : 18, (int)values[2]);
                Assert.Empty(values[3]);
                Assert.Equal(11, (double)values[4], 1);
                Assert.Equal(0, (int)values[5]);
                // The jump row leaves less height. Labels keep their minimum size and the drawing scrolls.
                if (name == Tower && height == 400) Assert.Equal(209, (int)values[1]);
                else if (name.StartsWith("03")) Assert.Equal(446, (int)values[1]);
                else if (height == 400) Assert.InRange((int)values[1], (int)values[0] + 1, 415);
                else Assert.Equal((int)values[0], (int)values[1]);
                if (expanded != 0) CheckScroll(p, height == 640, name == Tower);
            }
        }, theme);

        private void CheckScroll(PilesPage p, bool wide, bool tower)
        {
            const string Room = "document.querySelector('.pane .drawings')";
            const string Fit = "document.querySelector('.pane .pane-tools > button')";
            const string Whole = @"((room) => {
                const r = room.getBoundingClientRect(), b = room.querySelector('.drawing-first .drawing').getBoundingClientRect();
                return b.top >= r.top && b.bottom <= r.bottom;
            })(" + Room + ")";
            if (tower)
            {
                Assert.Equal(wide, p.Is(Whole));
                Assert.True(p.Is(Room + ".querySelectorAll('[data-group=sections]')[3].textContent.includes('Section D, P1')"));
            }
            if (!wide)
            {
                p.Read(Room + ".querySelector('.drawing-first').scrollIntoView({block:'end'})");
                Assert.True(p.Is(Room + ".querySelector('.drawing-first').getBoundingClientRect().bottom <= " +
                    Room + ".getBoundingClientRect().bottom + 1"));
            }
            string scroller = wide ? Room + ".querySelector('.drawing-column')" : Room;
            p.Read($"({scroller}).scrollTop = {scroller}.scrollHeight");
            p.Paint();
            Assert.True(p.Is(scroller + ".scrollTop > 0"));
            const string ends = "document.querySelector('[data-group=ends]')";
            Assert.True(p.Is(ends + ".getBoundingClientRect().top <= " + Room + ".getBoundingClientRect().top + 1"));
            Assert.True(p.Is(ends + ".nextElementSibling.getBoundingClientRect().bottom <= " + Room + ".getBoundingClientRect().bottom + 1"));
            if (wide && tower) Assert.True(p.Is(Whole));
            Assert.True(p.Is(Fit + ".ariaDisabled === 'true'"));
            p.Click("document.querySelector('.drawing-jumps [value=sections]')");
            Until(() => p.Is("Math.abs(document.querySelector('[data-group=sections]').getBoundingClientRect().top - " +
                Room + ".getBoundingClientRect().top) <= 1"));
        }

        [RealBrowserTheory]
        [InlineData("clay.light")]
        [InlineData("supabase.dark")]
        public void Drawing_room_sheet(string theme) => Run("01-simple-pile.xlsx", p =>
        {
            Open(p);
            p.Click(Pane);
            Until(() => p.Is("!!document.querySelector('.pane .drawing svg text')"));
            p.Click(Nav("Drawing"));
            Until(() => p.Is("!!document.querySelector('.page .drawing svg')"));
            foreach (int height in new[] { 640, 400 })
            {
                p.Size(height == 400 ? 600 : 1100, height);
                SaveDrawing(p, theme, "sheet", height);
                Assert.Equal("The export adds a page with the project's warnings.",
                    p.Read<string>("document.querySelector('.page .pane-notes').innerText"));
                Assert.True(p.Is(@"(() => {
                    const n = document.querySelector('.page .pane-notes'), d = document.querySelector('.page .drawing');
                    return n.scrollHeight <= n.clientHeight && n.firstChild.scrollWidth <= n.firstChild.clientWidth &&
                        d.clientHeight >= 99 && d.getBoundingClientRect().top >= n.getBoundingClientRect().bottom &&
                        document.querySelector('.pane').clientWidth > 0;
                })()"));
            }
        }, theme);

        private static void SaveDrawing(PilesPage p, string theme, string id, int height)
        {
            string folder = Environment.GetEnvironmentVariable("MBI_WRITE_PICTURES");
            if (folder != null)
                File.WriteAllBytes(Path.Combine(Directory.CreateDirectory(folder).FullName,
                    theme.Replace("supabase", "mint") + "-" + id + "-" + height + ".png"), p.Picture());
        }

        private static void Open(PilesPage p)
        {
            p.Click(Nav("Cage"));
            Until(() => p.Is("document.querySelectorAll('.page table').length===3"));
        }

#if !DEBUG
        [RealBrowserFact]
        public void Entry_and_copy() => Run(null, p =>
        {
            int actions = 0;
            void Click(string target)
            {
                p.Read(target + ".scrollIntoView({block:'nearest'})");
                p.Click(target);
                actions++;
                p.Paint();
            }
            void Type(string fields)
            {
                p.Press(fields.Select(c => c == ' ' ? "Tab" : c.ToString()).Append("Enter").ToArray());
                actions += fields.Length + 1;
                p.Paint();
            }
            Click(Nav("Pile types"));
            Click("document" + Add);
            Type("P1 1200  9000");
            Click("document.querySelector('.banner-actions button')");
            var values = new[] { "9000 12 25", "9000 12 150", "9000 20 2000" };
            for (int i = 0; i < 3; i++)
            {
                Click(Table(i) + Add);
                Type(values[i]);
            }
            int first = actions;
            Click(Nav("Piles"));
            foreach (string fields in new[] { "P-01 P1 1000 2000 -2 -11.1", "P-02  1003.6", "P-03  1000 2003.6", "P-04  1003.6" })
            {
                Click("document" + Add);
                Type(fields);
            }
            Assert.Equal(4, p.Piles.Rows.Count);
            for (int i = 0; i < 4; i++)
            {
                var r = p.Piles.Rows[i];
                Assert.Equal(($"P-0{i+1}", "P1", i % 2 == 0 ? 1000 : 1003.6, i < 2 ? 2000 : 2003.6, -2d, -11.1),
                    (r["Pile"].Text, r["Type"].Text, r["Easting"].Number, r["Northing"].Number, r["Cut-off"].Number, r["Toe"].Number));
                Assert.True(r["Cap"].IsBlank && r["On key plan"].IsBlank);
            }
            Click("document.querySelector('button.status-item[data-tip^=Calculate]')");
            Until(() => p.Is("document.querySelector('.status').textContent.includes('Bar schedule calculated')"));
            output.WriteLine($"First {first}, through Calculate {actions}");
            Assert.True(actions <= 175);
            actions = 0;
            Click(Nav("Pile types"));
            Click("document" + Add);
            p.Press("P", "2", "Ctrl+Enter");
            actions += 3;
            Until(() => p.Is("document.querySelector('.page .choice [aria-checked=true]')?.value==='P2'"));
            Click(Cell(0, 4));
            Type("10");
            output.WriteLine($"Second {actions}");
            Assert.True(actions * 3 < first);
            var tables = p.Project.Edits.Current.Tables;
            Assert.Equal(new[] { "P1", "P2" }, tables["PileTypes"].Rows.Select(r => r["Type"].Text));
            Assert.All(tables["PileTypes"].Rows, r => Assert.Equal((1200d, 9000d), (r["Diameter"].Number, r["Cage length"].Number)));
            for (int i = 0; i < 3; i++)
            {
                var rows = tables[Zones[i]].Rows;
                Assert.Equal(new[] { "P1", "P2" }, rows.Select(r => r["Type"].Text));
                Assert.Equal(new[] { values[i], i == 0 ? "9000 10 25" : values[i] },
                    rows.Select(r => string.Join(" ", tables[Zones[i]].Headers.Skip(2).Take(3).Select(h => r[h]))));
            }
        });
#endif

        [RealBrowserTheory]
        [InlineData("03-fewer-bars-below", "P1")]
        [InlineData("06-two-ring-zones", "P1")]
        [InlineData("16-bundled-bars", "TP1")]
        public void Sheet(string name, string mark) => Run(name + ".xlsx", p =>
        {
            Open(p);
            p.Click(Pane);
            Until(() => p.Is($"document.querySelector('.pane').innerText.includes('Elevation, {mark}')"));
            string[] Labels(string area) => p.Read<string[]>($"[...document.querySelectorAll('.{area} .drawing svg text')].map(t=>t.textContent)");
            var pane = Labels("pane :is([data-group=elevation],[data-group=sections])");
            p.Click(Nav("Drawing"));
            Until(() => p.Is($"document.querySelector('.page').textContent.includes('ELEVATION {mark} · NTS')"));
            var sheet = Labels("page");
            var elevation = sheet.SkipWhile(t => !t.StartsWith("CAP TOP")).TakeWhile(t => !t.StartsWith("ELEVATION ")).ToArray();
            output.WriteLine(string.Join("|", pane));
            output.WriteLine(string.Join("|", elevation));
            Assert.Contains(elevation[0] == "CAP TOP" ? "CAP TOP " + elevation[1] : elevation[0], pane);
            Assert.Contains(sheet.First(t => t.StartsWith("SOFFIT ")), pane);
            Assert.Equal(elevation.Where(t => t.Length == 1), pane.Where(t => t.Length == 1));
            bool bundled = mark == "TP1", rings = name.StartsWith("06");
            Assert.Equal((bundled ? "0.00 20.90 24.90" : rings ? "0.00 3.00 9.00" : "0.00 5.00 9.00").Split(' '),
                pane.Where(t => char.IsDigit(t[0]) && t.Contains(".")));
            Assert.Contains(mark + " · rings " + (rings ? "H20 @ 1.00 m, " : "") + "H20 @ 2.00 m", pane);
            var zones = elevation.Where(t => t.StartsWith("SPIRAL ") || t.StartsWith("LONGITUDINAL ")).ToArray();
            Assert.Equal(bundled ? new[] { "SPIRAL H16 @150 · 20900", "SPIRAL H12 @150 · 4000",
                    "LONGITUDINAL 13×2H32 · 20900", "LONGITUDINAL 13 H32 · 4000" } :
                rings ? new[] { "SPIRAL H12 @150 · 9000", "LONGITUDINAL 12 H25 · 9000" } :
                new[] { "SPIRAL H12 @150 · 9000", "LONGITUDINAL 12 H25 · 5000", "LONGITUDINAL 6 H25 · 4000" }, zones);
            foreach (var label in zones)
                Assert.Contains(label.Split('·')[0].Substring(label.IndexOf(' ') + 1).Trim().Replace(" @", "@"), pane);
            Assert.Equal(rings ? new[] { "RING H20 @1000 · 3000", "RING H20 @2000 · 6000" } :
                new[] { "RING H20 @2000 · " + (bundled ? "24900" : "9000") }, elevation.Where(t => t.StartsWith("RING ")));
        });

        [RealBrowserFact]
        public void Sixty_types() => Run("01-simple-pile.xlsx", p =>
        {
            var batch = new EditBatch("Four zones of each kind");
            foreach (string id in Zones.Prepend("PileTypes"))
            {
                var table = p.Project.Edits.Current.Tables[id];
                var row = Assert.Single(table.Rows);
                batch.DeleteRow(id, new RowRef(row.Key, row.SheetRow));
                for (int i = 1; i <= 60; i++)
                    for (int j = 1; j <= (id == "PileTypes" ? 1 : 4); j++)
                        batch.InsertRow(id, table.BodyRowCount, table.Headers.ToDictionary(h => h,
                            h => h == "Type" ? CellValue.FromText("P" + i) : h == "No." ? CellValue.FromNumber(j) :
                            h == "Length" ? CellValue.FromNumber(2250) : row[h]));
            }
            Assert.Equal(EditStatus.Written, p.Project.Edits.Submit(batch).Status);
            Open(p);
            Until(() => !p.Checking);
            Assert.Equal(60, p.Project.Edits.Current.Tables["PileTypes"].Rows.Count);
            Assert.All(Zones, id => Assert.Equal(240, p.Project.Edits.Current.Tables[id].Rows.Count));
            Assert.Equal(12, p.Read<int>("document.querySelectorAll('.page tr[data-row]').length"));
            var samples = new List<double>();
            for (int i = 1; i <= 3; i++)
            {
                p.Click(Cell(0, 4));
                foreach (string key in new[] { "1", (2 + i * 2).ToString(), "Tab", "Enter" })
                {
                    p.Read(@"window.ms=null; addEventListener('keydown', e => requestAnimationFrame(() => {
                        const {port1,port2}=new MessageChannel();
                        port1.onmessage=()=>{port1.close(); window.ms=performance.now()-e.timeStamp};
                        port2.postMessage(null);
                    }), {capture:true,once:true})");
                    p.Press(key);
                    Until(() => p.Is("window.ms !== null"));
                    samples.Add(p.Read<double>("window.ms"));
                }
                output.WriteLine(string.Join(" ", samples.Skip((i - 1) * 4).Select(t => t.ToString("F1"))));
                Assert.Equal(12 + 2 * i, p.Project.Edits.Current.Tables[Zones[0]].Rows.First(r => r["Type"].Text == "P1" && r["No."].Number == 1)["Count"].Number);
            }
            Assert.All(samples, ms => Assert.True(ms >= 0 && ms < 50, $"{ms} ms"));
        });

        [RealBrowserTheory]
        [InlineData("clay.light")]
        [InlineData("clay.dark")]
        [InlineData("mint.light")]
        [InlineData("mint.dark")]
        public void Pictures(string look)
        {
            var theme = look.Replace("mint.", "supabase.");
            foreach (int width in new[] { 1100, 600 })
            {
                void See(PilesPage p, string state)
                {
                    var png = p.Picture();
                    var folder = Environment.GetEnvironmentVariable("MBI_WRITE_PICTURES");
                    if (!string.IsNullOrEmpty(folder))
                        File.WriteAllBytes(Path.Combine(Directory.CreateDirectory(folder).FullName, $"{state}-{look.Replace('.', '-')}-{width}.png"), png);
                }
                Run(null, p =>
                {
                    p.Click(Nav("Cage"));
                    Until(() => p.Is("document.body.innerText.includes('Cage holds the bars')"));
                    p.Size(width, width == 600 ? 400 : 640);
                    See(p, "start");
                }, theme);
                Run(Tower, p =>
                {
                    void Focus(string target)
                    {
                        p.Read(target + ".scrollIntoView({block:'center',inline:'nearest'})");
                        p.Read(target + ".closest('.table-card').scrollTop=0");
                        p.Paint();
                        p.Click(target);
                    }
                    Open(p);
                    LightBand(p);
                    p.Click(Pane);
                    Until(() => p.Is("!!document.querySelector('.drawing .band')"));
                    p.Size(width, width == 600 ? 400 : 640);
                    See(p, "rest");
                    Focus(Cell(1, 2));
                    p.Paint();
                    Assert.True(p.Is(Cell(1, 2) + ".hasAttribute('data-cursor')"));
                    Assert.True(p.Is("document.querySelectorAll('.band').length===1"));
                    See(p, "zone");
                    p.Click(Pane);
                    Focus(Cell(0, 5));
                    p.Press("F4");
                    p.Paint();
                    Until(() => p.Is("!!document.querySelector('.list:popover-open')"));
                    See(p, "list");
                    p.Press("Escape", "Escape");
                    Focus(Cell(0, 2));
                    p.Press("a", "Enter", "ArrowUp");
                    Until(() => p.Is("!!document.querySelector('[data-state=refused]')"));
                    See(p, "refused");
                    p.Press("1", "0", "0", "0", "0", "Enter");
                    Focus(Cell(1, 5));
                    p.Press("1", "4", "8", "Enter", "ArrowUp");
                    Until(() => !p.Checking && p.Is("[...document.querySelectorAll('td[data-signed]')].some(c=>c.textContent==='148' && c.dataset.tip.includes('145 mm') && c.querySelector('[data-sign=warning]'))"));
                    See(p, "pitch");
                    if (width == 600)
                    {
                        p.Read($"{{const card={Table(1)}.querySelector('.table-card');card.scrollLeft=card.scrollWidth}}");
                        Assert.True(p.Is(Table(1) + ".querySelector('.table-card').scrollLeft>0"));
                        See(p, "end");
                    }
                    Focus(Cell(2, 2));
                    Focus(Table(2) + ".querySelector('tr[data-row] .table-action button')");
                    Until(() => p.Is("!" + Table(2) + ".querySelector('tr[data-row]')"));
                    See(p, "rings");
                }, theme);
            }
        }
    }
}
