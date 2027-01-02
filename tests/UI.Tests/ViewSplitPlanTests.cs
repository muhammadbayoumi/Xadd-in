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

        // ── ViewSplitPlanner.Pick (#973) ──

        [Fact]
        public void Pick_without_names_keeps_every_view()
        {
            var a = V("A");
            var b = V("B");
            var c = V("C");
            var views = new[] { a, b, c };

            var picked = ViewSplitPlanner.Pick(views, null, out var missing);
            Assert.Equal(new[] { a, b, c }, picked);
            Assert.NotNull(missing);
            Assert.Empty(missing);
        }

        [Fact]
        public void Pick_of_a_list_without_a_usable_name_is_empty()
        {
            var views = new[] { V("A"), V("B") };

            foreach (var names in new[] { new string[0], new[] { null, "", "  " } })
            {
                Assert.Empty(ViewSplitPlanner.Pick(views, names, out var missing));
                Assert.Empty(missing);
            }
        }

        [Fact]
        public void Pick_follows_the_rows_order()
        {
            var a = V("A");
            var b = V("B");
            var c = V("C");

            var picked = ViewSplitPlanner.Pick(new[] { a, b, c }, new[] { "C", "A" }, out var missing);
            Assert.Equal(new[] { c, a }, picked);
            Assert.Empty(missing);
        }

        [Fact]
        public void Pick_trims_and_ignores_case()
        {
            var a = V("A");
            var b = V("B");
            var c = V("C");

            var picked = ViewSplitPlanner.Pick(new[] { a, b, c }, new[] { " b " }, out var missing);
            Assert.Same(b, Assert.Single(picked));
            Assert.Empty(missing);
        }

        [Fact]
        public void Pick_reports_a_name_no_view_has()
        {
            var a = V("A");
            var b = V("B");
            var c = V("C");

            var picked = ViewSplitPlanner.Pick(new[] { a, b, c }, new[] { "A", "X", "C" }, out var missing);
            Assert.Equal(new[] { a, c }, picked);
            Assert.Equal("X", Assert.Single(missing));
        }

        [Fact]
        public void Pick_never_falls_back_to_other_views()
        {
            var a = V("A");
            var b = V("B");
            var c = V("C");

            var picked = ViewSplitPlanner.Pick(new[] { a, b, c }, new[] { "X" }, out var missing);
            Assert.Empty(picked);
            Assert.Equal("X", Assert.Single(missing));
            Assert.False(ViewSplitPlanner.Plan(picked, 5).Visible);
        }

        [Fact]
        public void Pick_takes_a_repeated_name_once()
        {
            var a = V("A");
            var b = V("B");
            var c = V("C");

            var picked = ViewSplitPlanner.Pick(new[] { a, b, c }, new[] { "A", "a", "B" }, out var missing);
            Assert.Equal(new[] { a, b }, picked);
            Assert.Empty(missing);
        }

        [Fact]
        public void Pick_of_null_views_is_empty()
        {
            var pickedNone = ViewSplitPlanner.Pick(null, null, out var missingNone);
            Assert.Empty(pickedNone);
            Assert.NotNull(missingNone);
            Assert.Empty(missingNone);

            var pickedOne = ViewSplitPlanner.Pick(null, new[] { "A" }, out var missingOne);
            Assert.Empty(pickedOne);
            Assert.Equal("A", Assert.Single(missingOne));
        }

        [Fact]
        public void Pick_skips_null_views()
        {
            var a = V("A");

            var picked = ViewSplitPlanner.Pick(new[] { null, a }, new[] { "A" }, out var missing);
            Assert.Same(a, Assert.Single(picked));
            Assert.Empty(missing);
        }
    }
}
