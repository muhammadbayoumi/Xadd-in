using System.Drawing;
using mbi.gallery;
using mbi.platform.window;
using Xunit;
using Xunit.Abstractions;

namespace Gallery.Tests
{
    /// <summary>
    /// The table editor's waiting colours against WCAG 2.2 AA (W-S7, #147). The owner's fill for a waiting cell,
    /// warning-600 text on warning-300 at 0.75, is measured; where it fails 4.5:1 the edge variant is drawn, its text in
    /// the normal foreground and its 3-px edge held to 3:1. Each ratio is written to the test's output.
    /// </summary>
    public class TableEditorContrastTests
    {
        private readonly ITestOutputHelper _output;

        public TableEditorContrastTests(ITestOutputHelper output) => _output = output;

        public static TheoryData<string> Themes() => new TheoryData<string> { "light", "dark" };

        private static EditorTheme Find(string name) => name == "light" ? EditorTheme.Light : EditorTheme.Dark;

        [Theory]
        [MemberData(nameof(Themes))]
        public void The_edge_variant_and_the_waiting_rows_meet_AA(string name)
        {
            TableEditorColours c = Find(name).Colours;
            double fill = Contrast.Ratio(c.PendingCellFore, c.PendingCellBack);
            double edgeText = Contrast.Ratio(c.Foreground, c.Background);
            double edge = Contrast.Ratio(c.PendingEdge, c.Background);
            double added = Contrast.Ratio(c.Foreground, c.AddedRowBack);
            double deleted = Contrast.Ratio(c.Foreground, c.DeletedRowBack);

            _output.WriteLine($"{name}: fill text {Hex(c.PendingCellFore)} on {Hex(c.PendingCellBack)} = {fill:0.00}:1");
            _output.WriteLine($"{name}: edge variant text {Hex(c.Foreground)} on {Hex(c.Background)} = {edgeText:0.00}:1");
            _output.WriteLine($"{name}: edge {Hex(c.PendingEdge)} on {Hex(c.Background)} = {edge:0.00}:1");
            _output.WriteLine($"{name}: added row text on {Hex(c.AddedRowBack)} = {added:0.00}:1");
            _output.WriteLine($"{name}: deleted row text on {Hex(c.DeletedRowBack)} = {deleted:0.00}:1");

            Assert.True(edgeText >= Contrast.MinimumForText, $"{name}: the edge variant's text is {edgeText:0.00}:1.");
            Assert.True(edge >= Contrast.MinimumForGraphics, $"{name}: the edge is {edge:0.00}:1.");
            Assert.True(added >= Contrast.MinimumForText, $"{name}: an added row's text is {added:0.00}:1.");
            Assert.True(deleted >= Contrast.MinimumForText, $"{name}: a deleted row's text is {deleted:0.00}:1.");
        }

        private static string Hex(Color colour) => ColorTranslator.ToHtml(colour);
    }
}
