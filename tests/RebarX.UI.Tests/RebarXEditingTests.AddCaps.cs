using System.Linq;
using mbi.platform.window;
using mbi.rebarx.ui;
using Xunit;

namespace RebarX.UI.Tests
{
    public partial class RebarXEditingTests
    {
        [Fact]
        public void Add_on_Pile_caps_copies_only_thickness_and_leaves_the_empty_line_blank()
        {
            var store = new Store();
            With(store, rig =>
            {
                TableView caps = rig.Open(RebarXContent.PileCapsPage).Single();
                var columns = RebarXTables.PileCaps.Columns;
                Assert.All(columns, c => Assert.True(Grid(caps).EditorRows[1][c.Header].IsBlank));
                PressAdd(caps, "Add pile cap");
                var rows = Grid(caps).EditorRows;
                Assert.True(rows[1][columns[0].Header].IsBlank);
                Assert.False(rows[0][columns[1].Header].IsBlank);
                Assert.Equal(rows[0][columns[1].Header], rows[1][columns[1].Header]);
                Type(Grid(caps), 1, columns[0].Header, "PC2");
                Assert.All(columns, c => Assert.True(Grid(caps).EditorRows[2][c.Header].IsBlank));
            });
        }
    }
}
