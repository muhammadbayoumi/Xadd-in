using System.Drawing;
using mbi.gallery;
using mbi.platform.window;
using Xunit;
using Xunit.Abstractions;

namespace Gallery.Tests
{
    /// <summary>
    /// The table editor's colours in Clay against WCAG 2.2 AA (W-S7, #147, round 2). The owner's fill for a waiting cell,
    /// warning-600 text on warning-300 at 0.75, and the tinted rows' text must hold 4.5:1; the options the owner chooses
    /// between (the rows' text marks, the flat ×) are measured and written to the test's output, each against its rule.
    /// </summary>
    public class TableEditorContrastTests
    {
        private readonly ITestOutputHelper _output;

        public TableEditorContrastTests(ITestOutputHelper output) => _output = output;

        public static TheoryData<string> Themes() => new TheoryData<string> { "light", "dark" };

        private static EditorTheme Find(string name) => name == "light" ? EditorTheme.Light : EditorTheme.Dark;

        [Theory]
        [MemberData(nameof(Themes))]
        public void The_waiting_cell_and_the_tinted_rows_meet_AA(string name)
        {
            TableEditorColours c = Find(name).Colours;
            double fill = Report(name, "waiting cell text (warning-600 on warning-300 at 0.75)", c.PendingCellFore, c.PendingCellBack);
            double added = Report(name, "added row, tint only, text (foreground)", c.Foreground, c.AddedRowBack);
            double deleted = Report(name, "deleted row, tint only, text (foreground)", c.Foreground, c.DeletedRowBack);

            Assert.True(fill >= Contrast.MinimumForText, $"{name}: a waiting cell's text is {fill:0.00}:1.");
            Assert.True(added >= Contrast.MinimumForText, $"{name}: an added row's text is {added:0.00}:1.");
            Assert.True(deleted >= Contrast.MinimumForText, $"{name}: a deleted row's text is {deleted:0.00}:1.");
        }

        [Theory]
        [MemberData(nameof(Themes))]
        public void The_options_are_measured(string name)
        {
            TableEditorColours c = Find(name).Colours;
            Report(name, "added row, text mark (brand-link), text 4.5", c.AddedRowFore, c.AddedRowBack);
            Report(name, "added row edge (brand-default), graphic 3", c.AddedRowEdge, c.AddedRowBack);
            Report(name, "deleted row, text mark (destructive-default), text 4.5", c.DeletedRowFore, c.DeletedRowBack);
            Report(name, "deleted row edge (destructive-default), graphic 3", c.DeletedRowEdge, c.DeletedRowBack);
            Report(name, "flat x at rest (foreground-muted), text 4.5", c.DeleteFore, c.Background);
            Report(name, "flat x under the pointer (on accent), text 4.5", c.DeleteFore, c.DeleteHover);
            Report(name, "flat x pressed (on tertiary), text 4.5", c.DeleteFore, c.DeletePressed);
            Report(name, "flat x off (tertiary-foreground), exempt", c.DeleteOff, c.Background);
            if (c.HeaderBack.HasValue) Report(name, "headers drawn in the pack (foreground on secondary)", c.HeaderFore.Value, c.HeaderBack.Value);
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
