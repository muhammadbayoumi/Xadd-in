using System;
using System.Collections.Generic;
using mbi.window.core;
using Xunit;

namespace Window.Core.Tests
{
    /// <summary>
    /// The status line's state and a product's own items (#306, part 6c): what a line's message and an item keep,
    /// what they refuse, and the rule that an item opens only what the product supplies.
    /// </summary>
    public class StatusLineTests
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

        // The group of the module: its element of piles, whose inputs open with the tab of issues, and whose bars
        // open with none.
        private static PageGroup Module()
        {
            var inputs = new WindowPage("rebarx.piles.inputs", "Inputs", null, "rebarx.issues");
            var bars = new WindowPage("rebarx.piles.bars", "Bars");
            var piles = new PageElement("rebarx.piles", "Piles", new[] { inputs, bars });
            return new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[] { piles });
        }

        // The tabs the product supplies: issues and details.
        private static SideTab[] Tabs()
        {
            return new[]
            {
                new SideTab("rebarx.issues", "Issues"),
                new SideTab("rebarx.details", "Details"),
            };
        }

        // What the product puts in the window, with those status items or with none.
        private static WindowContent Content(IEnumerable<StatusItem> statusItems = null)
        {
            return new WindowContent(new[] { Module() }, Tabs(), statusItems);
        }

        // The product's own items at the end of the line: the count of issues, which opens the tab of issues; the
        // workbook, which opens the page of inputs; and the source, which only shows.
        private static StatusItem[] Items()
        {
            return new[]
            {
                new StatusItem("rebarx.issue-count", "3 issues", StatusTone.Warning, opensTab: "rebarx.issues"),
                new StatusItem("rebarx.workbook", "Piles", opensPage: "rebarx.piles.inputs"),
                new StatusItem("rebarx.source", "Model"),
            };
        }

        [Fact]
        public void A_line_message_keeps_its_state_and_words()
        {
            var message = new LineMessage(LineState.Running, "The schedule is written.");

            Assert.Equal(LineState.Running, message.State);
            Assert.Equal("The schedule is written.", message.Words);
            Assert.Null(new LineMessage(LineState.Loading).Words);
        }

        [Theory]
        [InlineData(LineState.Ready, false)]
        [InlineData(LineState.Loading, false)]
        [InlineData(LineState.Running, false)]
        [InlineData(LineState.WaitingForHost, true)]
        public void Only_waiting_for_the_host_can_be_retried(LineState state, bool canRetry)
        {
            Assert.Equal(canRetry, new LineMessage(state).CanRetry);
        }

        [Fact]
        public void Ready_is_one_object_with_no_words()
        {
            Assert.Same(LineMessage.Ready, LineMessage.Ready);
            Assert.Equal(LineState.Ready, LineMessage.Ready.State);
            Assert.Null(LineMessage.Ready.Words);
            Assert.False(LineMessage.Ready.CanRetry);
        }

        [Fact]
        public void A_line_message_refuses_an_undefined_state_and_blank_words()
        {
            var state = Assert.Throws<ArgumentOutOfRangeException>(() => new LineMessage((LineState)9));
            var empty = Assert.Throws<ArgumentException>(() => new LineMessage(LineState.Ready, ""));
            var blank = Assert.Throws<ArgumentException>(() => new LineMessage(LineState.Ready, "  "));

            Assert.Equal("state", state.ParamName);
            Assert.Equal("words", empty.ParamName);
            Assert.Equal("words", blank.ParamName);
            Assert.Null(new LineMessage(LineState.Ready, null).Words);
        }

        [Fact]
        public void A_status_item_keeps_what_it_was_given()
        {
            var count = new StatusItem("rebarx.issue-count", "3 issues", StatusTone.Warning, "rebarx.issues");
            var source = new StatusItem("rebarx.source", "Model");

            Assert.Equal("rebarx.issue-count", count.Id);
            Assert.Equal("3 issues", count.Text);
            Assert.Equal(StatusTone.Warning, count.Tone);
            Assert.Equal("rebarx.issues", count.OpensTab);
            Assert.Null(count.OpensPage);
            Assert.True(count.Opens);
            Assert.Equal(StatusTone.Neutral, source.Tone);
            Assert.Null(source.OpensTab);
            Assert.Null(source.OpensPage);
            Assert.False(source.Opens);
        }

        [Fact]
        public void A_status_item_that_opens_a_page_opens()
        {
            var page = new StatusItem("rebarx.workbook", "Piles", opensPage: "rebarx.piles.inputs");

            Assert.True(page.Opens);
            Assert.Equal("rebarx.piles.inputs", page.OpensPage);
            Assert.Null(page.OpensTab);
        }

        [Theory]
        [MemberData(nameof(NullAndBlankTexts))]
        public void A_status_item_refuses_a_null_or_blank_id_or_text(string text, Type exception)
        {
            Assert.Throws(exception, () => new StatusItem(text, "3 issues"));
            Assert.Throws(exception, () => new StatusItem("rebarx.issue-count", text));
        }

        [Fact]
        public void A_status_item_refuses_an_id_of_the_window_s_list()
        {
            var error = Assert.Throws<ArgumentException>(() => new StatusItem("e1.retry", "Retry"));

            Assert.Equal("id", error.ParamName);
            Assert.StartsWith(
                "The id 'e1.retry' is one of the window's list (#267): a status item takes an id of its own.",
                error.Message);
        }

        [Fact]
        public void A_status_item_refuses_an_undefined_tone()
        {
            var error = Assert.Throws<ArgumentOutOfRangeException>(
                () => new StatusItem("rebarx.issue-count", "3 issues", (StatusTone)9));

            Assert.Equal("tone", error.ParamName);
        }

        [Theory]
        [InlineData("")]
        [InlineData("  ")]
        public void A_status_item_refuses_a_blank_target(string target)
        {
            var tab = Assert.Throws<ArgumentException>(
                () => new StatusItem("rebarx.issue-count", "3 issues", StatusTone.Warning, target));
            var page = Assert.Throws<ArgumentException>(
                () => new StatusItem("rebarx.issue-count", "3 issues", StatusTone.Warning, null, target));

            Assert.Equal("opensTab", tab.ParamName);
            Assert.Equal("opensPage", page.ParamName);
        }

        [Fact]
        public void A_status_item_opens_one_thing()
        {
            var error = Assert.Throws<ArgumentException>(() => new StatusItem(
                "rebarx.issue-count", "3 issues", StatusTone.Warning, "rebarx.issues", "rebarx.piles.inputs"));

            Assert.Equal("opensPage", error.ParamName);
            Assert.StartsWith("A status item opens one thing: a tab or a page.", error.Message);
        }

        [Fact]
        public void A_status_item_s_text_and_tone_change_and_are_checked()
        {
            var item = new StatusItem("rebarx.issue-count", "3 issues");

            item.Text = "4 issues";
            item.Tone = StatusTone.Warning;

            Assert.Equal("4 issues", item.Text);
            Assert.Equal(StatusTone.Warning, item.Tone);
            Assert.Equal("value", Assert.Throws<ArgumentNullException>(() => { item.Text = null; }).ParamName);
            Assert.Equal("value", Assert.Throws<ArgumentException>(() => { item.Text = ""; }).ParamName);
            Assert.Equal("value", Assert.Throws<ArgumentException>(() => { item.Text = "  "; }).ParamName);
            Assert.Equal(
                "value", Assert.Throws<ArgumentOutOfRangeException>(() => { item.Tone = (StatusTone)9; }).ParamName);
            Assert.Equal("4 issues", item.Text);
            Assert.Equal(StatusTone.Warning, item.Tone);
        }

        [Fact]
        public void A_content_keeps_its_status_items_in_order_and_finds_them()
        {
            StatusItem[] items = Items();
            var content = Content(items);

            Assert.Equal(3, content.StatusItems.Count);
            for (int i = 0; i < items.Length; i++)
                Assert.Same(items[i], content.StatusItems[i]);
            Assert.Same(items[0], content.Status("rebarx.issue-count"));
            Assert.Same(items[1], content.Status("rebarx.workbook"));
            Assert.Same(items[2], content.Status("rebarx.source"));
            Assert.Null(content.Status("nope"));
            Assert.Null(content.Status(null));
        }

        [Fact]
        public void A_lookup_tells_item_ids_apart_by_letter_case()
        {
            var content = Content(Items());

            Assert.Null(content.Status("REBARX.ISSUE-COUNT"));
        }

        [Fact]
        public void Two_items_whose_ids_differ_only_in_letter_case_are_both_kept()
        {
            var lower = new StatusItem("rebarx.issue-count", "3 issues");
            var upper = new StatusItem("REBARX.ISSUE-COUNT", "3 issues");
            var content = Content(new[] { lower, upper });

            Assert.Equal(2, content.StatusItems.Count);
            Assert.Same(lower, content.Status("rebarx.issue-count"));
            Assert.Same(upper, content.Status("REBARX.ISSUE-COUNT"));
        }

        [Fact]
        public void An_item_that_opens_a_tab_in_other_letter_case_is_refused()
        {
            var count = new StatusItem("rebarx.issue-count", "3 issues", StatusTone.Warning, "REBARX.ISSUES");

            var error = Assert.Throws<ArgumentException>(() => Content(new[] { count }));

            Assert.Equal("statusItems", error.ParamName);
            Assert.Contains("does not supply", error.Message);
            Assert.Contains("opens the tab 'REBARX.ISSUES'", error.Message);
        }

        [Fact]
        public void An_item_that_opens_a_page_in_other_letter_case_is_refused()
        {
            var workbook = new StatusItem("rebarx.workbook", "Piles", StatusTone.Neutral, null, "REBARX.PILES.INPUTS");

            var error = Assert.Throws<ArgumentException>(() => Content(new[] { workbook }));

            Assert.Equal("statusItems", error.ParamName);
            Assert.Contains("does not supply", error.Message);
            Assert.Contains("opens the page 'REBARX.PILES.INPUTS'", error.Message);
        }

        [Fact]
        public void An_item_that_opens_a_tab_or_a_page_not_supplied_is_refused()
        {
            var tab = new StatusItem("rebarx.issue-count", "3 issues", StatusTone.Warning, "rebarx.nope");
            var page = new StatusItem("rebarx.workbook", "Piles", StatusTone.Neutral, null, "rebarx.nope");

            var tabError = Assert.Throws<ArgumentException>(() => Content(new[] { tab }));
            var pageError = Assert.Throws<ArgumentException>(() => Content(new[] { page }));

            Assert.Contains("does not supply", tabError.Message);
            Assert.Contains("opens the tab 'rebarx.nope'", tabError.Message);
            Assert.Contains("does not supply", pageError.Message);
            Assert.Contains("opens the page 'rebarx.nope'", pageError.Message);
        }

        [Fact]
        public void Two_status_items_with_one_id_are_refused()
        {
            var error = Assert.Throws<ArgumentException>(() => Content(new[]
            {
                new StatusItem("rebarx.issue-count", "3 issues"),
                new StatusItem("rebarx.issue-count", "Another count"),
            }));

            Assert.Equal("statusItems", error.ParamName);
            Assert.Contains("rebarx.issue-count", error.Message);
        }

        [Fact]
        public void A_null_status_item_is_refused()
        {
            var error = Assert.Throws<ArgumentException>(() => Content(new StatusItem[] { null }));

            Assert.Equal("statusItems", error.ParamName);
        }

        [Fact]
        public void A_content_copies_its_status_items()
        {
            var items = new List<StatusItem> { new StatusItem("rebarx.issue-count", "3 issues") };
            var content = Content(items);
            items.Add(new StatusItem("rebarx.source", "Model"));

            Assert.Single(content.StatusItems);
            Assert.Equal("rebarx.issue-count", content.StatusItems[0].Id);
        }

        [Fact]
        public void A_content_with_no_status_items_has_an_empty_list()
        {
            Assert.Empty(Content().StatusItems);
            Assert.Empty(Content(new StatusItem[0]).StatusItems);
        }

        // RebarX's Calculate, as the owner kept it in the status line (#526 issuecomment-7750097586): an item whose
        // action writes the BBS sheet, and whose words follow the page's state.
        [Fact]
        public void An_item_with_an_action_runs_it_when_pressed_and_its_words_follow_the_state()
        {
            int written = 0;
            var calculate = new ButtonAction(() => written++);
            var item = new StatusItem("rebarx.calculate", "Calculate · inputs changed", action: calculate);

            Assert.Same(calculate, item.Action);
            Assert.False(item.Opens);
            Assert.Equal("rebarx.calculate", item.Place.Id);
            Assert.Null(item.Place.Glyph);
            Assert.Equal(ButtonScope.Fixed, item.Place.Scope);
            Assert.Equal(ButtonState.Active, item.Place.State);

            Assert.True(item.Place.Press());
            item.Text = "RebarX BBS written";

            Assert.Equal(1, written);
            Assert.Equal("RebarX BBS written", item.Text);
            Assert.Same(item, Content(new[] { item }).Status("rebarx.calculate"));
        }

        [Fact]
        public void An_item_with_no_action_has_no_place()
        {
            foreach (StatusItem item in Items())
            {
                Assert.Null(item.Action);
                Assert.Null(item.Place);
            }
        }

        [Fact]
        public void An_item_s_action_keeps_a_button_s_rules()
        {
            bool inputsRead = false;
            var calculate = new ButtonAction(() => { }, () => inputsRead, () => "Read the inputs first.",
                confirm: new ConfirmRequest("Write the BBS sheet?", null, "Write"));
            var item = new StatusItem("rebarx.calculate", "Calculate", action: calculate);

            Assert.Equal(ButtonState.Inactive, item.Place.State);
            Assert.Equal("Read the inputs first.", item.Place.ReasonText);
            Assert.False(item.Place.Press());

            inputsRead = true;
            Assert.Equal("Write the BBS sheet?", item.Place.Confirm.Title);
            Assert.Throws<InvalidOperationException>(() => item.Place.Press());
            Assert.True(item.Place.PressConfirmed(calculate));
        }

        [Fact]
        public void An_item_s_background_work_keeps_it_inactive_while_it_runs()
        {
            var done = new System.Threading.Tasks.TaskCompletionSource<bool>();
            var item = new StatusItem("rebarx.calculate", "Calculate",
                action: new ButtonAction((token, progress) => done.Task));

            Assert.True(item.Place.Press());

            Assert.True(item.Place.Running.IsRunning);
            Assert.Equal(ButtonState.Inactive, item.Place.State);
            done.SetResult(true);
            Assert.Equal(ButtonState.Active, item.Place.State);
        }

        [Fact]
        public void An_item_s_place_cannot_be_changed_by_a_product()
        {
            var item = new StatusItem("rebarx.calculate", "Calculate", action: new ButtonAction(() => { }));

            Assert.Throws<InvalidOperationException>(() => item.Place.Put("rebarx.other", null, (ButtonAction)null));
            Assert.Throws<InvalidOperationException>(() => item.Place.Hide());
            Assert.Throws<InvalidOperationException>(() => item.Place.LeaveOut());
        }

        [Theory]
        [InlineData("rebarx.issues", null)]
        [InlineData(null, "rebarx.piles.inputs")]
        public void An_item_that_opens_a_tab_or_a_page_takes_no_action(string tab, string page)
        {
            var error = Assert.Throws<ArgumentException>(() => new StatusItem(
                "rebarx.calculate", "Calculate", opensTab: tab, opensPage: page, action: new ButtonAction(() => { })));

            Assert.Equal("action", error.ParamName);
        }
    }
}
