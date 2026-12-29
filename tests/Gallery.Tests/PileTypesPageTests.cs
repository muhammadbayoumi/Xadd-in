using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using mbi.gallery;
using mbi.platform.editing;
using mbi.platform.validation;
using mbiXaddin.PlatformBridge;
using Xunit;
using Xunit.Abstractions;
using static Gallery.Tests.PilesPage;
using static Gallery.Tests.WebRunTests;

namespace Gallery.Tests
{
    [Collection(RealBrowserTests.Name)]
    public class PileTypesPageTests
    {
        private readonly ITestOutputHelper output;
        public PileTypesPageTests(ITestOutputHelper output) => this.output = output;
        private const string Add = "document.querySelector('[data-kind=add]')";
        private static string Nav(string name) => $"[...document.querySelectorAll('.nav-row')].find(e => e.querySelector('.fade')?.textContent === '{name}')";
        private static TableSnapshot Types(PilesPage p) => p.Project.Edits.Current.Tables["PileTypes"];

        private static void Open(PilesPage p)
        {
            p.Click(Nav("Pile types"));
            Until(() => p.Is("document.querySelector('.tables table')?.textContent.includes('Diameter')"));
        }

        [RealBrowserFact]
        public void Two_types_by_keys() => Run(Tower, p =>
        {
            var batch = new EditBatch("Start empty");
            foreach (var t in p.Project.Edits.Current.Tables.Values)
                foreach (var row in t.Rows) batch.DeleteRow(t.TableId, new RowRef(row.Key, row.SheetRow));
            Assert.Equal(EditStatus.Written, p.Project.Edits.Submit(batch).Status);
            Open(p);
            Assert.Empty(Types(p).Rows);
            string[] first = { "P", "1", "Tab", "1", "2", "0", "0", "Tab", "Tab", "9", "0", "0", "0", "Enter" };
            string[] second = { "P", "2", "Enter" };
            // Count opening the page once and Add once per row, as in the entry walk.
            output.WriteLine($"P1 {first.Length + 2}, P2 {second.Length + 1}");
            Assert.True(first.Length + 2 <= 16);
            Assert.True(second.Length + 1 < first.Length + 2);
            p.Click(Add);
            p.Press(first);
            Until(() => Types(p).Rows.Count == 1);
            p.Click(Add);
            p.Press(second);
            Until(() => Types(p).Rows.Count == 2);
            Assert.Equal(new[] { "P1", "P2" }, Types(p).Rows.Select(r => r["Type"].Text));
            Assert.All(Types(p).Rows, r =>
            {
                Assert.Equal(1200, r["Diameter"].Number);
                Assert.True(r["Cover"].IsBlank && r["Pile count"].IsBlank && r["Bottom cover"].IsBlank);
                Assert.Equal(9000, r["Cage length"].Number);
            });
        });

        [RealBrowserFact]
        public void Sixty_types() => Run(Tower, p =>
        {
            var batch = new EditBatch("Sixty types");
            for (int i = 4; i <= 60; i++)
                batch.InsertRow("PileTypes", 3, Types(p).Headers.ToDictionary(h => h,
                    h => h == "Type" ? CellValue.FromText("P" + i) : Types(p).Rows[2][h]));
            Assert.Equal(EditStatus.Written, p.Project.Edits.Submit(batch).Status);
            Open(p);
            Assert.Equal(60, Types(p).Rows.Count);
            p.Click("document.querySelector('tr[data-row] [data-at]')");
            var samples = new List<double>();
            for (int i = 1; i <= 3; i++)
            {
                var keys = new[] { "Ctrl+Home", "ArrowRight", "1", "2", "0", i.ToString(), "Tab", "Tab", "Enter" };
                var times = new List<double>();
                foreach (var key in keys)
                {
                    p.Read(@"window.ms=null; addEventListener('keydown', e => requestAnimationFrame(() => {
                        const {port1,port2}=new MessageChannel();
                        port1.onmessage=()=>{port1.close(); window.ms=performance.now()-e.timeStamp};
                        port2.postMessage(null);
                    }), {capture:true,once:true})");
                    p.Press(key);
                    Until(() => p.Is("window.ms !== null"));
                    times.Add(p.Read<double>("window.ms"));
                }
                output.WriteLine(string.Join(" ", times.Select(t => t.ToString("F1"))));
                samples.AddRange(times);
                Assert.Equal(1200 + i, Types(p).Rows[0]["Diameter"].Number);
            }
            Assert.All(samples, ms => Assert.True(ms >= 0 && ms < 50, $"{ms} ms"));
        });

        [RealBrowserTheory]
        [InlineData("clay.light")]
        [InlineData("clay.dark")]
        public void Removed_type_warns_at_the_bin(string look) => Run(Tower, p =>
        {
            Open(p);
            p.Click("document.querySelectorAll('tr[data-row] .table-action button')[1]");
            Until(() => Types(p).Rows.Count == 2);
            Until(() => p.Is("document.body.innerText.includes('P2 is removed. 2 piles in Piles still use it. Give them another type.')"));
            string folder = Environment.GetEnvironmentVariable("MBI_WRITE_PICTURES");
            if (!string.IsNullOrEmpty(folder))
            {
                // CapturePreview includes the display scale. Keep the page's logical size for review.
                using var stream = new MemoryStream(p.Picture());
                using var capture = new Bitmap(stream);
                using var picture = new Bitmap(capture, 1100, 640);
                picture.Save(Path.Combine(Directory.CreateDirectory(folder).FullName, look + ".png"), ImageFormat.Png);
            }
            p.Click("document.querySelector('.banner-actions button')");
            Until(() => p.Is("document.querySelector('tr[data-current]')?.textContent.includes('A-03')"));
        }, look);

        [RealBrowserTheory]
        [InlineData("01-simple-pile.xlsx", "P1")]
        [InlineData("11-four-sections.xlsx", "P1")]
        [InlineData("12-three-types.xlsx", "P1")]
        [InlineData("12-three-types.xlsx", "P2")]
        [InlineData("12-three-types.xlsx", "P3")]
        public void Sheet(string name, string mark) => Run(name.StartsWith("11") ? Tower : name, p =>
        {
            if (name.StartsWith("11"))
            {
                // Only 01 and 12 are embedded. Read the other fixture into the same disposable project.
                var log = new WebLog();
                using var projects = WebProduct.ProjectsFor(WebProduct.RebarX(log), log);
                var file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "../../../../Project.File.Tests/Cases", name);
                var source = projects.OpenAsync(Path.GetFullPath(file)).GetAwaiter().GetResult().Project;
                var batch = new EditBatch("Four sections");
                foreach (var t in source.Edits.Current.Tables.Values)
                {
                    var old = p.Project.Edits.Current.Tables[t.TableId];
                    foreach (var r in old.Rows) batch.DeleteRow(t.TableId, new RowRef(r.Key, r.SheetRow));
                    foreach (var r in t.Rows) batch.InsertRow(t.TableId, old.BodyRowCount, t.Headers.ToDictionary(h => h, h => r[h]));
                }
                Assert.Equal(EditStatus.Written, p.Project.Edits.Submit(batch).Status);
            }
            Open(p);
            p.Click($"[...document.querySelectorAll('tr[data-row] [data-at]')].find(c=>c.textContent==='{mark}')");
            p.Click("document.querySelector('.top [aria-label=\"Side pane\"]')");
            Until(() => p.Is($"document.querySelector('.pane').innerText.includes('Elevation, {mark}')"));
            string[] Labels(string area) => p.Read<string[]>($"[...document.querySelectorAll('.{area} .drawing svg text')].map(t=>t.textContent)");
            var pane = Labels("pane");
            p.Click(Nav("Drawing"));
            Until(() => p.Is($"document.querySelector('.page').textContent.includes('ELEVATION {mark} · NTS')"));
            var sheet = Labels("page");
            // Compare the elevation only. The sheet border also has A, B, C and D.
            int start = Array.IndexOf(sheet, "CAP TOP");
            Assert.InRange(start, 0, sheet.Length - 2);
            Assert.Equal("−0.575", sheet[start + 1]);
            Assert.Contains("CAP TOP " + sheet[start + 1], pane);
            Assert.Contains("SOFFIT −2.075", pane);
            Assert.Contains("SOFFIT −2.075", sheet);
            var elevation = sheet.Skip(start).TakeWhile(t => !t.StartsWith("ELEVATION ")).ToArray();
            bool four = name.StartsWith("11");
            string bars = mark == "P2" ? "8 H25" : mark == "P3" ? "16 H25" : "12 H25";
            var letters = (four ? "AABBCCDD" : "AA").Select(c => c.ToString());
            Assert.Equal(letters, pane.Where(t => t.Length == 1));
            Assert.Equal(letters, elevation.Where(t => t.Length == 1));
            Assert.Equal(four ? new[] { "0.00", "3.00", "4.50", "6.00", "9.00" } : new[] { "0.00", "9.00" },
                pane.Where(t => char.IsDigit(t[0]) && t.Contains(".")));
            Assert.Equal(four ? new[] { "H12@100", bars, "H12@150", "6 H25", "H12@100" } : new[] { bars, "H12@150" },
                pane.Where(t => t.Contains(" H25") || t.StartsWith("H12@")));
            Assert.Contains($"{mark} · rings H20 @ 2.00 m", pane);
            Assert.Equal(four ? new[] { "SPIRAL H12 @100 · 3000", "SPIRAL H12 @150 · 3000", "SPIRAL H12 @100 · 3000",
                "LONGITUDINAL 12 H25 · 4500", "LONGITUDINAL 6 H25 · 4500", "RING H20 @2000 · 9000" }
                : new[] { "SPIRAL H12 @150 · 9000", $"LONGITUDINAL {bars} · 9000", "RING H20 @2000 · 9000" },
                elevation.Where(t => t.StartsWith("SPIRAL ") || t.StartsWith("LONGITUDINAL ") || t.StartsWith("RING ")));
        });

#if !DEBUG
        // #2340's Release-only word, coverage and contrast check also writes the stills.
        private static IEnumerable<string> Faults(PilesPage page, string state, string look = "clay.light", int width = 1100) =>
            (IEnumerable<string>)typeof(PilesPageTests).GetMethod("Faults", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new object[] { page, state, look, width });

        [RealBrowserTheory]
        [InlineData("clay.light")]
        [InlineData("clay.dark")]
        [InlineData("supabase.light")]
        [InlineData("supabase.dark")]
        public void Value_key_beside_Drawing(string look) => Run("01-simple-pile.xlsx", p =>
        {
            Open(p);
            p.Click("document.querySelector('.top [aria-label=\"Side pane\"]')");
            Until(() => p.Is("!!document.querySelector('.drawing svg')"));
            Assert.True(p.Is("[...document.querySelectorAll('td[data-kind=derived]')].some(c => c.textContent === 'OK' && !c.querySelector('svg'))"));
            foreach (int width in new[] { 1100, 600, 1600 })
            {
                p.Size(width, width == 600 ? 400 : 640);
                Until(() => p.Is("document.querySelector('.table-kinds').hidden") == (width == 600));
                Assert.Empty(Faults(p, "kinds", look, width));
                File.WriteAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, $"kinds-{look}-{width}.png"), p.Picture());
            }
        }, look);

        [RealBrowserFact]
        public void Last_type() => Run(Tower, p =>
        {
            Open(p);
            var faults = new List<string>();
            for (int left = 2; left >= 0; left--)
            {
                p.Click("document.querySelector('tr[data-current] .table-action button')");
                Until(() => Types(p).Rows.Count == left && p.Is($"document.querySelectorAll('tr[data-row]').length === {left}"));
                if (left == 1) faults.AddRange(Faults(p, "last"));
            }
            faults.AddRange(Faults(p, "empty"));
            Assert.True(p.Is("document.querySelector('.page').innerText.includes('No pile types yet.')"));
            Assert.Empty(faults);
        });

        [RealBrowserFact]
        public void Pitch() => Run(Tower, p =>
        {
            var r = p.Project.Edits.Current.Tables["SpiralZones"].Rows.First();
            Assert.Equal(EditStatus.Written, p.Project.Edits.Submit(new EditBatch("Round pitch")
                .Set("SpiralZones", new RowRef(r.Key, r.SheetRow), "Pitch", CellValue.FromNumber(148))).Status);
            Open(p);
            Until(() => !p.Checking);
            Assert.Contains(p.Project.Findings.Current.Findings, f => f.RuleId == "Z-07" && f.Severity == Severity.Warning);
            Assert.True(p.Is("document.querySelector('tr[data-row]').textContent.includes('4 warnings')"));
            p.Read("{const c=document.querySelector('.table-card'); c.scrollLeft=c.scrollWidth}");
            var faults = Faults(p, "checks").ToList();
            p.Click(Nav("Cage"));
            Until(() => p.Is("!!document.querySelector('.page .choice')"));
            Assert.True(p.Is("[...document.querySelectorAll('td[data-signed]')].some(c=>c.textContent==='148' && c.dataset.tip.includes('145 mm') && c.querySelector('[data-sign=warning]'))"));
            faults.AddRange(Faults(p, "pitch"));
            Assert.Empty(faults);
        });

        [RealBrowserTheory]
        [InlineData("clay.light", 1100, 640)]
        [InlineData("clay.light", 600, 400)]
        [InlineData("clay.dark", 1100, 640)]
        [InlineData("clay.dark", 600, 400)]
        [InlineData("mint.light", 1100, 640)]
        [InlineData("mint.light", 600, 400)]
        [InlineData("mint.dark", 1100, 640)]
        [InlineData("mint.dark", 600, 400)]
        public void Whole(string look, int width, int height) => Run(Tower, p =>
        {
            var faults = new List<string>();
            void See(string state) => faults.AddRange(Faults(p, state, look, width));
            Open(p);
            p.Click("document.querySelector('.top [aria-label=\"Side pane\"]')");
            Until(() => p.Is("!!document.querySelector('.drawing svg')"));
            p.Size(width, height);
            See("rest");
            Assert.Equal(width == 1100 ? "320,448,332" : "0,320,280",
                p.Read<string>("['.side','.page','.pane'].map(q=>Math.round(document.querySelector(q).getBoundingClientRect().width)).join()"));
            if (look == "clay.light" && width == 1100)
            {
                p.Read("{const c=document.querySelector('.table-card'); c.scrollLeft=c.scrollWidth}");
                Assert.True(p.Is("document.querySelector('.table-card').scrollLeft > 0"));
                See("end");
                p.Read("document.querySelector('.table-card').scrollLeft=0");
                p.Click("document.querySelector('tr[data-row] [data-at=\"1\"]')");
                p.Press("a", "Enter", "ArrowUp");
                Until(() => p.Is("!!document.querySelector('[data-at=\"1\"][data-state=refused]')"));
                See("refused");
                p.Press("1", "2", "0", "0", "Enter");
                p.Click(Add);
                See("new-row");
                p.Press("P", "4", "Enter");
                Until(() => p.Is("document.body.innerText.includes('P4 starts with P3')"));
                See("banner");
            }
            Assert.True(faults.Count == 0, string.Join(Environment.NewLine, faults));
        }, look.Replace("mint.", "supabase."));
#endif
    }
}
