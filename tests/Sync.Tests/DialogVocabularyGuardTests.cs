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
            //
            // The window lives in Core.UI.ClickThrottle and takes TWO calls: ShouldRefuse asks, Stamp
            // opens the window. BOTH are required — a command that only asks never throttles anything.
            //
            // WHAT THIS GUARD CAN AND CANNOT HOLD, because it matters:
            //   The DECISION — is the click inside the window, and what should the user be told — is a
            //   pure type now, covered by ClickThrottleTests. What is NOT reachable by a compiled test
            //   is the WIRING, because every one of the five carries a VSTO RibbonButton and cannot be
            //   file-linked into net8. So the wiring is asserted against source text here.
            //
            //   Presence alone was too weak: it passed on the two calls in the wrong ORDER, and on a
            //   Stamp against some OTHER object. Both are checked below. What source text still cannot
            //   see is whether the Stamp sits on a branch that actually runs — for that there is no
            //   substitute for the Excel pass.
            var missing = new List<string>();

            foreach (string f in Commands)
            {
                string code = SourceTextGuard.Dense(Code(f));

                int ask = code.IndexOf("_throttle.ShouldRefuse(", StringComparison.Ordinal);
                int stamp = code.IndexOf("_throttle.Stamp(", StringComparison.Ordinal);

                if (ask < 0)
                    missing.Add($"{f} (never asks _throttle.ShouldRefuse)");
                else if (stamp < 0)
                    // Both anchored to _throttle, so a Stamp on a different object no longer counts.
                    missing.Add($"{f} (asks ShouldRefuse but never Stamps — the window never opens)");
                else if (stamp < ask)
                    // Stamping before asking opens the window for a click that may then be refused, and
                    // leaves the ask reading a window the same click just opened.
                    missing.Add($"{f} (Stamps before it asks — the two calls are in the wrong order)");

                // The refusal must be ACTED on, not merely obtained: an ignored return value throttles
                // nothing. The call has to sit inside a condition — either directly after `if (`, or
                // after a `&&`, which is how UpdateCommand combines it with "is this click a check".
                if (ask > 0)
                {
                    string before = code.Substring(0, ask);
                    bool inACondition = before.EndsWith("if(", StringComparison.Ordinal)
                                     || before.EndsWith("&&", StringComparison.Ordinal)
                                     || before.EndsWith("||", StringComparison.Ordinal);
                    if (!inACondition)
                        missing.Add($"{f} (asks ShouldRefuse outside a condition — the answer is not acted on)");
                }
            }

            Assert.True(missing.Count == 0,
                "These commands have no working click throttle: " + string.Join(", ", missing) +
                ". A gate stops OVERLAPPING clicks; only a throttle stops CONSECUTIVE ones.");
        }

        [Fact]
        public void NoCommandStampsItsThrottleBeforeItsConnectivityAbort()
        {
            // All five now stamp where the run PROCEEDS, not where the click arrives. Four of them used
            // to stamp on entry, so a click turned away offline still started the clock and refused the
            // user's next, legitimate click — in a message claiming the button HAD just done the work.
            //
            // Held against source text because the commands carry VSTO and cannot be file-linked.
            //
            // The search is SCOPED to the span between the throttle question and the stamp, which is
            // inside ExecuteAsync in all five. Searching the whole file does not work and is worth
            // recording: every one of these commands also reads IsOnline in a tooltip builder further
            // down, so an unscoped IndexOf finds that one and compares two unrelated positions. A guard
            // that passes or fails for the wrong reason is worse than no guard.
            var offenders = new List<string>();

            // Each of the five aborts on connectivity through one of these reads.
            string[] abortForms = { "!_state.Snapshot.IsOnline", "!snap.IsOnline", "if(!online)" };

            foreach (string f in Commands)
            {
                string code = SourceTextGuard.Dense(Code(f));

                int ask = code.IndexOf("_throttle.ShouldRefuse(", StringComparison.Ordinal);
                int stamp = code.IndexOf("_throttle.Stamp(", StringComparison.Ordinal);
                if (ask < 0 || stamp < 0) continue;      // the throttle guard above already reports this

                // The FIRST connectivity read after the question — i.e. the one on this click's path.
                int abort = -1;
                foreach (string form in abortForms)
                {
                    int at = code.IndexOf(form, ask, StringComparison.Ordinal);
                    if (at >= 0 && (abort < 0 || at < abort)) abort = at;
                }

                if (abort < 0 || abort > stamp)
                    offenders.Add($"{f} (stamps before its offline abort)");
            }

            Assert.True(offenders.Count == 0,
                "These commands open the throttle window for a click that may never run: " +
                string.Join(", ", offenders) +
                ". Stamp where the work PROCEEDS — otherwise the refusal claims work that never happened.");
        }

        [Fact]
        public void NoCommandReleasesItsEntryGateByHand()
        {
            // The three SemaphoreSlim commands used to release the gate on each early-return path by
            // hand. That was CORRECT — but it put the next early return anyone adds one line away from
            // leaking the gate, and a leaked gate kills the button for the rest of the Excel session
            // with nothing to reopen it. They now take the gate and open a try immediately, so the
            // finally is the one place that releases it.
            //
            // This guard holds that shape: exactly ONE _gate.Release() per file. A second one is either
            // a hand-rolled early-return release coming back, or a double release — which throws
            // SemaphoreFullException.
            var offenders = new List<string>();

            foreach (string f in Commands)
            {
                string code = SourceTextGuard.Dense(Code(f));
                if (code.IndexOf("_gate.Wait", StringComparison.Ordinal) < 0) continue;   // not a gate command

                int releases = 0;
                for (int i = code.IndexOf("_gate.Release(", StringComparison.Ordinal);
                     i >= 0;
                     i = code.IndexOf("_gate.Release(", i + 1, StringComparison.Ordinal))
                    releases++;

                if (releases != 1)
                    offenders.Add($"{f} ({releases} calls to _gate.Release)");
            }

            Assert.True(offenders.Count == 0,
                "These commands release the entry gate somewhere other than their single finally: " +
                string.Join(", ", offenders) +
                ". One release, reached on every path — a gate left closed disables the button for the session.");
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
