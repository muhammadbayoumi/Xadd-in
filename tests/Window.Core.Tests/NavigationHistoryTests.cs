using System;
using mbi.window.core;
using Xunit;

namespace Window.Core.Tests
{
    /// <summary>
    /// Back and forward through the pages visited: part A1 of the window, whose role the owner approved on
    /// 2026-12-08 (muhammadbayoumi/oxygen#5, issuecomment-7508587188). Page ids stand for any product's pages.
    /// </summary>
    public class NavigationHistoryTests
    {
        private static NavigationHistory Visited(params string[] pages)
        {
            var history = new NavigationHistory();
            foreach (string page in pages)
                history.Visit(page);
            return history;
        }

        [Fact]
        public void A_new_history_has_no_page_and_cannot_move()
        {
            var history = new NavigationHistory();

            Assert.Null(history.Current);
            Assert.False(history.CanGoBack);
            Assert.False(history.CanGoForward);
            Assert.False(history.Back());
            Assert.False(history.Forward());
            Assert.Null(history.Current);
        }

        [Fact]
        public void The_first_page_visited_is_current_with_nowhere_to_go()
        {
            var history = new NavigationHistory();

            Assert.True(history.Visit("rebarx/piles"));

            Assert.Equal("rebarx/piles", history.Current);
            Assert.False(history.CanGoBack);
            Assert.False(history.CanGoForward);
        }

        [Fact]
        public void Visiting_the_current_page_again_changes_nothing()
        {
            var history = Visited("rebarx/piles", "rebarx/settings");

            Assert.False(history.Visit("rebarx/settings"));

            Assert.Equal("rebarx/settings", history.Current);
            Assert.True(history.Back());
            Assert.Equal("rebarx/piles", history.Current);
            Assert.False(history.CanGoBack);
        }

        [Fact]
        public void Visiting_the_first_page_again_changes_nothing()
        {
            var history = Visited("a");

            Assert.False(history.Visit("a"));

            Assert.Equal("a", history.Current);
            Assert.False(history.CanGoBack);
            Assert.False(history.CanGoForward);
        }

        [Fact]
        public void Visiting_the_current_page_again_after_going_back_keeps_the_pages_ahead()
        {
            var history = Visited("a", "b", "c");
            history.Back();

            Assert.False(history.Visit("b"));

            Assert.Equal("b", history.Current);
            Assert.True(history.CanGoForward);
            Assert.True(history.Forward());
            Assert.Equal("c", history.Current);
            Assert.False(history.CanGoForward);
        }

        [Fact]
        public void Back_and_forward_walk_the_pages_visited_in_order()
        {
            var history = Visited("a", "b", "c");

            Assert.True(history.CanGoBack);
            Assert.False(history.CanGoForward);

            Assert.True(history.Back());
            Assert.Equal("b", history.Current);
            Assert.True(history.CanGoBack);
            Assert.True(history.CanGoForward);

            Assert.True(history.Back());
            Assert.Equal("a", history.Current);
            Assert.False(history.CanGoBack);
            Assert.True(history.CanGoForward);

            Assert.True(history.Forward());
            Assert.Equal("b", history.Current);
            Assert.True(history.Forward());
            Assert.Equal("c", history.Current);
            Assert.False(history.CanGoForward);
        }

        [Fact]
        public void Back_at_the_first_page_and_forward_at_the_last_do_nothing()
        {
            var history = Visited("a", "b");

            Assert.False(history.Forward());
            Assert.Equal("b", history.Current);

            Assert.True(history.Back());
            Assert.False(history.Back());
            Assert.Equal("a", history.Current);
        }

        [Fact]
        public void Visiting_a_page_after_going_back_drops_the_pages_ahead()
        {
            var history = Visited("a", "b", "c");
            history.Back();
            history.Back();

            Assert.True(history.Visit("d"));

            Assert.Equal("d", history.Current);
            Assert.False(history.CanGoForward);
            Assert.True(history.Back());
            Assert.Equal("a", history.Current);
            Assert.False(history.CanGoBack);
        }

        [Fact]
        public void Visiting_a_page_after_going_back_once_drops_the_one_page_ahead()
        {
            var history = Visited("a", "b");
            history.Back();

            Assert.True(history.Visit("c"));

            Assert.Equal("c", history.Current);
            Assert.False(history.CanGoForward);
            Assert.True(history.Back());
            Assert.Equal("a", history.Current);
            Assert.False(history.CanGoBack);
        }

        [Fact]
        public void Visiting_the_page_ahead_after_going_back_is_a_new_visit()
        {
            var history = Visited("a", "b", "c");
            history.Back();
            history.Back();

            Assert.True(history.Visit("b"));

            Assert.Equal("b", history.Current);
            Assert.False(history.CanGoForward);
            Assert.True(history.Back());
            Assert.Equal("a", history.Current);
        }

        [Fact]
        public void A_page_visited_again_later_is_a_new_entry_with_the_way_back_kept()
        {
            var history = Visited("a", "b", "a");

            Assert.Equal("a", history.Current);
            Assert.True(history.Back());
            Assert.Equal("b", history.Current);
            Assert.True(history.Back());
            Assert.Equal("a", history.Current);
            Assert.False(history.CanGoBack);
        }

        [Fact]
        public void Page_ids_are_compared_exactly()
        {
            var history = Visited("rebarx/piles");

            Assert.True(history.Visit("rebarx/Piles"));
            Assert.True(history.Visit("rebarx/piles "));

            Assert.Equal("rebarx/piles ", history.Current);
            Assert.True(history.Back());
            Assert.Equal("rebarx/Piles", history.Current);
        }

        [Fact]
        public void A_missing_page_id_is_refused_and_changes_nothing()
        {
            // A page behind and a page ahead, so a refusal that dropped either would show.
            var history = Visited("a", "b", "c");
            history.Back();

            Assert.Throws<ArgumentNullException>(() => history.Visit(null));
            Assert.Throws<ArgumentException>(() => history.Visit(""));
            Assert.Throws<ArgumentException>(() => history.Visit("   "));
            Assert.Throws<ArgumentNullException>(() => history.Remove(null));
            Assert.Throws<ArgumentException>(() => history.Remove(""));
            Assert.Throws<ArgumentException>(() => history.Remove("   "));

            Assert.Equal("b", history.Current);
            Assert.True(history.Forward());
            Assert.Equal("c", history.Current);
            Assert.True(history.Back());
            Assert.True(history.Back());
            Assert.Equal("a", history.Current);
            Assert.False(history.CanGoBack);
        }

        [Fact]
        public void Many_visits_are_all_kept()
        {
            var history = new NavigationHistory();
            for (int i = 0; i < 5000; i++)
                history.Visit(i % 2 == 0 ? "a" : "b");

            int steps = 0;
            while (history.Back())
                steps++;

            Assert.Equal(4999, steps);
            Assert.Equal("a", history.Current);
        }

        [Fact]
        public void Removing_a_page_never_visited_changes_nothing()
        {
            var history = Visited("a", "b");

            Assert.False(history.Remove("x"));

            Assert.Equal("b", history.Current);
            Assert.True(history.Back());
            Assert.Equal("a", history.Current);
        }

        [Fact]
        public void Removing_a_page_behind_keeps_the_current_page_and_drops_every_entry_of_it()
        {
            var history = Visited("a", "x", "b", "x", "c");

            Assert.False(history.Remove("x"));

            Assert.Equal("c", history.Current);
            Assert.True(history.Back());
            Assert.Equal("b", history.Current);
            Assert.True(history.Back());
            Assert.Equal("a", history.Current);
            Assert.False(history.CanGoBack);
        }

        [Fact]
        public void Removing_a_page_merges_the_entries_it_kept_apart()
        {
            var history = Visited("a", "x", "a");

            Assert.False(history.Remove("x"));

            Assert.Equal("a", history.Current);
            Assert.False(history.CanGoBack);
            Assert.False(history.CanGoForward);
        }

        [Fact]
        public void Merged_entries_keep_the_current_page_where_it_was()
        {
            var history = Visited("a", "x", "a", "b");
            history.Back();

            Assert.False(history.Remove("x"));

            Assert.Equal("a", history.Current);
            Assert.False(history.CanGoBack);
            Assert.True(history.Forward());
            Assert.Equal("b", history.Current);
        }

        [Fact]
        public void Removing_a_page_merges_only_the_entries_it_leaves_side_by_side()
        {
            var history = Visited("b", "a", "b", "c");

            Assert.True(history.Remove("c"));

            Assert.Equal("b", history.Current);
            Assert.True(history.Back());
            Assert.Equal("a", history.Current);
            Assert.True(history.Back());
            Assert.Equal("b", history.Current);
            Assert.False(history.CanGoBack);
        }

        [Fact]
        public void Removing_a_page_ahead_keeps_the_current_page_and_skips_it_going_forward()
        {
            var history = Visited("a", "b", "x", "c");
            history.Back();
            history.Back();

            Assert.False(history.Remove("x"));

            Assert.Equal("b", history.Current);
            Assert.True(history.Forward());
            Assert.Equal("c", history.Current);
            Assert.False(history.CanGoForward);
        }

        [Fact]
        public void Removing_the_current_page_moves_to_the_page_before_it()
        {
            var history = Visited("a", "b", "c");

            Assert.True(history.Remove("c"));

            Assert.Equal("b", history.Current);
            Assert.False(history.CanGoForward);
            Assert.True(history.Back());
            Assert.Equal("a", history.Current);
        }

        [Fact]
        public void Removing_the_current_page_in_the_middle_keeps_the_pages_ahead()
        {
            var history = Visited("a", "b", "c");
            history.Back();

            Assert.True(history.Remove("b"));

            Assert.Equal("a", history.Current);
            Assert.False(history.CanGoBack);
            Assert.True(history.Forward());
            Assert.Equal("c", history.Current);
        }

        [Fact]
        public void Removing_the_current_page_with_nothing_before_it_moves_to_the_page_after()
        {
            var history = Visited("a", "b", "c");
            history.Back();
            history.Back();

            Assert.True(history.Remove("a"));

            Assert.Equal("b", history.Current);
            Assert.False(history.CanGoBack);
            Assert.True(history.Forward());
            Assert.Equal("c", history.Current);
        }

        [Fact]
        public void Removing_the_current_page_that_was_also_visited_earlier_drops_both()
        {
            var history = Visited("x", "a", "x");

            Assert.True(history.Remove("x"));

            Assert.Equal("a", history.Current);
            Assert.False(history.CanGoBack);
            Assert.False(history.CanGoForward);
        }

        [Fact]
        public void Removing_the_only_page_leaves_no_page()
        {
            var history = Visited("x", "x");

            Assert.True(history.Remove("x"));

            Assert.Null(history.Current);
            Assert.False(history.CanGoBack);
            Assert.False(history.CanGoForward);
            Assert.True(history.Visit("a"));
            Assert.False(history.CanGoBack);
        }
    }
}
