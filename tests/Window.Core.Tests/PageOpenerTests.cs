using System;
using System.Linq;
using mbi.window.core;
using Xunit;

namespace Window.Core.Tests
{
    /// <summary>
    /// The open page fills A2's place with its main action, G1 with its other actions, and D2 with its tab's main button,
    /// and E2 shows the product's items (#306, part 6, task 6e2, #495; #348 item 1).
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
                Opener = new PageOpener(A2, G1, D2);
            }

            public ButtonSlot MainPlace
            {
                get { return A2.PlaceOf(A2.Rows.Single(row => row.Code == "A2.2")); }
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
            var piles = new PageElement("rebarx.piles", "Piles", new[] { schedule, inputs });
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
        public void Opening_a_page_puts_its_other_actions_in_G1_in_order()
        {
            var window = new Window();

            window.Opener.Open(Content(), "rebarx.schedule");

            ButtonSlot[] own = window.G1.Places.Where(place => place.Label != null).ToArray();
            Assert.Equal(new[] { "rebarx.check", "rebarx.export" }, own.Select(place => place.Id));
            Assert.Equal(new[] { "Check the inputs", "Export the schedule" }, own.Select(place => place.Label));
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
        public void Opening_another_page_replaces_the_places()
        {
            var window = new Window();
            WindowContent content = Content();
            ButtonSlot before = window.MainPlace;
            window.Opener.Open(content, "rebarx.schedule");

            window.Opener.Open(content, "rebarx.inputs");

            Assert.Same(before, window.MainPlace);
            Assert.Equal(ButtonState.LeftOut, window.MainPlace.State);
            Assert.Equal(new[] { "rebarx.check" },
                window.G1.Places.Where(place => place.Label != null).Select(place => place.Id));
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
            Assert.Equal(new[] { "rebarx.check", "rebarx.export" },
                window.G1.Places.Where(place => place.Label != null).Select(place => place.Id));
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
            window.G1["g1.share"].Put("rebarx.clash", null, (ButtonAction)null);
            var clash = new WindowPage("rebarx.clash-page", "Clash",
                actions: new[] { Main("rebarx.other-main", "Other"), Other("rebarx.clash", "Clash") });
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
            Assert.DoesNotContain(window.G1.Places, place => place.Label != null);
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
            Assert.Equal(2, window.G1.Places.Count(place => place.Label != null));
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

            Assert.Equal("a2", Assert.Throws<ArgumentNullException>(() => new PageOpener(null, g1, d2)).ParamName);
            Assert.Equal("g1", Assert.Throws<ArgumentNullException>(() => new PageOpener(a2, null, d2)).ParamName);
            Assert.Equal("d2", Assert.Throws<ArgumentNullException>(() => new PageOpener(a2, g1, null)).ParamName);
            Assert.Equal("a2", Assert.Throws<ArgumentException>(() => new PageOpener(g1, g1, d2)).ParamName);
            Assert.Equal("g1", Assert.Throws<ArgumentException>(() => new PageOpener(a2, d2, d2)).ParamName);
            Assert.Equal("d2", Assert.Throws<ArgumentException>(() => new PageOpener(a2, g1, g1)).ParamName);
        }
    }
}
