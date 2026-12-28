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
        [InlineData("16-bundled-bars", 8, "20569.9")]
        [InlineData("18-all-in-metres", 1, "189.6")]
        [InlineData("21-pairs-change-size", 10, "22239.4")]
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
            Assert.Equal(expected, p.Read<string[]>(@"[...document.querySelectorAll('.page .table-caption,.page .table-lines li,.page th,.page td[data-at]')].map(c=>c.textContent)"));
        });

        private static IEnumerable<IReadOnlyList<CellValue>> Rows(ResultTable table) =>
            table.TotalRow == null ? table.Rows : table.Rows.Concat(new[] { table.TotalRow });

        private static string Text(CellValue v, string format) => v.Kind == CellKind.Number
            ? v.Number.ToString(format, CultureInfo.InvariantCulture) : v.Text ?? "";

        [RealBrowserFact]
        public void Copy() => Run("01-simple-pile.xlsx", p =>
        {
            Open(p);
            int i = 0;
            foreach (var table in p.Project.Results.Sheets.Sheets.Single().Tables)
            {
                p.Read($"document.querySelectorAll('.page .table-grid')[{i++}].focus()");
                p.Press("Ctrl+a");
                // Only synthetic events, with a private data store. Never issue a native Copy command.
                var text = p.Read<string>(@"(() => {
                    const grid=document.activeElement, clipboardData=new DataTransfer();
                    grid.addEventListener('keydown', e=>{
                        e.preventDefault();
                        e.stopImmediatePropagation();
                        grid.dispatchEvent(new ClipboardEvent('copy',{clipboardData,cancelable:true,bubbles:true}));
                    },{capture:true,once:true});
                    grid.dispatchEvent(new KeyboardEvent('keydown',{key:'c',ctrlKey:true,cancelable:true,bubbles:true}));
                    return clipboardData.getData('text/plain');
                })()");
                Assert.Equal(string.Concat(Rows(table).Select(r => string.Join("\t", r.Select(v => Text(v, "G15"))) + "\r\n")), text);
                if (i == 1)
                {
                    Assert.Equal("3.86", p.Read<string>("document.querySelectorAll('.page tr[data-row]')[1].querySelector('[data-at=\"10\"]').textContent"));
                    Assert.Equal("3.86160533212149", text.Split('\n')[1].Split('\t')[10]);
                }
            }
        });
    }
}
