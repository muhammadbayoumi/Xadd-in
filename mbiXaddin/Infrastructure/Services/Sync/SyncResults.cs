/* ========================================================================================================
 * FILE: SyncResults.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * The result/report value types produced by SyncManager, extracted from SyncManager.cs (god-class
 * decomposition #10) so the manager file holds orchestration only:
 *
 *   • EntitySyncResult — the outcome of syncing one entity (ok/fail/skip/teaser + counts).
 *   • SyncReport       — the aggregate of a full run (per-entity results + timing + status-bar summary).
 *   • MetadataOutcome  — how the metadata step resolved (Fresh / Cached / Stale / Failed).
 *   • SyncOutcome      — the single coordinator's return (full-run / single-entity / offline / busy).
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Linq;

namespace mbiXaddin.Infrastructure.Services
{
    // ============================================================
    // RESULT TYPES
    // ============================================================

    public sealed class EntitySyncResult
    {
        public string EntityKey { get; set; }
        public bool Success { get; set; }
        public bool Skipped { get; set; }
        public bool IsTeaser { get; set; }
        public int RowsIngested { get; set; }
        public string FailReason { get; set; }
        public TimeSpan Duration { get; set; }

        public int SourcesTotal { get; set; }
        public int SourcesSynced { get; set; }
        public int SourcesFailed { get; set; }
        public int SourcesUnchanged { get; set; }
        public int SourcesBlocked { get; set; }
        public int SourcesInactive { get; set; }
        public int SourcesNotDue { get; set; }    // schedule not elapsed (and nothing changed)
        public int SourcesDeferred { get; set; }  // deferred — no download URL available yet

        public override string ToString()
        {
            if (!Success && !Skipped) return $"[FAIL] {EntityKey} — {FailReason}";
            if (IsTeaser) return $"[TEASER] {EntityKey}";
            if (Skipped) return $"[SKIP] {EntityKey} — {FailReason}";
            return $"[OK] {EntityKey} — {RowsIngested} rows | " +
                   $"synced={SourcesSynced} unchanged={SourcesUnchanged} notDue={SourcesNotDue} " +
                   $"deferred={SourcesDeferred} blocked={SourcesBlocked} inactive={SourcesInactive} " +
                   $"failed={SourcesFailed} | {Duration.TotalSeconds:F1}s";
        }
    }

    public sealed class SyncReport
    {
        private readonly List<EntitySyncResult> _results = new List<EntitySyncResult>();

        public DateTime StartedAt { get; } = DateTime.Now;
        public DateTime? FinishedAt { get; private set; }
        public bool WasOnline { get; set; }
        public bool MetadataSynced { get; set; }
        public string FailReason { get; set; }

        /// <summary>
        /// True when the user started this run themselves (the Data button, "Update Table") rather than
        /// it being the boot sync or a scheduled one. Carried through to the UI snapshot because some
        /// messages are only worth showing for a run the user did not ask for — someone who just clicked
        /// "Update Data" already knows the data is changing.
        /// </summary>
        public bool IsUserAction { get; set; }

        // Reconciliation stats
        public int OrphansRemoved { get; set; }
        public int LicensePurged { get; set; }
        public int RegionPurged { get; set; }

        // Reconciliation gating — true when destructive steps were SKIPPED because the run was not
        // fully trusted: license not verified this session, and/or metadata served from a stale cache.
        // Surfaced to the user (status bar) so a degraded, data-preserving run is visible, not silent.
        public bool LicenseUnverified { get; set; }
        /// <summary>Unverified but running on the RSA-signed offline proof (grace window) — honest wording for the status bar.</summary>
        public bool LicenseCachedGrace { get; set; }
        public bool MetadataStale { get; set; }

        /// <summary>
        /// The run ingested NOTHING because the licence tier was genuinely unknown — no verified verdict
        /// this session and no valid signed offline proof, so the kernel was on the Free safe default.
        ///
        /// Distinct from <see cref="LicenseUnverified"/>, which means "we DID ingest, at a known tier
        /// that simply was not re-verified online". A withheld run is unverified too, so both flags are
        /// true together — which is why the status-bar chain below is an else-if and this one leads.
        /// Cached data is untouched and fully readable; only new ingestion was withheld.
        /// </summary>
        public bool SyncWithheld { get; set; }

        public IReadOnlyList<EntitySyncResult> Results => _results;

        public int TotalEntities => _results.Count;
        public int Passed => _results.Count(r => r.Success && !r.Skipped && !r.IsTeaser);
        public int Failed => _results.Count(r => !r.Success && !r.Skipped);
        public int Skipped => _results.Count(r => r.Skipped);
        public int Teasers => _results.Count(r => r.IsTeaser);

        public int TotalSources => _results.Sum(r => r.SourcesTotal);
        public int SourcesSynced => _results.Sum(r => r.SourcesSynced);
        public int SourcesFailed => _results.Sum(r => r.SourcesFailed);
        public int SourcesUnchanged => _results.Sum(r => r.SourcesUnchanged);
        public int SourcesBlocked => _results.Sum(r => r.SourcesBlocked);
        public int SourcesInactive => _results.Sum(r => r.SourcesInactive);
        public int SourcesNotDue => _results.Sum(r => r.SourcesNotDue);
        public int SourcesDeferred => _results.Sum(r => r.SourcesDeferred);

        public bool AllDone => Failed == 0 && SourcesFailed == 0;
        public bool IsAborted => !string.IsNullOrEmpty(FailReason);
        public TimeSpan Duration => FinishedAt.HasValue ? FinishedAt.Value - StartedAt : TimeSpan.Zero;

        internal void Add(EntitySyncResult r) { if (r != null) _results.Add(r); }
        /// <summary>
        /// Stamps the finish time. Set-once: STEP 5 calls this before snapshotting the report (so the
        /// snapshot carries a real FinishedAt and a real Duration), and the finally block calls it
        /// again to cover the paths that never reach STEP 5. The first call is the one that counts.
        /// </summary>
        internal void Complete() { if (!FinishedAt.HasValue) FinishedAt = DateTime.Now; }

        public override string ToString()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append($"[SyncReport] {(AllDone && !IsAborted ? "SUCCESS" : "PARTIAL")} | ");
            sb.Append($"Sources={TotalSources} Synced={SourcesSynced} Unchanged={SourcesUnchanged} ");
            sb.Append($"Blocked={SourcesBlocked} Failed={SourcesFailed} Teasers={Teasers}");
            if (OrphansRemoved > 0) sb.Append($" Orphans={OrphansRemoved}");
            if (LicensePurged > 0) sb.Append($" LicPurge={LicensePurged}");
            if (RegionPurged > 0) sb.Append($" RegPurge={RegionPurged}");
            sb.Append($" | {Duration.TotalSeconds:F1}s");
            if (IsAborted) sb.Append($" | ABORTED: {FailReason}");
            return sb.ToString();
        }

        public string ToStatusBarString()
        {
            var parts = new System.Text.StringBuilder();
            // Lead with the degraded-mode note so a data-preserving skip is the first thing the user sees.
            // SyncWithheld outranks the other two: they mean "we synced, on a tier we trust but did not
            // re-verify", this means "we synced nothing at all". A withheld run also sets
            // LicenseUnverified, so appending both would read "held ... | cached — license unverified".
            if (SyncWithheld) parts.Append("held — licence not confirmed | ");
            else if (LicenseCachedGrace) parts.Append("offline entitlement (grace) | ");
            else if (LicenseUnverified) parts.Append("cached — license unverified | ");
            else if (MetadataStale) parts.Append("cached metadata | ");
            if (SourcesSynced > 0) parts.Append(SourcesSynced).Append(" synced | ");
            if (SourcesUnchanged > 0) parts.Append(SourcesUnchanged).Append(" unchanged | ");
            if (SourcesBlocked > 0) parts.Append(SourcesBlocked).Append(" blocked | ");
            if (SourcesNotDue > 0) parts.Append(SourcesNotDue).Append(" not due | ");
            if (SourcesDeferred > 0) parts.Append(SourcesDeferred).Append(" deferred | ");
            if (SourcesFailed > 0) parts.Append(SourcesFailed).Append(" failed | ");
            if (Teasers > 0) parts.Append(Teasers).Append(" teaser | ");
            if (OrphansRemoved > 0) parts.Append(OrphansRemoved).Append(" cleaned | ");
            if (parts.Length > 3) parts.Length -= 3;
            return parts.Length > 0 ? parts.ToString() : "Nothing to sync";
        }
    }

    /// <summary>
    /// Outcome of the metadata phase, in order of decreasing trust:
    ///   • Fresh  — rebuilt from a LIVE server fetch this run (authoritative for orphan deletion).
    ///   • Cached — served from the 24h SQLite TTL cache without a network fetch (defect #1). Usable
    ///              for reads, but NOT authoritative: it must never drive destructive orphan cleanup.
    ///   • Stale  — an OFFLINE SQLite fallback after a failed live fetch (also non-authoritative).
    ///   • Failed — no usable metadata at all.
    /// Only Fresh opens ReconciliationGate.AllowOrphanCleanup; Cached and Stale are kept distinct so
    /// logs/reports can name the real reason ("cached within TTL" vs "offline fallback").
    /// </summary>
    internal enum MetadataOutcome { Fresh, Cached, Stale, Failed }

    /// <summary>
    /// Result of SyncManager.ExecuteAsync — carries the full-sync report OR the per-entity result
    /// (whichever the request produced), plus whether the run observed the device offline and whether
    /// it was rejected by the single-flight guard. The thin RunAsync/SyncEntityAsync shims read the
    /// relevant field; callers that also need the offline signal use ExecuteAsync directly.
    /// </summary>
    public sealed class SyncOutcome
    {
        public SyncReport Report { get; }
        public EntitySyncResult Entity { get; }
        public bool WasOffline { get; }
        public bool WasBusy { get; }

        private SyncOutcome(SyncReport report, EntitySyncResult entity, bool wasOffline, bool wasBusy)
        {
            Report = report;
            Entity = entity;
            WasOffline = wasOffline;
            WasBusy = wasBusy;
        }

        public static SyncOutcome ForFull(SyncReport report, bool wasOffline)
            => new SyncOutcome(report, null, wasOffline, false);

        public static SyncOutcome ForEntity(EntitySyncResult entity, bool wasOffline)
            => new SyncOutcome(null, entity, wasOffline, false);

        /// <summary>
        /// Single-flight rejected the run. Provides the busy-shaped Report or Entity so the shims still
        /// return a non-null value of the expected kind.
        /// </summary>
        public static SyncOutcome Busy(SyncRequest request)
        {
            if (request.Kind == SyncKind.Entity)
            {
                return new SyncOutcome(null, new EntitySyncResult
                {
                    EntityKey = request.EntityKey,
                    Skipped = true,
                    FailReason = "Another sync is already in progress."
                }, false, true);
            }

            var busy = new SyncReport { FailReason = "Another sync is already in progress." };
            busy.Complete();
            return new SyncOutcome(busy, null, false, true);
        }
    }
}
