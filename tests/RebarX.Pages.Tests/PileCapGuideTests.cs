using System.Linq;
using mbi.platform.drawing;
using mbi.rebarx.ui;
using Xunit;

namespace RebarX.Pages.Tests
{
    public sealed partial class RebarXProductPagesTests
    {
        [Fact]
        public void HelpGuide_cap_stands_on_two_heads()
        {
            Open("12-three-types");
            var guide = Assert.Single(Guides(RebarXTables.PileCaps));
            Assert.Equal("Section · PC1", guide.Caption);
            Assert.Contains("Cap PC1", Texts(guide));
            Assert.Contains("Thickness 1,500 mm", Texts(guide));
            Assert.Equal(3, guide.Scene.Layers.Single().Primitives.OfType<Polyline>().Count(p => p.Closed));
        }
    }
}
