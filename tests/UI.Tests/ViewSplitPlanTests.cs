using System;
using System.Linq;
using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// <see cref="ViewSplitPlanner"/>: what a split button's click opens and what its menu lists (#836, #861).
    /// </summary>
    public class ViewSplitPlanTests
    {
        private static ViewMenuItem V(string key, int sort = 0) => new ViewMenuItem { ViewKey = key, SortOrder = sort };

        private static ViewMenuItem[] Many(int n)
            => Enumerable.Range(1, n).Select(i => V("V" + i, i * 10)).ToArray();

        private static void AssertHidden(ViewSplitPlan p)
        {
            Assert.False(p.Visible);
            Assert.Null(p.ClickView);
            Assert.NotNull(p.MenuViews);
            Assert.Empty(p.MenuViews);
            Assert.NotNull(p.Overflow);
            Assert.Empty(p.Overflow);
        }

        [Fact]
        public void Null_views_hide_the_button() => AssertHidden(ViewSplitPlanner.Plan(null, 5));

        [Fact]
        public void No_views_hide_the_button() => AssertHidden(ViewSplitPlanner.Plan(new ViewMenuItem[0], 5));

        [Fact]
        public void Only_null_entries_hide_the_button()
            => AssertHidden(ViewSplitPlanner.Plan(new ViewMenuItem[] { null, null }, 5));

        [Fact]
        public void One_view_is_the_click_and_the_menu_is_empty()
        {
            var latest = V("Latest");
            var p = ViewSplitPlanner.Plan(new[] { latest }, 5);
            Assert.True(p.Visible);
            Assert.Same(latest, p.ClickView);
            Assert.Empty(p.MenuViews);
            Assert.Empty(p.Overflow);
        }

        [Fact]
        public void Latest_and_History()
        {
            var latest = V("Latest", 10);
            var history = V("History", 20);
            var p = ViewSplitPlanner.Plan(new[] { latest, history }, 5);
            Assert.Same(latest, p.ClickView);
            Assert.Same(history, Assert.Single(p.MenuViews));
            Assert.Empty(p.Overflow);
        }

        [Fact]
        public void Views_past_the_menu_overflow_in_order()
        {
            var v = Many(7);
            var p = ViewSplitPlanner.Plan(v, 5);
            Assert.Same(v[0], p.ClickView);
            Assert.Equal(v.Skip(1).Take(5), p.MenuViews);
            Assert.Same(v[6], Assert.Single(p.Overflow));
        }

        [Fact]
        public void A_full_menu_leaves_no_overflow()
        {
            var v = Many(6);
            var p = ViewSplitPlanner.Plan(v, 5);
            Assert.Equal(v.Skip(1), p.MenuViews);
            Assert.Empty(p.Overflow);
        }

        [Fact]
        public void Menu_size_zero_sends_the_rest_to_overflow()
        {
            var v = Many(3);
            var p = ViewSplitPlanner.Plan(v, 0);
            Assert.Same(v[0], p.ClickView);
            Assert.Empty(p.MenuViews);
            Assert.Equal(new[] { v[1], v[2] }, p.Overflow);
        }

        [Fact]
        public void Null_entries_are_skipped()
        {
            var latest = V("Latest");
            var history = V("History");
            var p = ViewSplitPlanner.Plan(new[] { null, latest, null, history }, 5);
            Assert.Same(latest, p.ClickView);
            Assert.Same(history, Assert.Single(p.MenuViews));
        }

        [Fact]
        public void The_given_order_is_kept()
        {
            var history = V("History", 20);
            var latest = V("Latest", 10);
            var p = ViewSplitPlanner.Plan(new[] { history, latest }, 5);
            Assert.Same(history, p.ClickView);
            Assert.Same(latest, Assert.Single(p.MenuViews));
        }

        [Fact]
        public void Group_names_do_not_reorder_the_views()
        {
            var history = new ViewMenuItem { ViewKey = "History", SortOrder = 20, GroupName = "B" };
            var latest = new ViewMenuItem { ViewKey = "Latest", SortOrder = 10, GroupName = "A" };
            var p = ViewSplitPlanner.Plan(new[] { history, latest }, 5);
            Assert.Same(history, p.ClickView);
            Assert.Same(latest, Assert.Single(p.MenuViews));
        }

        [Fact]
        public void A_negative_menu_size_is_refused()
        {
            var ex = Assert.Throws<ArgumentOutOfRangeException>(() => ViewSplitPlanner.Plan(new[] { V("Latest") }, -1));
            Assert.Equal("menuSize", ex.ParamName);
        }
    }
}
