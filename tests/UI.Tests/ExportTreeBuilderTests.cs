using mbiXaddin.Core.UI;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace UI.Tests
{
    // Guards for the export tree — the menu that replaces hand-authored view+button pairs.
    //
    // The rule these tests exist to hold: the menu is DERIVED, so it can never disagree with the data.
    // The old arrangement (one SYS_EXPORT_VIEWS row + one SYS_RIBBON_CONTROLS row per category) was
    // correct only for as long as someone kept editing it, and went silently stale otherwise.
    public class ExportTreeBuilderTests
    {
        private const string CAT = "category", SUB = "sub", ORD = "ord", LEAF = "leaf";

        private static IReadOnlyDictionary<string, string> Row(
            string cat, string sub = null, string ord = null, string leaf = null)
        {
            var d = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase) { [CAT] = cat };
            if (sub != null) d[SUB] = sub;
            if (ord != null) d[ORD] = ord;
            if (leaf != null) d[LEAF] = leaf;
            return d;
        }

        private static ExportTreeOptions Opts(params string[] cols)
            => new ExportTreeOptions { GroupCols = cols.Length == 0 ? new[] { CAT } : cols, OrderCol = ORD };

        // ── 1. One node per distinct value ──

        [Fact]
        public void One_node_per_distinct_value_with_its_row_count()
        {
            var tree = ExportTreeBuilder.Build(
                new[] { Row("Water proofing"), Row("Water proofing"), Row("Tile adhesive") }, Opts());

            Assert.Equal(3, tree.TotalRows);
            Assert.Equal(2, tree.Nodes.Count);
            Assert.Equal(2, tree.Nodes.Single(n => n.Label == "Water proofing").RowCount);
            Assert.Equal(1, tree.Nodes.Single(n => n.Label == "Tile adhesive").RowCount);
        }

        [Fact]
        public void Distinct_values_are_matched_case_insensitively()
        {
            var tree = ExportTreeBuilder.Build(new[] { Row("Epoxy"), Row("EPOXY") }, Opts());
            Assert.Single(tree.Nodes);
            Assert.Equal(2, tree.Nodes[0].RowCount);
        }

        // THE defect this API shape exists to prevent. A node that merges spellings must hand the
        // consumer EVERY spelling, or the parameterized export returns fewer rows than the node
        // counted and the remainder are unreachable from the menu. SQLite compares TEXT under
        // BINARY collation, so one normalized value would not match the others.
        [Fact]
        public void A_merged_node_carries_every_raw_spelling_it_counted()
        {
            var tree = ExportTreeBuilder.Build(
                new[] { Row("Epoxy"), Row("EPOXY"), Row("epoxy") }, Opts());

            var node = Assert.Single(tree.Nodes);
            Assert.Equal(3, node.RowCount);
            Assert.Equal(3, node.Path.Single().Values.Count);
            Assert.Contains("Epoxy", node.Path.Single().Values);
            Assert.Contains("EPOXY", node.Path.Single().Values);
            Assert.Contains("epoxy", node.Path.Single().Values);
        }

        // Grouping trims; matching must not. Trimming at ingest is opt-in per column, so a padded
        // value genuinely reaches the table and a trimmed filter would miss it.
        [Fact]
        public void Padded_values_group_together_but_are_matched_untrimmed()
        {
            var tree = ExportTreeBuilder.Build(new[] { Row("Epoxy"), Row(" Epoxy ") }, Opts());

            var node = Assert.Single(tree.Nodes);
            Assert.Equal(2, node.RowCount);
            Assert.Contains(" Epoxy ", node.Path.Single().Values);
            Assert.Contains("Epoxy", node.Path.Single().Values);
        }

        [Fact]
        public void Values_are_deduplicated_but_never_normalized()
        {
            var tree = ExportTreeBuilder.Build(new[] { Row("Epoxy"), Row("Epoxy") }, Opts());
            Assert.Equal(new[] { "Epoxy" }, Assert.Single(tree.Nodes).Path.Single().Values);
        }

        // The label used to be the group key, i.e. whichever spelling the database happened to
        // return first, so the same data rendered a different menu depending on row order.
        [Fact]
        public void Label_does_not_depend_on_row_order()
        {
            var a = ExportTreeBuilder.Build(new[] { Row("EPOXY"), Row("Epoxy"), Row("Epoxy") }, Opts());
            var b = ExportTreeBuilder.Build(new[] { Row("Epoxy"), Row("Epoxy"), Row("EPOXY") }, Opts());

            Assert.Equal(a.Nodes.Single().Label, b.Nodes.Single().Label);
            Assert.Equal("Epoxy", a.Nodes.Single().Label);   // the majority spelling
        }

        // ── 2. The filter path is data, never SQL ──

        [Fact]
        public void Node_carries_its_filter_as_column_value_pairs()
        {
            var tree = ExportTreeBuilder.Build(new[] { Row("Water proofing") }, Opts());
            var step = tree.Nodes.Single().Path.Single();

            Assert.Equal(CAT, step.Column);
            Assert.Equal(new[] { "Water proofing" }, step.Values);
        }

        // A real Sika category. If the path were ever flattened into a SQL string this is the value that
        // would prove it — and a value containing an apostrophe would do worse than break the query.
        [Fact]
        public void Values_with_sql_significant_characters_survive_untouched()
        {
            var tree = ExportTreeBuilder.Build(
                new[] { Row("Epoxy & Cement Flooring"), Row("Bob's Mix") }, Opts());

            var values = tree.Nodes.SelectMany(n => n.Path.Single().Values).ToList();
            Assert.Contains("Epoxy & Cement Flooring", values);
            Assert.Contains("Bob's Mix", values);
        }

        [Fact]
        public void Nested_node_path_carries_every_level_in_order()
        {
            var tree = ExportTreeBuilder.Build(
                new[] { Row("Chemicals", "Epoxy") }, Opts(CAT, SUB));

            var child = tree.Nodes.Single().Children.Single();
            Assert.Equal(2, child.Path.Count);
            Assert.Equal(CAT, child.Path[0].Column);
            Assert.Equal(new[] { "Chemicals" }, child.Path[0].Values);
            Assert.Equal(SUB, child.Path[1].Column);
            Assert.Equal(new[] { "Epoxy" }, child.Path[1].Values);
        }

        // ── 3. Depth follows the columns ──

        [Fact]
        public void Depth_is_the_number_of_group_columns()
        {
            var rows = new[] { Row("A", "A1"), Row("A", "A2"), Row("B", "B1") };

            Assert.All(ExportTreeBuilder.Build(rows, Opts(CAT)).Nodes, n => Assert.Empty(n.Children));
            Assert.Equal(2, ExportTreeBuilder.Build(rows, Opts(CAT, SUB)).Nodes.Single(n => n.Label == "A").Children.Count);
        }

        [Fact]
        public void No_group_columns_yields_no_nodes_but_still_counts_the_rows()
        {
            // An authoring error the caller must report — but the row count still supports an
            // "export everything" item, so the control is not left useless.
            var tree = ExportTreeBuilder.Build(new[] { Row("A"), Row("B") },
                new ExportTreeOptions { GroupCols = new string[0] });

            Assert.Empty(tree.Nodes);
            Assert.Equal(2, tree.TotalRows);
        }

        // ── 4. Rows with no value are covered, not invented ──

        [Fact]
        public void Rows_missing_the_group_value_produce_no_node()
        {
            // They stay inside the parent's export, which already covers them. An "(unspecified)" node
            // would put a value in the menu that does not exist in the data.
            var tree = ExportTreeBuilder.Build(new[] { Row("A"), Row(null), Row("   ") }, Opts());

            Assert.Single(tree.Nodes);
            Assert.Equal("A", tree.Nodes[0].Label);
            Assert.Equal(3, tree.TotalRows);   // the export-everything item still covers all three
        }

        // ── 5. Ordering ──

        [Fact]
        public void Groups_sort_by_smallest_order_then_alphabetically()
        {
            var tree = ExportTreeBuilder.Build(new[]
            {
                Row("Zulu",  ord: "10"),
                Row("Alpha", ord: "20"),
                Row("Bravo"),            // no order → last
                Row("Alpha", ord: "5"),  // pulls Alpha ahead of Zulu
            }, Opts());

            Assert.Equal(new[] { "Alpha", "Zulu", "Bravo" }, tree.Nodes.Select(n => n.Label));
        }

        [Fact]
        public void Unordered_groups_are_alphabetical()
        {
            var tree = ExportTreeBuilder.Build(new[] { Row("Charlie"), Row("alpha"), Row("Bravo") }, Opts());
            Assert.Equal(new[] { "alpha", "Bravo", "Charlie" }, tree.Nodes.Select(n => n.Label));
        }

        // ── 6. The cap is never silent ──

        [Fact]
        public void Level_is_capped_and_the_overflow_is_counted()
        {
            var rows = Enumerable.Range(1, 60).Select(i => Row("cat" + i.ToString("D3"))).ToArray();
            var opts = Opts();
            opts.MaxNodesPerLevel = 50;

            var tree = ExportTreeBuilder.Build(rows, opts);

            Assert.Equal(50, tree.Nodes.Count);
            Assert.True(tree.Truncated);
            Assert.Equal(10, tree.HiddenNodes);
            Assert.Equal(60, tree.TotalRows);   // the row count is NOT capped — only the menu is
        }

        [Fact]
        public void Nothing_is_flagged_truncated_when_everything_fits()
        {
            var tree = ExportTreeBuilder.Build(new[] { Row("A"), Row("B") }, Opts());
            Assert.False(tree.Truncated);
            Assert.Equal(0, tree.HiddenNodes);
        }

        // ChildrenHidden must mean THIS node's own children. Deriving it by differencing the
        // whole-tree counter around the recursive call made every ancestor claim the same losses.
        [Fact]
        public void Hidden_children_are_attributed_only_to_the_parent_that_lost_them()
        {
            var rows = Enumerable.Range(1, 8).Select(i => Row("A", "sub" + i)).ToArray();
            var opts = Opts(CAT, SUB);
            opts.MaxNodesPerLevel = 5;

            var tree = ExportTreeBuilder.Build(rows, opts);
            var parent = tree.Nodes.Single();

            Assert.Equal(5, parent.Children.Count);
            Assert.True(parent.ChildrenTruncated);
            Assert.Equal(3, parent.ChildrenHidden);
            Assert.Equal(3, tree.HiddenNodes);

            // The grandchild level lost nothing, so no child may claim a loss.
            Assert.All(parent.Children, ch =>
            {
                Assert.False(ch.ChildrenTruncated);
                Assert.Equal(0, ch.ChildrenHidden);
            });
        }

        [Fact]
        public void A_deep_loss_is_not_charged_to_every_ancestor()
        {
            // One category, one sub, eight leaves, cap 5 -> only the SUB node lost children.
            var rows = Enumerable.Range(1, 8).Select(i => Row("A", "S1", leaf: "L" + i)).ToArray();
            var opts = new ExportTreeOptions { GroupCols = new[] { CAT, SUB, LEAF }, MaxNodesPerLevel = 5 };

            var tree = ExportTreeBuilder.Build(rows, opts);
            var cat = tree.Nodes.Single();
            var sub = cat.Children.Single();

            Assert.Equal(3, tree.HiddenNodes);
            Assert.Equal(0, cat.ChildrenHidden);      // it kept its only child
            Assert.False(cat.ChildrenTruncated);
            Assert.Equal(3, sub.ChildrenHidden);      // the loss belongs here
            Assert.True(sub.ChildrenTruncated);
        }

        // ── 7. Determinism ──

        // Building the same array twice cannot fail for any deterministic implementation, so it
        // proved nothing. The determinism that matters is across ROW ORDER: the database makes no
        // ordering promise, and a menu that reshuffles between syncs is the real risk.
        [Fact]
        public void Result_does_not_depend_on_the_order_rows_come_back_in()
        {
            var rows = new[] { Row("B", ord: "2"), Row("A", ord: "1"), Row("B"), Row("c") };
            var forward = ExportTreeBuilder.Build(rows, Opts());
            var reversed = ExportTreeBuilder.Build(rows.Reverse().ToArray(), Opts());

            Assert.Equal(forward.Nodes.Select(n => n.Label), reversed.Nodes.Select(n => n.Label));
            Assert.Equal(forward.Nodes.Select(n => n.RowCount), reversed.Nodes.Select(n => n.RowCount));
            Assert.Equal(forward.Nodes.Select(n => string.Join("|", n.Path.Single().Values)),
                         reversed.Nodes.Select(n => string.Join("|", n.Path.Single().Values)));
        }

        [Fact]
        public void Options_must_be_supplied()
            => Assert.Throws<System.ArgumentNullException>(
                   () => ExportTreeBuilder.Build(new[] { Row("A") }, null));

        [Fact]
        public void Null_rows_inside_the_sequence_are_skipped_not_counted()
        {
            var tree = ExportTreeBuilder.Build(new[] { Row("A"), null, Row("B") }, Opts());
            Assert.Equal(2, tree.TotalRows);
            Assert.Equal(2, tree.Nodes.Count);
        }

        [Fact]
        public void A_null_order_column_is_not_an_error()
        {
            var tree = ExportTreeBuilder.Build(new[] { Row("B"), Row("A") },
                new ExportTreeOptions { GroupCols = new[] { CAT } });   // OrderCol left null
            Assert.Equal(new[] { "A", "B" }, tree.Nodes.Select(n => n.Label));
        }

        [Fact]
        public void The_default_cap_is_fifty()
        {
            var rows = Enumerable.Range(1, 51).Select(i => Row("c" + i.ToString("D3"))).ToArray();
            var tree = ExportTreeBuilder.Build(rows, new ExportTreeOptions { GroupCols = new[] { CAT } });

            Assert.Equal(50, tree.Nodes.Count);
            Assert.Equal(1, tree.HiddenNodes);
        }

        [Fact]
        public void Parent_row_count_includes_rows_with_no_value_deeper_down()
        {
            // The parent exports everything beneath it, including rows the child level cannot show.
            var tree = ExportTreeBuilder.Build(new[] { Row("A", "S1"), Row("A") }, Opts(CAT, SUB));

            var parent = tree.Nodes.Single();
            Assert.Equal(2, parent.RowCount);
            Assert.Single(parent.Children);
            Assert.Equal(1, parent.Children[0].RowCount);
        }

        [Fact]
        public void Parent_nodes_carry_a_usable_filter_path_too()
        {
            var tree = ExportTreeBuilder.Build(new[] { Row("A", "S1") }, Opts(CAT, SUB));
            var parent = tree.Nodes.Single();

            Assert.Equal(CAT, parent.Path.Single().Column);
            Assert.Equal(new[] { "A" }, parent.Path.Single().Values);
        }

        [Fact]
        public void Null_and_empty_input_are_safe()
        {
            Assert.Empty(ExportTreeBuilder.Build(null, Opts()).Nodes);
            Assert.Equal(0, ExportTreeBuilder.Build(null, Opts()).TotalRows);
            Assert.Empty(ExportTreeBuilder.Build(new IReadOnlyDictionary<string, string>[0], Opts()).Nodes);
        }
    }
}
