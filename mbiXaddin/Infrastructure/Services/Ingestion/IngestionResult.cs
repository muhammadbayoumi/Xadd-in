/* ========================================================================================================
 * FILE: IngestionResult.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * Result and entitlement value types for the ingestion pipeline, extracted from DataIngestionService so the
 * service file holds orchestration only (god-class decomposition). Pure DTOs — no dependencies beyond the
 * license/security contracts RunEntitlement snapshots.
 *
 *   • SkipReason      — why a source was skipped (drives the "Up to Date"/"Not Due"/… labels).
 *   • IngestionResult — the per-source outcome (ok / fail / skip / teaser).
 *   • RunEntitlement  — an immutable license snapshot captured once per entity ingest and threaded through
 *                       every gate/mask/stamp, so a license verdict landing mid-run can't cause a TOCTOU.
 * ======================================================================================================== */

using System;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Security;

namespace mbiXaddin.Infrastructure.Services
{
    public enum SkipReason
    {
        None,
        Unchanged,            // decision inputs identical to last sync (NOT a content-bytes verification)
        Inactive,
        RegionMismatch,
        LicenseInsufficient,
        // New reasons kept at the end so existing ordinals are unchanged.
        NotDue,               // SyncFreq schedule has not elapsed AND nothing changed
        DeferredNoUrl         // no download URL available (offline cached metadata, or empty SOURCE_URI)
    }

    public sealed class IngestionResult
    {
        public string SourceKey { get; set; }
        public string EntityKey { get; set; }
        public bool Success { get; set; }
        public bool IsTeaser { get; set; }
        public bool IsSkipped { get; set; }
        public SkipReason SkipReason { get; set; }
        public int RowsIngested { get; set; }
        public int RowsSkipped { get; set; }
        public string ErrorMessage { get; set; }
        public TimeSpan Duration { get; set; }

        /// <summary>
        /// The failure is the server's or the sheet's final word, so a retry would repeat it exactly: the
        /// link answered 404/410, is not http(s), returned a web page instead of TSV, or the sheet row is
        /// misconfigured. It still counts as a failed source on the Data button; it does not hold the
        /// first-run setup (issue #30, ruling 3A — see SourceRetryPolicy).
        /// </summary>
        public bool IsPermanentFailure { get; set; }

        public static IngestionResult Ok(string src, string entity, int rows, int skipped, TimeSpan dur, bool teaser = false)
            => new IngestionResult { SourceKey = src, EntityKey = entity, Success = true, IsTeaser = teaser, RowsIngested = rows, RowsSkipped = skipped, Duration = dur };

        public static IngestionResult Fail(string src, string entity, string error)
            => new IngestionResult { SourceKey = src, EntityKey = entity, Success = false, ErrorMessage = error };

        /// <summary>A failure no retry can fix — see <see cref="IsPermanentFailure"/>.</summary>
        public static IngestionResult FailPermanent(string src, string entity, string error)
            => new IngestionResult { SourceKey = src, EntityKey = entity, Success = false, ErrorMessage = error, IsPermanentFailure = true };

        public static IngestionResult Skip(string src, string entity, string reason, SkipReason why)
            => new IngestionResult { SourceKey = src, EntityKey = entity, Success = true, IsSkipped = true, SkipReason = why, ErrorMessage = reason };

        public override string ToString()
        {
            if (IsTeaser) return $"[TEASER] {EntityKey}/{SourceKey}";
            if (IsSkipped) return $"[SKIP:{SkipReason}] {EntityKey}/{SourceKey} → {ErrorMessage}";
            if (!Success) return $"[FAIL] {EntityKey}/{SourceKey} → {ErrorMessage}";
            return $"[OK] {EntityKey}/{SourceKey} → {RowsIngested} rows | {RowsSkipped} dropped | {Duration.TotalSeconds:F1}s";
        }
    }

    /// <summary>
    /// Entitlement snapshot captured ONCE per IngestEntityAsync call and threaded through
    /// GATE 1 → GATE 2 → column masking → tier-resync check → SaveSyncState stamp. This kills
    /// the mid-run TOCTOU where a license verdict lands between Phase 1 (mask decision) and
    /// Phase 2 (state stamp): rows masked at Free but stamped Premium would satisfy the
    /// tier-aware unchanged check forever — re-creating the exact deadlock this fixes.
    /// Region checks stay live on ISecurityContext (the region axis is session-stable).
    /// </summary>
    internal readonly struct RunEntitlement
    {
        public readonly LicenseTier Tier;
        public readonly bool IsActive;
        public readonly bool Verified;

        private RunEntitlement(LicenseTier tier, bool isActive, bool verified)
        {
            Tier = tier;
            IsActive = isActive;
            Verified = verified;
        }

        public static RunEntitlement Capture(ISecurityContext security)
            => new RunEntitlement(security.GetCurrentTier(), security.IsUserActive, security.IsTierVerified);

        /// <summary>Pinned equivalent of SecurityContext's IsActive+weight tier test.</summary>
        public bool Allows(LicenseTier required) => IsActive && (int)Tier >= (int)required;
    }
}
