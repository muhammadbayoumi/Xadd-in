using System.Linq;
using mbi.platform.drawing;
using mbi.rebarx.pages;
using mbi.rebarx.ui;
using mbi.window.pages;
using Xunit;

namespace RebarX.Pages.Tests
{
    public sealed partial class RebarXProductPagesTests
    {
        [Fact]
        public void HelpGuide_type_keeps_blank_cover_and_omits_unavailable_columns()
        {
            Open("12-three-types");
            var guides = Guides(RebarXTables.PileTypes, 1);
            Assert.Equal(new[] { "Section · P2", "Elevation · P2" }, guides.Select(g => g.Caption));
            Assert.Contains("Diameter 900 mm", Texts(guides[0]));
            Assert.Contains("Cover", Texts(guides[0]));
            Assert.Equal(RebarXTables.ShowsUnreadInputs, Texts(guides[0]).Contains("CSL tube count"));
            Assert.Equal(RebarXTables.ShowsUnreadInputs ? 6 : 2, guides[0].Scene.Layers.Single().Primitives.OfType<Arc>().Count());
            Assert.Contains("Cage length 9,000 mm", Texts(guides[1]));
            Assert.Contains("Bottom cover", Texts(guides[1]));
            Assert.Contains("Pile count", Texts(guides[1]));
            Assert.DoesNotContain(Texts(guides), t => t.StartsWith("Test pile"));
        }

        [Fact]
        public void HelpGuide_large_and_wrong_inputs()
        {
            var schema = RebarXTables.PileTypes;
            var read = RebarXPropertiesTests.Typed(null, null, (schema, new[] { new object[] { "P1", 2500, "bad", 60000, 4, 100 } }));
            var table = read.Reads[schema].Snapshot;
            var texts = Texts(RebarXHelp.Of(new TablePart(schema), "Cover", table, table.Rows[0]).Sections.Last().Sketches.ToArray());
            Assert.Contains("Diameter 2,500 mm", texts);
            Assert.Contains("Cage length 60,000 mm", texts);
            Assert.Contains("Cover –", texts);
            Assert.Contains("Pile count 4", texts);
            Assert.Contains("Bottom cover 100 mm", texts);
        }
    }
}
