using System;
using mbi.window.core;
using Xunit;

namespace Window.Core.Tests
{
    /// <summary>
    /// A1's back and forward: fixed buttons that the history draws (milestone 2, part 2). Each is active while the
    /// history can move its way, and inactive while it cannot.
    /// </summary>
    public class NavigationButtonsTests
    {
        [Fact]
        public void Back_and_forward_are_fixed_buttons_with_the_study_s_glyphs()
        {
            var history = new NavigationHistory();

            var back = NavigationButtons.Back(history);
            var forward = NavigationButtons.Forward(history);

            Assert.Equal(ButtonScope.Fixed, back.Scope);
            Assert.Equal("a1.back", back.Id);
            Assert.Equal(NavigationButtons.BackId, back.Id);
            Assert.Equal("chevron-left", back.Glyph);

            Assert.Equal(ButtonScope.Fixed, forward.Scope);
            Assert.Equal("a1.forward", forward.Id);
            Assert.Equal(NavigationButtons.ForwardId, forward.Id);
            Assert.Equal("chevron-right", forward.Glyph);
        }

        [Fact]
        public void Back_and_forward_are_drawn_by_the_history_and_move_it()
        {
            var history = new NavigationHistory();
            var back = NavigationButtons.Back(history);
            var forward = NavigationButtons.Forward(history);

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
            var back = NavigationButtons.Back(history);
            var forward = NavigationButtons.Forward(history);

            Assert.False(back.Press());
            Assert.False(forward.Press());

            Assert.Equal("a", history.Current);
            Assert.False(history.CanGoBack);
            Assert.False(history.CanGoForward);
        }

        [Fact]
        public void Forward_goes_inactive_when_a_visit_drops_the_pages_ahead()
        {
            var history = new NavigationHistory();
            var forward = NavigationButtons.Forward(history);
            history.Visit("a");
            history.Visit("b");
            history.Back();
            Assert.Equal(ButtonState.Active, forward.State);

            history.Visit("c");

            Assert.Equal(ButtonState.Inactive, forward.State);
            Assert.False(forward.Press());
            Assert.Equal("c", history.Current);
        }

        [Fact]
        public void Back_pressed_after_the_history_moved_another_way_reads_the_history_again()
        {
            var history = new NavigationHistory();
            history.Visit("a");
            history.Visit("b");
            var back = NavigationButtons.Back(history);
            Assert.Equal(ButtonState.Active, back.State);

            history.Back();

            Assert.False(back.Press());
            Assert.Equal("a", history.Current);
            Assert.True(history.CanGoForward);
        }

        [Fact]
        public void A_product_cannot_change_back_or_forward()
        {
            var history = new NavigationHistory();

            foreach (var button in new[] { NavigationButtons.Back(history), NavigationButtons.Forward(history) })
            {
                string id = button.Id;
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
    }
}
