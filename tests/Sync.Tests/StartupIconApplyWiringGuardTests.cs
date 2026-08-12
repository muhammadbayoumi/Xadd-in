using System;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// StartupSeedTests proves the seed RULE is right. This proves the ribbon actually uses it, and that
    /// the backstop the rule cannot cover is still in place.
    ///
    /// <para>
    /// mbiXRibbon.cs carries VSTO and cannot be file-linked into a net8 test project, and both halves of
    /// this fix fail SILENTLY: the ribbon comes up, every control is present, the log stays clean, and
    /// only the pictures are missing — for the whole session, on roughly one launch in however many the
    /// race happens to lose. Nothing else in this repository would notice the regression.
    /// </para>
    /// </summary>
    public class StartupIconApplyWiringGuardTests
    {
        private static string Ribbon()
            => SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed("mbiXaddin", "mbiXRibbon.cs"));

        [Fact]
        public void TheSeedComesFromThePolicy_NotFromTheSnapshot()
        {
            string code = Ribbon();

            Assert.True(
                code.IndexOf("IconApplicationPolicy.SeedAfterStartup(", StringComparison.Ordinal) >= 0,
                "The ribbon no longer seeds its icon guard through SeedAfterStartup, so the decision is " +
                "back in a file no test can execute.");

            // The exact line that caused it: recording a ready state straight off the snapshot. Reading
            // snap.IconState is fine and necessary; ASSIGNING it to the tracked field is not.
            Assert.True(
                code.IndexOf("_lastIconStatus=snap.IconState", StringComparison.Ordinal) < 0,
                "The ribbon is tracking the snapshot's icon status again. That value is read at a " +
                "different instant from the apply attempt, and a ready status closes the Cached/UpToDate " +
                "branch on its own — so a prewarm finishing in between blanks every designer-declared " +
                "icon for the rest of the session, silently.");
        }

        [Fact]
        public void TheSeedIsFedByWhetherTheApplyActuallyRan()
        {
            string code = Ribbon();

            // ApplyInitialIcons must still REPORT what it did. Void again, and the caller has nothing to
            // seed from but the snapshot — which is where this started.
            Assert.True(
                code.IndexOf("boolApplyInitialIcons()", StringComparison.Ordinal) >= 0,
                "ApplyInitialIcons no longer reports whether it painted.");

            Assert.True(
                code.IndexOf("SubscribeToStateChanges(iconsPainted)", StringComparison.Ordinal) >= 0,
                "The result of ApplyInitialIcons is no longer threaded into the seed.");
        }

        /// <summary>
        /// The ribbon source with the backstop's DECLARATION removed, so what is left can only be a call.
        ///
        /// <para>
        /// Written this way because the first version of these two guards passed with the call deleted:
        /// searching for the bare name found <c>private void ApplyIconsIfStillUnpainted()</c> and was
        /// satisfied. A guard that a deliberate mutation cannot break is not protecting anything, and it
        /// took a mutation to notice.
        /// </para>
        /// </summary>
        private static string RibbonCallSites()
            => Ribbon().Replace("voidApplyIconsIfStillUnpainted()", "«declaration»");

        [Fact]
        public void TheBackstopForALostEventIsStillCalled()
        {
            // The half the seed cannot fix. AddinStateService.Notify captures the subscriber list BEFORE
            // posting to the UI thread, so a state published even microseconds before the ribbon
            // subscribes is never delivered to it at all — no replay, no latest-snapshot re-read. Without
            // this call the seed is correct and the icons are still never painted.
            Assert.True(
                RibbonCallSites().IndexOf("ApplyIconsIfStillUnpainted()", StringComparison.Ordinal) >= 0,
                "Nothing CALLS the backstop, so a prewarm that finishes during ribbon initialization is " +
                "never noticed and its state event is lost with no second chance.");
        }

        [Fact]
        public void TheBackstopRunsAfterTheLabelsAreSettled()
        {
            // Ordering is part of the fix, not a detail: state icons are selected by a control's current
            // LABEL, so an audit that runs before ApplyStateToControls reads labels that are about to
            // change and picks the wrong pictures.
            string code = RibbonCallSites();

            int push = code.IndexOf("ApplyStateToControls(_state.Snapshot)", StringComparison.Ordinal);
            int backstop = code.IndexOf("ApplyIconsIfStillUnpainted()", StringComparison.Ordinal);

            Assert.True(push >= 0, "The initial state push is gone.");
            Assert.True(backstop > push,
                "The icon backstop must run AFTER the initial state push — state icons are chosen by " +
                "label, and the labels are not settled until that push has happened.");
        }
    }
}
