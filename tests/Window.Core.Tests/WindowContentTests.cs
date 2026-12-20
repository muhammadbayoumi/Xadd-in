using System;
using System.Collections.Generic;
using mbi.window.core;
using Xunit;

namespace Window.Core.Tests
{
    /// <summary>
    /// The tabs a product supplies to the side pane, and the content that holds a product's groups and its tabs
    /// together (#306, part 6b): what they keep, what they refuse, and the rule that a page opens only with a tab
    /// the product supplies.
    /// </summary>
    public class WindowContentTests
    {
        // A text that is null, empty or only white space, and the exception it causes. A tab and a no-break space
        // come by their code point.
        public static IEnumerable<object[]> NullAndBlankTexts()
        {
            yield return new object[] { null, typeof(ArgumentNullException) };
            yield return new object[] { "", typeof(ArgumentException) };
            yield return new object[] { " ", typeof(ArgumentException) };
            yield return new object[] { new string((char)0x09, 1), typeof(ArgumentException) };
            yield return new object[] { new string((char)0xA0, 1), typeof(ArgumentException) };
        }

        // The job of a tab's button.
        private static ButtonAction Job()
        {
            return new ButtonAction(() => { });
        }

        // The group of the module: its element of piles, whose inputs open with the tab given, or with none, and
        // whose bars open with none.
        private static PageGroup Module(string opensWithTab)
        {
            var inputs = new WindowPage("rebarx.piles.inputs", "Inputs", null, opensWithTab);
            var bars = new WindowPage("rebarx.piles.bars", "Bars");
            var piles = new PageElement("rebarx.piles", "Piles", new[] { inputs, bars });
            return new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[] { piles });
        }

        // The group for the tools, with that id: one element with one page, which opens with no tab.
        private static PageGroup Tools(string id)
        {
            var settings = new WindowPage("tools.settings", "Settings");
            var general = new PageElement("tools.general", "General", new[] { settings });
            return new PageGroup(id, "Tools", PageGroupKind.Tools, new[] { general });
        }

        // The tabs the product supplies: issues, details, help, and drawing, whose use is not decided yet.
        private static SideTab[] Tabs()
        {
            return new[]
            {
                new SideTab("rebarx.issues", "Issues"),
                new SideTab("rebarx.details", "Details"),
                new SideTab("rebarx.help", "Help"),
                new SideTab("rebarx.drawing", "Drawing", null, InactiveReason.NotDecided),
            };
        }

        [Fact]
        public void A_content_keeps_its_groups_and_tabs_in_order()
        {
            var rebarx = Module("rebarx.issues");
            var tools = Tools("tools");
            SideTab[] tabs = Tabs();
            var content = new WindowContent(new[] { rebarx, tools }, tabs);

            Assert.Equal(2, content.Groups.Count);
            Assert.Same(rebarx, content.Groups[0]);
            Assert.Same(tools, content.Groups[1]);
            Assert.Equal(4, content.Tabs.Count);
            for (int i = 0; i < tabs.Length; i++)
                Assert.Same(tabs[i], content.Tabs[i]);
            Assert.Same(rebarx.Elements[0].Pages[1], content.Page("rebarx.piles.bars"));
            Assert.Same(rebarx, content.GroupOf("rebarx.piles.bars"));
            Assert.Same(rebarx.Elements[0], content.GroupOf("rebarx.piles.bars").ElementOf("rebarx.piles.bars"));
            Assert.False(content.Tab("rebarx.drawing").IsActive);
            Assert.Equal(InactiveReason.NotDecided, content.Tab("rebarx.drawing").Reason);
            Assert.True(content.Tab("rebarx.issues").IsActive);
        }

        [Fact]
        public void A_page_that_opens_with_a_tab_not_supplied_is_refused()
        {
            var error = Assert.Throws<ArgumentException>(
                () => new WindowContent(new[] { Module("rebarx.nope"), Tools("tools") }, Tabs()));

            Assert.Contains("does not supply", error.Message);
            Assert.Contains("rebarx.piles.inputs", error.Message);
            Assert.Contains("rebarx.nope", error.Message);
        }

        [Theory]
        [InlineData(InactiveReason.NotDecided)]
        [InlineData(InactiveReason.CannotActNow)]
        public void A_page_may_open_with_an_inactive_tab(InactiveReason reason)
        {
            var drawing = new SideTab("rebarx.drawing", "Drawing", null, reason);
            var content = new WindowContent(new[] { Module("rebarx.drawing") }, new[] { drawing });

            Assert.Same(drawing, content.Tab("rebarx.drawing"));
            Assert.False(content.Tab("rebarx.drawing").IsActive);
            Assert.Equal(reason, content.Tab("rebarx.drawing").Reason);
        }

        [Fact]
        public void A_page_with_no_opening_tab_needs_no_tab()
        {
            var content = new WindowContent(new[] { Module(null), Tools("tools") });
            var withNoTabs = new WindowContent(new[] { Module(null) }, new SideTab[0]);

            Assert.Empty(content.Tabs);
            Assert.Empty(withNoTabs.Tabs);
            Assert.NotNull(content.Page("rebarx.piles.inputs"));
        }

        // A group's row may show an icon, named as the window's places name theirs (#1027); none is the default, and a blank
        // name is refused.
        [Fact]
        public void A_group_keeps_the_icon_it_is_given_and_refuses_a_blank_one()
        {
            Assert.Null(new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new PageElement[0]).Glyph);
            Assert.Null(new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new PageElement[0], null).Glyph);
            Assert.Equal("rebarx", new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new PageElement[0], "rebarx").Glyph);
            var error = Assert.Throws<ArgumentException>(() => new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new PageElement[0], " "));
            Assert.Equal("glyph", error.ParamName);
        }

        [Fact]
        public void Two_groups_with_one_id_are_refused()
        {
            var other = new PageGroup("rebarx", "Another module", PageGroupKind.Module, new PageElement[0]);

            var error = Assert.Throws<ArgumentException>(() => new WindowContent(new[] { Module(null), other }));

            Assert.Contains("rebarx", error.Message);
        }

        [Fact]
        public void Two_tools_groups_are_refused()
        {
            var error = Assert.Throws<ArgumentException>(
                () => new WindowContent(new[] { Tools("tools"), Tools("rebarx.tools") }));

            Assert.StartsWith("The window has one group for the tools (#306).", error.Message);
        }

        [Fact]
        public void One_page_id_in_two_groups_is_refused()
        {
            var bars = new WindowPage("rebarx.piles.bars", "Bars");
            var other = new PageGroup(
                "stationx", "StationX", PageGroupKind.Module,
                new[] { new PageElement("stationx.columns", "Columns", new[] { bars }) });

            var error = Assert.Throws<ArgumentException>(() => new WindowContent(new[] { Module(null), other }));

            Assert.Contains("rebarx.piles.bars", error.Message);
        }

        [Fact]
        public void Two_tabs_with_one_id_are_refused()
        {
            var error = Assert.Throws<ArgumentException>(() => new WindowContent(
                new[] { Module(null) },
                new[] { new SideTab("rebarx.issues", "Issues"), new SideTab("rebarx.issues", "Another tab") }));

            Assert.Contains("rebarx.issues", error.Message);
        }

        [Fact]
        public void Null_groups_a_null_group_and_a_null_tab_are_refused()
        {
            Assert.Throws<ArgumentNullException>(() => new WindowContent(null));
            Assert.Throws<ArgumentException>(() => new WindowContent(new PageGroup[] { null }));
            Assert.Throws<ArgumentException>(
                () => new WindowContent(new[] { Module(null) }, new SideTab[] { null }));
        }

        [Theory]
        [MemberData(nameof(NullAndBlankTexts))]
        public void A_tab_refuses_a_null_or_blank_id_or_title(string text, Type exception)
        {
            Assert.Throws(exception, () => new SideTab(text, "Issues"));
            Assert.Throws(exception, () => new SideTab("rebarx.issues", text));
        }

        [Fact]
        public void A_tab_refuses_an_undefined_reason()
        {
            var error = Assert.Throws<ArgumentOutOfRangeException>(
                () => new SideTab("rebarx.drawing", "Drawing", null, (InactiveReason)9));

            Assert.Equal("inactive", error.ParamName);
        }

        [Theory]
        [InlineData(InactiveReason.None, true)]
        [InlineData(InactiveReason.NotDecided, false)]
        [InlineData(InactiveReason.CannotActNow, false)]
        public void A_tab_is_active_only_without_a_reason(InactiveReason reason, bool active)
        {
            var tab = new SideTab("rebarx.drawing", "Drawing", null, reason);

            Assert.Equal("rebarx.drawing", tab.Id);
            Assert.Equal("Drawing", tab.Title);
            Assert.Equal(reason, tab.Reason);
            Assert.Equal(active, tab.IsActive);
        }

        [Fact]
        public void A_tab_refuses_two_buttons_with_one_id()
        {
            var error = Assert.Throws<ArgumentException>(() => new SideTab("rebarx.issues", "Issues", new[]
            {
                new PageAction("rebarx.write-schedule", "Write schedule", "pencil", Job()),
                new PageAction("rebarx.write-schedule", "Write schedule", "pencil", Job()),
            }));

            Assert.Contains("rebarx.write-schedule", error.Message);
        }

        [Fact]
        public void A_tab_refuses_a_null_button()
        {
            Assert.Throws<ArgumentException>(
                () => new SideTab("rebarx.issues", "Issues", new PageAction[] { null }));
        }

        [Fact]
        public void A_tab_keeps_its_buttons_in_order()
        {
            var write = new PageAction("rebarx.write-schedule", "Write schedule", "pencil", Job());
            var export = new PageAction("rebarx.export-dxf", "Export DXF", "download", null);
            var tab = new SideTab("rebarx.issues", "Issues", new[] { write, export });

            Assert.Equal(new[] { write, export }, tab.Buttons);
            Assert.Empty(new SideTab("rebarx.help", "Help").Buttons);
        }

        [Fact]
        public void A_tab_copies_the_buttons_it_was_given()
        {
            var buttons = new List<PageAction> { new PageAction("rebarx.refresh", "Refresh", null, null) };
            var tab = new SideTab("rebarx.issues", "Issues", buttons);
            buttons.Add(new PageAction("rebarx.clear", "Clear", null, null));

            Assert.Single(tab.Buttons);
            Assert.Throws<NotSupportedException>(() =>
                ((IList<PageAction>)tab.Buttons).Add(new PageAction("rebarx.more", "More", null, null)));
        }

        [Fact]
        public void A_tab_tells_button_ids_apart_by_letter_case()
        {
            var tab = new SideTab("rebarx.issues", "Issues", new[]
            {
                new PageAction("rebarx.x", "X", null, null),
                new PageAction("REBARX.X", "X", null, null),
            });

            Assert.Equal(2, tab.Buttons.Count);
        }

        [Fact]
        public void A_content_with_no_groups_is_allowed()
        {
            var content = new WindowContent(new PageGroup[0]);

            Assert.Empty(content.Groups);
            Assert.Empty(content.Tabs);
        }

        [Fact]
        public void Lookups_of_an_unknown_id_return_null()
        {
            var content = new WindowContent(new[] { Module("rebarx.issues") }, Tabs());

            Assert.Null(content.Page("nope"));
            Assert.Null(content.GroupOf("nope"));
            Assert.Null(content.Tab("nope"));
            Assert.Null(content.Page(null));
            Assert.Null(content.GroupOf(null));
            Assert.Null(content.Tab(null));
        }

        [Fact]
        public void Ids_are_told_apart_by_letter_case()
        {
            var lower = new WindowPage("rebarx.a", "A");
            var upper = new WindowPage("REBARX.A", "A", null, "REBARX.ISSUES");
            var issues = new SideTab("rebarx.issues", "Issues");
            var other = new SideTab("REBARX.ISSUES", "Issues");
            var content = new WindowContent(
                new[]
                {
                    new PageGroup("rebarx", "RebarX", PageGroupKind.Module,
                        new[] { new PageElement("rebarx.all", "All", new[] { lower }) }),
                    new PageGroup("REBARX", "RebarX", PageGroupKind.Module,
                        new[] { new PageElement("REBARX.ALL", "All", new[] { upper }) }),
                },
                new[] { issues, other });

            Assert.Equal(2, content.Groups.Count);
            Assert.Same(lower, content.Page("rebarx.a"));
            Assert.Same(upper, content.Page("REBARX.A"));
            Assert.Same(content.Groups[1], content.GroupOf("REBARX.A"));
            Assert.Same(issues, content.Tab("rebarx.issues"));
            Assert.Same(other, content.Tab("REBARX.ISSUES"));
        }

        [Fact]
        public void A_content_copies_what_it_was_given()
        {
            var groups = new List<PageGroup> { Module(null), Tools("tools") };
            var tabs = new List<SideTab> { new SideTab("rebarx.issues", "Issues") };
            var content = new WindowContent(groups, tabs);

            groups.Add(Tools("rebarx.tools"));
            groups.RemoveAt(0);
            tabs.Add(new SideTab("rebarx.help", "Help"));

            Assert.Equal(2, content.Groups.Count);
            Assert.Equal("rebarx", content.Groups[0].Id);
            Assert.Single(content.Tabs);
            Assert.Equal("rebarx.issues", content.Tabs[0].Id);
        }
    }
}
