using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using mbi.rebarx.ui;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>RebarX's page tree as data (#2066), which every window builds its tree from.</summary>
    public class RebarXPagesTests
    {
        [Fact]
        public void The_tree_is_these_six_pages_in_this_order()
        {
            Assert.Equal(new[]
            {
                "pile-types | Pile types | Input | drawing | counted | PileTypes",
                "cage | Cage | Input | drawing | - | LongitudinalZones (Longitudinal), SpiralZones (Spiral), RingZones (Rings)",
                "piles | Piles | Input | drawing | counted | Piles",
                "pile-caps | Pile caps | Input | - | counted | PileCaps",
                "schedule | Bar schedule | Output | - | counted | " + mbi.rebarx.ui.results.BbsTable.Schema.TableId,
                "settings | Settings | - | - | - | Settings",
            }, RebarXPages.All.Select(p => string.Join(" | ", p.Id, p.Title, p.Section ?? "-", p.ShowsDrawing ? "drawing" : "-", p.CountsRows ? "counted" : "-",
                string.Join(", ", p.Tables.Select(t => t.Schema.TableId + (t.Caption == null ? "" : " (" + t.Caption + ")"))))));
        }

        [Theory]
        [InlineData("PileTypes", "pile-types", null)]
        [InlineData("LongitudinalZones", "cage", "Longitudinal")]
        [InlineData("SpiralZones", "cage", "Spiral")]
        [InlineData("RingZones", "cage", "Rings")]
        [InlineData("Piles", "piles", null)]
        [InlineData("PileCaps", "pile-caps", null)]
        [InlineData("Settings", "settings", null)]
        [InlineData("Parties", null, null)]
        [InlineData("Revisions", null, null)]
        [InlineData("References", null, null)]
        [InlineData("x", null, null)]
        [InlineData(null, null, null)]
        public void Every_table_a_page_shows_names_its_page(string tableId, string page, string caption)
        {
            Assert.Equal((page, caption), (RebarXPages.SectionOf(tableId), RebarXPages.CaptionOf(tableId)));
            // The three tables no page shows are RebarX's own, so a renamed one does not pass as "x" does.
            if (tableId != null && tableId != "x") Assert.Contains(RebarXTables.All, s => s.TableId == tableId);
        }

        [Fact]
        public void The_bar_schedule_names_its_page()
        {
            string id = mbi.rebarx.ui.results.BbsTable.Schema.TableId;
            Assert.Equal(("schedule", null), (RebarXPages.SectionOf(id), RebarXPages.CaptionOf(id)));
        }

        [Fact]
        public void The_page_list_names_no_window()
        {
            string code = CodeOf("..", "mbi.rebarx.project", "RebarXPages.cs");

            Assert.Contains("class RebarXPages", code);
            Assert.Empty(Windows(code));
            Assert.Equal(new[] { "System.Windows.Forms" }, Windows("using System.Windows.Forms;\r\n" + code));
            Assert.Empty(Windows("// not a TableView\r\n/* nor\r\nRebarXContent */" + code));
        }

        // A file of RebarX's window project, as it is in the repository.
        internal static string CodeOf(params string[] file)
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "mbiXaddin.slnx"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return File.ReadAllText(Path.Combine(dir.FullName, "modules", "rebarx", "mbi.rebarx.ui", Path.Combine(file)));
        }

        // What of a window a file's code names, its comments left out.
        internal static string[] Windows(string code)
        {
            string bare = Regex.Replace(code, @"/\*.*?\*/|//[^\r\n]*", " ", RegexOptions.Singleline);
            return new[] { "System.Windows.Forms", "mbi.platform.hosting", "TableView", "RebarXContent" }.Where(bare.Contains).ToArray();
        }
    }
}
