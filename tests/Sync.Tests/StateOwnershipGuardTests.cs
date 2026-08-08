using System;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// Guards the remaining "one owner per piece of state" fixes, all of which live in files that carry
    /// VSTO/Office dependencies and cannot be file-linked into net8. Every one of these failed SILENTLY
    /// in production — a frozen boot with no message, an icon that reverted, a status cleared out from
    /// under a running download — so a source-text guard is the only regression net available.
    /// </summary>
    public class StateOwnershipGuardTests
    {
        private static string Dense(params string[] parts)
            => SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed(parts));

        // ── Boot stages that could hang forever ──────────────────────────────────────────────────

        [Fact]
        public void TheTwoUnboundedBootStagesAreBounded()
        {
            // Bootstrapper declares six per-stage time limits and its header promises "a strict time
            // limit to ensure startup never freezes". Two stages had neither a limit nor a token: the
            // entitlement seed and the SQLite registry prime. A blocked SQLite open (a second Excel, a
            // sync client, antivirus) meant no lane ever latched, FinalizeStartup never ran, and every
            // gate stayed shut for the session with the status bar reading "Starting services...".
            string code = Dense("mbiXaddin", "Bootstrap", "Bootstrapper.cs");

            Assert.True(code.IndexOf("RunBoundedAsync(", StringComparison.Ordinal) >= 0,
                "The bounded-stage helper is gone — the pre-network boot stages can hang forever again.");

            foreach (string stage in new[] { "LicenseCacheSeedTimeoutMs", "RegistryPrimeTimeoutMs" })
                Assert.True(code.IndexOf(stage, StringComparison.Ordinal) >= 0,
                    $"{stage} is no longer applied. A stage with no limit and no token cannot be " +
                    "interrupted by anything, including shutdown.");

            Assert.True(
                code.IndexOf("await_license.InitializeFromCacheAsync().ConfigureAwait(false);", StringComparison.Ordinal) < 0,
                "The entitlement seed is a bare await again — no timeout, no cancellation.");
            Assert.True(
                code.IndexOf("awaitmetaOrchPrime.LoadFromSqliteAsync().ConfigureAwait(false);", StringComparison.Ordinal) < 0,
                "The registry prime is a bare await again — a blocked SQLite open would freeze the boot.");
        }

        [Fact]
        public void StuckStateCleanupDefersToARunningUserAction()
        {
            // ResetStuckStates mutates five lanes keyed only on their current status, fired by a single
            // GLOBAL timeout that cancels only the Bootstrapper's own tasks. A check the USER started
            // runs on the default token and is NOT cancelled — so clearing its status flipped the button
            // from "Checking Assets..." to "Assets Ready" while the download was still in flight, and
            // the next click hit the service's single-flight and did nothing.
            string code = Dense("mbiXaddin", "Bootstrap", "Bootstrapper.cs");

            int guard = code.IndexOf("Origin==AddinOrigin.UserAction", StringComparison.Ordinal);
            int firstReset = code.IndexOf("SetLicense(LicenseSyncStatus.Idle)", StringComparison.Ordinal);

            Assert.True(guard >= 0,
                "ResetStuckStates no longer checks whether a user action owns the lane it is about to " +
                "clear, so it can report a running operation as finished.");
            Assert.True(guard < firstReset,
                "The user-action check must come BEFORE the first lane reset, or it guards nothing.");
        }

        [Fact]
        public void TheTwoTokenlessCommandsDeclareTheirUserAction()
        {
            // The guard above is only worth anything if the commands actually set the origin. These two
            // were the ones that did not — which is exactly why they were the vulnerable pair.
            Assert.True(
                Dense("mbiXaddin", "UI", "Commands", "AssetCommand.cs")
                    .IndexOf("_state?.BeginUserAction()", StringComparison.Ordinal) >= 0,
                "AssetCommand no longer declares its user action, so the stuck-state cleanup cannot tell " +
                "its running download from abandoned boot work.");
        }

        // ── Icons: two writers, no precedence rule ───────────────────────────────────────────────

        [Fact]
        public void TheBulkAuditReplaysTheExplicitState()
        {
            // The audit re-resolves every control's icon from the manifest by matching the control's
            // LABEL. Two controls carry their state in the icon alone and key their StateIcons on
            // lowercase state names, never labels — so every audit reverted them to the default icon.
            // Permanently: their own "already applied this state" cache still matched, so the owner
            // never repainted.
            string code = Dense("mbiXaddin", "Infrastructure", "Icon", "IconService.cs");

            Assert.True(code.IndexOf("_explicitStates[controlName]=stateKey", StringComparison.Ordinal) >= 0,
                "IconService no longer remembers the caller's explicit state key.");
            Assert.True(code.IndexOf("_explicitStates.TryGetValue(field.Name,outstringexplicitState)", StringComparison.Ordinal) >= 0,
                "The bulk audit no longer replays the explicit state, so it will revert every control " +
                "whose StateIcons keys are state names rather than labels.");
        }

        [Fact]
        public void TheBulkAuditLeavesDataOwnedIconsAlone()
        {
            // Two writers, no precedence rule, driven by unrelated lanes: the rebind writes the ICON
            // column on a registry rebuild or region change, the audit writes the manifest default on an
            // icon-lane transition. Last writer wins, so a sheet edit appears to work and silently
            // un-works later in the same session, with no log line naming the conflict.
            Assert.True(
                Dense("mbiXaddin", "Infrastructure", "Icon", "IconService.cs")
                    .IndexOf("_dataOwnedIcons.ContainsKey(field.Name)", StringComparison.Ordinal) >= 0,
                "The bulk audit no longer skips data-owned icons — the ICON column will be overwritten " +
                "by the manifest default on the next icon-lane transition.");

            Assert.True(
                Dense("mbiXaddin", "UI", "Commands", "RibbonControlService.cs")
                    .IndexOf("SetIconOwnedByData(button.Name", StringComparison.Ordinal) >= 0,
                "RibbonControlService no longer claims ownership of the icons it applies from data rows, " +
                "so the audit has no way to know it must not touch them.");
        }

        // ── One lane writing another lane's terminal state ───────────────────────────────────────

        [Fact]
        public void TheDataCommandClearsTheLicenseLaneInAFinally()
        {
            // DataCommand sets the LICENSE lane to Running, and reset it only in a catch. But
            // CheckLicenseAsync has a no-throw, no-publish early return when connectivity drops
            // mid-call — the one path a catch can never cover. The lane stayed Running, so
            // btnSubscription was disabled and read "Checking License..." for the rest of the session,
            // on a button the user never touched.
            string code = Dense("mbiXaddin", "UI", "Commands", "DataCommand.cs");

            int setRunning = code.IndexOf("SetLicense(LicenseSyncStatus.Running)", StringComparison.Ordinal);
            int reset = code.IndexOf("SetLicense(LicenseSyncStatus.Idle)", StringComparison.Ordinal);
            int finallyBlock = code.IndexOf("finally{", setRunning < 0 ? 0 : setRunning, StringComparison.Ordinal);

            Assert.True(setRunning >= 0 && reset >= 0, "DataCommand's licence pre-check no longer publishes and clears the lane.");
            Assert.True(finallyBlock >= 0 && finallyBlock < reset,
                "The licence-lane reset is not inside the finally that follows the pre-check. In a catch " +
                "alone it cannot cover CheckLicenseAsync's no-throw offline return, which is the path " +
                "that actually stranded the lane.");
        }

        [Fact]
        public void TheAssetCheckProbesBeforeDeclaringOffline()
        {
            // It used to publish a terminal Offline straight from the connectivity snapshot — a value
            // another lane last wrote, and one that starts Unknown, for which !IsOnline is true. An
            // early click therefore reported the machine offline without a single request being made,
            // and wrote that verdict into this lane's own terminal state.
            string code = Dense("mbiXaddin", "UI", "Commands", "AssetCommand.cs");

            int probe = code.IndexOf("_network.RequestProbeAsync(userInvoked:true)", StringComparison.Ordinal);
            int verdict = code.IndexOf("SetAssetSync(AssetSyncStatus.Offline)", StringComparison.Ordinal);

            Assert.True(probe >= 0, "AssetCommand no longer probes the network before deciding offline.");
            Assert.True(probe < verdict,
                "The probe must run BEFORE the Offline verdict is published, or the verdict is still " +
                "inherited from whatever another lane last wrote.");
        }
    }
}
