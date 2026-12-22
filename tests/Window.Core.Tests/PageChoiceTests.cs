using System;
using System.Collections.Generic;
using System.Linq;
using mbi.window.core;
using Xunit;

namespace Window.Core.Tests
{
    /// <summary>
    /// A page's empty state offers two actions, a choice and an action, as the owner decided on 2026-12-15 (#310
    /// issuecomment-7746445570, relayed on #306 issuecomment-7746678292; task 6e2, #495): «Choose element», a drop-down
    /// whose items come from the page's data with Pile first, and «Recognize this workbook».
    /// </summary>
    public class PageChoiceTests
    {
        private static ButtonAction Job()
        {
            return new ButtonAction(() => { });
        }

        private static PageAction Item(string id, string label)
        {
            return new PageAction(id, label, null, Job());
        }

        private static PageChoice Elements()
        {
            return new PageChoice("rebarx.choose-element", "Choose element", "chevron-down", new[]
            {
                Item("rebarx.element.pile", "Pile"),
                Item("rebarx.element.raft", "Raft"),
            });
        }

        [Fact]
        public void A_choice_keeps_its_items_in_the_order_given()
        {
            PageChoice choice = Elements();

            Assert.Equal("rebarx.choose-element", choice.Id);
            Assert.Equal("Choose element", choice.Label);
            Assert.Equal("chevron-down", choice.Glyph);
            Assert.Equal(new[] { "Pile", "Raft" }, choice.Items.Select(item => item.Label));
        }

        [Fact]
        public void A_choice_copies_its_items()
        {
            var items = new List<PageAction> { Item("rebarx.element.pile", "Pile") };
            var choice = new PageChoice("rebarx.choose-element", "Choose element", null, items);

            items.Add(Item("rebarx.element.raft", "Raft"));

            Assert.Single(choice.Items);
        }

        [Fact]
        public void Choosing_an_item_runs_its_action()
        {
            int ran = 0;
            var pile = new PageAction("rebarx.element.pile", "Pile", null, new ButtonAction(() => ran++));
            var choice = new PageChoice("rebarx.choose-element", "Choose element", null, new[] { pile });
            var place = new ButtonSlot(ButtonScope.PerProduct, choice.Items[0].Id, null, choice.Items[0].Action);

            Assert.True(place.Press());
            Assert.Equal(1, ran);
        }

        [Fact]
        public void A_choice_refuses_null_or_no_items()
        {
            Assert.Throws<ArgumentNullException>(
                () => new PageChoice("rebarx.choose-element", "Choose element", null, null));
            var error = Assert.Throws<ArgumentException>(
                () => new PageChoice("rebarx.choose-element", "Choose element", null, new PageAction[0]));
            Assert.Equal("items", error.ParamName);
        }

        [Fact]
        public void A_choice_refuses_a_null_item_and_two_items_with_one_id()
        {
            var pile = Item("rebarx.element.pile", "Pile");

            Assert.Equal("items", Assert.Throws<ArgumentException>(
                () => new PageChoice("rebarx.choose-element", "Choose element", null, new[] { pile, null })).ParamName);
            var error = Assert.Throws<ArgumentException>(
                () => new PageChoice("rebarx.choose-element", "Choose element", null,
                    new[] { pile, Item("rebarx.element.pile", "Pile again") }));
            Assert.Contains("rebarx.element.pile", error.Message);
        }

        [Fact]
        public void A_choice_keeps_two_items_whose_ids_differ_only_in_letter_case()
        {
            var choice = new PageChoice("rebarx.choose-element", "Choose element", null,
                new[] { Item("rebarx.pile", "Pile"), Item("REBARX.PILE", "PILE") });

            Assert.Equal(2, choice.Items.Count);
        }

        [Fact]
        public void A_choice_refuses_an_id_of_the_window_s_list_and_empty_words()
        {
            var items = new[] { Item("rebarx.element.pile", "Pile") };

            Assert.Equal("id", Assert.Throws<ArgumentException>(
                () => new PageChoice("a2.main", "Choose element", null, items)).ParamName);
            Assert.Throws<ArgumentNullException>(() => new PageChoice(null, "Choose element", null, items));
            Assert.Throws<ArgumentNullException>(() => new PageChoice("rebarx.choose-element", null, null, items));
            Assert.Equal("label", Assert.Throws<ArgumentException>(
                () => new PageChoice("rebarx.choose-element", " ", null, items)).ParamName);
            Assert.Throws<ArgumentException>(() => new PageChoice("rebarx.choose-element", "Choose element", " ", items));
        }

        [Fact]
        public void A_page_holds_the_owner_s_two_actions_choice_first()
        {
            var recognize = Item("rebarx.recognize", "Recognize this workbook");
            PageChoice choose = Elements();

            var page = new WindowPage("rebarx.piles", "Piles",
                emptyText: "Choose the element, or let RebarX recognize it from the workbook's tables.",
                emptyAction: recognize, emptyChoice: choose);

            Assert.Same(choose, page.EmptyChoice);
            Assert.Same(recognize, page.EmptyAction);
            Assert.Equal("Pile", page.EmptyChoice.Items[0].Label);
        }

        [Fact]
        public void A_page_has_no_choice_unless_given_one()
        {
            Assert.Null(new WindowPage("rebarx.piles", "Piles").EmptyChoice);
        }

        [Fact]
        public void A_page_refuses_a_choice_with_the_id_of_one_of_its_actions()
        {
            var write = new PageAction("rebarx.choose-element", "Write", null, Job());

            var error = Assert.Throws<ArgumentException>(
                () => new WindowPage("rebarx.piles", "Piles", actions: new[] { write }, emptyChoice: Elements()));
            Assert.Equal("emptyChoice", error.ParamName);
        }

        [Fact]
        public void A_page_refuses_a_choice_with_the_id_of_its_empty_action()
        {
            var recognize = Item("rebarx.choose-element", "Recognize this workbook");

            var error = Assert.Throws<ArgumentException>(
                () => new WindowPage("rebarx.piles", "Piles", emptyAction: recognize, emptyChoice: Elements()));
            Assert.Equal("emptyChoice", error.ParamName);
        }

        [Fact]
        public void A_page_keeps_a_choice_whose_id_differs_from_an_action_s_only_in_letter_case()
        {
            var write = new PageAction("REBARX.CHOOSE-ELEMENT", "Write", null, Job());

            var page = new WindowPage("rebarx.piles", "Piles", actions: new[] { write }, emptyChoice: Elements());

            Assert.NotNull(page.EmptyChoice);
        }

        // The empty state runs a choice's items at once: the window asks a confirm text only for A2 and ⋯ More's
        // actions (W-S6 part 3, #903).
        [Fact]
        public void A_page_refuses_a_choice_with_an_item_that_asks_first()
        {
            var choose = new PageChoice("rebarx.choose-element", "Choose element", null, new[]
            {
                Item("rebarx.element.pile", "Pile"),
                new PageAction("rebarx.element.raft", "Raft", null, new ButtonAction(() => { }, confirm: new ConfirmRequest("Replace the raft?", null, "Replace"))),
            });

            var error = Assert.Throws<ArgumentException>(() => new WindowPage("rebarx.piles", "Piles", emptyChoice: choose));

            Assert.Equal("emptyChoice", error.ParamName);
            Assert.StartsWith("A page's empty state runs its actions at once, and 'rebarx.element.raft' asks first", error.Message);
        }

        [Fact]
        public void A_choice_alone_keeps_an_item_that_asks_first()
        {
            // The choice is data until a page's empty state takes it: the refusal is the page's.
            var raft = new PageAction("rebarx.element.raft", "Raft", null, new ButtonAction(() => { }, confirm: new ConfirmRequest("Replace the raft?", null, "Replace")));

            var choice = new PageChoice("rebarx.choose-element", "Choose element", null, new[] { raft });

            Assert.Same(raft, choice.Items[0]);
        }

        [Fact]
        public void A_choice_is_secondary_unless_given_primary()
        {
            var primary = new PageChoice("rebarx.choose-element", "Choose element", null,
                new[] { Item("rebarx.element.pile", "Pile") }, ButtonEmphasis.Primary);

            Assert.Equal(ButtonEmphasis.Secondary, Elements().Emphasis);
            Assert.Equal(ButtonEmphasis.Primary, primary.Emphasis);
        }

        [Theory]
        [InlineData(ButtonEmphasis.Destructive)]
        [InlineData((ButtonEmphasis)99)]
        public void A_choice_refuses_destructive_and_unknown_emphasis(ButtonEmphasis emphasis)
        {
            var error = Assert.Throws<ArgumentException>(() => new PageChoice("rebarx.choose-element", "Choose element", null,
                new[] { Item("rebarx.element.pile", "Pile") }, emphasis));

            Assert.Equal("emphasis", error.ParamName);
            Assert.StartsWith("A page's choice is drawn Secondary or Primary", error.Message);
        }
    }
}
