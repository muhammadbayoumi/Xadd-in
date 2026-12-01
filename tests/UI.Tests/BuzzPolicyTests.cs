using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// The dialog buzz decision. It lived inline in FluentDialog — a WinForms Form that compiles into no
    /// test project — and shipped one case wrong: a dialog that was CLOSING still buzzed, because closing
    /// deactivates the window exactly as Excel taking focus does.
    ///
    /// The owner found it by listening, not by reading: one sound on appearance, one per click outside,
    /// and one after closing. These tests exist so the third can never come back.
    /// </summary>
    public class BuzzPolicyTests
    {
        /// <summary>A dialog the user is looking at, mid-session: the state where a buzz is correct.</summary>
        private static bool Buzz(
            bool enabled = true,
            bool suppressed = false,
            bool alreadyBuzzing = false,
            bool closing = false,
            bool disposed = false,
            bool visible = true)
            => BuzzPolicy.ShouldBuzz(enabled, suppressed, alreadyBuzzing, closing, disposed, visible);

        [Fact]
        public void An_open_dialog_clicked_outside_buzzes()
        {
            Assert.True(Buzz());
        }

        // ── The case that shipped wrong ────────────────────────────────────────────────────────────

        [Fact]
        public void A_closing_dialog_does_not_buzz()
        {
            // THE defect. WM_NCACTIVATE(FALSE) arrives on every loss of activation, and closing is one, so
            // every dialog beeped on the way out — after the user had already answered it. The beep also
            // started a 240 ms shake timer on a form the caller was about to dispose.
            Assert.False(Buzz(closing: true));
        }

        [Fact]
        public void A_closing_dialog_does_not_buzz_even_while_still_visible()
        {
            // Ordering matters: FormClosing runs before the window is hidden, so `visible` is still true
            // at the moment the deactivation arrives. `closing` has to stand on its own.
            Assert.False(Buzz(closing: true, visible: true, disposed: false));
        }

        // ── The other ways out ────────────────────────────────────────────────────────────────────

        [Fact]
        public void A_disposed_dialog_does_not_buzz()
        {
            Assert.False(Buzz(disposed: true));
        }

        [Fact]
        public void A_hidden_dialog_does_not_buzz()
        {
            // Nothing to prompt: the user cannot be clicking outside a dialog they cannot see.
            Assert.False(Buzz(visible: false));
        }

        [Fact]
        public void A_dialog_that_opted_out_never_buzzes()
        {
            // FileListDialog sets this: it is a list the user scrolls, not a prompt.
            Assert.False(Buzz(enabled: false));
        }

        [Fact]
        public void A_suppressed_dialog_does_not_buzz()
        {
            // A dropdown is open over the dialog, so a click on it is not "outside".
            Assert.False(Buzz(suppressed: true));
        }

        [Fact]
        public void A_buzz_already_running_does_not_stack_another()
        {
            Assert.False(Buzz(alreadyBuzzing: true));
        }

        // ── Each reason stands alone ──────────────────────────────────────────────────────────────

        [Theory]
        [InlineData(false, false, false, false, false, true)]   // enabled=false
        [InlineData(true, true, false, false, false, true)]     // suppressed
        [InlineData(true, false, true, false, false, true)]     // already buzzing
        [InlineData(true, false, false, true, false, true)]     // closing
        [InlineData(true, false, false, false, true, true)]     // disposed
        [InlineData(true, false, false, false, false, false)]   // not visible
        public void Any_single_reason_is_enough_to_refuse(
            bool enabled, bool suppressed, bool alreadyBuzzing, bool closing, bool disposed, bool visible)
        {
            Assert.False(BuzzPolicy.ShouldBuzz(enabled, suppressed, alreadyBuzzing, closing, disposed, visible));
        }

        [Fact]
        public void Only_the_fully_open_state_buzzes()
        {
            // Exhaustive over all 64 combinations: exactly one of them may return true. A future reason
            // added to the policy without a test cannot slip past this.
            int allowed = 0;

            for (int mask = 0; mask < 64; mask++)
            {
                bool enabled = (mask & 1) != 0;
                bool suppressed = (mask & 2) != 0;
                bool alreadyBuzzing = (mask & 4) != 0;
                bool closing = (mask & 8) != 0;
                bool disposed = (mask & 16) != 0;
                bool visible = (mask & 32) != 0;

                if (BuzzPolicy.ShouldBuzz(enabled, suppressed, alreadyBuzzing, closing, disposed, visible))
                {
                    allowed++;
                    Assert.True(enabled && !suppressed && !alreadyBuzzing && !closing && !disposed && visible,
                        $"buzzed in an unexpected state (mask {mask})");
                }
            }

            Assert.Equal(1, allowed);
        }
    }
}
