using System.Collections.Generic;
using System.Drawing;
using mbi.gallery;
using mbi.platform.window;
using Xunit;
using Xunit.Abstractions;

namespace Gallery.Tests
{
    /// <summary>
    /// The table editor's colours in Clay against WCAG 2.2 AA (W-S7, #147, round 3): 4.5:1 for text, 3:1 for an edge or a
    /// glyph. The owner's fill for a waiting cell must hold; each row-role mapping the owner chooses from, (A), (B) and (C),
    /// must hold too, or it cannot be offered (#147 item 8). Every ratio is written to the test's output for the sheet.
    /// </summary>
    public class TableEditorContrastTests
    {
        private readonly ITestOutputHelper _output;

        public TableEditorContrastTests(ITestOutputHelper output) => _output = output;

        public static TheoryData<string> Themes() => new TheoryData<string> { "light", "dark" };

        public static TheoryData<string, RowRoles> ThemesAndRoles()
        {
            var data = new TheoryData<string, RowRoles>();
            foreach (string theme in new[] { "light", "dark" })
            {
                foreach (RowRoles roles in new[] { RowRoles.A, RowRoles.B, RowRoles.C }) data.Add(theme, roles);
            }
            return data;
        }

        private static EditorTheme Find(string name) => name == "light" ? EditorTheme.Light : EditorTheme.Dark;

        [Theory]
        [MemberData(nameof(Themes))]
        public void The_waiting_cell_meets_AA(string name)
        {
            TableEditorColours c = Find(name).Colours;
            double fill = Report(name, "waiting cell text (warning-600 on warning-300 at 0.75)", c.PendingCellFore, c.PendingCellBack);
            Assert.True(fill >= Contrast.MinimumForText, $"{name}: a waiting cell's text is {fill:0.00}:1.");
        }

        [Theory]
        [MemberData(nameof(ThemesAndRoles))]
        public void Each_row_role_option_meets_AA(string name, RowRoles roles)
        {
            TableEditorColours c = Find(name).ColoursFor(roles);
            Check(name, roles, "added", c.Added, c.Background);
            Check(name, roles, "deleted (struck)", c.Deleted, c.Background);
            Check(name, roles, "error", c.Error, c.Background);
            Check(name, roles, "warning", c.Warning, c.Background);
        }

        [Theory]
        [MemberData(nameof(Themes))]
        public void The_other_parts_are_measured(string name)
        {
            TableEditorColours c = Find(name).Colours;
            Report(name, "flat x at rest (foreground-muted), text 4.5", c.DeleteFore, c.Background);
            Report(name, "flat x under the pointer (on accent), text 4.5", c.DeleteFore, c.DeleteHover);
            Report(name, "flat x pressed (on tertiary), text 4.5", c.DeleteFore, c.DeletePressed);
            Report(name, "flat x off (tertiary-foreground), exempt", c.DeleteOff, c.Background);
            Report(name, "row menu text (foreground on popover), text 4.5", c.MenuFore, c.MenuBack);
            Report(name, "row menu text on the item under the pointer (accent), text 4.5", c.MenuFore, c.MenuHover);
            Report(name, "row menu edge (border on popover), graphic 3", c.MenuBorder, c.Background);
            Report(name, "row menu item off (tertiary-foreground), exempt", c.MenuOff, c.MenuBack);
            Report(name, "skeleton (muted on bg), no rule", c.Skeleton, c.Background);
            if (c.HeaderBack.HasValue)
            {
                Report(name, "headers drawn in the pack (foreground on secondary), text 4.5", c.HeaderFore.Value, c.HeaderBack.Value);
                Report(name, "header area against the rows (secondary on bg), no rule", c.HeaderBack.Value, c.Background);
                Report(name, "header edge (input on secondary) against the header, graphic 3", c.HeaderEdge.Value, c.HeaderBack.Value);
                Report(name, "header edge (input on secondary) against the rows, graphic 3", c.HeaderEdge.Value, c.Background);
            }
        }

        /// <summary>
        /// Under selection (#147 N3): Clay has no selection role, so selection is Windows' highlight. Each row's edge keeps a
        /// gutter in its row's colour, so it is still seen against that colour at 3:1 or better; its ratio against the
        /// highlight is reported. A selected waiting cell keeps its fill, framed in the highlight or, where the highlight is
        /// under 3:1 on the fill, in the highlight's text colour.
        /// </summary>
        [Theory]
        [MemberData(nameof(ThemesAndRoles))]
        public void Each_row_cue_holds_under_selection(string name, RowRoles roles)
        {
            TableEditorColours c = Find(name).ColoursFor(roles);
            Color highlight = SystemColors.Highlight, highlightText = SystemColors.HighlightText;
            // Windows' own pair, kept native (T); reported to three places, since it sits at the line.
            double text = Report(name, "selected text (HighlightText on Highlight), Windows' own, text 4.5", highlightText, highlight);
            _output.WriteLine($"{name}: selected text, exactly: {text:0.000}:1");
            foreach (KeyValuePair<string, RowRole> row in new Dictionary<string, RowRole>
                     { ["added"] = c.Added, ["deleted"] = c.Deleted, ["error"] = c.Error, ["warning"] = c.Warning })
            {
                if (!row.Value.Edge.HasValue) continue;
                double edge = Report(name, $"({roles}) {row.Key} edge, selected, on its gutter (the row's colour), 3", row.Value.Edge.Value, row.Value.Back);
                Assert.True(edge >= Contrast.MinimumForGraphics, $"{name} ({roles}) {row.Key}: edge on its gutter {edge:0.00}:1.");
                Report(name, $"({roles}) {row.Key} edge against Highlight, without a gutter (round 3), no longer drawn", row.Value.Edge.Value, highlight);
                Report(name, $"({roles}) {row.Key} gutter against Highlight, no rule", row.Value.Back, highlight);
            }

            Color frame = Contrast.Ratio(highlight, c.PendingCellBack) >= Contrast.MinimumForGraphics ? highlight : highlightText;
            double framed = Report(name, "selected waiting cell: its frame on its fill, 3", frame, c.PendingCellBack);
            Assert.True(framed >= Contrast.MinimumForGraphics, $"{name}: a selected waiting cell's frame is {framed:0.00}:1.");
            Report(name, "selected waiting cell: Highlight on its fill", highlight, c.PendingCellBack);
        }

        /// <summary>
        /// Windows' error glyph, a red disc with a white "!" (pure red, sampled from the raw pictures), on a selected cell:
        /// the disc against Windows' highlight is reported; the glyph is read by its mark, the "!" on the disc, which WCAG 2.2
        /// Understanding SC 1.4.11 measures as the part needed to understand the graphic (#147 S3).
        /// </summary>
        [Fact]
        public void The_error_glyph_is_read_by_its_mark()
        {
            Report("windows", "error glyph's disc on a selected cell (Highlight), no rule", Color.Red, SystemColors.Highlight);
            double mark = Report("windows", "error glyph's \"!\" on its disc, 3", Color.White, Color.Red);
            Assert.True(mark >= Contrast.MinimumForGraphics, $"the glyph's mark is {mark:0.00}:1.");
        }

        private void Check(string theme, RowRoles roles, string row, RowRole role, Color background)
        {
            string what = $"({roles}) {row}";
            double text = Report(theme, what + " text, 4.5", role.Fore, role.Back);
            Assert.True(text >= Contrast.MinimumForText, $"{theme} {what}: text {text:0.00}:1.");
            Report(theme, what + " row against the background, no rule", role.Back, background);
            if (role.Edge.HasValue)
            {
                double edge = Report(theme, what + " edge on the row, 3", role.Edge.Value, role.Back);
                Assert.True(edge >= Contrast.MinimumForGraphics, $"{theme} {what}: edge {edge:0.00}:1.");
            }
        }

        private double Report(string theme, string what, Color fore, Color back)
        {
            double ratio = Contrast.Ratio(fore, back);
            _output.WriteLine($"{theme}: {what}: {Hex(fore)} on {Hex(back)} = {ratio:0.00}:1");
            return ratio;
        }

        private static string Hex(Color colour) => ColorTranslator.ToHtml(colour);
    }
}
