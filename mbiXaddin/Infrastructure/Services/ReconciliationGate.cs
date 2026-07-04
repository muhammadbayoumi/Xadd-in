/* ========================================================================================================
 * FILE: ReconciliationGate.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * The single safety policy for SyncManager.Reconcile: it decides which DESTRUCTIVE reconciliation steps
 * are allowed to run, based on how trustworthy THIS run's source-of-truth is.
 *
 * INVARIANT (the golden rule):
 *   Never destroy data on the user's device unless the state that drives the deletion was POSITIVELY
 *   (re)verified online during THIS session. A failure-to-verify (offline, server error, bad signature,
 *   clock skew, request timeout) must be treated as "unknown" — never as a "downgrade" or an "orphan".
 *
 * WHY A DEDICATED TYPE:
 *   This is the most dangerous logic in the product: a wrong "true" silently wipes paid-for cached data
 *   with no offline recovery. Centralising the policy in one dependency-free value type makes it
 *     (a) DRY      — one place instead of scattered if-conditions that can drift apart,
 *     (b) explicit — self-describing property names instead of opaque boolean math, and
 *     (c) testable — exercised in isolation without a database or the Office host.
 *
 * INPUTS:
 *   licenseVerified — the license tier was confirmed by a valid, signed server response this session
 *                     (AddinState.LicenseCheck.Status == Succeeded). "Free because we could not verify"
 *                     is NOT verified.
 *   metadataFresh   — the metadata Registry was rebuilt from a live server fetch this run (NOT loaded as
 *                     a stale SQLite fallback). A stale Registry must never drive orphan deletion.
 * ======================================================================================================== */

namespace mbiXaddin.Infrastructure.Services
{
    /// <summary>
    /// Immutable decision policy that gates the destructive operations inside SyncManager.Reconcile.
    /// Pure and dependency-free by design so the safety invariant can be unit-tested exhaustively.
    /// </summary>
    public struct ReconciliationGate
    {
        /// <summary>License tier was positively verified online this session (signed server response).</summary>
        public bool LicenseVerified { get; }

        /// <summary>Metadata Registry was rebuilt from a live server fetch this run (not a SQLite fallback).</summary>
        public bool MetadataFresh { get; }

        public ReconciliationGate(bool licenseVerified, bool metadataFresh)
        {
            LicenseVerified = licenseVerified;
            MetadataFresh = metadataFresh;
        }

        /// <summary>
        /// License-tier enforcement drops every table above the current tier. It must only run on a
        /// verified tier — otherwise the Free safe-default (set when verification could not run) reads
        /// as a downgrade and wipes the cached paid data.
        /// </summary>
        public bool AllowLicenseEnforcement => LicenseVerified;

        /// <summary>
        /// Region enforcement truncates region-mismatched tables. The region comes from the verified user
        /// profile, so it shares the license-verified precondition.
        /// </summary>
        public bool AllowRegionEnforcement => LicenseVerified;

        /// <summary>
        /// Orphan cleanup drops tables/states that are absent from the Registry. It is only safe when the
        /// Registry is authoritative — i.e. freshly fetched from the server, not a stale offline snapshot.
        /// </summary>
        public bool AllowOrphanCleanup => MetadataFresh;

        /// <summary>
        /// Advancing the stored license/region watermark must only happen on a verified tier; otherwise an
        /// unverified Free-default would overwrite the true baseline and corrupt the next comparison.
        /// </summary>
        public bool AllowContextWatermarkSave => LicenseVerified;

        /// <summary>True only when every destructive reconciliation step is permitted (fully-trusted run).</summary>
        public bool AllowsAllDestructive
            => AllowLicenseEnforcement && AllowRegionEnforcement && AllowOrphanCleanup;

        public override string ToString()
            => "ReconciliationGate[licenseVerified=" + LicenseVerified + ", metadataFresh=" + MetadataFresh + "]";
    }
}
