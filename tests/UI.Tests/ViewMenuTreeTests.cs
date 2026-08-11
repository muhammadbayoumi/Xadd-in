using System.Collections.Generic;
using System.Linq;
using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// A view list turns SYS_EXPORT_VIEWS rows into a menu. Every arrangement decision lives here, so
    /// what an author sees can be pinned without a ribbon.
    /// </summary>
    public class ViewMenuTreeTests
    {
        private static ViewMenuItem V(string key, string label = null, string group = null, int order = 0)
            => new ViewMenuItem { ViewKey = key, Label = label, GroupName = group, SortOrder = order };

        /// <summary>The live shape today: 17 GARB views, no GROUP_NAME, SORT_ORDER 0 on every one.</summary>
        private static List<ViewMenuItem> LiveShape() => new List<ViewMenuItem>
        {
            V("V_OCT_2025", "GARB BOQ [Oct 2025]"),
            V("V_APR_2025", "GARB BOQ [Apr 2025]"),
            V("V_JAN_2024", "GARB BOQ [Jan 2024]"),
        };

        // ── Labels ──

        [Fact]
        public void A_view_with_no_label_shows_its_key_never_a_blank_item()
        {
            Assert.Equal("V_X", V("V_X").DisplayLabel);
            Assert.Equal("V_X", V("V_X", "   ").DisplayLabel);
            Assert.Equal("Oct 2025", V("V_X", "  Oct 2025  ").DisplayLabel);
        }

        // ── Ordering ──

        [Fact]
        public void Equal_sort_orders_keep_the_order_the_author_wrote()
        {
            // Regression: this used to fall back to the label, which on the very data the feature exists
            // for sorted seventeen dated views alphabetically BY MONTH NAME — Apr 2024, Apr 2025,
            // Dec 2016, Dec 2017. SORT_ORDER is 0 on every live view, so the tiebreak IS the menu order.
            // The sheet is already newest-first; a stable sort is all it takes to keep it that way.
            var tree = ViewMenuTreeBuilder.Build(LiveShape());

            Assert.Equal(
                new[] { "GARB BOQ [Oct 2025]", "GARB BOQ [Apr 2025]", "GARB BOQ [Jan 2024]" },
                tree.Groups.Single().Items.Select(i => i.DisplayLabel));
        }

        [Fact]
        public void Groups_with_equal_sort_orders_keep_first_appearance_order()
        {
            // Same rule one level up: no alphabetical tiebreak on group names either.
            var tree = ViewMenuTreeBuilder.Build(new[]
            {
                V("a", "A", group: "Zebra"),
                V("b", "B", group: "Apple"),
            });

            Assert.Equal(new[] { "Zebra", "Apple" }, tree.Groups.Select(g => g.Name));
        }

        [Fact]
        public void Sort_order_wins_over_the_label()
        {
            var tree = ViewMenuTreeBuilder.Build(new[]
            {
                V("a", "Zebra", order: 1),
                V("b", "Apple", order: 2),
            });

            Assert.Equal(new[] { "Zebra", "Apple" }, tree.Groups.Single().Items.Select(i => i.DisplayLabel));
        }

        // ── Grouping ──

        [Fact]
        public void No_group_name_anywhere_means_one_ungrouped_run()
        {
            var tree = ViewMenuTreeBuilder.Build(LiveShape());

            Assert.Single(tree.Groups);
            Assert.True(tree.Groups[0].IsUngrouped);
            Assert.False(tree.HasGroups);          // nothing for a layout to fold — the caller must say so
            Assert.False(tree.IsPartiallyGrouped); // and this is NOT a defect
            Assert.Equal(3, tree.TotalViews);
        }

        [Fact]
        public void Groups_inherit_the_earliest_sort_order_inside_them()
        {
            // So ordering a view also orders its group, and nobody has to number groups separately.
            var tree = ViewMenuTreeBuilder.Build(new[]
            {
                V("a", "A", group: "Second", order: 10),
                V("b", "B", group: "First",  order: 1),
                V("c", "C", group: "Second", order: 2),
            });

            Assert.Equal(new[] { "First", "Second" }, tree.Groups.Select(g => g.Name));
            Assert.True(tree.HasGroups);
        }

        [Fact]
        public void Group_names_are_matched_case_insensitively()
        {
            var tree = ViewMenuTreeBuilder.Build(new[]
            {
                V("a", "A", group: "Monthly"),
                V("b", "B", group: "monthly"),
            });

            Assert.Single(tree.Groups);
            Assert.Equal(2, tree.Groups[0].Items.Count);
        }

        // ── The partial case, which is a defect ──

        [Fact]
        public void Ungrouped_views_go_last_together_and_are_reported()
        {
            var tree = ViewMenuTreeBuilder.Build(new[]
            {
                V("a", "A", group: "Monthly"),
                V("b", "B"),
                V("c", "C", group: "Yearly"),
                V("d", "D"),
            });

            // Last, together: floating between two groups they would read as belonging to the one above.
            Assert.Equal(3, tree.Groups.Count);
            Assert.True(tree.Groups.Last().IsUngrouped);
            Assert.Equal(new[] { "B", "D" }, tree.Groups.Last().Items.Select(i => i.DisplayLabel));

            // Reported, because the menu is perfectly readable either way — the author would never look.
            Assert.True(tree.IsPartiallyGrouped);
        }

        // ── Flat drops the grouping at the source ──

        [Fact]
        public void Grouping_switched_off_collapses_everything_into_one_run()
        {
            var tree = ViewMenuTreeBuilder.Build(new[]
            {
                V("a", "A", group: "Monthly"),
                V("b", "B", group: "Yearly"),
            }, applyGrouping: false);

            Assert.Single(tree.Groups);
            Assert.True(tree.Groups[0].IsUngrouped);
            Assert.Equal(2, tree.Groups[0].Items.Count);

            // Not a defect: the author asked for Flat, so the mixed state was never in play.
            Assert.False(tree.IsPartiallyGrouped);
        }

        [Fact]
        public void Flat_still_reports_HasGroups_false_so_the_caller_cannot_claim_a_fold()
        {
            var tree = ViewMenuTreeBuilder.Build(new[] { V("a", "A", group: "Monthly") },
                applyGrouping: false);

            Assert.False(tree.HasGroups);
        }

        // ── Nothing at all ──

        [Fact]
        public void No_views_is_an_empty_tree_not_a_crash()
        {
            foreach (var tree in new[]
            {
                ViewMenuTreeBuilder.Build(null),
                ViewMenuTreeBuilder.Build(new ViewMenuItem[0]),
                ViewMenuTreeBuilder.Build(new ViewMenuItem[] { null, null }),
            })
            {
                Assert.Empty(tree.Groups);
                Assert.Equal(0, tree.TotalViews);
                Assert.False(tree.HasGroups);
            }
        }
    }
}
