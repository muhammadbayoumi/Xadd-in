using mbiXaddin.Core;

namespace mbiXaddin.Infrastructure.Icon
{
    // ════════════════════════════════════════════════════════════════════════════
    // PHASE 2 — NEW FILE (Decision 1-B) — FINAL VERSION (hotfix2 + hotfix3)
    //
    // HOTFIX 2 (post-test): NoChange decisions used to carry default/null tracked
    //          state, which HandleIconStateTransition unconditionally wrote to its
    //          guards → clobbered the real Succeeded/UpToDate + version, causing
    //          spurious re-applies on the next event. Added UpdateTrackedState
    //          flag; NoChange now explicitly says "don't update the guards".
    //
    // HOTFIX 3 (post-test): UpToDate → Checking → UpToDate (same version) used to
    //          trigger a full re-apply because wasReady dropped false during the
    //          intermediate state. Now: if we're returning to UpToDate with the
    //          exact version we already applied, it's a no-op — eliminates the
    //          3 redundant audits per manual-sync-that-finds-nothing.
    // ════════════════════════════════════════════════════════════════════════════

    public readonly struct IconApplyDecision
    {
        public bool ShouldApply { get; }
        public IconSyncStatus NewTrackedStatus { get; }
        public string NewTrackedVersion { get; }
        public string Reason { get; }

        /// <summary>
        /// True when the caller SHOULD write NewTrackedStatus / NewTrackedVersion
        /// to its guards. False means "leave the guards untouched" — used by
        /// NoChange decisions that would otherwise clobber known-good values
        /// with default(IconSyncStatus) / null.
        /// </summary>
        public bool UpdateTrackedState { get; }

        public IconApplyDecision(
            bool shouldApply,
            IconSyncStatus newTracked,
            string newVersion,
            string reason,
            bool updateTrackedState = true)
        {
            ShouldApply = shouldApply;
            NewTrackedStatus = newTracked;
            NewTrackedVersion = newVersion;
            Reason = reason;
            UpdateTrackedState = updateTrackedState;
        }

        public static IconApplyDecision NoChange(string reason)
            => new IconApplyDecision(
                shouldApply: false,
                newTracked: default,
                newVersion: null,
                reason: reason,
                updateTrackedState: false);   // ← preserve existing guards
    }

    /// <summary>
    /// Stateless decision engine. Given the previous tracked state and the new
    /// snapshot, decides whether the Ribbon should re-apply icons now.
    ///
    /// This replaces the buggy wasNotReady logic in the original
    /// HandleIconStateTransition by making intermediate states (Checking, Syncing)
    /// first-class: they're tracked so that the subsequent Succeeded transition
    /// is detected correctly.
    ///
    /// Idempotency guard: if the Ribbon already applied icons for this exact
    /// version while the state was Ready, we don't re-apply on duplicate events.
    /// </summary>
    public static class IconApplicationPolicy
    {
        /// <summary>
        /// Core decision. Called every time AddinState.Changed fires on the UI thread.
        /// </summary>
        /// <param name="previousTrackedStatus">
        /// Last icon status the Ribbon observed and acknowledged.
        /// Initialize to IconSyncStatus.Idle at construction time.
        /// </param>
        /// <param name="lastAppliedVersion">
        /// Manifest version that was last successfully applied to the Ribbon.
        /// null/empty means icons have never been applied yet.
        /// </param>
        /// <param name="currentStatus">Icon status in the new snapshot.</param>
        /// <param name="currentVersion">Manifest version in the new snapshot.</param>
        public static IconApplyDecision Decide(
            IconSyncStatus previousTrackedStatus,
            string lastAppliedVersion,
            IconSyncStatus currentStatus,
            string currentVersion)
        {
            bool wasReady = IsReady(previousTrackedStatus);
            bool sameVersion = string.Equals(lastAppliedVersion, currentVersion,
                                              System.StringComparison.Ordinal)
                               && !string.IsNullOrEmpty(currentVersion);

            switch (currentStatus)
            {
                // ── Succeeded: new sync just completed ─────────────────────
                // Apply unless we've already applied THIS exact version while ready.
                case IconSyncStatus.Succeeded:
                    if (wasReady && sameVersion)
                        return IconApplyDecision.NoChange("Already applied this version (idempotency guard)");

                    return new IconApplyDecision(
                        shouldApply: true,
                        newTracked: IconSyncStatus.Succeeded,
                        newVersion: currentVersion,
                        reason: sameVersion
                            ? "Re-apply after transition through intermediate state"
                            : "New version downloaded");

                // ── UpToDate: reported either on boot (cached) or post-check ─
                case IconSyncStatus.UpToDate:
                    if (wasReady)
                        return IconApplyDecision.NoChange("Already ready; UpToDate is a no-op");

                    // HOTFIX 3: if we came back from an intermediate state (Checking/Syncing)
                    // with the exact same version already applied, nothing changed on disk —
                    // no need to re-audit the ribbon. Common case: manual sync that ends in
                    // "Versions match, no ForceRefresh flagged".
                    if (sameVersion)
                        return IconApplyDecision.NoChange("UpToDate with same version — no changes to apply");

                    return new IconApplyDecision(
                        shouldApply: true,
                        newTracked: IconSyncStatus.UpToDate,
                        newVersion: currentVersion,
                        reason: "Initial apply from cached manifest");

                // ── Intermediate / terminal-non-ready states ──────────────────
                // Track the status so the next Ready transition is detected.
                // Preserve lastAppliedVersion — we haven't applied anything new.
                case IconSyncStatus.Checking:
                case IconSyncStatus.Syncing:
                case IconSyncStatus.Error:
                case IconSyncStatus.Idle:
                default:
                    return new IconApplyDecision(
                        shouldApply: false,
                        newTracked: currentStatus,
                        newVersion: lastAppliedVersion,   // unchanged
                        reason: $"Tracking intermediate state: {currentStatus}");
            }
        }

        /// <summary>
        /// Whether the given status means "icons are ready to be displayed".
        /// Kept public for tests and for callers that want to check readiness
        /// without invoking the full Decide().
        /// </summary>
        public static bool IsReady(IconSyncStatus status)
            => status == IconSyncStatus.Succeeded || status == IconSyncStatus.UpToDate;
    }
}