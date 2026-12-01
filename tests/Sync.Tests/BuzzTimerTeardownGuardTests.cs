using System;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// Holds the shape of the buzz animation's teardown in FluentDialog.
    ///
    /// The DECISION — should this dialog buzz at all — is a pure type covered by
    /// UI.Tests/BuzzPolicyTests. What no compiled test can reach is the WIRING, because FluentDialog is a
    /// WinForms Form and cannot be file-linked into the net8 test projects. So the wiring is asserted
    /// against the source text here.
    ///
    /// What went wrong, and what these guards hold:
    /// The shake timer was a LOCAL variable. Nothing outside the method could reach it, so the only way it
    /// ever stopped was by completing all eight ticks — 240 ms. A dialog that closed inside that window
    /// left the timer ticking against a form its caller had just disposed, throwing ObjectDisposedException
    /// inside a timer tick on the UI thread, with no path that would ever stop it. In a VSTO add-in that is
    /// how Excel disables an add-in.
    /// </summary>
    public class BuzzTimerTeardownGuardTests
    {
        private static string Dialog()
            => SourceTextGuard.Dense(
                SourceTextGuard.ReadScrubbed("mbiXaddin", "Infrastructure", "UI", "FluentDialog.cs"));

        [Fact]
        public void TheBuzzTimerIsAFieldSoTeardownCanReachIt()
        {
            string code = Dialog();

            Assert.True(
                code.IndexOf("private" + "System.Windows.Forms.Timer_buzzTimer", StringComparison.Ordinal) >= 0,
                "The buzz timer must be a FIELD. As a local it is unreachable from Dispose, OnFormClosing " +
                "and OnFormClosed, which is why it used to outlive the form it was animating.");
        }

        [Fact]
        public void EveryTeardownPathStopsTheBuzz()
        {
            string code = Dialog();

            // One helper, called from each path — so a new teardown path cannot forget the private details.
            Assert.True(code.IndexOf("privatevoidStopBuzz()", StringComparison.Ordinal) >= 0,
                "StopBuzz() is where the timer is stopped, released and the in-progress flag cleared. " +
                "Every path that can end a buzz is supposed to go through it.");

            // Matched on the full SIGNATURE, not the method name. "Dispose" alone appears first inside
            // StopBuzz and StartFadeIn, so a name search finds a call rather than the override and the
            // guard then passes or fails on the wrong text.
            var paths = new[]
            {
                "protectedoverridevoidOnFormClosing(FormClosingEventArgse)",
                "protectedoverridevoidOnFormClosed(FormClosedEventArgse)",
                "protectedoverridevoidDispose(booldisposing)",
            };

            foreach (string path in paths)
            {
                int at = code.IndexOf(path, StringComparison.Ordinal);
                Assert.True(at >= 0, $"{path} not found in FluentDialog — has this guard gone stale?");

                // The body is bounded by BRACE MATCHING, not by a character count. A fixed window was the
                // first draft and review caught it: 400 characters ran past the end of OnFormClosing into
                // the method after it, so that assertion could pass on a neighbour's text. A guard that
                // cannot fail for one of its three paths reports safety it does not have.
                string body = MethodBody(code, at);

                Assert.True(body.IndexOf("StopBuzz()", StringComparison.Ordinal) >= 0,
                    $"{path} does not stop the buzz timer. A buzz interrupted by this path leaks a ticking " +
                    "timer that holds — and touches — a form on its way out.");
            }
        }

        /// <summary>
        /// The dense text of one method body, from the first `{` at or after <paramref name="from"/> to its
        /// matching `}`. Literals and comments are already blanked by ReadScrubbed, so no brace inside a
        /// string can throw the count off.
        /// </summary>
        private static string MethodBody(string dense, int from)
        {
            int open = dense.IndexOf('{', from);
            Assert.True(open >= 0, "no method body found after the signature — has this guard gone stale?");

            int depth = 0;
            for (int i = open; i < dense.Length; i++)
            {
                if (dense[i] == '{') depth++;
                else if (dense[i] == '}')
                {
                    depth--;
                    if (depth == 0) return dense.Substring(open, i - open + 1);
                }
            }

            Assert.True(false, "unbalanced braces while bounding a method body");
            return string.Empty;
        }

        [Fact]
        public void TheInProgressFlagIsRaisedAfterTheResetNotBefore()
        {
            string code = Dialog();

            // StopBuzz clears _isBuzzing — deliberately, because an interrupted buzz used to leave the
            // flag set and silence the dialog for the rest of its life. That makes the ORDER inside
            // TriggerBuzz load-bearing: setting the flag and then calling StopBuzz clears the guard that
            // was just raised, so a second TriggerBuzz mid-animation beeps again and replaces the running
            // timer. The first draft of this fix had exactly that bug, and no compiled test could see it.
            int stop = code.IndexOf("StopBuzz();_isBuzzing=true", StringComparison.Ordinal);

            Assert.True(stop >= 0,
                "TriggerBuzz must call StopBuzz() and THEN set _isBuzzing = true, with nothing between " +
                "them. Reversed, StopBuzz clears the flag it was just given and the alreadyBuzzing guard " +
                "stops working.");

            // And nothing may clear it again further down: the only StopBuzz inside TriggerBuzz is the
            // one above, plus the ones in the tick handler, which run later and are meant to clear it.
            int trigger = code.IndexOf("publicvoidTriggerBuzz()", StringComparison.Ordinal);
            Assert.True(trigger >= 0, "TriggerBuzz not found — has this guard gone stale?");
            Assert.True(stop > trigger && stop - trigger < 500,
                "The StopBuzz/_isBuzzing pair must be inside TriggerBuzz, near its top.");
        }

        [Fact]
        public void TheBuzzDecisionIsNotInlinedBackIntoTheForm()
        {
            string code = Dialog();

            Assert.True(code.IndexOf("BuzzPolicy.ShouldBuzz(", StringComparison.Ordinal) >= 0,
                "TriggerBuzz must ask Core.UI.BuzzPolicy. Inlining the condition here puts it back in a " +
                "file no test compiles — which is how the closing case shipped wrong: a dialog beeped on " +
                "the way out, after the user had already answered it.");
        }

        [Fact]
        public void TheClosingFlagIsSetBeforeTheWindowGoesAway()
        {
            string code = Dialog();

            // The signal the policy needs. A closing window loses activation exactly as it does when Excel
            // takes focus, and WM_NCACTIVATE cannot tell them apart — only the form knows.
            Assert.True(code.IndexOf("_isClosing=true", StringComparison.Ordinal) >= 0,
                "Nothing sets _isClosing, so BuzzPolicy can never see that the dialog is closing and the " +
                "defect is back.");

            int closing = code.IndexOf(
                "protectedoverridevoidOnFormClosing(FormClosingEventArgse)", StringComparison.Ordinal);
            Assert.True(closing >= 0, "OnFormClosing not found — has this guard gone stale?");

            string body = code.Substring(closing, Math.Min(300, code.Length - closing));
            Assert.True(body.IndexOf("_isClosing=true", StringComparison.Ordinal) >= 0,
                "_isClosing must be set in OnFormClosing. It is the only hook that reliably runs BEFORE " +
                "the deactivation that triggers the buzz.");
        }

        [Fact]
        public void TheTickGuardsAgainstAFormThatWentAwayUnderIt()
        {
            string code = Dialog();

            // Ticks already queued on the message pump still arrive after Stop(). The handler has to check.
            Assert.True(code.IndexOf("IsDisposed||Disposing||_isClosing||!Visible", StringComparison.Ordinal) >= 0,
                "The buzz tick must bail out if the form has gone away under it. Stop() does not retract " +
                "ticks already queued, and the handler writes Left, reads ClientSize and calls Invalidate.");
        }
    }
}
