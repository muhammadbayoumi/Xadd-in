using System.Collections.Generic;
using System.Linq;
using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    // Verifies the PURE N-level tree builder for document-library menus. Depth is driven only by how
    // many grouping columns are supplied — the builder must nest to arbitrary depth, never a fixed 1/2.
    public class LibraryMenuTreeBuilderTests
    {
        // ── CodeLibrary column names (physical) ──
        private const string KEY = "CodeKey", LABEL = "label", ORDER = "UIOrder";
        private const string G1 = "UIGroup", G2 = "Discipline", G3 = "PartTitle";
        private const string URL = "DriveSource_DirectDownload", ACTION = "onAction";
        private const string STIP = "screentip", SUPTIP = "supertip", ICON = "IconKey";

        private static LibraryRoleMap Roles(params string[] groupCols) => new LibraryRoleMap
        {
            KeyCol = KEY, LabelCol = LABEL, OrderCol = ORDER,
            ScreenTipCol = STIP, SuperTipCol = SUPTIP, IconCol = ICON,
            ActionCol = ACTION, UrlCol = URL,
            GroupCols = groupCols
        };

        private static Dictionary<string, string> Row(
            string key, string label, string order = null,
            string g1 = null, string g2 = null, string g3 = null,
            string url = null, string action = null,
            string screentip = null, string supertip = null, string icon = null)
        {
            var d = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase)
            {
                [KEY] = key, [LABEL] = label, [ORDER] = order,
                [G1] = g1, [G2] = g2, [G3] = g3,
                [URL] = url, [ACTION] = action,
                [STIP] = screentip, [SUPTIP] = supertip, [ICON] = icon
            };
            return d;
        }

        // ── Flat (no grouping) ──
        [Fact]
        public void Flat_returns_leaves_sorted_by_order_then_label()
        {
            var rows = new[]
            {
                Row("K3", "Banana", order: "20"),
                Row("K1", "Apple",  order: "10"),
                Row("K2", "Cherry", order: "10"),
            };

            var tree = LibraryMenuTreeBuilder.BuildTree(rows, Roles());

            Assert.Equal(3, tree.Count);
            Assert.All(tree, n => Assert.True(n.IsLeaf));
            Assert.Equal(new[] { "Apple", "Cherry", "Banana" }, tree.Select(n => n.Label));
        }

        [Fact]
        public void Empty_input_returns_empty_tree()
            => Assert.Empty(LibraryMenuTreeBuilder.BuildTree(new Dictionary<string, string>[0], Roles()));

        // ── One level ──
        [Fact]
        public void Single_level_groups_rows_by_column()
        {
            var rows = new[]
            {
                Row("A", "a", g1: "Eurocode 2"),
                Row("B", "b", g1: "Eurocode 2"),
                Row("C", "c", g1: "Eurocode 3"),
            };

            var tree = LibraryMenuTreeBuilder.BuildTree(rows, Roles(G1));

            Assert.Equal(2, tree.Count);
            Assert.All(tree, n => Assert.False(n.IsLeaf));
            var ec2 = tree.Single(n => n.Label == "Eurocode 2");
            Assert.Equal(2, ec2.Children.Count);
            Assert.All(ec2.Children, c => Assert.True(c.IsLeaf));
        }

        // ── Two levels ──
        [Fact]
        public void Two_levels_nest_correctly()
        {
            var rows = new[]
            {
                Row("A", "a", g1: "Eurocode 2", g2: "Concrete"),
                Row("B", "b", g1: "Eurocode 2", g2: "Bridges"),
                Row("C", "c", g1: "Eurocode 3", g2: "Steel"),
            };

            var tree = LibraryMenuTreeBuilder.BuildTree(rows, Roles(G1, G2));

            var ec2 = tree.Single(n => n.Label == "Eurocode 2");
            Assert.Equal(2, ec2.Children.Count);                       // Bridges, Concrete
            Assert.All(ec2.Children, c => Assert.False(c.IsLeaf));     // both are sub-menus
            var concrete = ec2.Children.Single(c => c.Label == "Concrete");
            Assert.True(concrete.Children.Single().IsLeaf);
            Assert.Equal("a", concrete.Children.Single().Label);
        }

        // ── Three levels (the Eurocode example) ──
        [Fact]
        public void Three_levels_nest_to_full_depth()
        {
            var rows = new[]
            {
                Row("A", "EN 1992-1-1 (2023)", g1: "Eurocode 2", g2: "Concrete", g3: "Part 1-1"),
                Row("B", "EN 1992-1-1 (2004)", g1: "Eurocode 2", g2: "Concrete", g3: "Part 1-1"),
                Row("C", "EN 1992-2",          g1: "Eurocode 2", g2: "Concrete", g3: "Part 2"),
            };

            var tree = LibraryMenuTreeBuilder.BuildTree(rows, Roles(G1, G2, G3));

            var part11 = tree.Single(n => n.Label == "Eurocode 2")
                             .Children.Single(n => n.Label == "Concrete")
                             .Children.Single(n => n.Label == "Part 1-1");
            Assert.Equal(2, part11.Children.Count);
            Assert.All(part11.Children, c => Assert.True(c.IsLeaf));
        }

        // ── Ordering ──
        [Fact]
        public void Leaves_within_group_ordered_by_menu_order()
        {
            var rows = new[]
            {
                Row("A", "second", order: "20", g1: "G"),
                Row("B", "first",  order: "10", g1: "G"),
            };

            var leaves = LibraryMenuTreeBuilder.BuildTree(rows, Roles(G1)).Single().Children;

            Assert.Equal(new[] { "first", "second" }, leaves.Select(n => n.Label));
        }

        [Fact]
        public void Groups_ordered_by_min_order_not_just_alphabetically()
        {
            var rows = new[]
            {
                Row("A", "a", order: "99", g1: "Zebra"),   // alphabetically last, but...
                Row("B", "b", order: "1",  g1: "Zebra"),   // ...has the smallest order
                Row("C", "c", order: "50", g1: "Apple"),
            };

            var tree = LibraryMenuTreeBuilder.BuildTree(rows, Roles(G1));

            Assert.Equal(new[] { "Zebra", "Apple" }, tree.Select(n => n.Label));
        }

        // ── Partial hierarchy ──
        [Fact]
        public void Row_missing_group_value_becomes_leaf_at_that_level()
        {
            var rows = new[]
            {
                Row("A", "grouped",   g1: "Eurocode 2"),
                Row("B", "loose file", g1: null),          // no group → leaf at root, after groups
            };

            var tree = LibraryMenuTreeBuilder.BuildTree(rows, Roles(G1));

            Assert.False(tree[0].IsLeaf);                  // the group comes first
            Assert.Equal("Eurocode 2", tree[0].Label);
            Assert.True(tree[1].IsLeaf);                   // the loose file after it
            Assert.Equal("loose file", tree[1].Label);
        }

        // ── Leaf content ──
        [Fact]
        public void Leaf_carries_key_url_action_tips_icon()
        {
            var row = Row("EC0-1", "Basis", url: "https://x/y",
                          action: "Download", screentip: "st", supertip: "sup", icon: "pdf.svg");

            var leaf = LibraryMenuTreeBuilder.BuildTree(new[] { row }, Roles()).Single();

            Assert.Equal("EC0-1", leaf.Key);
            Assert.Equal("https://x/y", leaf.Url);
            Assert.Equal("Download", leaf.Action);
            Assert.Equal("st", leaf.ScreenTip);
            Assert.Equal("sup", leaf.SuperTip);
            Assert.Equal("pdf.svg", leaf.Icon);
        }

        [Fact]
        public void Label_falls_back_to_key_when_missing()
        {
            var noLabel = Row("K", null);
            Assert.Equal("K", LibraryMenuTreeBuilder.BuildTree(new[] { noLabel }, Roles()).Single().Label);
        }

        // There is deliberately NO default action. Guessing "Download" made a library whose MENU_ACTION
        // column was never tagged look correctly configured, so the authoring gap stayed invisible.
        // Null instead, and the renderer shows those rows disabled with the reason.
        [Fact]
        public void Action_is_null_when_missing_and_never_guessed()
        {
            var leaf = LibraryMenuTreeBuilder.BuildTree(new[] { Row("K", "L", action: null) }, Roles()).Single();
            Assert.Null(leaf.Action);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void Action_is_null_for_a_blank_cell_too(string blank)
        {
            // A blank cell and an untagged column are the same authoring gap — they must not differ.
            var leaf = LibraryMenuTreeBuilder.BuildTree(new[] { Row("K", "L", action: blank) }, Roles()).Single();
            Assert.Null(leaf.Action);
        }

        [Fact]
        public void Action_is_null_when_the_column_is_not_tagged_at_all()
        {
            var roles = Roles();
            roles.ActionCol = null;
            var leaf = LibraryMenuTreeBuilder.BuildTree(new[] { Row("K", "L", action: "Download") }, roles).Single();
            Assert.Null(leaf.Action);
        }

        [Fact]
        public void LeafCount_counts_all_descendants()
        {
            var rows = new[]
            {
                Row("A", "a", g1: "G1", g2: "S1"),
                Row("B", "b", g1: "G1", g2: "S1"),
                Row("C", "c", g1: "G2", g2: "S2"),
            };

            var tree = LibraryMenuTreeBuilder.BuildTree(rows, Roles(G1, G2));
            Assert.Equal(3, tree.Sum(n => n.LeafCount));
        }

        [Fact]
        public void Null_roles_throws()
            => Assert.Throws<System.ArgumentNullException>(
                () => LibraryMenuTreeBuilder.BuildTree(new Dictionary<string, string>[0], null));
    }
}
