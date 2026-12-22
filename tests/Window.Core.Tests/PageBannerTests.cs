using System;
using System.Collections.Generic;
using mbi.window.core;
using Xunit;

namespace Window.Core.Tests
{
    /// <summary>
    /// A page's banners, and its empty and loading states, as the window core's data (#306, part 6c2): what a banner
    /// keeps and refuses, and how a page shows and closes its banners. A banner's buttons are a page's actions
    /// (PageAction): a banner takes one or two of them.
    /// </summary>
    public class PageBannerTests
    {
        // A text that is null, empty or only white space, and the exception it causes. A tab comes by its code point.
        public static IEnumerable<object[]> NullAndBlankTexts()
        {
            yield return new object[] { null, typeof(ArgumentNullException) };
            yield return new object[] { "", typeof(ArgumentException) };
            yield return new object[] { " ", typeof(ArgumentException) };
            yield return new object[] { new string((char)0x09, 1), typeof(ArgumentException) };
        }

        // The job of a banner's button.
        private static ButtonAction Job()
        {
            return new ButtonAction(() => { });
        }

        // A banner that only tells something, with no button.
        private static PageBanner Banner(string id, string text)
        {
            return new PageBanner(id, text);
        }

        [Fact]
        public void A_banner_keeps_what_it_was_given()
        {
            var retry = new PageAction("rebarx.retry", "Try again", "pencil", Job());
            var log = new PageAction("rebarx.show-log", "Show the log", null, Job());

            var banner = new PageBanner(
                "area.failed", "The area failed.", BannerKind.StopsWork, new[] { retry, log });

            Assert.Equal("area.failed", banner.Id);
            Assert.Equal("The area failed.", banner.Text);
            Assert.Equal(BannerKind.StopsWork, banner.Kind);
            Assert.Equal(new[] { retry, log }, banner.Actions);
            Assert.Equal(BannerKind.Info, Banner("piles.read-only", "This page is read-only.").Kind);
        }

        [Theory]
        [MemberData(nameof(NullAndBlankTexts))]
        public void A_banner_refuses_a_null_or_blank_id_or_text(string text, Type exception)
        {
            var idError = (ArgumentException)Assert.Throws(
                exception, () => new PageBanner(text, "The host is busy."));
            Assert.Equal("id", idError.ParamName);

            var textError = (ArgumentException)Assert.Throws(
                exception, () => new PageBanner("host.busy", text));
            Assert.Equal("text", textError.ParamName);
        }

        [Fact]
        public void A_banner_refuses_an_undefined_kind()
        {
            var error = Assert.Throws<ArgumentOutOfRangeException>(
                () => new PageBanner("area.failed", "The area failed.", (BannerKind)9));

            Assert.Equal("kind", error.ParamName);
        }

        [Fact]
        public void A_banner_refuses_a_null_action()
        {
            var error = Assert.Throws<ArgumentException>(
                () => new PageBanner("area.failed", "The area failed.", actions: new PageAction[] { null }));

            Assert.Equal("actions", error.ParamName);
        }

        [Fact]
        public void A_banner_refuses_two_actions_with_one_id()
        {
            var actions = new[]
            {
                new PageAction("rebarx.retry", "Try again", null, Job()),
                new PageAction("rebarx.retry", "Try again later", null, Job()),
            };

            var error = Assert.Throws<ArgumentException>(
                () => new PageBanner("area.failed", "The area failed.", actions: actions));

            Assert.Equal("actions", error.ParamName);
            Assert.Contains("rebarx.retry", error.Message);
        }

        [Fact]
        public void A_banner_refuses_a_third_action()
        {
            var actions = new[]
            {
                new PageAction("rebarx.retry", "Try again", null, Job()),
                new PageAction("rebarx.show-log", "Show the log", null, Job()),
                new PageAction("rebarx.dismiss", "Dismiss", null, Job()),
            };

            var error = Assert.Throws<ArgumentException>(
                () => new PageBanner("area.failed", "The area failed.", actions: actions));

            Assert.Equal("actions", error.ParamName);
            Assert.Contains("one or two actions", error.Message);
        }

        [Fact]
        public void A_banner_copies_its_actions()
        {
            var retry = new PageAction("rebarx.retry", "Try again", null, Job());
            var actions = new List<PageAction> { retry };
            var banner = new PageBanner("area.failed", "The area failed.", BannerKind.StopsWork, actions);

            actions.Add(new PageAction("rebarx.show-log", "Show the log", null, Job()));

            Assert.Equal(new[] { retry }, banner.Actions);
        }

        [Fact]
        public void A_banner_with_no_actions_has_an_empty_list()
        {
            Assert.Empty(Banner("piles.read-only", "This page is read-only.").Actions);
            Assert.Empty(
                new PageBanner("piles.read-only", "This page is read-only.", actions: new PageAction[0]).Actions);
        }

        [Fact]
        public void A_banner_keeps_two_actions_whose_ids_differ_only_in_letter_case()
        {
            var lower = new PageAction("rebarx.retry", "Try again", null, Job());
            var upper = new PageAction("rebarx.RETRY", "Try again later", null, Job());

            var banner = new PageBanner("area.failed", "The area failed.", actions: new[] { lower, upper });

            Assert.Equal(new[] { lower, upper }, banner.Actions);
        }

        [Fact]
        public void A_page_starts_with_content_and_no_banners()
        {
            var page = new WindowPage("rebarx.piles", "Piles");

            Assert.Equal(PageState.Content, page.State);
            Assert.Empty(page.Banners);
            Assert.Null(page.EmptyText);
        }

        [Fact]
        public void A_page_keeps_its_empty_words()
        {
            var page = new WindowPage("rebarx.piles", "Piles", emptyText: "Choose a pile group to see its piles.");

            Assert.Equal("Choose a pile group to see its piles.", page.EmptyText);
        }

        [Fact]
        public void A_page_keeps_its_empty_detail()
        {
            var page = new WindowPage("rebarx.piles", "Piles", emptyText: "No RebarX element in this workbook",
                emptyDetail: "Choose an element to create its tables.");
            var none = new WindowPage("rebarx.piles", "Piles", emptyText: "No RebarX element in this workbook");

            Assert.Equal("Choose an element to create its tables.", page.EmptyDetail);
            Assert.Null(none.EmptyDetail);
        }

        [Theory]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData("\t")]
        public void A_page_refuses_a_blank_empty_detail(string emptyDetail)
        {
            var error = Assert.Throws<ArgumentException>(
                () => new WindowPage("rebarx.piles", "Piles", emptyText: "No RebarX element", emptyDetail: emptyDetail));

            Assert.Equal("emptyDetail", error.ParamName);
            Assert.StartsWith("A page's empty detail is null, or words that are not empty.", error.Message);
        }

        [Fact]
        public void A_page_refuses_an_empty_detail_without_empty_words()
        {
            var error = Assert.Throws<ArgumentException>(
                () => new WindowPage("rebarx.piles", "Piles", emptyDetail: "Choose an element to create its tables."));

            Assert.Equal("emptyDetail", error.ParamName);
            Assert.StartsWith("A page's empty detail goes under its empty words", error.Message);
        }

        [Theory]
        [InlineData("")]
        [InlineData("  ")]
        public void A_page_refuses_blank_empty_words(string emptyText)
        {
            var error = Assert.Throws<ArgumentException>(
                () => new WindowPage("rebarx.piles", "Piles", emptyText: emptyText));

            Assert.Equal("emptyText", error.ParamName);
            Assert.StartsWith("A page's empty words", error.Message);
        }

        [Fact]
        public void A_page_keeps_its_empty_action()
        {
            var create = new PageAction("rebarx.create-tables", "Create the input tables", null, null);

            var page = new WindowPage("rebarx.piles", "Piles", emptyAction: create);

            Assert.Same(create, page.EmptyAction);
            Assert.Null(new WindowPage("rebarx.piles", "Piles").EmptyAction);
        }

        [Fact]
        public void A_page_s_empty_action_may_be_one_of_its_actions()
        {
            var create = new PageAction("rebarx.create-tables", "Create the input tables", null, Job());
            var page = new WindowPage("rebarx.piles", "Piles", actions: new[] { create }, emptyAction: create);

            Assert.Same(create, page.EmptyAction);
        }

        // A page's banners and its empty state run their actions at once; only A2 and ⋯ More's actions are asked first,
        // by the window's confirm (W-S6 part 3, #903).
        private static PageAction AsksFirst(string id)
        {
            return new PageAction(id, "Overwrite the schedule", null, new ButtonAction(() => { }, confirm: new ConfirmRequest("Overwrite the schedule?", null, "Overwrite")));
        }

        [Fact]
        public void A_banner_refuses_an_action_that_asks_first()
        {
            var retry = new PageAction("rebarx.retry", "Try again", null, Job());

            var error = Assert.Throws<ArgumentException>(
                () => new PageBanner("area.failed", "The area failed.", BannerKind.StopsWork, new[] { retry, AsksFirst("rebarx.overwrite") }));

            Assert.Equal("actions", error.ParamName);
            Assert.StartsWith("A banner runs its actions at once, and 'rebarx.overwrite' asks first", error.Message);
        }

        [Fact]
        public void A_banner_keeps_an_action_whose_use_is_not_decided()
        {
            var later = new PageAction("rebarx.later", "Later", null, null);

            var banner = new PageBanner("area.failed", "The area failed.", BannerKind.Warning, new[] { later });

            Assert.Same(later, banner.Actions[0]);
        }

        [Fact]
        public void A_page_refuses_an_empty_action_that_asks_first()
        {
            var error = Assert.Throws<ArgumentException>(
                () => new WindowPage("rebarx.piles", "Piles", emptyAction: AsksFirst("rebarx.overwrite")));

            Assert.Equal("emptyAction", error.ParamName);
            Assert.StartsWith("A page's empty state runs its actions at once, and 'rebarx.overwrite' asks first", error.Message);
        }

        [Fact]
        public void A_page_keeps_an_action_that_asks_first_in_its_own_actions()
        {
            PageAction overwrite = AsksFirst("rebarx.overwrite");

            var page = new WindowPage("rebarx.piles", "Piles", actions: new[] { overwrite });

            Assert.Equal(new[] { overwrite }, page.OtherActions);
        }

        [Fact]
        public void A_page_refuses_an_empty_action_with_another_action_s_id()
        {
            var write = new PageAction("rebarx.write", "Write", null, Job());
            var other = new PageAction("rebarx.write", "Write again", null, Job());

            var error = Assert.Throws<ArgumentException>(
                () => new WindowPage("rebarx.piles", "Piles", actions: new[] { write }, emptyAction: other));

            Assert.Equal("emptyAction", error.ParamName);
            Assert.StartsWith("The empty state's action 'rebarx.write'", error.Message);
        }

        [Fact]
        public void A_page_tells_its_empty_action_s_id_apart_by_letter_case()
        {
            var lower = new PageAction("rebarx.write", "Write", null, Job());
            var upper = new PageAction("REBARX.WRITE", "Write again", null, Job());
            var page = new WindowPage("rebarx.piles", "Piles", actions: new[] { lower }, emptyAction: upper);

            Assert.Same(upper, page.EmptyAction);
        }

        [Fact]
        public void A_page_s_state_changes_and_refuses_an_undefined_one()
        {
            var page = new WindowPage("rebarx.piles", "Piles");

            page.State = PageState.Empty;
            Assert.Equal(PageState.Empty, page.State);
            page.State = PageState.Loading;
            Assert.Equal(PageState.Loading, page.State);

            var error = Assert.Throws<ArgumentOutOfRangeException>(() => { page.State = (PageState)9; });

            Assert.Equal("value", error.ParamName);
            Assert.Equal(PageState.Loading, page.State);
        }

        [Fact]
        public void Showing_banners_keeps_their_order()
        {
            var readOnly = Banner("piles.read-only", "This page is read-only.");
            var busy = new PageBanner(
                "host.busy", "The host is busy. Wait for it, then try again.", BannerKind.StopsWork);
            var page = new WindowPage("rebarx.piles", "Piles");

            page.Show(busy);
            page.Show(readOnly);

            Assert.Equal(new[] { busy, readOnly }, page.Banners);
        }

        [Fact]
        public void Showing_a_banner_again_takes_its_place()
        {
            var page = new WindowPage("rebarx.piles", "Piles");
            page.Show(Banner("piles.read-only", "This page is read-only."));
            page.Show(Banner("host.busy", "The host is busy."));
            page.Show(new PageBanner("piles.issues", "3 issues need a look.", BannerKind.Warning));

            page.Show(Banner("host.busy", "The host is still busy. Wait for it, then try again."));

            Assert.Equal(3, page.Banners.Count);
            Assert.Equal("piles.read-only", page.Banners[0].Id);
            Assert.Equal("host.busy", page.Banners[1].Id);
            Assert.Equal("The host is still busy. Wait for it, then try again.", page.Banners[1].Text);
            Assert.Equal("piles.issues", page.Banners[2].Id);
        }

        [Fact]
        public void Closing_a_banner_removes_it_and_says_so()
        {
            var readOnly = Banner("piles.read-only", "This page is read-only.");
            var page = new WindowPage("rebarx.piles", "Piles");
            page.Show(readOnly);
            page.Show(Banner("host.busy", "The host is busy."));

            Assert.True(page.Close("host.busy"));
            Assert.Equal(new[] { readOnly }, page.Banners);
            Assert.False(page.Close("host.busy"));
            Assert.Equal(new[] { readOnly }, page.Banners);
        }

        [Fact]
        public void Closing_an_unknown_or_null_id_returns_false()
        {
            var busy = Banner("host.busy", "The host is busy.");
            var page = new WindowPage("rebarx.piles", "Piles");
            page.Show(busy);

            Assert.False(page.Close("area.failed"));
            Assert.False(page.Close(null));
            Assert.Equal(new[] { busy }, page.Banners);
            Assert.False(new WindowPage("rebarx.piles", "Piles").Close("host.busy"));
        }

        [Fact]
        public void Showing_null_is_refused()
        {
            var page = new WindowPage("rebarx.piles", "Piles");

            Assert.Throws<ArgumentNullException>(() => page.Show(null));
            Assert.Empty(page.Banners);
        }

        [Fact]
        public void A_banner_list_read_before_a_change_does_not_change_under_its_reader()
        {
            var readOnly = Banner("piles.read-only", "This page is read-only.");
            var busy = Banner("host.busy", "The host is busy.");
            var page = new WindowPage("rebarx.piles", "Piles");
            page.Show(readOnly);
            page.Show(busy);
            IReadOnlyList<PageBanner> read = page.Banners;

            var issues = Banner("piles.issues", "3 issues need a look.");
            page.Show(issues);
            page.Close("piles.read-only");

            Assert.Equal(2, read.Count);
            Assert.Equal(new[] { readOnly, busy }, read);
            Assert.Equal(new[] { busy, issues }, page.Banners);
        }

        [Fact]
        public void The_banner_list_cannot_be_changed_from_outside()
        {
            var readOnly = Banner("piles.read-only", "This page is read-only.");
            var page = new WindowPage("rebarx.piles", "Piles");
            page.Show(readOnly);

            Assert.Throws<NotSupportedException>(
                () => { ((IList<PageBanner>)page.Banners)[0] = Banner("host.busy", "The host is busy."); });

            Assert.Equal(new[] { readOnly }, page.Banners);
        }

        [Fact]
        public void Banner_ids_are_told_apart_by_letter_case()
        {
            var lower = Banner("x.busy", "The host is busy.");
            var upper = Banner("X.BUSY", "The host is busy again.");
            var page = new WindowPage("rebarx.piles", "Piles");

            page.Show(lower);
            page.Show(upper);

            Assert.Equal(new[] { lower, upper }, page.Banners);
            Assert.False(page.Close("X.Busy"));
            Assert.Equal(new[] { lower, upper }, page.Banners);

            page.Show(Banner("x.busy", "The host is still busy."));

            Assert.Equal("The host is still busy.", page.Banners[0].Text);
            Assert.Same(upper, page.Banners[1]);
        }
    }
}
