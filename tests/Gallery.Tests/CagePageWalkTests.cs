using System;
using System.IO;
using System.Linq;
using Xunit;
using static Gallery.Tests.WebRunTests;

namespace Gallery.Tests
{
    [Collection(RealBrowserTests.Name)]
    public class CagePageWalkTests
    {
        private static string Table(int t) => $"document.querySelectorAll('.page .tables > div')[{t}]";
        private static string New(int t, int at) => $"{Table(t)}.querySelector('.table-new [data-at=\"{at}\"]')";
        private static string Type(string mark) =>
            $"[...document.querySelectorAll('.page .choice [role=radio]')].find(b => b.value === '{mark}')";

        private static string Zones(PilesPage page, string table) =>
            string.Join(" ", page.Project.Edits.Current.Tables[table].Rows.Select(r => $"{r["Type"]}/{r["No."]}/{r["Length"]}"));

        private static void Shows(PilesPage page, string mark, string cursor = null)
        {
            Until(() => page.Is($"{Type(mark)}?.ariaChecked === 'true' && " +
                $"document.querySelector('.pane').textContent.includes('Elevation, {mark}')"));
            if (cursor != null)
                Until(() => page.Is($"document.activeElement.querySelector('[data-cursor]')?.textContent === '{cursor}'"));
        }

        [RealBrowserTheory]
        [InlineData(1100, 640, "clay.light", null)]
        [InlineData(600, 400, "clay.light", null)]
        [InlineData(1100, 640, "supabase.dark", null)]
        [InlineData(600, 400, "supabase.dark", null)]
        [InlineData(1100, 640, "clay.light", "Drawing")]
        [InlineData(1100, 640, "clay.light", "Issues")]
        [InlineData(1100, 640, "clay.light", "Properties")]
        public void Pitch_heading_opens_help_from_rings_and_keeps_the_keys(int width, int height, string look, string tab) =>
            PilesPage.Run("12-three-types.xlsx", page =>
            {
                OpenCage(page);
                const string tabs = "[...document.querySelectorAll('.pane [role=tab]')]";
                const string selected = "document.querySelector('.pane [aria-selected=true]')?.textContent";
                if (tab == null)
                {
                    page.Click("document.querySelector('.top [aria-label=\"Side pane\"]')");
                    Until(() => page.Is(tabs + ".length === 0"));
                }
                else
                {
                    page.Click($"{tabs}.find(t => t.textContent.startsWith('{tab}'))");
                    Until(() => page.Is($"{selected}?.startsWith('{tab}')"));
                }
                page.Size(width, height);
                void Press(string target)
                {
                    page.Read($"({target}).scrollIntoView({{block:'center',inline:'center'}})");
                    page.Paint();
                    page.Click(target);
                }
                Press(Table(2) + ".querySelector('tr[data-row] [data-at]')");
                Assert.True(page.Is(Table(2) + ".contains(document.activeElement)"));
                string grid = Table(1) + ".querySelector('[role=grid]')";
                string column = $"Number({grid}.querySelector('[data-cursor]').dataset.at)";
                void Heading(string name)
                {
                    Press($"[...{Table(1)}.querySelectorAll('th')].find(h => h.textContent.startsWith('{name}'))");
                    Until(() => page.Is($"{selected} === 'Help' && document.querySelector('.pane').textContent.includes('About · {name}')"));
                    page.Paint();
                    Assert.True(page.Is($"document.activeElement === {grid}"));
                }
                Heading("Pitch");
                // Opening the pane narrows the grid. Neither the pinned keys nor Delete may cover the value.
                Assert.True(page.Is($@"(() => {{
                    const cell = {grid}.querySelector('[data-cursor]'), r = cell.getBoundingClientRect();
                    return cell.textContent === '150' && [r.left + 3, r.right - 3].every(x =>
                        cell.contains(document.elementFromPoint(x, r.y + r.height / 2)));
                }})()"));
                string folder = Environment.GetEnvironmentVariable("MBI_WRITE_PICTURES");
                if (tab == null && !string.IsNullOrEmpty(folder))
                    File.WriteAllBytes(Path.Combine(folder, $"pitch-{look}-{width}x{height}.png"), page.Picture());
                int at = page.Read<int>(column);
                page.Press("ArrowLeft");
                Until(() => page.Read<int>(column) == at - 1);
                Heading("Pitch");
                Heading("Length");
                Assert.NotEqual(at, page.Read<int>(column));
                if (tab == "Properties" || tab == "Issues")
                {
                    page.Press("a", "b", "c");
                    if (tab == "Properties") Heading("Pitch");
                    else Press($"{grid}.querySelector('tr[data-row] [data-at=\"{at}\"]')");
                    Until(() => page.Is(grid + ".querySelector('[data-state=refused]')?.textContent === 'abc'"));
                    Assert.Equal(at, page.Read<int>(column));
                    Assert.True(page.Is($"document.activeElement === {grid}"));
                }
            }, look);

        private static string Nav(string name) =>
            $"[...document.querySelectorAll('.nav-row[data-level=\"3\"]')].find(e => e.querySelector('.fade')?.textContent === '{name}')";

        // Properties on each input page, 1100 by 640, for the pictures of the pull request (#2959): the row's values alone, with no
        // sketch and no word of Help. With MBI_WRITE_PICTURES set to a folder, each picture is kept there.
        [RealBrowserTheory]
        [InlineData("clay.light", "Pile types", "Diameter", "Pile type P1")]
        [InlineData("clay.light", "Cage", "Count", "Longitudinal zone 1")]
        [InlineData("clay.light", "Piles", "Easting", "Pile P-01")]
        [InlineData("clay.light", "Pile caps", "Thickness", "Pile cap PC1")]
        [InlineData("supabase.dark", "Piles", "Easting", "Pile P-01")]
        public void Properties_shows_the_rows_values(string look, string page, string column, string title) =>
            PilesPage.Run("12-three-types.xlsx", p =>
            {
                p.Click(Nav(page));
                Until(() => p.Is($"document.querySelector('.page .tables')?.textContent.includes('{column}')"));
                const string tabs = "Array.from(document.querySelectorAll('.pane [role=tab]'))";
                if (p.Is(tabs + ".length === 0")) p.Click("document.querySelector('.top [aria-label=\"Side pane\"]')");
                Until(() => p.Is(tabs + ".some(t => t.textContent === 'Properties')"));
                // The first row of the page's first table, then the tab.
                string cell = Table(0) + ".querySelector('tr[data-row] [data-at]')";
                p.Read($"({cell}).scrollIntoView({{block:'center',inline:'center'}})");
                p.Paint();
                p.Click(cell);
                p.Click(tabs + ".find(t => t.textContent === 'Properties')");
                const string facts = "document.querySelector('.pane .facts')";
                Until(() => p.Is("document.querySelector('.pane [aria-selected=true]')?.textContent === 'Properties' && " +
                    $"({facts})?.textContent.startsWith('{title}')"));
                // The values of the row, and nothing of Help.
                Assert.True(p.Is("!document.querySelector('.pane .facts svg, .pane .facts figure') && " +
                    "document.querySelector('.pane .facts').textContent.indexOf('Every column') < 0"));
                string folder = Environment.GetEnvironmentVariable("MBI_WRITE_PICTURES");
                if (!string.IsNullOrEmpty(folder))
                    File.WriteAllBytes(Path.Combine(Directory.CreateDirectory(folder).FullName,
                        $"properties-{page.ToLowerInvariant().Replace(' ', '-')}-{look.Replace("supabase", "mint")}-1100x640.png"), p.Picture());
            }, look);

        private static void OpenCage(PilesPage page)
        {
            page.Click("[...document.querySelectorAll('.nav-row')].find(e => e.querySelector('.fade')?.textContent === 'Cage')");
            page.Click("document.querySelector('.top [aria-label=\"Side pane\"]')");
            Shows(page, "P1");
        }

        [RealBrowserFact]
        public void Bar_list_keeps_spacing_and_the_line_keeps_units() => PilesPage.Run(PilesPage.Tower, page =>
        {
            OpenCage(page);
            page.Paint();
            // With Drawing open, measure the text itself, even if the value's box spans two lines.
            var units = page.Read<string[]>(@"[...document.querySelectorAll('.page .choice-line [data-kind]')].map(value => {
                const range = document.createRange();
                range.selectNodeContents(value.firstChild);
                return range.getClientRects().length === 1 ? value.firstChild.textContent : '';
            })");
            foreach (string value in new[] { "75 mm", "18,000 mm", "1,724.7 kg" }) Assert.Contains(value, units);

            page.Click("document.querySelector('.top [aria-label=\"Side pane\"]')");
            page.Paint();
            string first = Table(0);
            string Widths() => page.Read("[" + first + ".querySelector('.table-card').clientWidth, " +
                "...[..." + first + ".querySelectorAll('th')].map(h => h.offsetWidth)]");
            string[] Spacing() => page.Read<string[]>("[..." + first +
                ".querySelectorAll('tr[data-row] td[data-at]:nth-last-child(2):not([data-cut])')].map(c => c.textContent)");
            var before = Widths();
            Assert.Equal(new[] { "132", "284" }, Spacing());
            page.Click(first + ".querySelector('tr[data-row] td[data-choice]')");
            page.Press("F4");
            Until(() => page.Is("!!document.querySelector('.list:popover-open')"));
            page.Paint();
            Assert.Equal(before, Widths());
            Assert.Equal(new[] { "132", "284" }, Spacing());
        });

        [RealBrowserFact]
        public void Two_notices_leave_room_for_a_row() => PilesPage.Run("01-simple-pile.xlsx", page =>
        {
            OpenCage(page);
            page.Click("[..." + Table(0) + ".querySelectorAll('tr[data-row] td')].find(c => c.textContent === '12')");
            page.Press("1", "0", "Enter");
            page.Paint();
            Until(() => !page.Checking);
            Assert.Equal(10, page.Project.Edits.Current.Tables["LongitudinalZones"].Rows[0]["Count"].Number);
            const string cards = "[...document.querySelectorAll('.page .table-card')]";
            void Check(int count, params int[] fullHeights)
            {
                page.Paint();
                var heights = page.Read<int[]>(cards + ".map(c => c.clientHeight)");
                Assert.Equal(count, heights.Length);
                Assert.All(heights, height => Assert.True(height >= 68, $"Only {height}px"));
                if (fullHeights.Length > 0) Assert.Equal(fullHeights, heights);
                Assert.True(page.Is(cards + ".every((c,i,a) => !i || c.getBoundingClientRect().top >= a[i-1].getBoundingClientRect().bottom)"));
            }
            page.Size(600, 400);
            Check(3);
            page.Size(1100, 640);
            page.Click("[...document.querySelectorAll('.nav-row')].find(e => e.querySelector('.fade')?.textContent === 'Bar schedule')");
            page.Paint();
            Assert.Equal(2, page.Read<int>("document.querySelectorAll('.page-room .banner').length"));
            page.Read("window.warning = document.querySelector('.banner[data-kind=warning]').cloneNode(true); 0");
            Check(3, 170, 170, 102);
            page.Size(600, 400);
            Check(3);
            page.Size(1100, 640);
            PilesPage.OpenPiles(page.Window);
            // The stale schedule warning belongs to its page. Give the copy notice the same neighbour here.
            page.Read("document.querySelector('.banner-scroll').append(window.warning)");
            Assert.Equal(2, page.Read<int>("document.querySelectorAll('.page-room .banner').length"));
            Check(1, 204);
            Assert.True(page.Is("((pane) => pane.scrollHeight === pane.clientHeight)(document.querySelector('.page .tables'))"));
            page.Size(600, 400);
            Check(1);
        });

        [RealBrowserFact]
        public void Add_longitudinal_shows_the_copy_and_undo_removes_it() => PilesPage.Run("12-three-types.xlsx", page =>
        {
            OpenCage(page);
            string table = Table(0);
            page.Click(table + ".querySelector('[data-kind=add]')");
            const string zones = "LongitudinalZones";
            Until(() => Zones(page, zones) == "P1/1/9000 P1/2/9000 P2/1/9000 P3/1/9000");
            var rows = page.Project.Edits.Current.Tables[zones].Rows;
            foreach (string column in new[] { "Count", "Bar" }) Assert.Equal(rows[0][column], rows[1][column]);
            Shows(page, "P1", "9,000");
            string copy = table + ".querySelectorAll('tr[data-row]')[1]";
            Until(() => page.Is(copy + "?.querySelector('[data-at=\"2\"]')?.hasAttribute('data-cursor')"));
            Assert.Equal("2", page.Read<string>(copy + ".querySelector('[data-at=\"1\"]').textContent"));
            Assert.Contains("9,000–18,000", page.Read<string>(copy + ".textContent"));
            page.Press("Ctrl+z");
            Until(() => Zones(page, zones) == "P1/1/9000 P2/1/9000 P3/1/9000");
            page.Click(Type("P2"));
            Shows(page, "P2");
            Assert.Equal(1, page.Read<int>(table + ".querySelectorAll('tr[data-row]').length"));
        });

        [RealBrowserFact]
        public void Zones_go_to_the_type_shown_and_undo_shows_theirs() => PilesPage.Run("12-three-types.xlsx", page =>
        {
            OpenCage(page);
            const string spiral = "SpiralZones";
            const string original = "P1/1/9000 P2/1/9000 P3/1/9000";
            page.Click(Table(1) + ".querySelector('[data-kind=add]')");
            Until(() => Zones(page, spiral) == "P1/1/9000 P1/2/9000 P2/1/9000 P3/1/9000");
            page.Press("Ctrl+z");
            Until(() => Zones(page, spiral) == original);
            page.Click(Type("P3"));
            page.Click(New(1, 2));
            page.Press("5", "0", "0", "Enter");
            Shows(page, "P3");
            Until(() => Zones(page, spiral) == original + " P3/2/500");
            Assert.Equal(2, page.Read<int>(Table(1) + ".querySelectorAll('tr[data-row]').length"));
            page.Click(Type("P1"));
            Shows(page, "P1");
            page.Press("Ctrl+z");
            Shows(page, "P3");
            Until(() => Zones(page, spiral) == original);
            page.Press("Ctrl+y");
            Shows(page, "P3", "500");
            page.Click(Table(1) + ".querySelector('tr[data-row] .table-action button')");
            Until(() => Zones(page, spiral) == "P1/1/9000 P2/1/9000 P3/1/500");
            page.Click(Type("P2"));
            Shows(page, "P2");
            page.Press("Ctrl+z");
            Shows(page, "P3", "9,000");
            Assert.Equal(original + " P3/2/500", Zones(page, spiral));
        });

        [RealBrowserFact]
        public void Typing_on_the_words_New_zone_loses_nothing() => PilesPage.Run("12-three-types.xlsx", page =>
        {
            OpenCage(page);
            page.Click(New(0, 0));
            page.Press("3", "0", "0", "0", "Tab", "1", "2", "Tab", "2", "5", "Enter");
            page.Paint();
            Until(() => !page.Checking);
            Assert.Equal("P1/1/9000 P1/2/3000 P2/1/9000 P3/1/9000", Zones(page, "LongitudinalZones"));
            var row = page.Project.Edits.Current.Tables["LongitudinalZones"].Rows[1];
            Assert.Equal((12d, 25d), (row["Count"].Number, row["Bar"].Number));
        });
    }
}
