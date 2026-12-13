using System;
using System.Linq;
using mbi.window.core;
using Xunit;

namespace Window.Core.Tests
{
    /// <summary>
    /// A1's back and forward: fixed buttons that the history draws (milestone 2, part 2). Each is active while the
    /// history can move its way, and inactive while it cannot. Since part 5b they are rows A1.3 and A1.4 of the window's
    /// list (<see cref="WindowButtons"/>): the list holds their place, their scope and their glyph, and the window builds
    /// A1 from it, giving each the action the history draws.
    /// </summary>
    public class NavigationButtonsTests
    {
        // A1 as the window builds it, with its history.
        private static ButtonPart A1(NavigationHistory history)
        {
            return new ButtonPart("A1", row => row.Id == NavigationButtons.BackId ? NavigationButtons.Back(history)
                                             : row.Id == NavigationButtons.ForwardId ? NavigationButtons.Forward(history) : null);
        }

        [Fact]
        public void Back_and_forward_are_A1_s_rows_3_and_4_fixed_with_the_study_s_glyphs()
        {
            ButtonPart a1 = A1(new NavigationHistory());
            ButtonSlot back = a1[NavigationButtons.BackId];
            ButtonSlot forward = a1[NavigationButtons.ForwardId];

            Assert.Equal(new[] { "a1.menu", "a1.sidebar-toggle", NavigationButtons.BackId, NavigationButtons.ForwardId, "a1.mode-switch" },
                a1.Places.Select(place => place.Id));
            Assert.Equal(ButtonScope.Fixed, back.Scope);
            Assert.Equal("a1.back", back.Id);
            Assert.Equal("chevron-left", back.Glyph);
            Assert.Equal(ButtonScope.Fixed, forward.Scope);
            Assert.Equal("a1.forward", forward.Id);
            Assert.Equal("chevron-right", forward.Glyph);
        }

        [Fact]
        public void Back_and_forward_are_drawn_by_the_history_and_move_it()
        {
            var history = new NavigationHistory();
            var back = A1(history)[NavigationButtons.BackId];
            var forward = A1(history)[NavigationButtons.ForwardId];

            Assert.Equal(ButtonState.Inactive, back.State);
            Assert.Equal(ButtonState.Inactive, forward.State);

            history.Visit("a");
            history.Visit("b");
            history.Visit("c");

            Assert.Equal(ButtonState.Active, back.State);
            Assert.Equal(ButtonState.Inactive, forward.State);

            Assert.True(back.Press());
            Assert.Equal("b", history.Current);
            Assert.Equal(ButtonState.Active, back.State);
            Assert.Equal(ButtonState.Active, forward.State);

            Assert.True(back.Press());
            Assert.Equal("a", history.Current);
            Assert.Equal(ButtonState.Inactive, back.State);
            Assert.Equal(ButtonState.Active, forward.State);

            Assert.True(forward.Press());
            Assert.Equal("b", history.Current);
            Assert.True(forward.Press());
            Assert.Equal("c", history.Current);
            Assert.Equal(ButtonState.Active, back.State);
            Assert.Equal(ButtonState.Inactive, forward.State);
        }

        [Fact]
        public void Pressing_back_or_forward_where_the_history_cannot_move_does_nothing()
        {
            var history = new NavigationHistory();
            history.Visit("a");
            var a1 = A1(history);

            Assert.False(a1[NavigationButtons.BackId].Press());
            Assert.False(a1[NavigationButtons.ForwardId].Press());

            Assert.Equal("a", history.Current);
            Assert.False(history.CanGoBack);
            Assert.False(history.CanGoForward);
        }

        [Fact]
        public void Forward_goes_inactive_when_a_visit_drops_the_pages_ahead()
        {
            var history = new NavigationHistory();
            var a1 = A1(history);
            history.Visit("a");
            history.Visit("b");
            history.Back();
            Assert.Equal(ButtonState.Active, a1[NavigationButtons.ForwardId].State);

            history.Visit("c");

            Assert.Equal(ButtonState.Inactive, a1[NavigationButtons.ForwardId].State);
            Assert.False(a1[NavigationButtons.ForwardId].Press());
            Assert.Equal("c", history.Current);
        }

        [Fact]
        public void Back_pressed_after_the_history_moved_another_way_reads_the_history_again()
        {
            var history = new NavigationHistory();
            history.Visit("a");
            history.Visit("b");
            var a1 = A1(history);
            Assert.Equal(ButtonState.Active, a1[NavigationButtons.BackId].State);

            history.Back();

            Assert.False(a1[NavigationButtons.BackId].Press());
            Assert.Equal("a", history.Current);
            Assert.True(history.CanGoForward);
        }

        [Fact]
        public void A_product_cannot_change_back_or_forward()
        {
            var a1 = A1(new NavigationHistory());

            foreach (string id in new[] { NavigationButtons.BackId, NavigationButtons.ForwardId })
            {
                ButtonSlot button = a1[id];

                Assert.Throws<InvalidOperationException>(() => button.Put("rebarx.codes", "book-open", () => { }));
                Assert.Throws<InvalidOperationException>(() => button.Hide());
                Assert.Throws<InvalidOperationException>(() => button.Show());
                Assert.Throws<InvalidOperationException>(() => button.LeaveOut());
                Assert.Equal(id, button.Id);
                Assert.Equal(ButtonState.Inactive, button.State);
            }
        }

        [Fact]
        public void A_missing_history_is_refused()
        {
            Assert.Equal("history", Assert.Throws<ArgumentNullException>(() => NavigationButtons.Back(null)).ParamName);
            Assert.Equal("history", Assert.Throws<ArgumentNullException>(() => NavigationButtons.Forward(null)).ParamName);
        }

        [Fact]
        public void Each_history_has_its_own_actions()
        {
            var first = new NavigationHistory();
            var second = new NavigationHistory();

            Assert.NotSame(NavigationButtons.Back(first), NavigationButtons.Back(second));
            Assert.NotSame(NavigationButtons.Back(first), NavigationButtons.Forward(first));
        }

        [Fact]
        public void A1_holds_the_places_of_back_and_forward_before_the_window_gives_a_history()
        {
            var a1 = new ButtonPart("A1", row => null);

            foreach (string id in new[] { NavigationButtons.BackId, NavigationButtons.ForwardId })
            {
                Assert.Null(a1[id].Action);
                Assert.Equal(ButtonState.Inactive, a1[id].State);
                Assert.Equal(InactiveReason.NotDecided, a1[id].Reason);
                Assert.False(a1[id].Press());
            }
        }
    }
}
