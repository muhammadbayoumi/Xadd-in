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
            foreach (string value in new[] { "75 mm", "18000 mm", "1724.7 kg" }) Assert.Contains(value, units);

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
            Shows(page, "P1", "9000");
            string copy = table + ".querySelectorAll('tr[data-row]')[1]";
            Until(() => page.Is(copy + "?.querySelector('[data-at=\"2\"]')?.hasAttribute('data-cursor')"));
            Assert.Equal("2", page.Read<string>(copy + ".querySelector('[data-at=\"1\"]').textContent"));
            Assert.Contains("9000–18000", page.Read<string>(copy + ".textContent"));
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
            Shows(page, "P3", "9000");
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
