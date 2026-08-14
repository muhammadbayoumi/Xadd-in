using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// Keeps the five ribbon commands speaking one language.
    ///
    /// The audit found the same event answered five different ways: three yellow warnings titled
    /// "Connection Offline" with three different bodies, one red error titled "Connection Failed", and
    /// one button that said nothing at all. That did not happen because anyone decided it — it happened
    /// because each command was written separately and nothing noticed them drifting. A shared copy class
    /// only fixes it for as long as nobody hand-rolls the next dialog, and nothing about compiling
    /// prevents that.
    ///
    /// So: a command may raise a dialog, but the WORDS have to come from CommandDialogCopy. The commands
    /// carry VSTO and cannot be file-linked into net8, so this is asserted against the source text.
    /// </summary>
    public class DialogVocabularyGuardTests
    {
        // The five state-carrying ribbon commands. Named rather than globbed, because the rule is about
        // these five speaking alike — ActionRouter and the menu builders have their own vocabulary.
        private static readonly string[] Commands =
        {
            "UpdateCommand.cs", "DataCommand.cs", "AssetCommand.cs",
            "IconCommand.cs", "SubscriptionCommand.cs",
        };

        private static string Code(string file)
            => SourceTextGuard.ReadScrubbed("mbiXaddin", "UI", "Commands", file);

        [Fact]
        public void EveryCommandRoutesItsDialogsThroughTheSharedCopy()
        {
            var missing = Commands
                .Where(f => SourceTextGuard.Dense(Code(f))
                                .IndexOf("CommandDialogCopy.", StringComparison.Ordinal) < 0)
                .ToList();

            Assert.True(missing.Count == 0,
                "These commands raise dialogs without using the shared copy: " +
                string.Join(", ", missing) + ". One event must not get five wordings again.");
        }

        [Fact]
        public void NoCommandHandRollsAnOfflineMessage()
        {
            // The exact drift the audit caught. Each of these strings was somebody writing the same
            // sentence again, slightly differently, in a file that could not see the other four.
            var banned = new[]
            {
                "Internet connection is required",
                "Connection Offline",
                "Connection Failed",
                "Unable to reach the licensing server",
            };

            var offenders = new List<string>();

            foreach (string file in Commands)
            {
                // NOT scrubbed: the point is to catch these as LITERALS, and a scrub blanks string
                // literals — which is exactly where they would hide.
                string raw = File.ReadAllText(Path.Combine(
                    SourceTextGuard.RepoRoot(), "mbiXaddin", "UI", "Commands", file));

                foreach (string phrase in banned)
                {
                    // A comment naming the old wording is documentation, not a dialog. Only flag it
                    // where it is being SHOWN.
                    int at = raw.IndexOf("\"" + phrase, StringComparison.Ordinal);
                    if (at >= 0) offenders.Add($"{file}: \"{phrase}...\"");
                }
            }

            Assert.True(offenders.Count == 0,
                "Hand-written offline wording is back:\n  " + string.Join("\n  ", offenders) +
                "\nUse CommandDialogCopy.Offline(action, stillWorks) so all five say the same thing.");
        }

        [Fact]
        public void EveryCommandThrottlesRepeatClicks()
        {
            // The live defect: 13 complete passes in 37 seconds, one dialog each, because a fast check
            // finishes before the next click arrives — so the re-entrancy gate never sees an overlap.
            // The gate is not the throttle, and every one of the five needs both.
            // The window moved out of a per-command DebounceSeconds constant into Core.UI.ClickThrottle,
            // and it now takes TWO calls: ShouldThrottle asks, Stamp opens the window. BOTH are required.
            // A command that only asks never throttles anything — a fresh route straight back to the
            // defect above, and therefore exactly what this guard has to catch.
            var missing = new List<string>();

            foreach (string f in Commands)
            {
                string code = SourceTextGuard.Dense(Code(f));

                if (code.IndexOf("ShouldThrottle", StringComparison.Ordinal) < 0)
                    missing.Add($"{f} (never asks ShouldThrottle)");
                else if (code.IndexOf(".Stamp(", StringComparison.Ordinal) < 0)
                    missing.Add($"{f} (asks ShouldThrottle but never Stamps — the window never opens)");
            }

            Assert.True(missing.Count == 0,
                "These commands have no working click throttle: " + string.Join(", ", missing) +
                ". A gate stops OVERLAPPING clicks; only a throttle stops CONSECUTIVE ones.");
        }

        [Fact]
        public void TheTemporaryPreviewButtonIsGone()
        {
            // It was a review harness, not a feature: it showed every dialog a command could raise so
            // the wording could be judged in Excel. Shipping it would put a developer tool on a
            // customer's ribbon.
            foreach (var (parts, what) in new[]
            {
                (new[] { "mbiXaddin", "mbiXRibbon.cs" }, "the handler"),
                (new[] { "mbiXaddin", "mbiXRibbon.Designer.cs" }, "the control"),
            })
            {
                string raw = File.ReadAllText(Path.Combine(
                    new[] { SourceTextGuard.RepoRoot() }.Concat(parts).ToArray()));

                Assert.True(raw.IndexOf("btnPreviewDialogs", StringComparison.Ordinal) < 0,
                    $"The temporary dialog-preview button is still wired ({what}).");
            }
        }
    }
}
