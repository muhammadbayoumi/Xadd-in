using Xunit;
using static Gallery.Tests.WebRunTests;

namespace Gallery.Tests
{
    [Collection(RealBrowserTests.Name)]
    public class ZoneBarsWalkTests
    {
        private const string Box = "document.querySelector('.drawing-first .drawing')";
        private static string Cell(int table, int row, int at) =>
            $"document.querySelectorAll('.page .tables > div')[{table}].querySelectorAll('tr[data-row]')[{row}].querySelector('[data-at=\"{at}\"]')";
        private static string Nav(string name) => $"[...document.querySelectorAll('.nav-row[data-level=\"3\"]')].find(e => e.querySelector('.fade').textContent === '{name}')";

        // The middle of a bar's first line that is on the screen.
        private static void PressBar(PilesPage page, string bar) => page.Click(
            $"(() => {{ const b = {Box}.getBoundingClientRect(); for (const p of {Box}.querySelectorAll('path[data-entity=\"bar:{bar}\"]')) " +
            "for (const f of [.5, .4, .6, .3, .7]) { const q = p.getPointAtLength(p.getTotalLength() * f).matrixTransform(p.getScreenCTM()); " +
            "if (q.y > b.y && q.y < Math.min(b.bottom, innerHeight)) return { getBoundingClientRect: () => new DOMRect(q.x, q.y) }; } })()");
        private static void Stand(PilesPage page, int table, int row, int at)
        {
            page.Read(Cell(table, row, at) + ".scrollIntoView({ block: 'nearest' })");
            page.Paint();
            page.Click(Cell(table, row, at));
            Until(() => page.Is(Cell(table, row, at) + ".hasAttribute('data-cursor')"));
        }
        private static void Marks(PilesPage page, int lines) => Until(() => page.Is(Box + $".querySelectorAll('.mark.ink path').length === {lines}"));
        private static void Settle(PilesPage page) { for (int i = 0; i < 10; i++) page.Paint(); }

        private static void OpenCage(PilesPage page)
        {
            page.Click(Nav("Cage"));
            page.Click("document.querySelector('.top [aria-label=\"Side pane\"]')");
            Until(() => page.Is(Box + "?.querySelectorAll('.mark.ink path').length > 0"));
        }

        [RealBrowserFact]
        public void A_bar_leads_to_its_zone_on_Cage_alone() => PilesPage.Run("06-two-ring-zones.xlsx", page =>
        {
            OpenCage(page);
            Stand(page, 2, 1, 2);
            Marks(page, 7);
            page.Click(Nav("Pile types"));
            Until(() => page.Is("document.querySelector('.page').textContent.includes('Diameter')"));
            Settle(page);
            Assert.Equal(0, page.Read<int>(Box + ".querySelectorAll('.mark.ink path').length"));
            PressBar(page, "P1-04");
            Settle(page);
            Assert.Equal("Pile types", page.Read<string>("document.querySelector('[aria-current] .fade').textContent"));
            // The cursor moves here, and Cage opens again at the zone it was left at.
            Stand(page, 0, 0, 1);
            page.Click(Nav("Cage"));
            Marks(page, 7);
            PressBar(page, "P1-04");
            Until(() => page.Is(Cell(2, 0, 2) + "?.hasAttribute('data-cursor')"));
        });

        [RealBrowserFact]
        public void The_same_bar_leads_to_its_zone_each_time() => PilesPage.Run("06-two-ring-zones.xlsx", page =>
        {
            OpenCage(page);
            Stand(page, 2, 1, 2);
            Marks(page, 7);
            for (int time = 0; time < 2; time++)
            {
                PressBar(page, "P1-04");
                Until(() => page.Is(Cell(2, 0, 2) + ".hasAttribute('data-cursor')"));
                page.Press("Enter", "ArrowDown");
                Until(() => page.Is(Cell(2, 1, 2) + ".hasAttribute('data-cursor')"));
                Settle(page);
            }
        });

        [RealBrowserFact]
        public void A_press_in_the_cursors_own_zone_keeps_all_its_bars_marked() => PilesPage.Run("03-fewer-bars-below.xlsx", page =>
        {
            OpenCage(page);
            Stand(page, 0, 0, 2);
            Marks(page, 4);
            PressBar(page, "P1-01");
            Settle(page);
            Assert.Equal(4, page.Read<int>(Box + ".querySelectorAll('.mark.ink path').length"));
        });

        [RealBrowserFact]
        public void A_press_on_a_bar_does_not_move_a_zoomed_drawing() => PilesPage.Run("05-two-spiral-pitches.xlsx", page =>
        {
            OpenCage(page);
            Stand(page, 1, 1, 2);
            Marks(page, 81);
            page.Read(Box + ".focus()");
            page.Press("=", "=", "=", "=", "=", "=", "Ctrl+ArrowDown", "Ctrl+ArrowDown", "Ctrl+ArrowDown");
            Settle(page);
            string view = page.Read(Box + ".querySelector('svg').getAttribute('viewBox')");
            PressBar(page, "P1-01");
            Marks(page, 2);
            Assert.Equal(view, page.Read(Box + ".querySelector('svg').getAttribute('viewBox')"));
        });
    }
}
