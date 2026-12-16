using System;
using System.Linq;
using mbi.window.core;
using Xunit;

namespace Window.Core.Tests
{
    /// <summary>
    /// The open page fills A2's place with its main action, ⋯ More's menu (A2.5) with its other actions, and D2 with its
    /// tab's main button, and E2 shows the product's items (#306, part 6, task 6e2, #495; #348 item 1). A page's other
    /// actions are not in G1 (the owner, 2026-12-16, #526 issuecomment-7750097586).
    /// </summary>
    public class PageOpenerTests
    {
        private static ButtonAction Job(ButtonEmphasis emphasis = ButtonEmphasis.Secondary)
        {
            return new ButtonAction(() => { }, emphasis: emphasis);
        }

        private static PageAction Main(string id, string label)
        {
            return new PageAction(id, label, null, Job(ButtonEmphasis.Primary));
        }

        private static PageAction Other(string id, string label)
        {
            return new PageAction(id, label, null, Job());
        }

        private sealed class Window
        {
            public readonly ButtonPart A2 = new ButtonPart("A2", id => null);
            public readonly ButtonPart G1 = new ButtonPart("G1", id => null);
            public readonly ButtonPart D2 = new ButtonPart("D2", id => null);
            public readonly PageOpener Opener;

            public Window()
            {
                Opener = new PageOpener(A2, D2);
            }

            public ButtonSlot MainPlace
            {
                get { return A2.PlaceOf(A2.Rows.Single(row => row.Code == "A2.2")); }
            }

            public ButtonSlot MorePlace
            {
                get { return A2.PlaceOf(A2.Rows.Single(row => row.Code == "A2.5")); }
            }

            public string[] More
            {
                get { return Opener.MoreActions.Select(action => action.Id).ToArray(); }
            }
        }

        private static readonly PageAction Write = Main("rebarx.write-schedule", "Write schedule");
        private static readonly PageAction Check = Other("rebarx.check", "Check the inputs");
        private static readonly PageAction Export = Other("rebarx.export", "Export the schedule");
        private static readonly PageAction Refresh = Other("rebarx.issues.refresh", "Check again");
        private static readonly PageAction Filter = Main("rebarx.issues.filter", "Filter");

        private static WindowContent Content()
        {
            var schedule = new WindowPage("rebarx.schedule", "Bar schedule",
                actions: new[] { Check, Write, Export }, opensWithTab: "rebarx.issues");
            var inputs = new WindowPage("rebarx.inputs", "Inputs", actions: new[] { Check });
            var issuesPage = new WindowPage("rebarx.issues-page", "Issues", actions: new[] { Filter });
            var piles = new PageElement("rebarx.piles", "Piles", new[] { schedule, inputs, issuesPage });
            var group = new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[] { piles });
            var issues = new SideTab("rebarx.issues", "Issues", new[] { Refresh, Filter });
            var details = new SideTab("rebarx.details", "Details");
            var drawing = new SideTab("rebarx.drawing", "Drawing", inactive: InactiveReason.NotDecided);
            var count = new StatusItem("rebarx.issue-count", "3 issues", StatusTone.Warning, opensTab: "rebarx.issues");
            return new WindowContent(new[] { group }, new[] { issues, details, drawing }, new[] { count });
        }

        [Fact]
        public void Nothing_is_open_at_first()
        {
            var window = new Window();

            Assert.Null(window.Opener.Content);
            Assert.Null(window.Opener.Page);
            Assert.Null(window.Opener.Tab);
            Assert.Empty(window.Opener.StatusItems);
            Assert.Empty(window.Opener.MoreActions);
            Assert.Empty(window.Opener.MorePlaces);
            Assert.Equal(ButtonState.Hidden, window.MorePlace.State);
        }

        [Fact]
        public void Opening_a_page_puts_its_main_action_in_A2_s_place()
        {
            var window = new Window();
            ButtonSlot before = window.MainPlace;

            window.Opener.Open(Content(), "rebarx.schedule");

            Assert.Same(before, window.MainPlace);
            Assert.Equal("rebarx.write-schedule", window.MainPlace.Id);
            Assert.Equal("Write schedule", window.MainPlace.Label);
            Assert.Same(Write.Action, window.MainPlace.Action);
            Assert.Equal(ButtonState.Active, window.MainPlace.State);
            Assert.Null(window.A2["a2.main"]);
        }

        [Fact]
        public void Opening_a_page_puts_its_other_actions_in_More_in_order_and_none_in_G1()
        {
            var window = new Window();
            string[] g1Before = window.G1.Places.Select(place => place.Id).ToArray();

            window.Opener.Open(Content(), "rebarx.schedule");

            Assert.Equal(new[] { "rebarx.check", "rebarx.export" }, window.More);
            Assert.Equal(new[] { "Check the inputs", "Export the schedule" },
                window.Opener.MoreActions.Select(action => action.Label));
            Assert.Same(Check, window.Opener.MoreActions[0]);
            Assert.Equal("a2.more", window.MorePlace.Id);
            Assert.Equal("ellipsis", window.MorePlace.Glyph);
            Assert.NotEqual(ButtonState.Hidden, window.MorePlace.State);
            Assert.Equal(g1Before, window.G1.Places.Select(place => place.Id));
        }

        [Fact]
        public void More_is_drawn_with_the_window_s_action_for_it()
        {
            int opened = 0;
            var a2 = new ButtonPart("A2", id => id == "a2.more" ? new ButtonAction(() => opened++) : null);
            var opener = new PageOpener(a2, new ButtonPart("D2", id => null));
            ButtonSlot more = a2.PlaceOf(a2.Rows.Single(row => row.Code == "A2.5"));

            opener.Open(Content(), "rebarx.schedule");

            Assert.Equal(ButtonState.Active, more.State);
            Assert.True(more.Press());
            Assert.Equal(1, opened);
        }

        [Fact]
        public void More_s_places_carry_each_action_with_its_label_and_press_it()
        {
            int checkedInputs = 0;
            var check = new PageAction("rebarx.check", "Check the inputs", "list-checks", new ButtonAction(() => checkedInputs++));
            var undecided = new PageAction("rebarx.later", "Later", null, null);
            var page = new WindowPage("rebarx.p", "P", actions: new[] { check, undecided });
            var content = new WindowContent(new[] { new PageGroup("rebarx", "RebarX", PageGroupKind.Module,
                new[] { new PageElement("rebarx.e", "E", new[] { page }) }) });
            var window = new Window();

            window.Opener.Open(content, "rebarx.p");

            ButtonSlot[] places = window.Opener.MorePlaces.ToArray();
            Assert.Equal(new[] { "rebarx.check", "rebarx.later" }, places.Select(place => place.Id));
            Assert.Equal(new[] { "Check the inputs", "Later" }, places.Select(place => place.Label));
            Assert.Equal("list-checks", places[0].Glyph);
            Assert.Equal(ButtonScope.Fixed, places[0].Scope);
            Assert.True(places[0].Press());
            Assert.Equal(1, checkedInputs);
            Assert.Equal(ButtonState.Inactive, places[1].State);
            Assert.Equal(InactiveReason.NotDecided, places[1].Reason);

            window.Opener.Close();
            Assert.Empty(window.Opener.MorePlaces);
        }

        [Fact]
        public void An_open_or_a_close_refused_by_More_left_out_changes_nothing()
        {
            // The opener owns A2.5, but the part is public: a place left out from outside refuses Show and Hide, and the
            // refusal comes before any other change (#624's gate).
            var window = new Window();
            WindowContent content = Content();
            window.Opener.Open(content, "rebarx.schedule");
            window.MorePlace.LeaveOut();

            Assert.Throws<InvalidOperationException>(() => window.Opener.Open(content, "rebarx.issues-page"));
            Assert.Equal("rebarx.schedule", window.Opener.Page.Id);
            Assert.Equal("rebarx.write-schedule", window.MainPlace.Id);
            Assert.Equal(new[] { "rebarx.check", "rebarx.export" }, window.More);

            Assert.Throws<InvalidOperationException>(() => window.Opener.Close());
            Assert.Equal("rebarx.schedule", window.Opener.Page.Id);
            Assert.Equal(ButtonState.Active, window.MainPlace.State);
        }

        [Fact]
        public void A_page_with_no_other_actions_hides_More()
        {
            var window = new Window();
            WindowContent content = Content();
            window.Opener.Open(content, "rebarx.schedule");

            window.Opener.Open(content, "rebarx.issues-page");

            Assert.Empty(window.Opener.MoreActions);
            Assert.Equal(ButtonState.Hidden, window.MorePlace.State);
        }

        [Fact]
        public void Opening_a_page_shows_its_tab_with_the_main_button_in_D2()
        {
            var window = new Window();

            window.Opener.Open(Content(), "rebarx.schedule");

            Assert.Equal("rebarx.issues", window.Opener.Tab.Id);
            ButtonSlot[] own = window.D2.Places.Where(place => place.Label != null).ToArray();
            Assert.Equal(new[] { "rebarx.issues.filter" }, own.Select(place => place.Id));
            Assert.Equal(new[] { "rebarx.issues.refresh" }, window.Opener.Tab.OtherButtons.Select(button => button.Id));
        }

        [Fact]
        public void Opening_a_page_shows_the_product_s_status_items()
        {
            var window = new Window();
            WindowContent content = Content();

            window.Opener.Open(content, "rebarx.schedule");

            Assert.Same(content, window.Opener.Content);
            Assert.Equal("rebarx.schedule", window.Opener.Page.Id);
            Assert.Same(content.StatusItems, window.Opener.StatusItems);
        }

        [Fact]
        public void E2_shows_exactly_the_open_page_s_status_items_and_none_while_no_page_is_open()
        {
            // E2.2 is the row for a product's own items, and PageOpener.StatusItems is its one source: AddOwn never fills
            // it (#413 item 36).
            var window = new Window();
            var e2 = new ButtonPart("E2", id => null);
            WindowContent content = Content();
            Assert.True(e2.TakesOwn);
            Assert.Contains(e2.Rows, row => row.Code == "E2.2" && row.Own);
            Assert.Empty(window.Opener.StatusItems);

            window.Opener.Open(content, "rebarx.schedule");
            Assert.Equal(new[] { "rebarx.issue-count" }, window.Opener.StatusItems.Select(item => item.Id));
            Assert.Same(content.StatusItems, window.Opener.StatusItems);

            window.Opener.Close();
            Assert.Empty(window.Opener.StatusItems);
            Assert.Empty(e2.Places);
        }

        [Fact]
        public void Opening_another_page_replaces_the_places()
        {
            var window = new Window();
            WindowContent content = Content();
            ButtonSlot before = window.MainPlace;
            window.Opener.Open(content, "rebarx.schedule");

            window.Opener.Open(content, "rebarx.inputs");

            Assert.Same(before, window.MainPlace);
            Assert.Equal(ButtonState.LeftOut, window.MainPlace.State);
            Assert.Equal(new[] { "rebarx.check" }, window.More);
            Assert.NotEqual(ButtonState.Hidden, window.MorePlace.State);
            Assert.Null(window.Opener.Tab);
            Assert.DoesNotContain(window.D2.Places, place => place.Label != null);
        }

        [Fact]
        public void A_page_with_a_main_action_after_one_without_takes_A2_s_place_again()
        {
            var window = new Window();
            WindowContent content = Content();
            window.Opener.Open(content, "rebarx.inputs");

            window.Opener.Open(content, "rebarx.schedule");

            Assert.Equal(ButtonState.Active, window.MainPlace.State);
            Assert.Equal("rebarx.write-schedule", window.MainPlace.Id);
        }

        [Fact]
        public void ShowTab_switches_D2_to_another_tab()
        {
            var window = new Window();
            window.Opener.Open(Content(), "rebarx.schedule");

            window.Opener.ShowTab("rebarx.details");

            Assert.Equal("rebarx.details", window.Opener.Tab.Id);
            Assert.DoesNotContain(window.D2.Places, place => place.Label != null);
            Assert.Equal("rebarx.write-schedule", window.MainPlace.Id);
        }

        [Fact]
        public void ShowTab_null_shows_no_tab()
        {
            var window = new Window();
            window.Opener.Open(Content(), "rebarx.schedule");

            window.Opener.ShowTab(null);

            Assert.Null(window.Opener.Tab);
            Assert.DoesNotContain(window.D2.Places, place => place.Label != null);
        }

        [Fact]
        public void An_inactive_tab_is_shown_as_any_other()
        {
            var window = new Window();
            window.Opener.Open(Content(), "rebarx.schedule");

            window.Opener.ShowTab("rebarx.drawing");

            Assert.False(window.Opener.Tab.IsActive);
        }

        [Fact]
        public void A_status_item_opens_the_tab_it_names()
        {
            var window = new Window();
            window.Opener.Open(Content(), "rebarx.inputs");

            window.Opener.ShowTab(window.Opener.StatusItems[0].OpensTab);

            Assert.Equal("rebarx.issues", window.Opener.Tab.Id);
        }

        [Fact]
        public void ShowTab_with_no_page_open_is_refused()
        {
            var window = new Window();

            Assert.Throws<InvalidOperationException>(() => window.Opener.ShowTab("rebarx.issues"));
        }

        [Fact]
        public void An_unknown_tab_is_refused_and_leaves_D2()
        {
            var window = new Window();
            window.Opener.Open(Content(), "rebarx.schedule");

            var error = Assert.Throws<ArgumentException>(() => window.Opener.ShowTab("REBARX.ISSUES"));

            Assert.Equal("tabId", error.ParamName);
            Assert.Equal("rebarx.issues", window.Opener.Tab.Id);
            Assert.Contains(window.D2.Places, place => place.Id == "rebarx.issues.filter");
        }

        [Fact]
        public void An_unknown_page_is_refused_and_leaves_the_window_as_it_was()
        {
            var window = new Window();
            WindowContent content = Content();
            window.Opener.Open(content, "rebarx.schedule");

            Assert.Equal("pageId", Assert.Throws<ArgumentException>(
                () => window.Opener.Open(content, "rebarx.missing")).ParamName);
            Assert.Throws<ArgumentException>(() => window.Opener.Open(content, null));
            Assert.Throws<ArgumentNullException>(() => window.Opener.Open(null, "rebarx.schedule"));

            AssertAsOpened(window, content);
        }

        // The window as Content() opens rebarx.schedule: every part of the opener's state, so a refused open or tab
        // that changed any of it fails (#497, the gate's tests verdict).
        private static void AssertAsOpened(Window window, WindowContent content)
        {
            Assert.Same(content, window.Opener.Content);
            Assert.Equal("rebarx.schedule", window.Opener.Page.Id);
            Assert.Same(content.StatusItems, window.Opener.StatusItems);
            Assert.Equal("rebarx.write-schedule", window.MainPlace.Id);
            Assert.Equal(ButtonState.Active, window.MainPlace.State);
            Assert.Equal(new[] { "rebarx.check", "rebarx.export" }, window.More);
            Assert.NotEqual(ButtonState.Hidden, window.MorePlace.State);
            Assert.Equal("rebarx.issues", window.Opener.Tab.Id);
            Assert.Equal(new[] { "rebarx.issues.filter" },
                window.D2.Places.Where(place => place.Label != null).Select(place => place.Id));
        }

        [Fact]
        public void An_open_whose_action_a_product_s_put_already_holds_is_refused_before_any_change()
        {
            var window = new Window();
            WindowContent content = Content();
            window.Opener.Open(content, "rebarx.schedule");
            window.A2["a2.share"].Put("rebarx.clash", null, (ButtonAction)null);
            var clash = new WindowPage("rebarx.clash-page", "Clash",
                actions: new[] { Main("rebarx.clash", "Clash"), Other("rebarx.other", "Other") });
            var piles = new PageElement("rebarx.piles", "Piles", new[] { content.Page("rebarx.schedule"), clash });
            var clashing = new WindowContent(
                new[] { new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[] { piles }) },
                content.Tabs, content.StatusItems);

            var error = Assert.Throws<ArgumentException>(() => window.Opener.Open(clashing, "rebarx.clash-page"));

            Assert.Equal("pageId", error.ParamName);
            AssertAsOpened(window, content);
        }

        [Fact]
        public void A_tab_whose_main_button_a_product_s_put_already_holds_is_refused_before_any_change()
        {
            var window = new Window();
            var other = new SideTab("rebarx.other", "Other", new[] { Main("rebarx.clash", "Clash") });
            WindowContent content = Content();
            var withOther = new WindowContent(content.Groups,
                content.Tabs.Concat(new[] { other }), content.StatusItems);
            window.Opener.Open(withOther, "rebarx.schedule");
            window.D2["d2.title"].Put("rebarx.clash", null, (ButtonAction)null);

            var error = Assert.Throws<ArgumentException>(() => window.Opener.ShowTab("rebarx.other"));

            Assert.Equal("tabId", error.ParamName);
            Assert.Equal("rebarx.issues", window.Opener.Tab.Id);
            Assert.Equal(new[] { "rebarx.issues.filter" },
                window.D2.Places.Where(place => place.Label != null).Select(place => place.Id));
        }

        [Fact]
        public void Close_empties_the_places_and_the_state()
        {
            var window = new Window();
            window.Opener.Open(Content(), "rebarx.schedule");

            window.Opener.Close();

            Assert.Equal(ButtonState.LeftOut, window.MainPlace.State);
            Assert.Equal(ButtonState.Hidden, window.MorePlace.State);
            Assert.Empty(window.Opener.MoreActions);
            Assert.DoesNotContain(window.D2.Places, place => place.Label != null);
            Assert.Null(window.Opener.Content);
            Assert.Null(window.Opener.Page);
            Assert.Null(window.Opener.Tab);
            Assert.Empty(window.Opener.StatusItems);
        }

        [Fact]
        public void Opening_after_close_fills_the_places_again()
        {
            var window = new Window();
            WindowContent content = Content();
            window.Opener.Open(content, "rebarx.schedule");
            window.Opener.Close();

            window.Opener.Open(content, "rebarx.schedule");

            Assert.Equal(ButtonState.Active, window.MainPlace.State);
            Assert.Equal(new[] { "rebarx.check", "rebarx.export" }, window.More);
            Assert.NotEqual(ButtonState.Hidden, window.MorePlace.State);
        }

        [Fact]
        public void The_window_s_own_places_are_left_as_they_were()
        {
            var window = new Window();
            string[] g1Before = window.G1.Places.Select(place => place.Id).ToArray();

            window.Opener.Open(Content(), "rebarx.schedule");
            window.Opener.Close();

            Assert.Equal(g1Before, window.G1.Places.Select(place => place.Id));
            Assert.NotNull(window.A2["a2.title"]);
            Assert.NotNull(window.D2["d2.title"]);
        }

        [Fact]
        public void A_wrong_or_null_part_is_refused()
        {
            var a2 = new ButtonPart("A2", id => null);
            var g1 = new ButtonPart("G1", id => null);
            var d2 = new ButtonPart("D2", id => null);

            Assert.Equal("a2", Assert.Throws<ArgumentNullException>(() => new PageOpener(null, d2)).ParamName);
            Assert.Equal("d2", Assert.Throws<ArgumentNullException>(() => new PageOpener(a2, null)).ParamName);
            Assert.Equal("a2", Assert.Throws<ArgumentException>(() => new PageOpener(g1, d2)).ParamName);
            Assert.Equal("d2", Assert.Throws<ArgumentException>(() => new PageOpener(a2, g1)).ParamName);
        }
    }
}
