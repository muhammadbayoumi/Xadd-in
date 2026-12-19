using System;
using System.IO;
using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    // RibbonText.SheetTip (#948): a tooltip cell read from a sheet is split on "  |  " into lines, because
    // the published TSV the add-in reads turns a line break inside a cell into a space.
    public class RibbonSheetTipTests
    {
        private static readonly string NL = Environment.NewLine;

        [Fact]
        public void The_marker_is_two_spaces_a_bar_two_spaces()
        {
            Assert.Equal("  |  ", RibbonText.LineMarker);
        }

        [Fact]
        public void Null_and_empty_pass_through()
        {
            Assert.Null(RibbonText.SheetTip(null));
            Assert.Equal("", RibbonText.SheetTip(""));
        }

        [Fact]
        public void A_cell_without_the_marker_shows_as_before()
        {
            // Untouched, spaces at the ends included: the split must not change a cell that has no marker.
            const string s = " Contains 450+ items. Updated monthly. ";
            Assert.Same(s, RibbonText.SheetTip(s));
        }

        [Fact]
        public void A_single_bar_without_the_spaces_is_not_a_marker()
        {
            const string s = "A|B | C  |D";
            Assert.Equal(s, RibbonText.SheetTip(s));
        }

        [Fact]
        public void One_marker_gives_two_lines()
        {
            Assert.Equal("First" + NL + "Second", RibbonText.SheetTip("First  |  Second"));
        }

        [Fact]
        public void The_four_part_codes_tooltip_gives_four_lines()
        {
            // CodeLibrary row 18 (EC2 Part 1-1, 2004), as #948 quotes it.
            string cell = "General rules and rules for buildings  |  Edition 2004 · EN 1992-1-1:2004 · English" +
                          "  |  Status: Current  |  Issued by: Eurocode (CEN)";

            string tip = RibbonText.SheetTip(cell);

            Assert.Equal(
                "General rules and rules for buildings" + NL +
                "Edition 2004 · EN 1992-1-1:2004 · English" + NL +
                "Status: Current" + NL +
                "Issued by: Eurocode (CEN)", tip);
            Assert.Equal(4, tip.Split(new[] { NL }, StringSplitOptions.None).Length);
        }

        [Fact]
        public void Leading_and_trailing_markers_leave_no_empty_line()
        {
            Assert.Equal("A" + NL + "B", RibbonText.SheetTip("  |  A  |  B  |  "));
        }

        [Fact]
        public void Empty_parts_between_markers_are_dropped()
        {
            Assert.Equal("A" + NL + "B", RibbonText.SheetTip("A  |    |  B"));
        }

        [Fact]
        public void A_cell_that_is_only_markers_is_empty()
        {
            Assert.Equal("", RibbonText.SheetTip("  |    |  "));
        }

        [Fact]
        public void Each_line_is_trimmed()
        {
            Assert.Equal("A" + NL + "B", RibbonText.SheetTip("A     |     B"));
        }

        [Fact]
        public void Arabic_text_splits_the_same_way()
        {
            string cell = "الأحمال والقوى  |  الإصدار 2024 · SBC 301 (2024) · العربية  |  الحالة: سارية";

            Assert.Equal(
                "الأحمال والقوى" + NL +
                "الإصدار 2024 · SBC 301 (2024) · العربية" + NL +
                "الحالة: سارية", RibbonText.SheetTip(cell));
        }

        [Fact]
        public void The_clamp_counts_the_split_text()
        {
            // Two parts of 600 characters: 1205 with the marker, 1202 once split on a CRLF. Both over the
            // limit, so the result is clamped, and it holds the line break, not the marker.
            string part = new string('x', 600);
            string tip = RibbonText.SheetTip(part + RibbonText.LineMarker + part);

            Assert.Equal(RibbonText.MaxLength, tip.Length);
            Assert.EndsWith("…", tip);
            Assert.DoesNotContain(RibbonText.LineMarker, tip);
            Assert.StartsWith(part + NL, tip);
        }

        [Fact]
        public void A_split_that_fits_is_not_clamped()
        {
            // 1020 characters with the markers, under the limit either way: nothing is cut.
            string part = new string('y', 335);
            string cell = part + RibbonText.LineMarker + part + RibbonText.LineMarker + part;

            string tip = RibbonText.SheetTip(cell);

            Assert.Equal(part + NL + part + NL + part, tip);
        }

        [Fact]
        public void Splitting_twice_changes_nothing()
        {
            string once = RibbonText.SheetTip("A  |  B  |  C");
            Assert.Equal(once, RibbonText.SheetTip(once));
        }
        // The wiring: every place that puts a sheet's tooltip cell on a ribbon control goes through SheetTip,
        // so the marker never reaches Excel as text. A plain Clamp on one of these cells would pass every
        // test above and still show "  |  " in the codes menus.
        [Theory]
        [InlineData("LibraryMenuBuilder.cs", "RibbonText.SheetTip(node.SuperTip)", 1)]
        [InlineData("RibbonContentBuilder.cs", "RibbonText.SheetTip(view.SUPER_TIP)", 1)]
        [InlineData("ViewListMenuBuilder.cs", "RibbonText.SheetTip(v.SuperTip)", 1)]
        [InlineData("RibbonControlService.cs", "RibbonText.SheetTip(tips.SuperTip)", 1)]
        [InlineData("RibbonControlService.cs", "RibbonText.SheetTip(display.SuperTip", 6)]
        public void Sheet_tooltips_reach_the_ribbon_through_SheetTip(string file, string call, int count)
        {
            string source = ReadCommand(file);
            int found = (source.Length - source.Replace(call, string.Empty).Length) / call.Length;
            Assert.Equal(count, found);
        }

        [Theory]
        [InlineData("LibraryMenuBuilder.cs", "RibbonText.Clamp(node.SuperTip)")]
        [InlineData("RibbonContentBuilder.cs", "RibbonText.Clamp(view.SUPER_TIP)")]
        [InlineData("ViewListMenuBuilder.cs", "RibbonText.Clamp(v.SuperTip)")]
        [InlineData("RibbonControlService.cs", "RibbonText.Clamp(tips.SuperTip)")]
        [InlineData("RibbonControlService.cs", "RibbonText.Clamp(display.SuperTip")]
        public void No_sheet_tooltip_is_only_clamped(string file, string call)
        {
            Assert.DoesNotContain(call, ReadCommand(file));
        }

        private static string ReadCommand(string file)
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "mbiXaddin.slnx"))) dir = dir.Parent;
            Assert.True(dir != null, "Could not locate the repository root (mbiXaddin.slnx).");
            return File.ReadAllText(Path.Combine(dir.FullName, "mbiXaddin", "UI", "Commands", file));
        }
    }
}
