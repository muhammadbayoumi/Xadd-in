using System.Linq;
using mbi.platform.window;
using mbi.rebarx.ui;
using Xunit;

namespace RebarX.UI.Tests
{
    public partial class RebarXEditingTests
    {
        [Fact]
        public void Add_on_Pile_caps_copies_nothing()
        {
            var store = new Store();
            With(store, rig =>
            {
                TableView caps = rig.Open(RebarXContent.PileCapsPage).Single();
                PressAdd(caps, "Add pile cap");
                Assert.All(RebarXTables.PileCaps.Columns, c => Assert.True(Grid(caps).EditorRows[1][c.Header].IsBlank));
            });
        }
    }
}
