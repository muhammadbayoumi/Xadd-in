using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// Guards the one-button-one-lane rule against the coupling that has now shipped TWICE.
    ///
    /// Decision 7-A removed `&amp;&amp; !snap.IsBusy` from three buttons' ENABLE path after each stayed
    /// disabled until the whole boot pipeline finished. The same read then reappeared in their CLICK
    /// handlers, where it was strictly worse: the button was enabled, looked ready, said "Up to Date",
    /// and discarded the click with a log line. A user cannot see that, and neither can any behavioural
    /// test — the command classes carry WinForms/VSTO and cannot be file-linked into net8.
    ///
    /// So the rule is asserted against the source text. It lives in Sync.Tests because
    /// <see cref="SourceTextGuard"/> — and specifically its comment/literal scrubber — lives here; this
    /// repo writes long banner comments that name the very symbols being matched, and an unscrubbed
    /// scan counts that prose as code.
    /// </summary>
    public class LaneScopedGateGuardTests
    {
        // Every file that owns a ribbon control's behaviour. Scanned as a folder, not a fixed list, so a
        // new command cannot introduce the coupling simply by not being named here.
        private static string CommandsFolder()
        {
            string path = Path.Combine(SourceTextGuard.RepoRoot(), "mbiXaddin", "UI", "Commands");
            Assert.True(Directory.Exists(path), $"Expected the Commands folder at {path}");
            return path;
        }

        private static IEnumerable<(string File, string Code)> SourceFiles(string folder)
            => Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories)
                        .OrderBy(f => f, StringComparer.Ordinal)
                        .Select(f => (Path.GetFileName(f), SourceTextGuard.Scrub(File.ReadAllText(f))));

        [Fact]
        public void NoCommandGatesOnTheGlobalBusyFlag()
        {
            var offenders = new List<string>();

            foreach (var (file, code) in SourceFiles(CommandsFolder()))
                if (SourceTextGuard.Dense(code).IndexOf(".IsBusy", StringComparison.Ordinal) >= 0)
                    offenders.Add(file);

            Assert.True(offenders.Count == 0,
                "These command classes read the GLOBAL IsBusy: " + string.Join(", ", offenders) + ". " +
                "SystemBootState stays Initializing until EVERY lane finishes, so this makes a control " +
                "wait for — or silently reject a click because of — work it does not depend on. Gate on " +
                "the control's own lane instead (DataSync.Status, LicenseCheck.Status, IconState, " +
                "UpdateState). See decision 7-A in mbiXRibbon.cs.");
        }

        [Fact]
        public void TheLaneScopedBusyConveniencesStayDeleted()
        {
            // IsUpdateBusy / IsLicenseBusy / IsIconBusy each folded the global flag into one lane. They
            // were removed because their only real effect was to make the re-coupling look like the
            // obvious property to reach for — every consumer of them was a defect. Re-adding one would
            // compile, read naturally, and quietly restore the bug.
            string state = SourceTextGuard.ReadScrubbed("mbiXaddin", "Core", "AddinState.cs");

            foreach (string revived in new[] { "IsUpdateBusy", "IsLicenseBusy", "IsIconBusy" })
                Assert.True(state.IndexOf(revived, StringComparison.Ordinal) < 0,
                    $"AddinSnapshot.{revived} is back. It folds the global IsBusy into one lane, which is " +
                    "the coupling 7-A removed. If a lane needs a busy flag, derive it from that lane's " +
                    "own status only.");
        }

        [Fact]
        public void EachCommandGatesItsClickOnItsOwnLane()
        {
            // Presence, not just absence: proving IsBusy is gone is worth little if the guard was
            // deleted outright rather than narrowed.
            var expected = new (string File, string LaneRead)[]
            {
                ("DataCommand.cs",         "DataSync.Status==DataSyncStatus.Running"),
                ("IconCommand.cs",         "snap.IconState==IconSyncStatus.Checking"),
                ("SubscriptionCommand.cs", "snap.LicenseCheck.Status==LicenseSyncStatus.Running"),
            };

            foreach (var (file, laneRead) in expected)
            {
                string dense = SourceTextGuard.Dense(
                    SourceTextGuard.ReadScrubbed("mbiXaddin", "UI", "Commands", file));

                Assert.True(dense.IndexOf(laneRead, StringComparison.Ordinal) >= 0,
                    $"{file} no longer gates on its own lane ({laneRead}). Narrowing the gate to the lane " +
                    "is the fix; deleting it entirely is a different bug.");
            }
        }
    }
}
