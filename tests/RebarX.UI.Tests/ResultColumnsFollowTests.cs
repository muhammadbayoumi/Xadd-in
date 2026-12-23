using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.window.core;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// The result columns follow every change the window follows, not only Calculate (#1378 part 2, the study's row 18): a
    /// change in one table works out again the results that the other tables show, with no Recognize. What a table shows
    /// after the change is what a window opened on the changed sheet shows.
    /// </summary>
    public class ResultColumnsFollowTests
    {
        private static readonly WorkbookRef Workbook = new WorkbookRef("wb-1", "Piles.xlsx");

        [Fact]
        public void Pile_types_shows_its_results_right_after_Pile_count_and_ahead_of_Bottom_cover()
        {
            string[] shown = null;
            With(new RebarXEditingTests.Store(), (context, open) =>
                shown = Grid(open(RebarXContent.PileTypesPage)).Columns.Cast<DataGridViewColumn>()
                                                              .Where(c => c.Visible).OrderBy(c => c.DisplayIndex).Select(c => c.Name).ToArray());

            // The study's map, row 11 (-7943814720), and concept v26: the results right after Pile count, in the sheet's order,
            // and a typed column after Pile count, such as Bottom cover, after them.
            string count = RebarXTables.HeaderOf(PileTables.Types, PileTables.PileCount);
            int at = Array.IndexOf(shown, count);
            Assert.True(at >= 0, "Pile types shows " + count + ": " + string.Join(", ", shown));
            Assert.Equal(new[] { count, RebarXResults.MassPerPile, RebarXResults.Mass, RebarXResults.Checks }, shown.Skip(at).Take(4));
            Assert.True(Array.IndexOf(shown, RebarXTables.HeaderOf(PileTables.Types, PileTables.BottomCover)) > at + 3, string.Join(", ", shown));
        }

        [Fact]
        public void A_types_Mass_follows_a_change_in_Piles()
        {
            var store = new RebarXEditingTests.Store();
            // Pile count left blank: P1's count is its piles in Piles, the example's 24.
            store.Tables.SetCell(PileTables.Types, Sheet.HeaderRow + 1, RebarXTables.HeaderOf(PileTables.Types, PileTables.PileCount), CellValue.Empty);
            CellValue before = default, followed = default, perPile = default;
            With(store, (context, open) =>
            {
                DataGridView types = Grid(open(RebarXContent.PileTypesPage));
                before = (CellValue)types.Rows[0].Cells[RebarXResults.Mass].Value;
                perPile = (CellValue)types.Rows[0].Cells[RebarXResults.MassPerPile].Value;

                // One of P1's piles goes to a type with no row: P1 has 23 piles.
                store.Tables.SetCell(PileTables.Piles, Sheet.HeaderRow + 1, RebarXTables.HeaderOf(PileTables.Piles, PileTables.Type),
                                     CellValue.FromText("P2"));
                store.Changed(null);
                context.RunPosted();
                Application.DoEvents();

                followed = (CellValue)types.Rows[0].Cells[RebarXResults.Mass].Value;
                Assert.Equal(perPile, types.Rows[0].Cells[RebarXResults.MassPerPile].Value);
            });

            Assert.True(followed.Number < before.Number, "P1's Mass follows its 23 piles: " + before.Number + " then " + followed.Number);
            With(store, (context, open) => Assert.Equal(followed, Grid(open(RebarXContent.PileTypesPage)).Rows[0].Cells[RebarXResults.Mass].Value));
        }

        [Fact]
        public void A_zones_Clear_spacing_follows_a_change_in_Pile_types()
        {
            var store = new RebarXEditingTests.Store();
            CellValue[] before = null, followed = null;
            With(store, (context, open) =>
            {
                DataGridView longitudinal = Grid(open(RebarXContent.CagePage));
                before = ClearSpacing(longitudinal);

                // P1 narrower: 1,000 mm where it was 1,200, so its bars sit closer.
                store.Tables.SetCell(PileTables.Types, Sheet.HeaderRow + 1, RebarXTables.HeaderOf(PileTables.Types, PileTables.Diameter),
                                     CellValue.FromNumber(1000));
                store.Changed(null);
                context.RunPosted();
                Application.DoEvents();

                followed = ClearSpacing(longitudinal);
            });

            Assert.All(before.Zip(followed, (b, f) => (b, f)), pair => Assert.True(pair.f.Number < pair.b.Number,
                "The clear spacing follows the narrower pile: " + pair.b.Number + " then " + pair.f.Number));
            With(store, (context, open) => Assert.Equal(followed, ClearSpacing(Grid(open(RebarXContent.CagePage)))));
        }

        // A page out of the window, as PageArea keeps one while another page shows, takes its results when it shows again,
        // not at each change while it is away (#1607's gate, performance SHOULD-1).
        [Fact]
        public void A_page_out_of_the_window_takes_its_results_when_it_shows_again()
        {
            var store = new RebarXEditingTests.Store();
            store.Tables.SetCell(PileTables.Types, Sheet.HeaderRow + 1, RebarXTables.HeaderOf(PileTables.Types, PileTables.PileCount), CellValue.Empty);
            With(store, (context, open) =>
            {
                TableView[] views = open(RebarXContent.PileTypesPage);
                DataGridView types = Grid(views);
                var before = (CellValue)types.Rows[0].Cells[RebarXResults.Mass].Value;
                Control body = views[0];
                while (!(body.Parent is Form)) body = body.Parent;
                Form form = body.FindForm();
                form.Controls.Remove(body);

                store.Tables.SetCell(PileTables.Piles, Sheet.HeaderRow + 1, RebarXTables.HeaderOf(PileTables.Piles, PileTables.Type),
                                     CellValue.FromText("P2"));
                store.Changed(null);
                context.RunPosted();
                Application.DoEvents();
                Assert.Equal(before, types.Rows[0].Cells[RebarXResults.Mass].Value);

                form.Controls.Add(body);
                var followed = (CellValue)types.Rows[0].Cells[RebarXResults.Mass].Value;
                Assert.True(followed.Number < before.Number, "P1's Mass follows its 23 piles once the page shows: " + before.Number + " then " + followed.Number);
            });
        }

        // P1's two zones; the «*» row after them shows no result.
        private static CellValue[] ClearSpacing(DataGridView grid) =>
            grid.Rows.Cast<DataGridViewRow>().Take(2).Select(r => (CellValue)r.Cells[RebarXResults.ClearSpacing].Value).ToArray();

        // The page's table that shows the first result column it is asked for; a page of one table, that table's.
        private static DataGridView Grid(TableView[] views) =>
            views.Select(v => v.Controls.OfType<DataGridView>().Single())
                 .First(g => g.Columns.Contains(RebarXResults.Mass) || g.Columns.Contains(RebarXResults.ClearSpacing));

        /// <summary>
        /// RebarX's content over a window's view whose handle is never made, the store's tables, and a form, never shown, for
        /// the pages' bodies (RebarXEditingTests' rig): <c>open</c> gives a page's tables with every handle made.
        /// </summary>
        private static void With(RebarXEditingTests.Store store, Action<EditingContext, Func<string, TableView[]>> act)
        {
            using (var owner = new Form { ShowInTaskbar = false })
            using (var window = new ShellWindow(new EditingWindowApi(), owner.Handle, 600, 400))
            using (var view = new WindowView(window, WindowTheme.Contrast(), new EditingFrameApi()))
            {
                var context = new EditingContext(view);
                using (var content = new RebarXContent(context, store.Counted, hasher: TextHasher.Instance, workbook: Workbook, store: store))
                using (var form = new Form { ShowInTaskbar = false, Size = new Size(800, 600) })
                {
                    act(context, pageId =>
                    {
                        Control body = content.CreatePageBody(pageId);
                        form.Controls.Add(body);
                        IntPtr made = form.Handle;
                        TableView[] views = RebarXEditingTests.Descendants(body).OfType<TableView>().ToArray();
                        foreach (TableView table in views)
                        {
                            IntPtr own = table.Handle;
                        }
                        return views;
                    });
                }
            }
        }
    }
}
