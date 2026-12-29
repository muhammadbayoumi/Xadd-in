using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using mbi.platform.editing;
using Xunit;
using Xunit.Abstractions;
using static Gallery.Tests.PilesPage;
using static Gallery.Tests.WebRunTests;

namespace Gallery.Tests
{
    [Collection(RealBrowserTests.Name)]
    public class SchedulePageTests
    {
        private readonly ITestOutputHelper output;
        public SchedulePageTests(ITestOutputHelper output) => this.output = output;
        private const string Warning = "document.querySelector('.banner-actions button')";
        private const string Calculate = "document.querySelector('button.status-item[data-tip^=Calculate]')";
        private const string Current = "document.querySelector('.status').textContent.includes('Bar schedule calculated')";

        [RealBrowserFact]
        public void Keys() => Run(null, p =>
        {
            void Reach(string target)
            {
                for (int i = 0; i < 40; i++)
                {
                    if (p.Is($"document.activeElement==={target}")) return;
                    p.Press("Tab");
                }
                Assert.Fail("Tab did not reach " + target + " from " + p.Read("document.activeElement.className"));
            }
            void Go(string name)
            {
                Reach(Nav(name));
                p.Press("Enter");
                p.Paint();
            }
            Go("Pile types");
            Reach("document.querySelector('[data-kind=add]')");
            p.Press("Enter");
            p.Paint();
            p.Press("P", "1", "Tab", "1", "2", "0", "0", "Tab", "Tab", "9", "0", "0", "0", "Tab", "4", "Enter");
            p.Paint();
            Assert.Single(p.Project.Edits.Current.Tables["PileTypes"].Rows);
            Go("Cage");
            int at = 0;
            foreach (var values in new[] { "9000 12 25", "9000 12 150", "9000 20 2000" })
            {
                Reach($"document.querySelectorAll('.page [data-kind=add]')[{at++}]");
                p.Press("Enter");
                p.Paint();
                p.Press(values.Select(c => c == ' ' ? "Tab" : c.ToString()).Concat(new[] { "Enter" }).ToArray());
                p.Paint();
            }
            foreach (string id in new[] { "LongitudinalZones", "SpiralZones", "RingZones" })
                Assert.Equal(9000, Assert.Single(p.Project.Edits.Current.Tables[id].Rows)["Length"].Number);
            Reach(Calculate);
            p.Press("Enter");
            Until(() => p.Is(Current));
            Go("Bar schedule");
            Assert.Contains("P1-04", p.Read("document.querySelector('.page').textContent"));
            var before = p.Read("document.querySelector('.page table').textContent");
            Go("Pile types");
            Reach("document.querySelector('.page .table-grid')");
            p.Press("Ctrl+Home", "ArrowRight", "1", "3", "0", "0", "Enter");
            p.Paint();
            Go("Bar schedule");
            Reach(Warning);
            Assert.Equal(before, p.Read("document.querySelector('.page table').textContent"));
            p.Press("Enter");
            Until(() => p.Is(Current));
            Assert.NotEqual(before, p.Read("document.querySelector('.page table').textContent"));
            p.Press("Ctrl+z");
            Until(() => p.Project.Edits.Current.Tables["PileTypes"].Rows[0]["Diameter"].Number == 1200);
            Until(() => p.Is("!!" + Calculate));
        });

        private static void Change(PilesPage p, string table, string column, int value)
        {
            var row = p.Project.Edits.Current.Tables[table].Rows.First();
            Assert.Equal(EditStatus.Written, p.Project.Edits.Submit(new EditBatch("Change " + column)
                .Set(table, new RowRef(row.Key, row.SheetRow), column, CellValue.FromNumber(value))).Status);
        }

        [RealBrowserFact]
        public void Six_hundred_marks() => Run("21-pairs-change-size.xlsx", p =>
        {
            var batch = new EditBatch("Repeat case 21");
            foreach (var id in new[] { "PileTypes", "LongitudinalZones", "SpiralZones", "RingZones" })
            {
                var t = p.Project.Edits.Current.Tables[id];
                for (int i = 2; i <= 60; i++)
                    foreach (var r in t.Rows)
                        batch.InsertRow(id, t.BodyRowCount, t.Headers.ToDictionary(h => h,
                            h => h == "Type" ? CellValue.FromText("TP" + i) : h == "Pile count" ? CellValue.FromNumber(3) : r[h]));
            }
            Assert.Equal(EditStatus.Written, p.Project.Edits.Submit(batch).Status);
            Until(() => !p.Checking && p.Is("!!" + Calculate));
            p.Click(Calculate);
            Until(() => p.Is(Current));
            var samples = new List<double>();
            for (int i = 1; i <= 3; i++)
            {
                p.Click(Nav("Pile types"));
                Until(() => p.Is("document.querySelector('.page table')?.textContent.includes('Diameter')"));
                var watch = Stopwatch.StartNew();
                Open(p);
                p.Paint();
                samples.Add(watch.Elapsed.TotalMilliseconds);
                var before = p.Read("document.querySelector('.page table').textContent");
                Change(p, "PileTypes", "Diameter", 1000 + 10 * i);
                Until(() => !p.Checking && p.Is("!!" + Warning));
                watch.Restart();
                p.Click(Warning);
                Until(() => p.Is(Current) && p.Read("document.querySelector('.page table').textContent") != before);
                p.Paint();
                samples.Add(watch.Elapsed.TotalMilliseconds);
                output.WriteLine($"Open {samples[samples.Count-2]:F1} ms, Calculate {samples.Last():F1} ms");
                var rows = p.Project.Results.Sheets.Sheets.Single().Blocks[1].Table.Rows;
                Assert.Equal(600, rows.Count);
                Assert.All(rows.GroupBy(r => r[0].Text), g => Assert.Equal(10, g.Count()));
            }
            Assert.All(samples, ms => Assert.True(ms < 1000, $"{ms} ms"));
        });

        [RealBrowserTheory]
        [InlineData("clay.light")]
        [InlineData("clay.dark")]
        [InlineData("mint.light")]
        [InlineData("mint.dark")]
        public void Pictures(string look)
        {
            void See(PilesPage p, string state)
            {
                foreach (int w in new[] { 1100, 600 })
                {
                    p.Size(w, w == 600 ? 400 : 640);
                    p.Read($"document.querySelector('.page .tables')?.scrollTo(0,{(state == "mass" ? 100000 : 0)})");
                    var png = p.Picture();
                    if (state == "rest" || state == "edit")
                        output.WriteLine($"{state} {w} card client height, header height, row height: " +
                            p.Read(@"(() => {const c=document.querySelector('.page .table-card');
                                return [c.clientHeight,c.querySelector('th').offsetHeight,c.querySelector('td[data-at]')?.offsetHeight]})()"));
                    var folder = Environment.GetEnvironmentVariable("MBI_WRITE_PICTURES");
                    if (!string.IsNullOrEmpty(folder))
                        File.WriteAllBytes(Path.Combine(Directory.CreateDirectory(folder).FullName, $"{state}-{look.Replace('.', '-')}-{w}.png"), png);
                }
                p.Size(1100, 640);
            }
            var theme = look.Replace("mint.", "supabase.");
            Run(null, p =>
            {
                p.Click(Nav("Bar schedule"));
                Until(() => p.Is("document.body.innerText.includes('No bar schedule yet.')"));
                See(p, "start");
            }, theme);
            Run("18-all-in-metres.xlsx", p => { Open(p); See(p, "partial"); }, theme);
            Run("01-simple-pile.xlsx", p =>
            {
                Open(p);
                See(p, "rest");
                See(p, "mass");
                Change(p, "LongitudinalZones", "Count", 10);
                Until(() => p.Is("!!" + Warning));
                See(p, "edit");
            }, theme);
        }

        private static string Nav(string name) => $"[...document.querySelectorAll('.nav-row')].find(b=>b.querySelector('.fade')?.textContent==='{name}')";
        private static void Open(PilesPage p)
        {
            p.Click(Nav("Bar schedule"));
            Until(() => p.Is("document.querySelectorAll('.page .table-grid').length===3"));
        }

        [RealBrowserTheory]
        [InlineData("01-simple-pile", 4, "2800.0")]
        [InlineData("11-four-sections", 8, "2615.7")]
        [InlineData("12-three-types", 12, "6554.4")]
        [InlineData("16-bundled-bars", 8, "20539.0")]
        [InlineData("18-all-in-metres", 1, "189.6")]
        [InlineData("21-pairs-change-size", 10, "22208.5")]
        public void Figures(string name, int marks, string kg) => Run(name + ".xlsx", p =>
        {
            Open(p);
            var blocks = p.Project.Results.Sheets.Sheets.Single().Blocks;
            Assert.Equal(marks, blocks[1].Table.Rows.Count);
            Assert.Equal(name.StartsWith("18") ? "Total written" : "Total", blocks[2].Table.TotalRow[0].Text);
            Assert.Equal(kg, blocks[2].Table.TotalRow[1].Number.ToString("0.0", CultureInfo.InvariantCulture));
            if (name.StartsWith("16")) Assert.Contains(blocks[0].Lines, s => s.StartsWith("TP1 has bundled main bars:"));
            var expected = new List<string>();
            foreach (var block in blocks)
            {
                expected.Add(block.Title);
                expected.AddRange(block.Lines);
                var table = block.Table;
                if (table == null) continue;
                expected.AddRange(table.Columns.Select(c => c.Header));
                foreach (var row in Rows(table))
                    expected.AddRange(row.Select((v, i) => Text(v, table.Columns[i].NumberFormat)));
            }
            Assert.Equal(expected, p.Read<string[]>(@"[...document.querySelectorAll('.page .table-caption,.page .table-lines li,.page th,.page td[data-at]')].map(c=>(c.matches('.table-caption')?c.firstChild:c).textContent)"));
        });

        private static IEnumerable<IReadOnlyList<CellValue>> Rows(ResultTable table) =>
            table.TotalRow == null ? table.Rows : table.Rows.Concat(new[] { table.TotalRow });

        private static string Text(CellValue v, string format) => v.Kind == CellKind.Number
            ? v.Number.ToString(format, CultureInfo.InvariantCulture) : v.Text ?? "";

        // The table as the page copies it whole: a line for each row and the total, a tab between the cells, and no line of headers.
        private static string Text(ResultTable table) =>
            string.Concat(Rows(table).Select(r => string.Join("\t", r.Select(v => Text(v, "G15"))) + "\r\n"));

        // What Ctrl+C puts on a clipboard of the test's own, from the grid that has the focus. Only synthetic events, with a private
        // data store: never a native Copy command.
        private static string CopiedByKeys(PilesPage p) => p.Read<string>(@"(() => {
            const grid=document.activeElement, clipboardData=new DataTransfer();
            grid.addEventListener('keydown', e=>{
                e.preventDefault();
                e.stopImmediatePropagation();
                grid.dispatchEvent(new ClipboardEvent('copy',{clipboardData,cancelable:true,bubbles:true}));
            },{capture:true,once:true});
            grid.dispatchEvent(new KeyboardEvent('keydown',{key:'c',ctrlKey:true,cancelable:true,bubbles:true}));
            return clipboardData.getData('text/plain');
        })()");

        [RealBrowserFact]
        public void Copy() => Run("01-simple-pile.xlsx", p =>
        {
            Open(p);
            int i = 0;
            foreach (var table in p.Project.Results.Sheets.Sheets.Single().Tables)
            {
                p.Read($"document.querySelectorAll('.page .table-grid')[{i++}].focus()");
                p.Press("Ctrl+a");
                var text = CopiedByKeys(p);
                Assert.Equal(Text(table), text);
                if (i == 1)
                {
                    Assert.Equal("3.86", p.Read<string>("document.querySelectorAll('.page tr[data-row]')[1].querySelector('[data-at=\"10\"]').textContent"));
                    Assert.Equal("3.86160533212149", text.Split('\n')[1].Split('\t')[10]);
                }
            }
        });

        // ---- The Copy button over the bar bending schedule (#2904) ----

        // A stand-in for the browser's clipboard, which the page asks for at each press: what it was asked to put there, and whether
        // it refuses as a browser can. With it no test reads, empties or fills the user's clipboard.
        private const string Clipboard = @"(() => {
            window.copied = null;
            window.refuseCopy = false;
            const standIn = { writeText: text => {
                window.copied = text;
                return window.refuseCopy ? Promise.reject(new DOMException('Document is not focused.', 'NotAllowedError')) : Promise.resolve();
            } };
            Object.defineProperty(navigator, 'clipboard', { configurable: true, get: () => standIn });
            return navigator.clipboard === standIn;
        })()";

        private const string Button = "document.querySelector('.page .tables button')";
        private const string Caption = Button + ".closest('.table-caption')";
        private const string Line = "[...document.querySelectorAll('.page-room .banner')].find(b => b.textContent.includes('was not copied'))";

        // 1. The page's one button (5), in the heading of the first table, and a secondary one; what it reads and what a screen reader hears.
        private const string Alone = "document.querySelectorAll('.page .tables button').length === 1 && !document.querySelector('.page .tables button').hasAttribute('data-kind')" +
            " && " + Button + " === document.querySelectorAll('.page .table-grid')[0].closest('.table').querySelector('.table-caption button')" +
            " && " + Caption + ".firstChild.data === 'Bar bending schedule'";

        private const string Words = "[" + Button + ".classList.value, " + Button + ".textContent, " + Button + ".getAttribute('aria-label')]";

        // How high the button is, how far its end is from the end of its row, how far the heading ends before it, and its room above and below.
        private const string Place = @"(() => {
            const b = document.querySelector('.page .tables button').getBoundingClientRect(), row = document.querySelector('.page .tables button').closest('.table-caption').getBoundingClientRect();
            const heading = document.createRange();
            heading.selectNodeContents(document.querySelector('.page .tables button').closest('.table-caption').firstChild);
            const t = heading.getBoundingClientRect();
            return [b.height, row.right - b.right, b.left - t.right, b.top - row.top, row.bottom - b.bottom];
        })()";

        // What the button reads, what it is called, what the table's own status says, and how many other live regions and banners have words.
        private const string Said = "[" + Button + ".textContent, " + Button + ".getAttribute('aria-label'), " + Button +
            ".closest('.table').querySelector('.table-status').textContent, String(document.querySelectorAll('.page-said p').length)," +
            " String([...document.querySelectorAll('.page-room .banner')].filter(b => !b.textContent.includes('This is a copy of')).length)]";

        // The computed styles in which the Copy button and the window's own secondary button, a banner's, differ.
        private const string Differs = @"(() => {
            const mine = getComputedStyle(document.querySelector('.page .tables button')), other = getComputedStyle(document.querySelector('.banner-actions button'));
            return ['height', 'paddingLeft', 'borderTopWidth', 'borderTopStyle', 'borderTopColor', 'borderTopLeftRadius', 'backgroundColor', 'color', 'fontSize', 'fontWeight']
                .filter(k => mine[k] !== other[k]).map(k => k + ': ' + mine[k] + ' against ' + other[k]);
        })()";

        // Where the first table stands: its cursor, its selection, and how far its card and the page are scrolled.
        private const string State = @"(() => {
            const table = document.querySelectorAll('.page .table-grid')[0].closest('.table'), card = table.querySelector('.table-card'), cursor = table.querySelector('[data-cursor]');
            return [table.querySelector('.table-grid').getAttribute('aria-activedescendant'), cursor ? cursor.closest('tr').dataset.row + ':' + cursor.dataset.at : '',
                [...table.querySelectorAll('[data-picked]')].map(cell => cell.closest('tr').dataset.row + ':' + cell.dataset.at).join(),
                String(card.scrollTop), String(card.scrollLeft), String(document.querySelector('.page .tables').scrollTop)];
        })()";

        // The stand-in goes into the page as it is, and into every page that takes its place, as one does when its browser ends.
        private static void StandIn(PilesPage p)
        {
            Assert.True(p.Is(Clipboard));
            var every = Core(p.Window).AddScriptToExecuteOnDocumentCreatedAsync(Clipboard);
            Until(() => every.IsCompleted);
            every.GetAwaiter().GetResult();
        }

        private static void Stands(PilesPage p)
        {
            Assert.True(p.Is(Alone));
            Assert.Equal(new[] { "button", "Copy", "Copy Bar bending schedule" }, p.Read<string[]>(Words));
            var place = p.Read<double[]>(Place);
            Assert.Equal(new[] { 30d, 0d }, place.Take(2).Select(v => Math.Round(v, 2)));
            Assert.True(place.Skip(2).All(room => room >= 0), string.Join(" ", place));
        }

        private static string Copied(PilesPage p) => p.Read<string>("window.copied");

        private static void Reach(PilesPage p, string target)
        {
            for (int i = 0; i < 60; i++)
            {
                if (p.Is($"document.activeElement==={target}")) return;
                p.Press("Tab");
            }
            Assert.Fail("Tab did not reach the Copy button from " + p.Read("document.activeElement.className"));
        }

        [RealBrowserFact]
        public void Copy_button() => Run("01-simple-pile.xlsx", p =>
        {
            Open(p);
            StandIn(p);
            string text = Text(p.Project.Results.Sheets.Sheets.Single().Blocks[1].Table);

            // 1. At the right end of the heading, as a secondary button, and what a screen reader hears. 5. The other tables have no button.
            foreach (int w in new[] { 1100, 600 })
            {
                p.Size(w, w == 600 ? 400 : 640);
                Stands(p);
            }
            p.Size(1100, 640);
            p.Read(Button + ".scrollIntoView({block: 'center'})");

            // 3. Two cells selected: they, the scrolls and the cursor stay as they are, and the keyboard stays on the button.
            p.Click("document.querySelectorAll('.page .table-grid')[0].querySelector('tr[data-row=\"2\"] [data-at=\"2\"]')");
            p.Press("Shift+ArrowDown");
            Assert.Equal(2, p.Read<int>("document.querySelectorAll('.page .table-grid')[0].querySelectorAll('[data-picked]').length"));
            var before = p.Read<string[]>(State);
            var watch = Stopwatch.StartNew();
            p.Click(Button);
            Until(() => Copied(p) == text);
            // 2. Every row of that table whatever is selected, and no line of headers: what Ctrl+A and then Ctrl+C give (5).
            Assert.Equal(before, p.Read<string[]>(State));
            Assert.True(p.Is($"document.activeElement === {Button}"));

            // 4. The button reads Copied for two seconds, and a screen reader is told once: by the table's status alone.
            Assert.Equal(new[] { "Copied", "Copied", "Copied", "0", "0" }, p.Read<string[]>(Said));
            Until(() => p.Is(Button + ".textContent === 'Copy'"));
            long ms = watch.ElapsedMilliseconds;
            Assert.True(ms >= 1900 && ms < 20000, ms + " ms");
            Assert.Equal(new[] { "button", "Copy", "Copy Bar bending schedule" }, p.Read<string[]>(Words));

            // 5. The keys work as they did, and give the same text.
            p.Read("document.querySelectorAll('.page .table-grid')[0].focus()");
            p.Press("Ctrl+a");
            Assert.Equal(text, CopiedByKeys(p));

            // Keyboard alone: Tab reaches the button, and Enter and Space each copy, with every cell selected.
            p.Read("document.querySelector('.top button').focus()");
            Reach(p, Button);
            foreach (string key in new[] { "Enter", " " })
            {
                p.Read("window.copied = null");
                p.Press(key);
                Until(() => Copied(p) == text);
                Assert.True(p.Is($"document.activeElement === {Button} && {Button}.textContent === 'Copied'"));
            }

            // 4. Where the browser refuses, the button stays Copy and the page's line says so.
            Until(() => p.Is(Button + ".textContent === 'Copy'"));
            p.Read("window.refuseCopy = true");
            p.Press("Enter");
            Until(() => p.Is("!!" + Line));
            Assert.Equal("The table was not copied. Select it, then press Ctrl+C.", p.Read<string>(Line + ".querySelector('p').textContent"));
            Assert.True(p.Is($"document.activeElement === {Button} && {Button}.textContent === 'Copy'"));
            p.Click(Line + ".querySelector('button')");
            Until(() => p.Is("!" + Line));
            p.Read("window.refuseCopy = false");

            // 6. An old schedule is copied as it stands, under the banner that says it is old. The line's close took the keys to the table.
            Change(p, "LongitudinalZones", "Count", 10);
            Until(() => !p.Checking && p.Is("!!" + Warning));
            p.Read("window.copied = null");
            p.Read(Button + ".focus()");
            p.Press("Enter");
            Until(() => Copied(p) == text);
            Assert.True(p.Is("!!" + Warning));

            // 1. The same look as the window's own secondary button, the banner's Calculate. The picture takes the pointer off both.
            p.Picture();
            Assert.Empty(p.Read<string[]>(Differs));
        });

        // 2. Rows the page has not drawn, and rows scrolled out of sight, are copied too (case 21's type, three times over: thirty marks).
        [RealBrowserFact]
        public void Copy_button_takes_what_is_out_of_sight() => Run("21-pairs-change-size.xlsx", p =>
        {
            var batch = new EditBatch("Repeat case 21");
            foreach (var id in new[] { "PileTypes", "LongitudinalZones", "SpiralZones", "RingZones" })
            {
                var t = p.Project.Edits.Current.Tables[id];
                for (int i = 2; i <= 3; i++)
                    foreach (var r in t.Rows)
                        batch.InsertRow(id, t.BodyRowCount, t.Headers.ToDictionary(h => h,
                            h => h == "Type" ? CellValue.FromText("TP" + i) : h == "Pile count" ? CellValue.FromNumber(3) : r[h]));
            }
            Assert.Equal(EditStatus.Written, p.Project.Edits.Submit(batch).Status);
            Until(() => !p.Checking && p.Is("!!" + Calculate));
            p.Click(Calculate);
            Until(() => p.Is(Current));
            Open(p);
            StandIn(p);
            string text = Text(p.Project.Results.Sheets.Sheets.Single().Blocks[1].Table);
            Assert.Equal(31, text.Split('\n').Length);
            Stands(p);

            // The page has drawn some of the rows, and is scrolled past the first of them.
            const string card = "document.querySelectorAll('.page .table-grid')[0].closest('.table-card')";
            p.Read(card + ".scrollTop = " + card + ".scrollHeight");
            p.Paint();
            int drawn = p.Read<int>("document.querySelectorAll('.page .table-grid')[0].querySelectorAll('tr[data-row]').length");
            Assert.True(drawn > 0 && drawn < 30, drawn + " rows drawn");
            string first = card + ".querySelector('tr[data-row]').getBoundingClientRect().bottom";
            string under = card + ".querySelector('th').getBoundingClientRect().bottom";
            Assert.True(p.Is(card + ".scrollTop > 0 && " + first + " < " + under));
            var before = p.Read<string[]>(State);
            p.Read(Button + ".click()");
            Until(() => Copied(p) == text);
            Assert.Equal(before, p.Read<string[]>(State));
        });

        // A picture of the button as it reads Copy and as it reads Copied, in the four looks, at 1100 and 600. The two seconds of Copied
        // are a minute here, so that a picture finds those words.
        [RealBrowserTheory]
        [InlineData("clay.light")]
        [InlineData("clay.dark")]
        [InlineData("mint.light")]
        [InlineData("mint.dark")]
        public void Copy_button_pictures(string look) => Run("01-simple-pile.xlsx", p =>
        {
            Open(p);
            StandIn(p);
            var widths = new[] { 1100, 600 };
            foreach (int w in widths)
            {
                p.Size(w, w == 600 ? 400 : 640);
                p.Read(Caption + ".scrollIntoView({block: 'start'})");
                Stands(p);
                Keep("copy", look, w, p.Picture());
            }
            p.Read("window.setTimeout = ((wait) => (run, ms, ...rest) => wait(run, ms === 2000 ? 60000 : ms, ...rest))(window.setTimeout.bind(window))");
            p.Read(Button + ".click()");
            Assert.Equal(new[] { "Copied", "Copied" }, p.Read<string[]>(Words).Skip(1));
            foreach (int w in widths)
            {
                p.Size(w, w == 600 ? 400 : 640);
                p.Read(Caption + ".scrollIntoView({block: 'start'})");
                Keep("copied", look, w, p.Picture());
            }
        }, look.Replace("mint.", "supabase."));

        // In the test project's bin folder, or where MBI_WRITE_PICTURES says.
        private static void Keep(string state, string look, int width, byte[] picture)
        {
            string folder = Environment.GetEnvironmentVariable("MBI_WRITE_PICTURES") ?? AppContext.BaseDirectory;
            string file = Path.Combine(Directory.CreateDirectory(folder).FullName, $"copy-{state}-{look.Replace('.', '-')}-{width}.png");
            File.WriteAllBytes(file, picture);
        }
    }
}
