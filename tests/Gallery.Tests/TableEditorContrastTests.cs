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
