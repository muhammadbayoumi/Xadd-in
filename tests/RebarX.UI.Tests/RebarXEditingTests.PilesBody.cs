using System.Linq;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using Xunit;

namespace RebarX.UI.Tests
{
    // What today's window takes from the Piles page as data (#2067) and no other test sees: each fails with its member taken out.
    public partial class RebarXEditingTests
    {
        [Fact]
        public void A_pile_s_name_typed_again_is_told_in_the_table_s_words()
        {
            With(new Store(), rig =>
            {
                TableEditor piles = Grid(rig.Open(RebarXContent.PilesPage).Single());
                string name = RebarXTables.HeaderOf(PileTables.Piles, PileTables.Pile);
                Assert.Equal("P2", piles.Rows[1].Cells[name].Value.ToString());

                Type(piles, 0, name, "P2");

                Assert.Equal("Error: Pile P2 is already on row 6 of Piles. Type another name.", piles.Rows[0].Cells[name].ErrorText);
            });
        }

        [Fact]
        public void Piles_leaves_a_row_s_faults_to_the_findings()
        {
            var store = new Store();
            With(store, rig => Assert.True(rig.Open(RebarXContent.PilesPage).Single().LeavesRowsToFindings), make: WithScheduler(store, new FakeScheduler()));
            With(new Store(), rig => Assert.False(rig.Open(RebarXContent.PilesPage).Single().LeavesRowsToFindings));
        }

        [Fact]
        public void Piles_gone_from_the_workbook_says_so_on_its_page()
        {
            var store = new Store();
            store.Tables.Remove(PileTables.Piles);
            With(store, rig =>
            {
                TableView piles = rig.Open(RebarXContent.PilesPage).Single();
                Assert.Contains("The table RebarX_Piles is not in this workbook.", Descendants(piles).OfType<Label>().Select(l => l.Text));
                Assert.DoesNotContain(Descendants(piles).OfType<Button>(), b => b.Text == "Add pile");
            });
        }
    }
}
