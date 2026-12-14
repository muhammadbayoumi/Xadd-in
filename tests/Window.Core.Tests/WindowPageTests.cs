using System;
using System.Collections.Generic;
using mbi.window.core;
using Xunit;

namespace Window.Core.Tests
{
    /// <summary>
    /// A page and a group of pages as the window core's data (#306, part 6a): what they keep, and what they refuse. The
    /// rules of an id, a glyph and an emphasis are the place's (ButtonSlot, ButtonAction): a page's action goes through
    /// them and keeps only its own.
    /// </summary>
    public class WindowPageTests
    {
        // A text that is null, empty or only white space, and the exception it causes. A tab comes by its code point.
        public static IEnumerable<object[]> NullAndBlankTexts()
        {
            yield return new object[] { null, typeof(ArgumentNullException) };
            yield return new object[] { "", typeof(ArgumentException) };
            yield return new object[] { " ", typeof(ArgumentException) };
            yield return new object[] { new string((char)0x09, 1), typeof(ArgumentException) };
        }

        // The job of an action of a page's title menu, G1.
        private static ButtonAction Job()
        {
            return new ButtonAction(() => { });
        }

        // The job of a page's main action, which A2 shows.
        private static ButtonAction MainJob()
        {
            return new ButtonAction(() => { }, emphasis: ButtonEmphasis.Primary);
        }

        // The job of an action that destroys, which is no main action.
        private static ButtonAction DestructiveJob()
        {
            return new ButtonAction(() => { }, emphasis: ButtonEmphasis.Destructive);
        }

        [Fact]
        public void A_page_keeps_its_title_its_main_action_and_its_other_actions_in_order()
        {
            var write = new PageAction("rebarx.write-schedule", "pencil", MainJob());
            var export = new PageAction("rebarx.export-dxf", "download", null);
            var page = new WindowPage("rebarx.piles", "Piles", new[] { write, export }, "rebarx.issues");

            Assert.Equal("rebarx.piles", page.Id);
            Assert.Equal("Piles", page.Title);
            Assert.Same(write, page.MainAction);
            Assert.Equal(new[] { export }, page.OtherActions);
            Assert.Equal("rebarx.issues", page.OpensWithTab);
            Assert.Null(page.Count);
            Assert.Null(new WindowPage("rebarx.piles", "Piles").OpensWithTab);
        }

        [Fact]
        public void A_page_with_two_main_actions_is_refused()
        {
            var error = Assert.Throws<ArgumentException>(() => new WindowPage("rebarx.piles", "Piles", new[]
            {
                new PageAction("rebarx.write-schedule", null, MainJob()),
                new PageAction("rebarx.import", null, MainJob()),
            }));

            Assert.Equal("actions", error.ParamName);
            Assert.Contains("one main action", error.Message);
        }

        [Fact]
        public void A_page_with_no_main_action_has_none()
        {
            var export = new PageAction("rebarx.export-dxf", null, Job());
            var delete = new PageAction("rebarx.delete", null, DestructiveJob());
            var page = new WindowPage("rebarx.piles", "Piles", new[] { export, delete });

            Assert.Null(page.MainAction);
            Assert.Equal(new[] { export, delete }, page.OtherActions);
            Assert.Null(new WindowPage("rebarx.piles", "Piles").MainAction);
            Assert.Empty(new WindowPage("rebarx.piles", "Piles").OtherActions);
        }

        [Fact]
        public void A_page_action_takes_no_id_of_the_window_s_list()
        {
            Assert.Throws<ArgumentException>(() => new PageAction("a2.main", null, null));
            Assert.Throws<ArgumentException>(() => new PageAction("g1.export", null, null));
        }

        [Fact]
        public void A_page_action_without_its_action_is_not_main()
        {
            Assert.False(new PageAction("rebarx.export-dxf", null, null).IsMain);
            Assert.False(new PageAction("rebarx.export-dxf", null, Job()).IsMain);
            Assert.False(new PageAction("rebarx.delete", null, DestructiveJob()).IsMain);
            Assert.True(new PageAction("rebarx.write-schedule", null, MainJob()).IsMain);
        }

        [Fact]
        public void A_page_action_keeps_its_id_its_glyph_and_its_action()
        {
            var job = Job();
            var action = new PageAction("rebarx.write-schedule", "pencil", job);

            Assert.Equal("rebarx.write-schedule", action.Id);
            Assert.Equal("pencil", action.Glyph);
            Assert.Same(job, action.Action);
            Assert.Null(new PageAction("rebarx.export-dxf", null, null).Glyph);
        }

        [Fact]
        public void A_page_action_refuses_a_null_or_blank_id_and_a_blank_glyph()
        {
            Assert.Throws<ArgumentNullException>(() => new PageAction(null, null, null));
            Assert.Throws<ArgumentException>(() => new PageAction("", null, null));
            Assert.Throws<ArgumentException>(() => new PageAction(" ", null, null));
            Assert.Throws<ArgumentException>(() => new PageAction("rebarx.export-dxf", "", null));
            Assert.Throws<ArgumentException>(() => new PageAction("rebarx.export-dxf", " ", null));
        }

        [Theory]
        [MemberData(nameof(NullAndBlankTexts))]
        public void A_page_refuses_a_null_or_blank_id_or_title(string text, Type exception)
        {
            Assert.Throws(exception, () => new WindowPage(text, "Piles"));
            Assert.Throws(exception, () => new WindowPage("rebarx.piles", text));
        }

        [Fact]
        public void A_page_refuses_a_blank_opening_tab()
        {
            Assert.Throws<ArgumentException>(() => new WindowPage("rebarx.piles", "Piles", null, ""));
            Assert.Throws<ArgumentException>(() => new WindowPage("rebarx.piles", "Piles", null, " "));
            Assert.Null(new WindowPage("rebarx.piles", "Piles", null, null).OpensWithTab);
        }

        [Fact]
        public void A_page_refuses_two_actions_with_one_id()
        {
            var error = Assert.Throws<ArgumentException>(() => new WindowPage("rebarx.piles", "Piles", new[]
            {
                new PageAction("rebarx.export-dxf", null, Job()),
                new PageAction("rebarx.export-dxf", null, null),
            }));

            Assert.Equal("actions", error.ParamName);
            Assert.Contains("rebarx.export-dxf", error.Message);
        }

        [Fact]
        public void A_page_tells_action_ids_apart_by_letter_case()
        {
            var page = new WindowPage("rebarx.piles", "Piles", new[]
            {
                new PageAction("rebarx.a", null, null),
                new PageAction("REBARX.A", null, null),
            });

            Assert.Equal(2, page.OtherActions.Count);
        }

        [Fact]
        public void A_page_refuses_a_null_action_entry()
        {
            var error = Assert.Throws<ArgumentException>(
                () => new WindowPage("rebarx.piles", "Piles", new PageAction[] { null }));

            Assert.Equal("actions", error.ParamName);
        }

        [Fact]
        public void A_page_s_count_refuses_a_negative_value()
        {
            var page = new WindowPage("rebarx.piles", "Piles");

            var error = Assert.Throws<ArgumentOutOfRangeException>(() => page.Count = -1);
            Assert.Equal("value", error.ParamName);
            page.Count = 0;
            Assert.Equal(0, page.Count);
            page.Count = 12;
            Assert.Equal(12, page.Count);
            page.Count = null;
            Assert.Null(page.Count);
        }

        [Fact]
        public void A_page_copies_the_actions_it_was_given()
        {
            var export = new PageAction("rebarx.export-dxf", null, null);
            var actions = new List<PageAction> { export };
            var page = new WindowPage("rebarx.piles", "Piles", actions);
            actions.Add(new PageAction("rebarx.delete", null, null));

            var other = Assert.Single(page.OtherActions);
            Assert.Same(export, other);
        }

        [Fact]
        public void A_group_keeps_its_pages_in_order_and_finds_one_by_id()
        {
            var piles = new WindowPage("rebarx.piles", "Piles");
            var bars = new WindowPage("rebarx.bars", "Bars");
            var group = new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[] { piles, bars });

            Assert.Equal("rebarx", group.Id);
            Assert.Equal("RebarX", group.Title);
            Assert.Equal(PageGroupKind.Module, group.Kind);
            Assert.Equal(new[] { piles, bars }, group.Pages);
            Assert.Same(bars, group["rebarx.bars"]);
            Assert.Null(group["nope"]);
            Assert.Null(group["REBARX.BARS"]);
            Assert.Null(group[null]);
        }

        [Fact]
        public void A_group_copies_the_pages_it_was_given()
        {
            var piles = new WindowPage("rebarx.piles", "Piles");
            var pages = new List<WindowPage> { piles };
            var group = new PageGroup("rebarx", "RebarX", PageGroupKind.Module, pages);
            pages.Add(new WindowPage("rebarx.bars", "Bars"));

            Assert.Single(group.Pages);
        }

        [Fact]
        public void A_group_refuses_two_pages_with_one_id()
        {
            var error = Assert.Throws<ArgumentException>(
                () => new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[]
                {
                    new WindowPage("rebarx.piles", "Piles"),
                    new WindowPage("rebarx.piles", "Piles, again"),
                }));

            Assert.Equal("pages", error.ParamName);
            Assert.Contains("rebarx.piles", error.Message);
        }

        [Fact]
        public void A_group_tells_page_ids_apart_by_letter_case()
        {
            var group = new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[]
            {
                new WindowPage("rebarx.a", "First"),
                new WindowPage("REBARX.A", "Second"),
            });

            Assert.Equal(2, group.Pages.Count);
        }

        [Fact]
        public void A_group_refuses_null_pages_and_a_null_page()
        {
            var missing = Assert.Throws<ArgumentNullException>(
                () => new PageGroup("rebarx", "RebarX", PageGroupKind.Module, null));
            var entry = Assert.Throws<ArgumentException>(
                () => new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new WindowPage[] { null }));

            Assert.Equal("pages", missing.ParamName);
            Assert.Equal("pages", entry.ParamName);
        }

        [Fact]
        public void A_group_refuses_an_undefined_kind()
        {
            var error = Assert.Throws<ArgumentOutOfRangeException>(
                () => new PageGroup("rebarx", "RebarX", (PageGroupKind)7, new WindowPage[0]));

            Assert.Equal("kind", error.ParamName);
        }

        [Theory]
        [MemberData(nameof(NullAndBlankTexts))]
        public void A_group_refuses_a_null_or_blank_id_or_title(string text, Type exception)
        {
            Assert.Throws(exception, () => new PageGroup(text, "RebarX", PageGroupKind.Module, new WindowPage[0]));
            Assert.Throws(exception, () => new PageGroup("rebarx", text, PageGroupKind.Module, new WindowPage[0]));
        }

        [Fact]
        public void An_empty_group_is_allowed()
        {
            var group = new PageGroup("tools", "Tools", PageGroupKind.Tools, new WindowPage[0]);

            Assert.Equal(PageGroupKind.Tools, group.Kind);
            Assert.Empty(group.Pages);
            Assert.Null(group["tools.settings"]);
        }
    }
}
