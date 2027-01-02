using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using mbi.rebarx.ui;
using RebarX.UI.Tests;
using Xunit;

namespace RebarX.Pages.Tests
{
    /// <summary>RebarX's page tree as data (#2066), which every window builds its tree from.</summary>
    public class RebarXPagesTests
    {
        // A finding counts in a section and shows on its page: one list of ids, in one order.
        [Fact]
        public void Each_section_is_a_page_in_the_same_order() => Assert.Equal(RebarXSections.Ids, RebarXPages.All.Select(p => p.Id));

        [Fact]
        public void The_tree_is_these_seven_pages_in_this_order()
        {
            Assert.Equal(new[]
            {
                "pile-types | Pile types | Input | drawing | counted | PileTypes",
                "cage | Cage | Input | drawing | - | LongitudinalZones (Longitudinal), SpiralZones (Spiral), RingZones (Rings)",
                "piles | Piles | Input | drawing | counted | Piles",
                "pile-caps | Pile caps | Input | - | counted | PileCaps",
                "title-block | Title block | Input | drawing | - | Parties (Parties), Revisions (Revisions), References (References)",
                "schedule | Bar schedule | Output | - | counted | " + mbi.rebarx.ui.results.BbsTable.Schema.TableId,
                "settings | Settings | - | - | - | Settings",
            }, RebarXPages.All.Select(p => string.Join(" | ", p.Id, p.Title, p.Section ?? "-", p.ShowsDrawing ? "drawing" : "-", p.CountsRows ? "counted" : "-",
                string.Join(", ", p.Tables.Select(t => t.Schema.TableId + (t.Caption == null ? "" : " (" + t.Caption + ")"))))));
        }

        [Fact]
        public void Drawing_is_outside_the_table_tree() => Assert.Null(RebarXPages.Of("drawing"));

        [Theory]
        [InlineData("PileTypes", "pile-types", null)]
        [InlineData("LongitudinalZones", "cage", "Longitudinal")]
        [InlineData("SpiralZones", "cage", "Spiral")]
        [InlineData("RingZones", "cage", "Rings")]
        [InlineData("Piles", "piles", null)]
        [InlineData("PileCaps", "pile-caps", null)]
        [InlineData("Settings", "settings", null)]
        [InlineData("Parties", "title-block", "Parties")]
        [InlineData("Revisions", "title-block", "Revisions")]
        [InlineData("References", "title-block", "References")]
        [InlineData("x", null, null)]
        [InlineData(null, null, null)]
        public void Every_table_a_page_shows_names_its_page(string tableId, string page, string caption)
        {
            Assert.Equal((page, caption), (RebarXPages.SectionOf(tableId), RebarXPages.CaptionOf(tableId)));
            // Check the table ids against the schema too.
            if (tableId != null && tableId != "x") Assert.Contains(RebarXTables.All, s => s.TableId == tableId);
        }

        [Fact]
        public void The_bar_schedule_names_its_page()
        {
            string id = mbi.rebarx.ui.results.BbsTable.Schema.TableId;
            Assert.Equal(("schedule", null), (RebarXPages.SectionOf(id), RebarXPages.CaptionOf(id)));
        }
    }
}
