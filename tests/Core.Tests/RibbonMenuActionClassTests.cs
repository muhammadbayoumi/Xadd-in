using System;
using System.Linq;
using mbiXaddin.Core.Entities;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// RibbonControlEntity.MenuActionClasses is what an author is TOLD exists when they mistype an
    /// ACTION_CLASS. These pin it to what the code actually recognises, because a list that drifts does
    /// not fail loudly — it quietly denies a real feature to the one person trying to use it.
    /// </summary>
    public class RibbonMenuActionClassTests
    {
        private static RibbonControlEntity Row(string actionClass)
            => new RibbonControlEntity { ITEM_KEY = "k", CONTROL_KEY = "c", ACTION_CLASS = actionClass };

        [Fact]
        public void Every_listed_menu_class_is_recognised_by_exactly_one_predicate()
        {
            foreach (var name in RibbonControlEntity.MenuActionClasses)
            {
                var row = Row(name);

                int matches =
                    (row.IsMenuContainer ? 1 : 0) +
                    (row.IsLibraryNode ? 1 : 0) +
                    (row.IsExportTreeNode ? 1 : 0) +
                    (row.IsViewListNode ? 1 : 0);

                Assert.True(matches == 1,
                    $"'{name}' is listed as a menu class but {matches} predicate(s) recognise it. " +
                    "Either the array or a predicate has drifted.");
            }
        }

        [Fact]
        public void The_list_is_complete_no_predicate_answers_to_an_unlisted_name()
        {
            // The other direction: a predicate that recognises a name the array omits would leave that
            // name working but undiscoverable — the exact failure this array exists to prevent.
            var recognised = new[] { "Menu", "Library", "ExportTree", "ViewList" };

            Assert.Equal(
                recognised.OrderBy(x => x, StringComparer.Ordinal),
                RibbonControlEntity.MenuActionClasses.OrderBy(x => x, StringComparer.Ordinal));
        }

        [Theory]
        [InlineData("viewlist")]
        [InlineData("VIEWLIST")]
        [InlineData("ViewList")]
        public void Menu_classes_are_matched_case_insensitively(string spelling)
        {
            // An author types into a spreadsheet, not a compiler.
            Assert.True(Row(spelling).IsViewListNode);
        }

        [Fact]
        public void A_clickable_action_is_not_a_menu_class()
        {
            foreach (var name in new[] { "Export", "Download", "Stream", "UpdateTable" })
            {
                var row = Row(name);
                Assert.False(row.IsMenuContainer || row.IsLibraryNode
                             || row.IsExportTreeNode || row.IsViewListNode,
                    $"'{name}' runs on click and must not be treated as a menu.");
            }
        }

        [Fact]
        public void The_shorthand_that_actually_got_typed_is_not_a_menu_class()
        {
            // Regression from the live lab: a summary table wrote "ViewList x2" meaning "two ViewList
            // rows", and it was authored verbatim into ACTION_CLASS. It must NOT partially match.
            var row = Row("ViewList ×2");

            Assert.False(row.IsViewListNode);
            Assert.False(row.IsMenuContainer || row.IsLibraryNode || row.IsExportTreeNode);
        }
    }
}
