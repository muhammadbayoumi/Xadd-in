using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.IO;
using mbi.gallery;
using Xunit;
using Xunit.Abstractions;
using static Gallery.Tests.PilesPage;
using static Gallery.Tests.WebRunTests;

namespace Gallery.Tests
{
    public sealed class RealBrowserTheoryAttribute : TheoryAttribute
    {
        public RealBrowserTheoryAttribute() => Skip = new RealBrowserFactAttribute().Skip;
    }

    [Collection(RealBrowserTests.Name)]
    public class PilesPageTests
    {
        private readonly ITestOutputHelper output;
        public PilesPageTests(ITestOutputHelper output) => this.output = output;

        // The developer build has an extra Platform level column. Gate 2 counts the Release walk only.
#if !DEBUG
        [RealBrowserFact]
        public void Four_piles_with_Add() => Run(Entry, page => Enter(page, true));

        [RealBrowserFact]
        public void Four_piles_in_the_new_row_line() => Run(Entry, page => Enter(page, false));

        [RealBrowserFact]
        public void Four_piles_with_Add_at_600_by_400() => Run(Entry, page => Enter(page, true, small: true));

        [RealBrowserFact]
        public void Four_piles_in_the_new_row_line_at_600_by_400() => Run(Entry, page => Enter(page, false, small: true));

        [RealBrowserFact]
        public void A_wrong_level_does_not_stop_the_entry() => Run(Entry, page => Enter(page, false, wrong: true));

        [RealBrowserFact]
        public void The_file_is_not_touched() => Run(Entry, page =>
        {
            // Run compares the bytes again after close. Check the open file too.
            var bytes = File.ReadAllBytes(page.Project.Path);
            Enter(page, true);
            Assert.Equal(bytes, File.ReadAllBytes(page.Project.Path));
        });

        private void Enter(PilesPage page, bool add, bool small = false, bool wrong = false)
        {
            if (small)
            {
                ClosePane(page);
                page.Size(600, 400);
                page.Read(@"window.inView = [];
                    window.addEventListener('keydown', e => {
                        if (e.key.length !== 1 || !e.target.matches('.table-grid')) return;
                        const cell = document.querySelector('[data-cursor]'), r = cell.getBoundingClientRect();
                        inView.push(cell.contains(document.elementFromPoint(r.x+r.width/2, r.y+r.height/2)));
                    }, true)");
            }
            Assert.Empty(page.Piles.Rows);
            Assert.Equal(8, page.Piles.Headers.Count);
            // Queue every key between mouse clicks, including the Tab into the next empty row.
            var keys = new List<string>();
            for (int i = 0; i < 4; i++)
            {
                string name = $"P-0{i + 1}", east = i % 2 == 0 ? "1000" : "1003.6", north = i < 2 ? "2000" : "2003.6";
                string cut = wrong && i == 1 ? "abc" : "-2";
                string[] fields = !add || i == 0 ? new[] { name, "P1", east, north, cut, "-11.1", "", "PC1" }
                    : i == 2 ? new[] { name, "", east, north } : new[] { name, "", east };
                int clicks = add || i == 0 ? 1 : 0;
                if (clicks == 1) page.Click(add ? "document.querySelector('[data-kind=add]')" : "document.querySelector('.table-new [data-at=\"0\"]')");
                var rowKeys = string.Join("\t", fields).Select(c => c == '\t' ? "Tab" : c.ToString()).ToList();
                rowKeys.Add(add || i == 3 ? "Enter" : "Tab");
                keys.AddRange(rowKeys);
                int characters = rowKeys.Count(key => key.Length == 1);
                int other = rowKeys.Count - characters + clicks;
                output.WriteLine($"{name}  {characters} + {other}");
                if (!wrong)
                {
                    int saving = add && i > 0 ? 1 : 0;
                    Assert.InRange(characters, 1, new[] { 24, 26, 26, 28 }[i] - saving);
                    Assert.InRange(other, 1, (i == 0 ? 10 : 8) - saving);
                }
                if (add || i == 3) { page.Press(keys.ToArray()); keys.Clear(); }
            }
            page.Paint();
            Until(() => !page.Checking);
            if (wrong)
            {
                const string refused = "document.querySelector('[data-state=refused]')";
                Assert.Equal("P-02", page.Read<string>(refused + ".closest('tr').querySelector('[data-at]').textContent"));
                Assert.Equal("abc", page.Read<string>(refused + ".textContent"));
                Assert.Equal("'Cut-off' needs a number, not the text 'abc'.", page.Read<string>(refused + ".dataset.tip"));
                page.Click(refused);
                page.Press("-", "2", "Enter");
                Until(() => page.Piles.Rows[1]["Cut-off"].Number == -2 && !page.Checking);
            }
            if (small) Assert.True(page.Is("inView.length >= 7 && inView.every(Boolean)"));
            Assert.False(page.Is("!!document.querySelector('[data-state=refused]')"));
            Assert.Equal(4, page.Piles.Rows.Count);
            Assert.Equal(4, page.Read<int>("document.querySelectorAll('.table-grid tr[data-row]').length"));
            for (int i = 0; i < 4; i++)
            {
                var row = page.Piles.Rows[i];
                Assert.Equal($"P-0{i + 1}", row["Pile"].Text);
                Assert.Equal("P1", row["Type"].Text);
                Assert.Equal(i % 2 == 0 ? 1000 : 1003.6, row["Easting"].Number);
                Assert.Equal(i < 2 ? 2000 : 2003.6, row["Northing"].Number);
                Assert.Equal(-2, row["Cut-off"].Number);
                Assert.Equal(-11.1, row["Toe"].Number);
                Assert.True(row["On key plan"].IsBlank);
                Assert.Equal("PC1", row["Cap"].Text);
            }
        }

        [RealBrowserTheory]
        [InlineData("clay.light", 1100, 640)]
        [InlineData("clay.light", 600, 400)]
        [InlineData("clay.dark", 1100, 640)]
        [InlineData("clay.dark", 600, 400)]
        [InlineData("mint.light", 1100, 640)]
        [InlineData("mint.light", 600, 400)]
        [InlineData("mint.dark", 1100, 640)]
        [InlineData("mint.dark", 600, 400)]
        public void The_page_stands_whole(string look, int width, int height) => Run(Tower, page =>
        {
            // Every state is seen before the first fault stops the test.
            var faults = new List<string>();
            void See(string state) => faults.AddRange(Faults(page, state, look, width));
            page.Size(width, height);
            OpenPlan(page);
            // As it opens. The banner that nothing is saved has no close (#2391), so it stands in every picture.
            See("banner");
            page.Click(Cell(1, 0));
            Until(() => page.Is("!!document.querySelector('.drawing .ink path')"));
            See("rest");
            string widths = page.Read<string>("['.side', '.page', '.pane'].map(q => Math.round(document.querySelector(q).getBoundingClientRect().width)).join()");
            if (widths != (width == 1100 ? "320,448,332" : "0,320,280")) faults.Add("rest: the widths are " + widths);
            string names = page.Read<string>("[...document.querySelectorAll('.drawing > svg > :not(.mark) text')].filter(t => t.getClientRects().length).map(t => t.textContent).filter(t => /^[AB]-/.test(t)).sort().join()");
            if (names != "A-01 · P1,A-02 · P1,A-03 · P2,B-01 · P2,B-02 · P3") faults.Add("rest: the plan's names are " + names);
            // To the right end of the table, where On key plan and Cap are.
            page.Read("{ const card = document.querySelector('.table-card'); card.scrollLeft = card.scrollWidth; }");
            Until(() => page.Is("document.querySelector('.table-card').scrollLeft > 0"));
            See("end");
            page.Read("document.querySelector('.table-card').scrollLeft = 0");
            if (width == 600)
            {
                ClosePane(page);
                See("pane-closed");
                page.Click("document.querySelector('.top button')");
                Until(() => page.Is("!!document.querySelector('.frame[data-over]')"));
                See("sidebar-over");
                page.Click("document.querySelector('.top button')");
                Until(() => !page.Is("!!document.querySelector('.frame[data-over]')"));
                OpenPlan(page);
            }
            else
            {
                // B-02 is the one pile with no warning, whose edge would take the eye from the bar of the current row.
                page.Click(Cell(5, 0));
                See("current");
                page.Click(Cell(1, 0));
                page.Press("Shift+ArrowDown", "Shift+ArrowDown", "Shift+ArrowRight", "Shift+ArrowRight");
                Until(() => page.Is("document.querySelectorAll('[data-picked]').length === 9"));
                See("range");
                page.Click(Cell(2, 1));
                page.Press("F4");
                Until(() => page.Is("!!document.querySelector('.list:popover-open')"));
                See("list");
                page.Press("Escape", "Escape");
                page.Click(Cell(2, 0), button: "right");
                Until(() => page.Is("!!document.querySelector('.menu:popover-open')"));
                See("row-menu");
                page.Press("Escape");
                page.Click(Tab + ".find(t=>t.textContent === 'Drawing')");
                Until(() => page.Is("document.querySelector('.pane').textContent.includes('Elevation, P1')"));
                See("drawing");
                Expand(page);
                See("expanded");
                Expand(page);
                OpenPlan(page);
                page.Click(Cell(2, 4));
                page.Press("a", "b", "c", "Enter", "ArrowUp");
                Until(() => page.Is("!!document.querySelector('[data-cursor][data-state=refused]')"));
                See("refused");
                page.Press("-", "2", ".", "5", "Enter");
                Until(() => page.Is("!document.querySelector('[data-state=refused]')"));
                page.Click("document.querySelector('.table-new [data-at=\"0\"]')");
                page.Press("C", "-", "0", "1", "Tab", "P", "1", "Tab", "5", "1", "2");
                // The checks of words do not read what stands in an open cell.
                Until(() => page.Read<string>("[0, 1].map(at => document.querySelector('[data-cursor]')?.closest('tr').querySelector(`[data-at=\"${at}\"]`)?.textContent).concat(document.querySelector('.table-editor input').value).join()") == "C-01,P1,512");
                See("new-row");
                page.Press("Escape");
                page.Click("document.querySelector('[data-kind=add]')");
                Until(() => page.Is("document.querySelectorAll('.table-grid tr[data-row]').length === 7"));
                See("added");
            }
            page.Click(Cell(1, 0));
            page.Press("Ctrl+a", "Delete");
            Until(() => page.Is("!document.querySelector('.table-grid tr[data-row]')"));
            See("empty");
            Assert.True(faults.Count == 0, string.Join(Environment.NewLine, faults));
        }, look.Replace("mint", "supabase"));

        [RealBrowserFact]
        public void The_page_stands_whole_with_five_hundred_piles() => Run(Many, page =>
        {
            var faults = new List<string>();
            foreach (int width in new[] { 1100, 600 })
            {
                page.Size(width, width == 1100 ? 640 : 400);
                OpenPlan(page);
                page.Click("document.querySelector('.table-grid tr[data-row] [data-at]')");
                page.Read("{ const card = document.querySelector('.table-card'); card.scrollTop = (card.scrollHeight - card.clientHeight) / 2; }");
                // The rows of the middle stand there, one under the other over all of the card's room.
                Until(() => page.Is(@"(() => {
                    const card = document.querySelector('.table-card'), names = [];
                    for (let y = 34 * 1.5; y < card.clientHeight - 17; y += 34) {
                        const box = card.getBoundingClientRect(), cell = document.elementFromPoint(box.left + 60, box.top + y)?.closest('tr[data-row]');
                        names.push(Number(cell?.querySelector('[data-at=""0""]').textContent.slice(2)));
                    }
                    return names.length > 1 && names[0] > 200 && names.every((name, i) => name === names[0] + i);
                })()"));
                faults.AddRange(Faults(page, "many", "clay.light", width));
            }
            Assert.True(faults.Count == 0, string.Join(Environment.NewLine, faults));
        });

        private static string Cell(int row, int at) => $"document.querySelector('[data-row=\"{row}\"] [data-at=\"{at}\"]')";

        private static void Expand(PilesPage page)
        {
            bool was = page.Is("!!document.querySelector('.frame[data-expanded]')");
            page.Click("document.querySelector('.pane [aria-label=Move]')");
            Until(() => page.Is("!!document.querySelector('.menu:popover-open')"));
            page.Click("document.querySelector('.pane [role=menuitemcheckbox]')");
            Until(() => page.Is("!!document.querySelector('.frame[data-expanded]')") != was);
        }

        // Every word on the screen: whether the window or its own box cuts it, whether another word lies on it in the plan, and
        // where it stands with its colour. The way is CHECK in docs/platform/pages/2026-12-26-web-window-frame/check.mjs.
        private const string Words = @"(() => {
            const bad = [], words = [], labels = [], all = new CSSStyleSheet(), pen = new OffscreenCanvas(1, 1).getContext('2d', { willReadFrequently: true });
            const rgba = c => { pen.clearRect(0, 0, 1, 1); pen.fillStyle = c; pen.fillRect(0, 0, 1, 1); return [...pen.getImageData(0, 0, 1, 1).data]; };
            const some = (a, b) => ({ left: Math.max(a.left, b.left), top: Math.max(a.top, b.top), right: Math.min(a.right, b.right), bottom: Math.min(a.bottom, b.bottom) });
            const past = (a, b) => a.left < b.left - 1 || a.top < b.top - 1 || a.right > b.right + 1 || a.bottom > b.bottom + 1;
            all.replaceSync('* { pointer-events: auto !important }');
            document.adoptedStyleSheets.push(all);
            const open = !!document.querySelector(':popover-open, .frame[data-over]'), text = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
            while (text.nextNode()) {
                const e = text.currentNode.parentElement, say = text.currentNode.data.trim().slice(0, 40), range = new Range();
                // A name that the plan hides has no box of its own, though checkVisibility says that it is seen.
                if (!say || !e.getClientRects().length || !e.checkVisibility({ opacityProperty: true, visibilityProperty: true }) || e.closest('.page-said, .table-status, .mark.halo')) continue;
                range.selectNodeContents(text.currentNode);
                const at = range.getBoundingClientRect(), style = getComputedStyle(e), svg = e.closest('svg');
                // What is left of the word in each box round it. A title and a name may be cut, and what scrolls is out of sight.
                let seen = at, scrolls = false, opacity = 1;
                for (let x = e; x && seen.right - seen.left >= 1 && seen.bottom - seen.top >= 1; x = x.parentElement) {
                    const own = getComputedStyle(x), box = x.getBoundingClientRect();
                    opacity *= own.opacity;
                    if (own.overflowX === 'visible') continue;
                    if (/auto|scroll/.test(own.overflowX)) scrolls = true;
                    else if (!x.matches('.cut, .fade') && past(seen, box)) bad.push('cut: ' + say);
                    // Without its scrollbars, which are no ground of a word.
                    const left = box.left + x.clientLeft, top = box.top + x.clientTop;
                    seen = some(seen, x === svg ? box : { left, top, right: left + x.clientWidth, bottom: top + x.clientHeight });
                }
                if (!svg && style.overflowX === 'visible' && e.clientWidth && e.scrollWidth > e.clientWidth + 1 && !e.closest('.table-new')) bad.push('runs out of its box: ' + say + ' ' + e.clientWidth + '/' + e.scrollWidth);
                const whole = { left: 0, top: 0, right: innerWidth, bottom: innerHeight };
                if (past(seen, whole)) bad.push('outside the window: ' + say);
                seen = some(seen, whole);
                if (seen.right - seen.left < 1 || seen.bottom - seen.top < 1) continue;
                const hit = document.elementFromPoint((seen.left + seen.right) / 2, (seen.top + seen.bottom) / 2);
                if (!hit?.contains(e) && !e.contains(hit) && !(svg && svg.contains(hit))) { if (!open && !scrolls) bad.push('covered: ' + say); continue; }
                if (svg?.closest('[data-group=plan]') && !e.closest('.mark')) {
                    for (const [other, what] of labels) if (at.left < other.right - 1 && other.left < at.right - 1 && at.top < other.bottom - 4 && other.top < at.bottom - 4) bad.push('on each other: ' + say + ' | ' + what);
                    labels.push([at, say]);
                }
                const [r, g, b, a] = rgba(svg ? style.fill : style.color);
                if (!e.closest('[aria-disabled=true], :disabled')) words.push({ say, box: [seen.left, seen.top, seen.right, seen.bottom], colour: [r, g, b], alpha: a / 255 * opacity });
            }
            document.adoptedStyleSheets.pop();
            return { bad, words, ratio: devicePixelRatio };
        })()";
        private sealed class Seen { public string[] Bad { get; set; } public Word[] Words { get; set; } public double Ratio { get; set; } }
        private sealed class Word { public string Say { get; set; } public double[] Box { get; set; } public int[] Colour { get; set; } public double Alpha { get; set; } }

        /// <summary>What does not stand whole in the page as it is now. With MBI_WRITE_PICTURES set to a folder it is kept there too.</summary>
        private static IEnumerable<string> Faults(PilesPage page, string state, string look, int width)
        {
            byte[] file = page.Picture();
            string folder = Environment.GetEnvironmentVariable("MBI_WRITE_PICTURES");
            if (!string.IsNullOrEmpty(folder)) File.WriteAllBytes(Path.Combine(Directory.CreateDirectory(folder).FullName, $"{state}-{look.Replace('.', '-')}-{width}.png"), file);
            var seen = page.Read<Seen>(Words);
            using var picture = new Bitmap(new MemoryStream(file));
            var colours = new HashSet<Color>();
            var faults = seen.Bad.ToList();
            foreach (Word word in seen.Words)
            {
                // The ground is what most of the word's box has in the picture, whatever drew it: a shade, a range, a paper.
                var box = word.Box.Select(v => (int)Math.Round(v * seen.Ratio)).ToArray();
                var ground = (from x in Enumerable.Range(box[0], Math.Max(1, box[2] - box[0])) from y in Enumerable.Range(box[1], Math.Max(1, box[3] - box[1]))
                              where x < picture.Width && y < picture.Height select picture.GetPixel(x, y)).GroupBy(c => c).OrderByDescending(g => g.Count()).First().Key;
                colours.Add(ground);
                int Over(int i, int under) => (int)Math.Round(word.Colour[i] * word.Alpha + under * (1 - word.Alpha));
                double contrast = Contrast.Ratio(Color.FromArgb(Over(0, ground.R), Over(1, ground.G), Over(2, ground.B)), ground);
                if (contrast < 4.5) faults.Add($"contrast {contrast:F2}: {word.Say} on #{ground.R:X2}{ground.G:X2}{ground.B:X2}");
            }
            Assert.True(colours.Count > 1, state + " has one ground everywhere.");
            return faults.Distinct().Select(fault => $"{state}: {fault}");
        }
#endif

        private const string PaneButton = "document.querySelector('.top [aria-label=\"Side pane\"]')";
        private const string Tab = "Array.from(document.querySelectorAll('.pane [role=tab]'))";
        private static void ClosePane(PilesPage page)
        {
            if (page.Is(Tab + ".length > 0")) page.Click(PaneButton);
            Until(() => page.Is(Tab + ".length === 0"));
        }

        private static void OpenPlan(PilesPage page)
        {
            if (page.Is(Tab + ".length === 0")) page.Click(PaneButton);
            Until(() => page.Is(Tab + ".some(t=>t.textContent === 'Drawing')"));
            page.Click(Tab + ".find(t=>t.textContent === 'Drawing')");
            const string plan = "document.querySelector('.drawing-jumps [value=plan]')";
            Until(() => page.Is("!!" + plan));
            const string dropdown = "document.querySelector('.drawing-jumps .dropdown')";
            if (page.Is(dropdown + ".hidden")) page.Click(plan);
            else
            {
                page.Click(dropdown);
                const string option = "document.querySelector('.drawing-jumps .list:popover-open [role=option]')";
                Until(() => page.Is(option + "?.textContent === 'Plan'"));
                page.Click(option);
                Until(() => page.Is("!" + option));
            }
            Until(() => page.Is(plan + ".ariaChecked === 'true' && !!document.querySelector('[data-group=plan] path[data-entity]')"));
        }

        [RealBrowserTheory]
        [InlineData("clay.light")]
        [InlineData("supabase.light")]
        public void Shrinking_keeps_the_first_type_in_sight(string look) => Run(Tower, page =>
        {
            page.Click("[...document.querySelectorAll('.nav-row')].find(e => e.querySelector('.fade')?.textContent === 'Pile types')");
            Until(() => page.Is("document.querySelector('.page').textContent.includes('Diameter')"));
            if (page.Is(Tab + ".length === 0")) page.Click(PaneButton);
            Until(() => page.Is(Tab + ".some(t=>t.textContent === 'Drawing')"));
            page.Click(Tab + ".find(t=>t.textContent === 'Drawing')");
            Until(() => page.Is("document.querySelector('.pane').textContent.includes('Elevation, P1')"));
            const string visible = @"(() => {
                const cell = document.querySelector('.table-grid [data-cursor]'), card = cell.closest('.table-card');
                const row = cell.closest('tr'), r = row.getBoundingClientRect();
                return row.querySelector('[data-at]').textContent === 'P1' &&
                    r.top >= card.querySelector('th').getBoundingClientRect().bottom - 1 &&
                    r.bottom <= card.getBoundingClientRect().top + card.clientTop + card.clientHeight + 1;
            })()";
            Assert.True(page.Is(visible));
            page.Size(600, 400);
            Assert.True(page.Is(visible));
        }, look);

        [RealBrowserFact]
        public void The_drawing_follows() => Run(Tower, page =>
        {
            // The plan follows the cursor, and a pick from Pile types opens the row without moving the plan.
            OpenPlan(page);
            page.Click("document.querySelector('tr[data-row] [data-at]')");
            page.Press("ArrowDown", "ArrowDown");
            const string ring = "document.querySelector('.drawing path[data-entity=\"row:Piles/A-03\"]')";
            Until(() => page.Is($"[...document.querySelectorAll('.ink path')].some(p => p.getAttribute('d') === {ring}.getAttribute('d'))"));
            page.Click(Tab + ".find(t=>t.textContent === 'Drawing')");
            Until(() => page.Is("document.querySelector('.pane').textContent.includes('Elevation, P2')"));
            OpenPlan(page);
            page.Click("document.querySelector('.drawing path[data-entity=\"row:Piles/A-01\"]')", edge: true);
            Until(() => page.Is("document.querySelector('[data-cursor]').closest('tr').querySelector('[data-at]').textContent === 'A-01'"));
            page.Click("[...document.querySelectorAll('.nav-row')].find(e => e.querySelector('.fade')?.textContent === 'Pile types')");
            Until(() => page.Is("document.querySelector('.page').textContent.includes('Diameter')"));
            OpenPlan(page);
            Assert.True(page.Is("document.querySelector('.drawing-first').textContent.includes('Elevation, P1')"));
            const string top = "document.querySelector('.drawings').scrollTop";
            page.Read(top + " = 12");
            page.Paint();
            Assert.Equal(12, page.Read<int>(top));
            page.Click(ring, edge: true);
            Until(() => page.Is("document.querySelector('.page').textContent.includes('Easting') && " +
                "document.querySelector('[data-cursor]')?.closest('tr').querySelector('[data-at]').textContent === 'A-03'"));
            Until(() => page.Is("document.querySelector('.drawing-first').textContent.includes('Elevation, P2')"));
            Assert.Equal(12, page.Read<int>(top));
        });

        [RealBrowserFact]
        public void Five_hundred_piles_answer_in_time() => Run(Many, page =>
        {
            Assert.Equal(500, page.Piles.Rows.Count);
            Assert.Equal("P-001", page.Piles.Rows.First()["Pile"].Text);
            Assert.Equal("P-500", page.Piles.Rows.Last()["Pile"].Text);
            Assert.Equal(50, page.Piles.Rows.Count(r => r["Toe"].IsBlank));
            string[] keys = { "Ctrl+Home", "ArrowDown", "ArrowDown", "ArrowDown", "ArrowDown", "ArrowDown",
                "ArrowRight", "ArrowRight", "ArrowRight", "PageDown", "PageDown", "PageDown", "Ctrl+End",
                "PageUp", "PageUp", "PageUp", "Shift+ArrowDown", "Shift+ArrowDown", "End", "Home",
                "2", "5", "Enter", "F2", "ArrowLeft", "Escape", "7", "Tab" };
            // speed.js uses the page's clock. Wait for the message after paint before sending the next key.
            const string measure = @"window.elapsed = null;
                window.addEventListener('keydown', e => {
                    const inTable = e.target.matches('.table-grid, .table-editor input');
                    requestAnimationFrame(() => {
                        const {port1, port2} = new MessageChannel();
                        port1.onmessage = () => {
                            port1.close();
                            window.elapsed = inTable ? performance.now() - e.timeStamp : -1;
                        };
                        port2.postMessage(null);
                    });
                }, {capture:true, once:true})";
            double[] Best()
            {
                var best = Enumerable.Repeat(double.PositiveInfinity, keys.Length).ToArray();
                for (int round = 0; round < 3; round++)
                {
                    // Another value each round: one typed over itself changes nothing, so no check and no plan would share the time.
                    int east = 0;
                    var now = (string[])keys.Clone();
                    now[21] = (5 + round).ToString();
                    now[26] = (7 + round).ToString();
                    for (int i = 0; i < keys.Length; i++)
                    {
                        if (i == 20)
                        {
                            // From Home, reveal Easting even when it is outside the width beside Plan.
                            page.Press("ArrowRight", "ArrowRight");
                            Assert.True(page.Is("document.querySelector('[data-cursor]').dataset.at === '2'"));
                            east = page.Read<int>("+document.querySelector('[data-cursor]').closest('tr').dataset.row") - 1;
                        }
                        page.Read(measure);
                        page.Press(now[i]);
                        Until(() => page.Is("window.elapsed !== null"));
                        var ms = page.Read<double>("window.elapsed");
                        Assert.True(ms >= 0, $"{now[i]} missed the table");
                        best[i] = Math.Min(best[i], ms);
                    }
                    Assert.Equal(25 + round, page.Piles.Rows[east]["Easting"].Number);
                    Assert.Equal(7 + round, page.Piles.Rows[east + 1]["Easting"].Number);
                }
                return best;
            }

            OpenPlan(page);
            page.Click("document.querySelector('tr[data-row] [data-at]')");
            var plan = Best();
            ClosePane(page);
            page.Click("document.querySelector('[data-cursor]')");
            var closed = Best();
            for (int i = 0; i < keys.Length; i++) output.WriteLine($"{i + 1} {keys[i]} {plan[i]:F1} {closed[i]:F1}");
            Assert.All(plan.Concat(closed), ms => Assert.True(ms < 50, $"{ms} ms"));
        });

        // Above, no key is sent while the page is at work. Here one falls on the plan as it is drawn again, and the worst of them
        // says how long that held the page.
        [RealBrowserFact]
        public void Keys_pressed_while_the_plan_is_drawn_again_answer_in_time() => Run(Many, page =>
        {
            OpenPlan(page);
            page.Click("document.querySelector('tr[data-row] [data-at]')");
            page.Press("ArrowRight", "ArrowRight");
            Assert.True(page.Is("document.querySelector('[data-cursor]').dataset.at === '2'"));
            page.Read(@"window.late = [];
                window.addEventListener('keydown', e => requestAnimationFrame(() => {
                    const {port1, port2} = new MessageChannel();
                    port1.onmessage = () => { port1.close(); late.push(performance.now() - e.timeStamp); };
                    port2.postMessage(null);
                }), true)");
            double Worst(int row, string east)
            {
                string place = $"document.querySelector('.drawing path[data-entity=\"row:Piles/P-{row:000}\"]').getAttribute('d')", before = page.Read(place);
                page.Press(east.Select(c => c.ToString()).Append("Enter").ToArray());
                var clock = Stopwatch.StartNew();
                for (int i = 0; i % 2 == 1 || clock.ElapsedMilliseconds < 700; i++) page.Press(i % 2 == 0 ? "ArrowRight" : "ArrowLeft");
                Assert.NotEqual(before, page.Read(place)); // Drawn before the last key.
                page.Paint();
                Until(() => !page.Checking);
                double worst = page.Read<double[]>("late.splice(0)").Max();
                output.WriteLine($"{east} {worst:F1}");
                return worst;
            }

            // Another program slows one edit now and then, and a slow plan each of the three. The first three each lie outside all the
            // others, so the paper and every place on it are new. The next three move their own piles alone.
            foreach (var (first, edits) in new[] { (1, new[] { "21", "20", "19" }), (4, new[] { "30", "31", "32" }) })
            {
                double ms = edits.Select((east, i) => Worst(first + i, east)).Min();
                Assert.True(ms < 50, $"{ms} ms");
            }
        });

        [RealBrowserFact]
        public void Nothing_is_logged() => Run(Many, page =>
        {
            for (int round = 0; round < 3; round++)
            {
                page.Size(600, 400);
                page.Size(1100, 640);
            }
        });
    }
}
