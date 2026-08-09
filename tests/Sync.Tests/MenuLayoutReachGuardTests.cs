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

        /// <summary>
        /// The tile size is decided in CreateRibbonObjects, the last moment ItemSize is writable. VSTO
        /// calls it from inside Office's ribbon query with no try/catch of its own, so an exception
        /// escaping costs the ENTIRE ribbon — every tab, every button — not just the tile size.
        ///
        /// Nothing else can catch this. The method cannot be unit-tested (it constructs a live VSTO
        /// ribbon), and the failure does not appear in a build or a test run: the add-in simply has no
        /// ribbon on the next Excel start, with the tile feature the least of what is missing.
        /// </summary>
        [Fact]
        public void TheStartupTileHookCannotThrowIntoOffice()
        {
            string addin = Raw("mbiXaddin", "ThisAddIn.cs");

            // Anchored on the DECLARATION, not the bare name: the name also appears in the comment
            // above the method explaining why this hook point was chosen, and matching that instead
            // sliced a body the assertions then judged. The first version of this guard did exactly
            // that and failed on correct code.
            const string Decl = "protected override Microsoft.Office.Tools.Ribbon.IRibbonExtension[] CreateRibbonObjects";

            int at = addin.IndexOf(Decl, StringComparison.Ordinal);
            if (at < 0) return;   // hook removed entirely — nothing to guard

            // The method's own closing brace is the first one at class-member indentation.
            int end = addin.IndexOf("\n        }", at, StringComparison.Ordinal);
            string body = end > at ? addin.Substring(at, end - at) : addin.Substring(at);

            Assert.True(body.IndexOf("try", StringComparison.Ordinal) >= 0
                     && body.IndexOf("catch (Exception", StringComparison.Ordinal) >= 0,
                "CreateRibbonObjects has no catch-all. VSTO invokes it from Office's ribbon query with " +
                "no guard of its own, so anything thrown here removes the whole ribbon from Excel.");

            // The ribbon must exist before the work starts, so the catch has something to hand back.
            int made = body.IndexOf("new mbiXRibbon()", StringComparison.Ordinal);
            int tried = body.IndexOf("try", StringComparison.Ordinal);
            Assert.True(made >= 0 && made < tried,
                "The ribbon must be constructed BEFORE the guarded block, or the catch path has no " +
                "ribbon to return and Excel gets an empty array.");

            Assert.True(addin.IndexOf("new LocalDbManager", StringComparison.Ordinal) < 0,
                "ThisAddIn constructs a LocalDbManager. It must not be used at phase 0: its builder " +
                "sets FailIfMissing=false and it runs PRAGMA journal_mode=WAL, so it would CREATE and " +
                "WRITE a database inside a folder Paths.Initialize() has not made yet.");

            Assert.True(addin.IndexOf("Read Only=True", StringComparison.Ordinal) >= 0,
                "The phase-0 database read is not read-only. At this moment the add-in has no claim on " +
                "the file and no folder of its own yet; a writable connection can create one.");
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
