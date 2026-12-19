using System.Collections.Generic;
using mbiXaddin.Core.Entities;
using mbiXaddin.UI.Commands;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// MenuRootTips decides the tooltip on a library menu's own button, such as AASHTO's, from the one
    /// row that stands for the control (#705). Each case breaks one condition of that rule.
    /// </summary>
    public class MenuRootTipsTests
    {
        private const string Issuer = "American Association of State Highway and Transportation Officials";

        private static RibbonControlEntity Row(
            string actionClass = "Library", string control = "mnuAashto", string screenTip = "AASHTO",
            string superTip = Issuer, string parent = null, bool active = true, string region = "Global")
            => new RibbonControlEntity
            {
                ITEM_KEY = "btn_" + control + "_" + actionClass,
                CONTROL_KEY = control,
                ACTION_CLASS = actionClass,
                ACTION_TAG = "T_CODE_LIBRARY|V_CODES_AASHTO",
                SCREEN_TIP = screenTip,
                SUPER_TIP = superTip,
                PARENT_KEY = parent,
                IS_ACTIVE = active,
                REGION = region,
            };

        private static MenuRootTips.Tips For(params RibbonControlEntity[] rows)
            => MenuRootTips.For(rows, "mnuAashto", "SA");

        [Fact]
        public void A_sole_library_row_gives_its_tips_to_the_menu()
        {
            var tips = For(Row());

            Assert.NotNull(tips);
            Assert.Equal("AASHTO", tips.ScreenTip);
            Assert.Equal(Issuer, tips.SuperTip);
        }

        [Theory]
        [InlineData("ExportTree")]
        [InlineData("ViewList")]
        public void The_other_kinds_that_render_into_the_control_also_give_their_tips(string actionClass)
        {
            Assert.NotNull(For(Row(actionClass)));
        }

        [Fact]
        public void An_ordinary_item_row_gives_no_tips()
        {
            Assert.Null(For(Row("Export")));
        }

        [Fact]
        public void Two_top_level_rows_give_no_tips()
        {
            Assert.Null(For(Row(), Row("Export", screenTip: "Other")));
        }

        [Fact]
        public void A_child_row_does_not_count_as_a_top_level_row()
        {
            Assert.NotNull(For(Row(), Row("Export", screenTip: "Child", parent: "btn_mnuAashto_Library")));
        }

        [Fact]
        public void An_inactive_row_gives_no_tips()
        {
            Assert.Null(For(Row(active: false)));
        }

        [Fact]
        public void An_inactive_second_row_does_not_hide_the_active_one()
        {
            Assert.NotNull(For(Row(), Row("Export", active: false)));
        }

        [Fact]
        public void A_row_of_another_region_gives_no_tips()
        {
            Assert.Null(For(Row(region: "EG")));
        }

        [Fact]
        public void A_row_of_another_control_gives_no_tips()
        {
            Assert.Null(For(Row(control: "mnuEurocode")));
        }

        [Fact]
        public void The_control_key_is_matched_without_case()
        {
            Assert.NotNull(MenuRootTips.For(new[] { Row() }, "MNUAASHTO", "SA"));
        }

        [Fact]
        public void Blank_tips_give_none()
        {
            Assert.Null(For(Row(screenTip: " ", superTip: "")));
        }

        [Fact]
        public void One_blank_tip_is_null_and_the_other_is_kept_trimmed()
        {
            var tips = For(Row(screenTip: "", superTip: "  " + Issuer + " "));

            Assert.Null(tips.ScreenTip);
            Assert.Equal(Issuer, tips.SuperTip);
        }

        [Fact]
        public void The_root_row_is_the_sole_library_export_tree_or_view_list_row()
        {
            foreach (var kind in new[] { "Library", "ExportTree", "ViewList" })
            {
                var row = Row(kind);
                Assert.Same(row, MenuRootTips.RootRow(new[] { row }));
            }
        }

        [Fact]
        public void There_is_no_root_row_for_an_ordinary_item_two_rows_or_none()
        {
            Assert.Null(MenuRootTips.RootRow(new[] { Row("Export") }));
            Assert.Null(MenuRootTips.RootRow(new[] { Row(), Row("ViewList") }));
            Assert.Null(MenuRootTips.RootRow(new RibbonControlEntity[0]));
            Assert.Null(MenuRootTips.RootRow(null));
        }

        [Fact]
        public void Resolve_shows_the_row_tips_over_the_built_ones()
        {
            var tips = MenuRootTips.Resolve(new[] { Row() }, "mnuAashto", "SA", "Built", "Built body");

            Assert.Equal("AASHTO", tips.ScreenTip);
            Assert.Equal(Issuer, tips.SuperTip);
        }

        [Fact]
        public void Resolve_puts_the_built_tips_back_when_the_row_gives_none()
        {
            // A region whose row has no tips (or no row at all) must not leave the last region's tips behind.
            var none = MenuRootTips.Resolve(new[] { Row(region: "EG") }, "mnuAashto", "SA", "Built", "Built body");
            Assert.Equal("Built", none.ScreenTip);
            Assert.Equal("Built body", none.SuperTip);

            var nothingBuilt = MenuRootTips.Resolve(new RibbonControlEntity[0], "mnuAashto", "SA", null, null);
            Assert.Null(nothingBuilt.ScreenTip);
            Assert.Null(nothingBuilt.SuperTip);
        }

        // ── The name (#707, owner 2026-12-19: «Row, then view, then code») ──

        private static RibbonControlEntity Labelled(string label, string region = "Global")
        {
            var row = Row(region: region);
            row.LABEL = label;
            return row;
        }

        private static string Label(RibbonControlEntity[] rows, string viewLabel, string built = "Eurocodes")
            => MenuRootTips.ResolveLabel(rows, "mnuAashto", "SA", _ => viewLabel, built);

        [Fact]
        public void The_name_is_the_rows_LABEL_first()
        {
            Assert.Equal("EUROCODE", Label(new[] { Labelled("  EUROCODE ") }, "Eurocodes view"));
        }

        [Fact]
        public void A_blank_LABEL_gives_way_to_the_views_LABEL()
        {
            Assert.Equal("Codes view", Label(new[] { Labelled(" ") }, " Codes view "));
            Assert.Equal("Codes view", Label(new[] { Labelled(null) }, "Codes view"));
        }

        [Fact]
        public void With_neither_the_name_is_the_one_typed_in_the_designer()
        {
            Assert.Equal("Eurocodes", Label(new[] { Labelled("") }, null));
            Assert.Equal("Eurocodes", Label(new[] { Labelled("") }, "  "));
        }

        [Fact]
        public void No_row_for_the_region_or_no_root_row_puts_the_designer_name_back()
        {
            // A region with no row must not keep the last region's name.
            Assert.Equal("Eurocodes", Label(new[] { Labelled("EUROCODE", region: "EG") }, "view"));

            // Two top-level rows: none stands for the control, so neither names it.
            var second = Labelled("Other");
            second.ITEM_KEY = "btn_second";
            Assert.Equal("Eurocodes", Label(new[] { Labelled("EUROCODE"), second }, "view"));

            Assert.Equal("Eurocodes", Label(null, "view"));
        }

        [Fact]
        public void The_view_lookup_is_given_the_root_row()
        {
            RibbonControlEntity asked = null;
            var row = Labelled(null);
            MenuRootTips.ResolveLabel(new[] { row }, "mnuAashto", "SA", r => { asked = r; return null; }, "Built");
            Assert.Same(row, asked);

            // No lookup at all is the same as a view without a name.
            Assert.Equal("Built", MenuRootTips.ResolveLabel(new[] { row }, "mnuAashto", "SA", null, "Built"));
        }

        [Fact]
        public void Resolve_falls_back_one_tip_at_a_time()
        {
            var tips = MenuRootTips.Resolve(new[] { Row(screenTip: "") }, "mnuAashto", "SA", "Built", "Built body");

            Assert.Equal("Built", tips.ScreenTip);
            Assert.Equal(Issuer, tips.SuperTip);
        }

        [Fact]
        public void ForControl_keeps_the_active_rows_of_the_control_and_skips_nulls()
        {
            var mine = Row();
            var rows = MenuRootTips.ForControl(
                new[] { mine, null, Row(active: false), Row(control: "mnuEurocode") }, "MNUAASHTO");

            Assert.Same(mine, Assert.Single(rows));
        }

        [Fact]
        public void VisibleIn_and_TopLevel_keep_the_region_rows_and_the_top_level_ones_in_order()
        {
            var second = Row("Export", screenTip: "B");
            second.ORDER = 2;
            var first = Row("Export", screenTip: "A");
            first.ORDER = 1;
            var child = Row("Export", parent: "btn_mnuAashto_Library");
            var elsewhere = Row(region: "EG");

            var visible = MenuRootTips.VisibleIn(new[] { second, first, child, elsewhere }, "SA");
            Assert.DoesNotContain(elsewhere, visible);

            Assert.Equal(new[] { first, second }, MenuRootTips.TopLevel(visible));
        }

        [Fact]
        public void No_rows_or_no_control_key_give_no_tips()
        {
            Assert.Null(MenuRootTips.For(null, "mnuAashto", "SA"));
            Assert.Null(MenuRootTips.For(new List<RibbonControlEntity> { Row() }, " ", "SA"));
        }
    }
}
