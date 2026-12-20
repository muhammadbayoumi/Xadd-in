using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using mbi.platform.window;
using mbi.window.core;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// B1b's tree folds without the flicker (#1126): it asks its native window for double buffering as its handle is made,
    /// and it pauses its own redraw round every fold and unfold, so a fold is drawn once instead of animated in erase steps.
    /// No window is shown: a tree gets its handle and is never shown, and the redraw messages WinForms sends it are read by a
    /// watcher on its handle.
    /// </summary>
    public class PageTreePaintTests
    {
        private static WindowTheme Dark => WindowTheme.From(PackRegistry.ClayDark);

        // RebarX's first version as the core's tests hold it (RebarXFirstVersionTests): RebarX > Piles > Bar schedule, with
        // its 3 issues, and Inputs.
        private static WindowContent RebarX()
        {
            var schedule = new WindowPage("rebarx.schedule", "Bar schedule") { Count = 3 };
            var inputs = new WindowPage("rebarx.inputs", "Inputs");
            var piles = new PageElement("rebarx.piles", "Piles", new[] { schedule, inputs });
            return new WindowContent(new[] { new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[] { piles }) });
        }

        // A tree with RebarX's rows, every group open, its handle made and never shown.
        private static PageTree TreeOf()
        {
            var tree = new PageTree(Dark) { Size = new Size(320, 300) };
            IntPtr unused = tree.Handle;
            tree.Fill(RebarX());
            return tree;
        }

        // The tree had no double buffering, so every repaint first erased the whole tree (#1126). Windows cannot answer here
        // whether the tree now has it: a test runner's tree is comctl32 5.82, where TVM_GETEXTENDEDSTYLE still answers 0
        // after TVM_SETEXTENDEDSTYLE was sent straight from a test (measured), while Excel's and the gallery's trees are
        // Common Controls 6 (facts-ui-build 3.1). So the asking itself is held: as the handle is made, the tree hands its
        // native window TVM_SETEXTENDEDSTYLE with TVS_EX_DOUBLEBUFFER as the mask and the value.
        [Fact]
        public void The_tree_asks_Windows_for_double_buffering()
        {
            string body = BodyOf(PageTreeCode(), "protected override void OnHandleCreated(EventArgs e)");

            Assert.Matches(DoubleBufferAsk, body);
            // The guard finds the call, not the shape around it: with the line gone, it finds nothing.
            Assert.DoesNotMatch(DoubleBufferAsk, Regex.Replace(body, @"DefWndProc\(ref \w+\);", ""));
            // TVM_SETEXTENDEDSTYLE is TV_FIRST + 44, and TVS_EX_DOUBLEBUFFER 0x0004.
            Assert.Equal(0x1100 + 44, typeof(PageTree)
                .GetField("TvmSetExtendedStyle", BindingFlags.NonPublic | BindingFlags.Static).GetRawConstantValue());
            Assert.Equal(0x0004, PageTree.TvsExDoubleBuffer);
        }

        private const string DoubleBufferAsk =
            @"base\.OnHandleCreated\(e\); Message (\w+) = Message\.Create\(Handle, TvmSetExtendedStyle, " +
            @"\(IntPtr\)TvsExDoubleBuffer, \(IntPtr\)TvsExDoubleBuffer\); DefWndProc\(ref \1\);";

        // The repository's root: the folder that holds the solution, walked up from where the tests run.
        private static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "mbiXaddin.slnx"))) dir = dir.Parent;
            Assert.True(dir != null, "The folder that holds mbiXaddin.slnx is not above " + AppContext.BaseDirectory);
            return dir.FullName;
        }

        // PageTree.cs as code: comments gone, so that prose naming a call is not mistaken for it, and each run of spaces one.
        private static string PageTreeCode() => Regex.Replace(
            Regex.Replace(File.ReadAllText(Path.Combine(RepoRoot(), "platform", "mbi.platform", "Window", "PageTree.cs")),
                @"//[^\n]*|/\*.*?\*/", "", RegexOptions.Singleline),
            @"\s+", " ");

        // The body of the one method with this signature, to its closing brace.
        private static string BodyOf(string code, string signature)
        {
            int at = code.IndexOf(signature, StringComparison.Ordinal);
            Assert.True(at >= 0, "PageTree.cs has no " + signature + ": anchor this guard again.");
            int open = code.IndexOf('{', at);
            int depth = 0;
            for (int i = open; i < code.Length; i++)
            {
                if (code[i] == '{') depth++;
                else if (code[i] == '}' && --depth == 0) return code.Substring(open, i - open + 1);
            }
            throw new InvalidOperationException("Unbalanced braces after " + signature);
        }

        private const int WM_SETREDRAW = 0x000B;

        // The tree's redraw messages as WinForms sends them to its handle, read by a window procedure set over the tree's
        // own: WM_SETREDRAW as Windows reads it, 0 when the redraw is off and 1 when it is on, in order. (WinForms turns it
        // back on with -1.)
        private sealed class RedrawWatcher : NativeWindow
        {
            private readonly List<int> _redraws = new List<int>();

            public int[] Redraws => _redraws.ToArray();

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_SETREDRAW) _redraws.Add(m.WParam == IntPtr.Zero ? 0 : 1);
                base.WndProc(ref m);
            }
        }

        // The redraw messages the tree is sent while the action runs. The watcher is released before the tree goes: a
        // procedure still set on its handle would take the messages of its going.
        private static int[] RedrawsWhile(PageTree tree, Action action)
        {
            var watcher = new RedrawWatcher();
            watcher.AssignHandle(tree.Handle);
            try
            {
                action();
                return watcher.Redraws;
            }
            finally
            {
                watcher.ReleaseHandle();
            }
        }

        // A left click on the row, as Windows raises it on the tree: the tree's OnNodeMouseClick, by reflection, as
        // SidebarTests does.
        private static void Click(PageTree tree, TreeNode node, Point at) =>
            typeof(TreeView).GetMethod("OnNodeMouseClick", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(tree, new object[] { new TreeNodeMouseClickEventArgs(node, MouseButtons.Left, 1, at.X, at.Y) });

        // A fold pauses the tree's redraw and ends the pause as the fold is done: Windows animates a fold in many erase
        // steps, which flicker, and with the redraw paused the fold is drawn once (#1126). One pause for each fold, and no
        // more: Collapse() on the group folds the element it holds first, then the group itself, and Expand() unfolds the
        // group alone. The later pairs prove the earlier pauses ended: with a pause left open, WinForms would send no
        // WM_SETREDRAW at all for the next one.
        [Fact]
        public void A_fold_pauses_the_tree_s_redraw_once()
        {
            using (PageTree tree = TreeOf())
            {
                TreeNode group = tree.Find("rebarx");
                Assert.Equal(new[] { 0, 1, 0, 1 }, RedrawsWhile(tree, () => group.Collapse()));
                Assert.False(group.IsExpanded);
                Assert.Equal(new[] { 0, 1 }, RedrawsWhile(tree, () => group.Expand()));
                Assert.True(group.IsExpanded);
            }
        }

        // A click on a row that holds rows folds it with the redraw paused too: the click folds through OnNodeMouseClick to
        // Toggle, as it does for a user, and each of its folds is drawn once as well (#1126).
        [Fact]
        public void A_click_on_a_group_row_folds_it_with_redraw_paused()
        {
            using (PageTree tree = TreeOf())
            {
                TreeNode group = tree.Find("rebarx");
                int[] redraws = RedrawsWhile(tree, () => Click(tree, group, new Point(12, group.Bounds.Top + 4)));
                Assert.Equal(new[] { 0, 1, 0, 1 }, redraws);
                Assert.False(group.IsExpanded);
            }
        }

        // The pause is the fold's alone: selecting a row has the tree repainted too, and pauses nothing.
        [Fact]
        public void Selecting_a_page_row_pauses_nothing()
        {
            using (PageTree tree = TreeOf())
                Assert.Empty(RedrawsWhile(tree, () => tree.SelectedNode = tree.Find("rebarx.inputs")));
        }
    }
}
