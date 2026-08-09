using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// MENU_LAYOUT reaches every row that renders a menu — and nothing overrides it in code.
    ///
    /// Both halves failed on the feature's first real use, and both failed SILENTLY, which is the only
    /// reason a source guard earns its place here (the VSTO ribbon classes cannot be linked into a net8
    /// test project, so no behavioural test can reach this code):
    ///
    ///   1. `ACTION_CLASS='Menu'` rows ignored the column. Three of the nine filled cells sat on menu
    ///      containers — the most natural row to reach for, since that row IS a menu — and the shape
    ///      never applied.
    ///   2. `mnuRepository` carried `ItemSize = Large` in mbiXRibbon.Designer.cs, so it rendered as tiles
    ///      no matter what the sheet said, while every other menu obeyed the column. Two menus with the
    ///      same cell value drew differently, and nothing in the data explained it.
    ///
    /// The second is the one worth guarding hardest: a Designer ItemSize is not merely redundant, it is
    /// unbeatable. The property is frozen once the ribbon registers the designer tree and there is no
    /// getItemSize callback anywhere in the VSTO assemblies, so no runtime code — including this feature —
    /// can ever take it back.
    /// </summary>
    public class MenuLayoutReachGuardTests
    {
        private static string Raw(params string[] parts)
            => File.ReadAllText(Path.Combine(
                   new[] { SourceTextGuard.RepoRoot() }.Concat(parts).ToArray()));

        private static string Service() => Raw("mbiXaddin", "UI", "Commands", "RibbonControlService.cs");

        [Fact]
        public void AuthoredMenusAreShapedByTheColumnToo()
        {
            string code = Service();

            Assert.True(code.IndexOf("EmitAuthoredChildren", StringComparison.Ordinal) >= 0,
                "BuildSubMenu no longer routes authored children through a layout-aware emitter — an " +
                "ACTION_CLASS='Menu' row's MENU_LAYOUT cell is being dropped without a word.");

            // Resolve-and-ignore is the failure this actually guards against: reading the cell is not the
            // same as acting on it, and the first version of the feature read it in two places and acted
            // on it in two others.
            foreach (string call in new[] { "MenuLayoutParser.IsFlattened", "MenuLayoutParser.ShowsGroupHeaders" })
                Assert.True(code.IndexOf(call, StringComparison.Ordinal) >= 0,
                    $"{call} is never consulted here, so an authored menu cannot flatten.");
        }

        [Fact]
        public void NoMenuIsGivenItsShapeInTheDesigner()
        {
            string designer = Raw("mbiXaddin", "mbiXRibbon.Designer.cs");

            int at = designer.IndexOf(".ItemSize", StringComparison.Ordinal);
            Assert.True(at < 0,
                "A menu sets ItemSize in mbiXRibbon.Designer.cs. That value is frozen at load and no " +
                "getItemSize callback exists, so MENU_LAYOUT can never override it: the menu renders as " +
                "tiles regardless of the sheet, while its neighbours obey the column. Delete the line and " +
                "set MENU_LAYOUT=Tiles on the row instead. Offending line: " +
                designer.Substring(Math.Max(0, at - 60), Math.Min(120, designer.Length - Math.Max(0, at - 60))));
        }
    }
}
