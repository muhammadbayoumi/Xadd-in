using System.Collections.Generic;
using System.Linq;
using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// A facet is the first thing in this ribbon that can make a document DISAPPEAR from a menu. Every
    /// test here is really one question: can a row vanish without the menu being able to say so?
    /// </summary>
    public class MenuFacetsTests
    {
        private static IReadOnlyDictionary<string, string> Row(string status, string label = "doc")
            => new Dictionary<string, string> { ["Status"] = status, ["Label"] = label };

        /// <summary>The live Eurocode shape: 50 CURRENT, 13 SUPERSEDED.</summary>
        private static List<IReadOnlyDictionary<string, string>> Eurocode()
        {
            var rows = new List<IReadOnlyDictionary<string, string>>();
            for (int i = 0; i < 50; i++) rows.Add(Row("CURRENT", "current-" + i));
            for (int i = 0; i < 13; i++) rows.Add(Row("SUPERSEDED", "old-" + i));
            return rows;
        }

        private static readonly string[] StatusCol = { "Status" };

        // ── Untagged is the normal state and changes nothing ──

        [Fact]
        public void No_facet_column_means_no_switches_and_every_row_survives()
        {
            var view = MenuFacets.Build(Eurocode(), null, null);

            Assert.Empty(view.Options);
            Assert.Equal(63, view.ShownRows);
            Assert.False(view.IsFiltered);
        }

        [Fact]
        public void A_single_valued_facet_column_draws_no_switch()
        {
            // Turning it off would empty the menu and turning it on would change nothing: a control that
            // cannot do anything is worse than no control, because it looks like one that is broken.
            var rows = Enumerable.Range(0, 5).Select(i => Row("CURRENT", "d" + i)).ToList();

            var view = MenuFacets.Build(rows, StatusCol, null);

            Assert.Empty(view.Options);
            Assert.Equal(5, view.ShownRows);
        }

        // ── The switches themselves ──

        [Fact]
        public void Switches_carry_the_count_they_would_hide_biggest_first()
        {
            var view = MenuFacets.Build(Eurocode(), StatusCol, null);

            Assert.Equal(2, view.Options.Count);
            Assert.Equal("CURRENT", view.Options[0].Value);
            Assert.Equal(50, view.Options[0].Count);
            Assert.Equal("SUPERSEDED", view.Options[1].Value);
            Assert.Equal(13, view.Options[1].Count);
            Assert.All(view.Options, o => Assert.False(o.Hidden));
        }

        [Fact]
        public void The_count_does_not_move_when_the_value_is_hidden()
        {
            // "SUPERSEDED (13)" must still read 13 while it is switched off, or the reader cannot tell
            // how much is being withheld — which is the entire purpose of showing the number.
            var hidden = new[] { MenuFacets.KeyOf("Status", "SUPERSEDED") };

            var view = MenuFacets.Build(Eurocode(), StatusCol, hidden);

            Assert.Equal(13, view.Options.Single(o => o.Value == "SUPERSEDED").Count);
            Assert.True(view.Options.Single(o => o.Value == "SUPERSEDED").Hidden);
        }

        // ── Hiding, and being able to say so ──

        [Fact]
        public void Hiding_a_value_removes_its_rows_and_reports_the_shortfall()
        {
            var hidden = new[] { MenuFacets.KeyOf("Status", "SUPERSEDED") };

            var view = MenuFacets.Build(Eurocode(), StatusCol, hidden);

            Assert.Equal(50, view.ShownRows);
            Assert.Equal(63, view.TotalRows);
            Assert.True(view.IsFiltered);   // the menu MUST announce this
        }

        [Fact]
        public void Nothing_hidden_is_not_reported_as_filtered()
        {
            var view = MenuFacets.Build(Eurocode(), StatusCol, new string[0]);

            Assert.Equal(63, view.ShownRows);
            Assert.False(view.IsFiltered);
        }

        [Fact]
        public void A_row_with_no_value_for_the_facet_is_never_hidden()
        {
            // You cannot switch off a claim a row does not make. Dropping these would turn a filter into
            // a delete — the same rule the export tree applies to a missing group value.
            var rows = Eurocode();
            rows.Add(Row(null, "untagged"));
            rows.Add(Row("   ", "blank"));

            var hidden = new[]
            {
                MenuFacets.KeyOf("Status", "CURRENT"),
                MenuFacets.KeyOf("Status", "SUPERSEDED"),
            };

            var view = MenuFacets.Build(rows, StatusCol, hidden);

            Assert.Equal(2, view.ShownRows);
            Assert.Equal(65, view.TotalRows);
        }

        // ── Two facet columns are two independent questions ──

        [Fact]
        public void Every_facet_must_be_cleared_for_a_row_to_show()
        {
            var rows = new List<IReadOnlyDictionary<string, string>>
            {
                new Dictionary<string, string> { ["Status"] = "CURRENT", ["Lang"] = "EN" },
                new Dictionary<string, string> { ["Status"] = "CURRENT", ["Lang"] = "AR" },
                new Dictionary<string, string> { ["Status"] = "OLD", ["Lang"] = "EN" },
                new Dictionary<string, string> { ["Status"] = "OLD", ["Lang"] = "AR" },
            };

            var view = MenuFacets.Build(rows, new[] { "Status", "Lang" },
                new[] { MenuFacets.KeyOf("Status", "OLD"), MenuFacets.KeyOf("Lang", "AR") });

            // Passing one facet does not rescue a row that fails the other.
            Assert.Equal(1, view.ShownRows);
            Assert.Equal("CURRENT", view.Rows[0]["Status"]);
            Assert.Equal("EN", view.Rows[0]["Lang"]);
        }

        [Fact]
        public void The_same_value_in_two_columns_stays_two_switches()
        {
            var rows = new List<IReadOnlyDictionary<string, string>>
            {
                new Dictionary<string, string> { ["A"] = "X", ["B"] = "X" },
                new Dictionary<string, string> { ["A"] = "X", ["B"] = "Y" },
                new Dictionary<string, string> { ["A"] = "Z", ["B"] = "Y" },
            };

            // Hiding A=X must not also hide B=X, or one switch would silently move another.
            var view = MenuFacets.Build(rows, new[] { "A", "B" }, new[] { MenuFacets.KeyOf("A", "X") });

            Assert.Equal(1, view.ShownRows);
            Assert.Equal("Z", view.Rows[0]["A"]);
            Assert.NotEqual(MenuFacets.KeyOf("A", "X"), MenuFacets.KeyOf("B", "X"));
        }

        [Fact]
        public void Hiding_everything_leaves_an_empty_result_the_caller_can_detect()
        {
            var hidden = new[]
            {
                MenuFacets.KeyOf("Status", "CURRENT"),
                MenuFacets.KeyOf("Status", "SUPERSEDED"),
            };

            var view = MenuFacets.Build(Eurocode(), StatusCol, hidden);

            Assert.Equal(0, view.ShownRows);
            Assert.True(view.IsFiltered);
            Assert.Equal(2, view.Options.Count);   // the switches survive, or there is no way back
        }

        [Fact]
        public void Column_lookup_is_case_insensitive()
        {
            // The sheet spells column names by hand; the tag and the data need not agree on case.
            var view = MenuFacets.Build(Eurocode(), new[] { "status" }, null);

            Assert.Equal(2, view.Options.Count);
        }
    }

    /// <summary>
    /// The session store. Its whole job is to be forgettable — every test here is about the way back.
    /// </summary>
    public class MenuFacetStateTests
    {
        [Fact]
        public void A_fresh_session_hides_nothing()
        {
            var state = new MenuFacetState();

            Assert.Empty(state.HiddenFor("mnuEurocode"));
            Assert.Equal(0, state.Count);
        }

        [Fact]
        public void Toggle_switches_off_then_on_again()
        {
            var state = new MenuFacetState();

            Assert.True(state.Toggle("mnuEurocode", "k"));
            Assert.Single(state.HiddenFor("mnuEurocode"));

            Assert.False(state.Toggle("mnuEurocode", "k"));
            Assert.Empty(state.HiddenFor("mnuEurocode"));
        }

        [Fact]
        public void One_control_never_filters_another()
        {
            var state = new MenuFacetState();
            state.Toggle("mnuEurocode", "k");

            // Two menus over the same library are two menus. A shared column name must not join them.
            Assert.Empty(state.HiddenFor("mnuRepository"));
        }

        [Fact]
        public void ClearAll_is_the_reset_a_sync_needs()
        {
            var state = new MenuFacetState();
            state.Toggle("a", "k1");
            state.Toggle("b", "k2");
            Assert.Equal(2, state.Count);

            // A hidden key names a VALUE, and a sync can retire it. The filter would then apply to
            // nothing, invisibly, with no switch left in the menu to undo it.
            state.ClearAll();
            Assert.Equal(0, state.Count);
        }

        [Fact]
        public void Unknown_controls_and_empty_keys_are_answered_not_thrown()
        {
            var state = new MenuFacetState();

            Assert.Empty(state.HiddenFor("never-seen"));
            Assert.Empty(state.HiddenFor(null));
            Assert.False(state.Toggle(null, "k"));
            Assert.False(state.Toggle("c", null));
        }
    }
}
