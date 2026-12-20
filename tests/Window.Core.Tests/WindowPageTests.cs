using System;
using System.Collections.Generic;
using mbi.window.core;
using Xunit;

namespace Window.Core.Tests
{
    /// <summary>
    /// A page, an element and a group as the window core's data (#306, part 6a): what they keep, and what they refuse.
    /// A page's action carries the product's own words for it, its label. The rules of an id, a glyph and an emphasis
    /// are the place's (ButtonSlot, ButtonAction): a page's action goes through them and keeps only its own.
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

        // The job of an action of a page's ⋯ More menu, A2.5.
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
            var write = new PageAction("rebarx.write-schedule", "Write schedule", "pencil", MainJob());
            var export = new PageAction("rebarx.export-dxf", "Export DXF", "download", null);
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
                new PageAction("rebarx.write-schedule", "Write schedule", null, MainJob()),
                new PageAction("rebarx.import", "Import", null, MainJob()),
            }));

            Assert.Equal("actions", error.ParamName);
            Assert.Contains("one main action", error.Message);
        }

        [Fact]
        public void A_page_with_no_main_action_has_none()
        {
            var export = new PageAction("rebarx.export-dxf", "Export DXF", null, Job());
            var delete = new PageAction("rebarx.delete", "Delete", null, DestructiveJob());
            var page = new WindowPage("rebarx.piles", "Piles", new[] { export, delete });

            Assert.Null(page.MainAction);
            Assert.Equal(new[] { export, delete }, page.OtherActions);
            Assert.Null(new WindowPage("rebarx.piles", "Piles").MainAction);
            Assert.Empty(new WindowPage("rebarx.piles", "Piles").OtherActions);
        }

        [Fact]
        public void A_page_action_takes_no_id_of_the_window_s_list()
        {
            Assert.Throws<ArgumentException>(() => new PageAction("a2.main", "Main", null, null));
            Assert.Throws<ArgumentException>(() => new PageAction("g1.export", "Export", null, null));
        }

        [Fact]
        public void A_page_action_without_its_action_is_not_main()
        {
            Assert.False(new PageAction("rebarx.export-dxf", "Export DXF", null, null).IsMain);
            Assert.False(new PageAction("rebarx.export-dxf", "Export DXF", null, Job()).IsMain);
            Assert.False(new PageAction("rebarx.delete", "Delete", null, DestructiveJob()).IsMain);
            Assert.True(new PageAction("rebarx.write-schedule", "Write schedule", null, MainJob()).IsMain);
        }

        [Fact]
        public void A_page_action_keeps_its_id_its_glyph_and_its_action()
        {
            var job = Job();
            var action = new PageAction("rebarx.write-schedule", "Write schedule", "pencil", job);

            Assert.Equal("rebarx.write-schedule", action.Id);
            Assert.Equal("pencil", action.Glyph);
            Assert.Same(job, action.Action);
            Assert.Null(new PageAction("rebarx.export-dxf", "Export DXF", null, null).Glyph);
        }

        [Fact]
        public void A_page_action_keeps_its_label()
        {
            var write = new PageAction("rebarx.write-schedule", "Write schedule", "pencil", MainJob());
            var export = new PageAction("rebarx.export-dxf", "Export DXF", null, null);

            Assert.Equal("Write schedule", write.Label);
            Assert.Equal("Export DXF", export.Label);
        }

        [Fact]
        public void A_page_action_refuses_a_null_or_blank_id_and_a_blank_glyph()
        {
            Assert.Throws<ArgumentNullException>(() => new PageAction(null, "Export DXF", null, null));
            Assert.Throws<ArgumentException>(() => new PageAction("", "Export DXF", null, null));
            Assert.Throws<ArgumentException>(() => new PageAction(" ", "Export DXF", null, null));
            Assert.Throws<ArgumentException>(() => new PageAction("rebarx.export-dxf", "Export DXF", "", null));
            Assert.Throws<ArgumentException>(() => new PageAction("rebarx.export-dxf", "Export DXF", " ", null));
        }

        [Theory]
        [MemberData(nameof(NullAndBlankTexts))]
        public void A_page_action_refuses_a_null_or_blank_label(string text, Type exception)
        {
            Assert.Throws(exception, () => new PageAction("rebarx.write-schedule", text, "pencil", MainJob()));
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
        public void A_page_has_no_section_unless_one_is_given()
        {
            // A page is under no section by default, and where every argument before the section is left out too.
            Assert.Null(new WindowPage("rebarx.piles", "Piles").Section);
            Assert.Null(new WindowPage("rebarx.piles", "Piles", null, null, null, null, null).Section);
            // The section is the last argument, given by name or in place, and its words come back as they were given.
            Assert.Equal("Input", new WindowPage("rebarx.pile-types", "Pile types", section: "Input").Section);
            var page = new WindowPage("rebarx.pile-types", "Pile types", null, "rebarx.types", "Nothing yet", null,
                null, "Output");
            Assert.Equal(("rebarx.types", "Nothing yet", "Output"), (page.OpensWithTab, page.EmptyText, page.Section));
        }

        // A section that is empty or only white space. A tab and a no-break space come by their code points.
        public static IEnumerable<object[]> BlankSections()
        {
            yield return new object[] { "" };
            yield return new object[] { " " };
            yield return new object[] { "  " };
            yield return new object[] { new string((char)0x09, 1) };
            yield return new object[] { new string((char)0xA0, 2) };
        }

        [Theory]
        [MemberData(nameof(BlankSections))]
        public void A_blank_section_is_refused(string section)
        {
            // As a page's empty words are refused: null is none, and the rest are words that are not empty.
            var error = Assert.Throws<ArgumentException>(
                () => new WindowPage("rebarx.piles", "Piles", section: section));

            Assert.Equal("section", error.ParamName);
        }

        [Fact]
        public void A_page_refuses_two_actions_with_one_id()
        {
            var error = Assert.Throws<ArgumentException>(() => new WindowPage("rebarx.piles", "Piles", new[]
            {
                new PageAction("rebarx.export-dxf", "Export DXF", null, Job()),
                new PageAction("rebarx.export-dxf", "Export DXF", null, null),
            }));

            Assert.Equal("actions", error.ParamName);
            Assert.Contains("rebarx.export-dxf", error.Message);
        }

        [Fact]
        public void A_page_tells_action_ids_apart_by_letter_case()
        {
            var page = new WindowPage("rebarx.piles", "Piles", new[]
            {
                new PageAction("rebarx.a", "First", null, null),
                new PageAction("REBARX.A", "Second", null, null),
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
            var export = new PageAction("rebarx.export-dxf", "Export DXF", null, null);
            var actions = new List<PageAction> { export };
            var page = new WindowPage("rebarx.piles", "Piles", actions);
            actions.Add(new PageAction("rebarx.delete", "Delete", null, null));

            var other = Assert.Single(page.OtherActions);
            Assert.Same(export, other);
        }

        [Fact]
        public void An_element_keeps_its_pages_in_order_and_finds_one_by_id()
        {
            var first = new WindowPage("rebarx.a", "First");
            var second = new WindowPage("rebarx.b", "Second");
            var element = new PageElement("rebarx.piles", "Piles", new[] { first, second });

            Assert.Equal("rebarx.piles", element.Id);
            Assert.Equal("Piles", element.Title);
            Assert.Equal(new[] { first, second }, element.Pages);
            Assert.Same(second, element["rebarx.b"]);
            Assert.Null(element["nope"]);
            Assert.Null(element["REBARX.A"]);
            Assert.Null(element[null]);
        }

        [Fact]
        public void An_element_tells_page_ids_apart_by_letter_case()
        {
            var element = new PageElement("rebarx.piles", "Piles", new[]
            {
                new WindowPage("rebarx.a", "First"),
                new WindowPage("REBARX.A", "Second"),
            });

            Assert.Equal(2, element.Pages.Count);
        }

        [Fact]
        public void An_element_refuses_null_pages_a_null_page_and_two_pages_with_one_id()
        {
            var missing = Assert.Throws<ArgumentNullException>(
                () => new PageElement("rebarx.piles", "Piles", null));
            var entry = Assert.Throws<ArgumentException>(
                () => new PageElement("rebarx.piles", "Piles", new WindowPage[] { null }));
            var twice = Assert.Throws<ArgumentException>(
                () => new PageElement("rebarx.piles", "Piles", new[]
                {
                    new WindowPage("rebarx.piles", "Piles"),
                    new WindowPage("rebarx.piles", "Piles, again"),
                }));

            Assert.Equal("pages", missing.ParamName);
            Assert.Equal("pages", entry.ParamName);
            Assert.Equal("pages", twice.ParamName);
            Assert.Contains("rebarx.piles", twice.Message);
        }

        [Theory]
        [MemberData(nameof(NullAndBlankTexts))]
        public void An_element_refuses_a_null_or_blank_id_or_title(string text, Type exception)
        {
            Assert.Throws(exception, () => new PageElement(text, "Piles", new WindowPage[0]));
            Assert.Throws(exception, () => new PageElement("rebarx.piles", text, new WindowPage[0]));
        }

        [Fact]
        public void An_element_copies_the_pages_it_was_given()
        {
            var piles = new WindowPage("rebarx.piles", "Piles");
            var pages = new List<WindowPage> { piles };
            var element = new PageElement("rebarx.piles", "Piles", pages);
            pages.Add(new WindowPage("rebarx.bars", "Bars"));

            var only = Assert.Single(element.Pages);
            Assert.Same(piles, only);
        }

        [Fact]
        public void An_empty_element_is_allowed()
        {
            var element = new PageElement("rebarx.piles", "Piles", new WindowPage[0]);

            Assert.Empty(element.Pages);
            Assert.Null(element["rebarx.piles.inputs"]);
        }

        [Fact]
        public void A_group_keeps_its_pages_in_order_and_finds_one_by_id()
        {
            var piles = new WindowPage("rebarx.piles", "Piles");
            var bars = new WindowPage("rebarx.bars", "Bars");
            var element = new PageElement("rebarx.piles", "Piles", new[] { piles, bars });
            var group = new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[] { element });

            Assert.Equal("rebarx", group.Id);
            Assert.Equal("RebarX", group.Title);
            Assert.Equal(PageGroupKind.Module, group.Kind);
            Assert.Equal(new[] { piles, bars }, group.Elements[0].Pages);
            Assert.Same(bars, group["rebarx.bars"]);
            Assert.Null(group["nope"]);
            Assert.Null(group["REBARX.BARS"]);
            Assert.Null(group[null]);
        }

        [Fact]
        public void A_group_holds_two_elements_and_finds_a_page_in_either()
        {
            var inputs = new WindowPage("rebarx.piles.inputs", "Inputs");
            var bars = new WindowPage("rebarx.piles.bars", "Bars");
            var raftInputs = new WindowPage("rebarx.rafts.inputs", "Inputs");
            var piles = new PageElement("rebarx.piles", "Piles", new[] { inputs, bars });
            var rafts = new PageElement("rebarx.rafts", "Rafts", new[] { raftInputs });
            var group = new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[] { piles, rafts });

            Assert.Equal(new[] { piles, rafts }, group.Elements);
            Assert.Same(raftInputs, group["rebarx.rafts.inputs"]);
            Assert.Same(bars, group["rebarx.piles.bars"]);
            Assert.Same(piles, group.ElementOf("rebarx.piles.bars"));
            Assert.Same(rafts, group.ElementOf("rebarx.rafts.inputs"));
            Assert.Null(group.ElementOf("nope"));
        }

        [Fact]
        public void A_group_copies_the_elements_it_was_given()
        {
            var piles = new PageElement(
                "rebarx.piles", "Piles", new[] { new WindowPage("rebarx.piles.inputs", "Inputs") });
            var elements = new List<PageElement> { piles };
            var group = new PageGroup("rebarx", "RebarX", PageGroupKind.Module, elements);
            elements.Add(
                new PageElement("rebarx.rafts", "Rafts", new[] { new WindowPage("rebarx.rafts.inputs", "Inputs") }));

            var only = Assert.Single(group.Elements);
            Assert.Same(piles, only);
        }

        [Fact]
        public void A_group_refuses_one_page_id_in_two_elements()
        {
            var piles = new PageElement(
                "rebarx.piles", "Piles", new[] { new WindowPage("rebarx.piles.inputs", "Inputs") });
            var rafts = new PageElement(
                "rebarx.rafts", "Rafts", new[] { new WindowPage("rebarx.piles.inputs", "Inputs, again") });

            var error = Assert.Throws<ArgumentException>(
                () => new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[] { piles, rafts }));

            Assert.Equal("elements", error.ParamName);
            Assert.Contains("rebarx.piles.inputs", error.Message);
        }

        [Fact]
        public void A_group_refuses_two_elements_with_one_id()
        {
            var error = Assert.Throws<ArgumentException>(
                () => new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[]
                {
                    new PageElement("rebarx.piles", "Piles", new WindowPage[0]),
                    new PageElement("rebarx.piles", "Piles, again", new WindowPage[0]),
                }));

            Assert.Equal("elements", error.ParamName);
            Assert.Contains("rebarx.piles", error.Message);
        }

        [Fact]
        public void A_group_tells_page_ids_apart_by_letter_case()
        {
            var element = new PageElement("rebarx.piles", "Piles", new[]
            {
                new WindowPage("rebarx.a", "First"),
                new WindowPage("REBARX.A", "Second"),
            });
            var group = new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[] { element });

            Assert.Equal(2, group.Elements[0].Pages.Count);
        }

        [Fact]
        public void A_group_tells_element_ids_apart_by_letter_case()
        {
            var group = new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[]
            {
                new PageElement("rebarx.a", "First", new[] { new WindowPage("rebarx.a.inputs", "Inputs") }),
                new PageElement("REBARX.A", "Second", new[] { new WindowPage("rebarx.b.inputs", "Inputs") }),
            });

            Assert.Equal(2, group.Elements.Count);
        }

        [Fact]
        public void A_group_refuses_null_elements_and_a_null_element()
        {
            var missing = Assert.Throws<ArgumentNullException>(
                () => new PageGroup("rebarx", "RebarX", PageGroupKind.Module, null));
            var entry = Assert.Throws<ArgumentException>(
                () => new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new PageElement[] { null }));

            Assert.Equal("elements", missing.ParamName);
            Assert.Equal("elements", entry.ParamName);
        }

        [Fact]
        public void A_group_refuses_an_undefined_kind()
        {
            var error = Assert.Throws<ArgumentOutOfRangeException>(
                () => new PageGroup("rebarx", "RebarX", (PageGroupKind)7, new PageElement[0]));

            Assert.Equal("kind", error.ParamName);
        }

        [Theory]
        [MemberData(nameof(NullAndBlankTexts))]
        public void A_group_refuses_a_null_or_blank_id_or_title(string text, Type exception)
        {
            Assert.Throws(exception, () => new PageGroup(text, "RebarX", PageGroupKind.Module, new PageElement[0]));
            Assert.Throws(exception, () => new PageGroup("rebarx", text, PageGroupKind.Module, new PageElement[0]));
        }

        [Fact]
        public void An_empty_group_is_allowed()
        {
            var group = new PageGroup("tools", "Tools", PageGroupKind.Tools, new PageElement[0]);

            Assert.Equal(PageGroupKind.Tools, group.Kind);
            Assert.Empty(group.Elements);
            Assert.Null(group["tools.settings"]);
            Assert.Null(group.ElementOf("tools.settings"));
        }
    }
}
