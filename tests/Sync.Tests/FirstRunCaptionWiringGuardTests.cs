using System;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// BootPresentationTests proves the first-run caption is CHOSEN correctly. This proves the fact it
    /// depends on is actually published and actually consumed.
    ///
    /// <para>
    /// The flag has exactly one writer (mbiXRibbon, the only component that knows the ribbon is reduced)
    /// and one reader (IconCommand, which renders the button). Both live in files carrying VSTO, so
    /// neither can be file-linked into a net8 test project and neither half is reachable behaviourally.
    /// Both halves also fail SILENTLY: drop the writer and the button narrates the icon lane to someone
    /// staring at an otherwise empty ribbon; drop the reader and the same thing happens, with the state
    /// sitting there correct and unread. Nothing throws, nothing logs, and only a first run on a fresh
    /// machine shows it — which is precisely the run nobody re-tests before shipping.
    /// </para>
    /// </summary>
    public class FirstRunCaptionWiringGuardTests
    {
        private static string Ribbon()
            => SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed("mbiXaddin", "mbiXRibbon.cs"));

        private static string IconCommand()
            => SourceTextGuard.Dense(
                SourceTextGuard.ReadScrubbed("mbiXaddin", "UI", "Commands", "IconCommand.cs"));

        [Fact]
        public void TheRibbonAnnouncesTheFirstRunWhenItReducesItself()
        {
            Assert.True(
                Ribbon().IndexOf("SetFirstRunSetup(true)", StringComparison.Ordinal) >= 0,
                "The ribbon reduces itself to one button without telling anyone, so that button falls " +
                "back to narrating the icon lane — 'Checking Icons...', 'Downloading Icons...' — to a " +
                "user who has never seen the add-in and has no other control to read it against.");
        }

        [Fact]
        public void TheRibbonWithdrawsTheAnnouncementWhenItRestoresItself()
        {
            // The half that actually strands a user. Set and never cleared, the caption reads
            // "Setting Up mbiX..." for the whole session — including after a FAILED download, where the
            // ribbon is back, nothing is being set up, and the button is inviting the click that would
            // retry.
            Assert.True(
                Ribbon().IndexOf("SetFirstRunSetup(false)", StringComparison.Ordinal) >= 0,
                "Nothing clears the first-run flag, so the icon button keeps its setup caption for the " +
                "rest of the session after the ribbon has already come back.");
        }

        [Fact]
        public void TheIconButtonReadsTheFlagForBothTheLabelAndTheTooltip()
        {
            string code = IconCommand();

            Assert.True(
                code.IndexOf("firstRun:snap.IsFirstRunSetup", StringComparison.Ordinal) >= 0,
                "IconCommand no longer passes the first-run fact to IconButtonView, so the caption is " +
                "decided without it.");

            // The label and the SuperTip are built by two different pieces of code walking the same
            // state ladder. A tooltip that still explains an icon sync under a caption that says the
            // add-in is starting up is the exact contradiction this codebase has already shipped once.
            Assert.True(
                code.IndexOf("snap.IsFirstRunSetup", StringComparison.Ordinal)
                    != code.LastIndexOf("snap.IsFirstRunSetup", StringComparison.Ordinal),
                "Only ONE of the icon button's two texts consults the first-run flag. The label and the " +
                "SuperTip must agree — the tooltip ladder in BuildIconSuperTip mirrors IconButtonView.From.");
        }
    }
}
