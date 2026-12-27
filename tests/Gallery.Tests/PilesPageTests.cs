using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.IO;
using Xunit;
using Xunit.Abstractions;
using static Gallery.Tests.PilesPage;
using static Gallery.Tests.WebRunTests;

namespace Gallery.Tests
{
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
            Until(() => page.Is(Tab + ".some(t=>t.textContent === 'Plan')"));
            page.Click(Tab + ".find(t=>t.textContent === 'Plan')");
            Until(() => page.Is("document.querySelector('.pane [aria-selected=true]')?.textContent === 'Plan' && !!document.querySelector('.drawing path[data-entity]')"));
        }

        [RealBrowserFact]
        public void The_drawing_follows() => Run(Tower, page =>
        {
            // The plan is open already: it follows a move of the cursor, not its own opening.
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
