/* ========================================================================================================
 * FILE: ReconciliationExecutor.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * STEP 3 of the sync pipeline — the reconciliation engine that makes SQLite a perfect mirror of the live
 * Registry after a metadata sync. Extracted out of SyncManager (god-class decomposition #10 / arch review
 * T3) into a focused collaborator with a slim, substitutable surface: the ONLY things it touches are the
 * developer log, a narrow DB store (IReconcileStore), the metadata registry, the security context, and a
 * library-file cleaner. That lets the security-critical gate wiring below be exercised in isolation against
 * a recording double — proving which destructive steps fire under each ReconciliationGate — without the
 * SQLite / Office host. SyncManager owns one instance and delegates to it.
 *
 * INVARIANT: every DESTRUCTIVE step (orphan cleanup, license/region enforcement, watermark save) stays
 * gated by the ReconciliationGate passed in. An untrusted run (cache / offline / unverified) never deletes.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using mbiXaddin.Core.Constants;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Logging;
using mbiXaddin.Core.Models;
using mbiXaddin.Core.Security;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Engines;

namespace mbiXaddin.Infrastructure.Services
{
    /// <summary>
    /// The reconciliation engine (sync STEP 3). Compares the Registry against SQLite and the user context,
    /// then runs each gated destructive step so SQLite mirrors the authoritative Registry. A focused,
    /// unit-testable collaborator of SyncManager.
    /// </summary>
    internal sealed class ReconciliationExecutor
    {
        // Log under the SyncManager source so the developer-log stream is unchanged by the extraction.
        internal const string SourceName = "SyncManager";
        internal const string LicenseStateKey = "_LICENSE_TIER";
        internal const string RegionStateKey = "_USER_REGION";

        private readonly ILoggerService _log;
        private readonly IReconcileStore _db;
        private readonly IMetadataRegistry _registry;
        private readonly ISecurityContext _security;
        private readonly ILibraryFileCleaner _library;

        public ReconciliationExecutor(
            ILoggerService log,
            IReconcileStore db,
            IMetadataRegistry registry,
            ISecurityContext security,
            ILibraryFileCleaner library)
        {
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _security = security ?? throw new ArgumentNullException(nameof(security));
            _library = library ?? throw new ArgumentNullException(nameof(library));
        }

        // ============================================================
        // STEP 3: RECONCILIATION ENGINE
        // ============================================================

        /// <param name="leftOut">Config keys the live fetch left out for a Critical finding (#729) or as a repeated
        /// SOURCE_KEY (#967): orphan cleanup keeps
        /// their tables, states and rows. Null: none.</param>
        internal void Reconcile(SyncReport report, ReconciliationGate gate, LicenseTier tierNow, MetadataOutcome metaOutcome,
            LeftOutConfigKeys leftOut = null)
        {
            leftOut = leftOut ?? LeftOutConfigKeys.None;
            var sw = Stopwatch.StartNew();
            _log.LogInfo($"Reconciliation starting... {gate}", SourceName);

            {
                // Reconciliation diagnostics go to the developer log.

                // tierNow is the run-scoped tier captured by RunAsync — no live re-read here, so the
                // gate decision and the enforcement below always see the SAME tier.
                string userRegion = GetCurrentUserRegion();

                // Load all sync states ONCE — avoids N+1 queries in the loops below.
                // Pre-loaded snapshot is safe here because Reconcile runs on a single
                // thread and no other sync operation can modify state during this method.
                var allStates = _db.GetAllSyncStates();

                // ── 3a/3b: Orphan cleanup — only when the Registry is authoritative (fresh server fetch).
                //           A stale offline snapshot could be missing server-valid tables and wrongly
                //           flag them as orphans, so we preserve everything on a non-fresh run.
                if (gate.AllowOrphanCleanup)
                {
                    report.OrphansRemoved = CleanOrphanTables(leftOut) + CleanOrphanStates(allStates, leftOut);
                }
                else
                {
                    // Name the REAL reason: a healthy 24h-TTL cache hit (defect #1) is not the same as
                    // an offline fallback — conflating them in the log hides which one actually fired.
                    string reason = metaOutcome == MetadataOutcome.Cached
                        ? "metadata served from the 24h TTL cache (no live fetch this run)"
                        : "metadata is a stale offline fallback";
                    _log.LogWarning(
                        $"Orphan cleanup SKIPPED: {reason}. " +
                        "Cached tables preserved to avoid deleting server-valid data.", SourceName);
                }

                // ── 3c: License enforcement — only on a verified tier. Never purge on the Free
                //        safe-default that a failed/absent license check leaves behind.
                if (gate.AllowLicenseEnforcement)
                {
                    report.LicensePurged = EnforceLicense(tierNow, leftOut);
                }
                else
                {
                    _log.LogWarning(
                        "License enforcement SKIPPED: license not verified this session. Cached data " +
                        "preserved until a successful verification confirms a real tier change.", SourceName);
                }

                // ── 3d: Region enforcement — shares the verified-license precondition (region comes
                //        from the verified user profile).
                if (gate.AllowRegionEnforcement)
                {
                    report.RegionPurged = EnforceRegion(userRegion, allStates, leftOut);
                }
                else
                {
                    _log.LogWarning(
                        "Region enforcement SKIPPED: license not verified this session. Cached data " +
                        "preserved until a successful verification confirms a real region change.", SourceName);
                }

                // ── Advance the license/region watermark ONLY on a verified tier, so an unverified
                //    Free-default can never overwrite the true baseline used by the next comparison.
                if (gate.AllowContextWatermarkSave)
                {
                    SaveUserContext(tierNow, userRegion);
                }
                else
                {
                    _log.LogWarning(
                        "User-context watermark NOT advanced: license unverified — preserving last verified baseline.",
                        SourceName);
                }

                // Reconciliation summary → developer log (destructive purges kept at Warning)
                if (report.LicensePurged > 0)
                    _log.LogWarning($"License enforcement: {report.LicensePurged} table(s) purged due to tier downgrade.", SourceName);
                if (report.RegionPurged > 0)
                    _log.LogWarning($"Region enforcement: {report.RegionPurged} table(s) purged due to region change.", SourceName);

                sw.Stop();
            }

            _log.LogInfo(
                $"Reconciliation done ({sw.ElapsedMilliseconds}ms): " +
                $"Orphans={report.OrphansRemoved} LicPurge={report.LicensePurged} " +
                $"RegPurge={report.RegionPurged}", SourceName);
        }

        // ── 3a: ORPHAN TABLES ─────────────────────────────────────

        private int CleanOrphanTables(LeftOutConfigKeys leftOut)
        {
            var registryKeys = new HashSet<string>(
                _registry.GetAll().Select(c => c.EntityKey),
                StringComparer.OrdinalIgnoreCase);

            var sqliteTables = _db.GetTableNames()
                .Where(t => !t.StartsWith("_SYS_", StringComparison.OrdinalIgnoreCase) &&
                             !t.StartsWith("sqlite_", StringComparison.OrdinalIgnoreCase))
                .ToList();

            int removed = 0;
            foreach (var table in sqliteTables)
            {
                if (!registryKeys.Contains(table))
                {
                    // Its definition is left out for a Critical finding, not removed: keep the data (#729).
                    if (leftOut.KeepsTable(table))
                    {
                        _log.LogInfo($"Table '{table}' kept: its SYS_DEFINITIONS row is left out for a critical " +
                                     "finding this sync, so its data stays until the sheet is fixed.", SourceName);
                        continue;
                    }

                    _db.DropTable(table);
                    _db.ClearSyncState(table);
                    _log.LogInfo($"Orphan table removed: '{table}'.", SourceName);
                    removed++;
                }
            }
            return removed;
        }

        // ── 3b: ORPHAN SOURCE STATES ──────────────────────────────

        private int CleanOrphanStates(Dictionary<string, SyncStateRecord> allStates, LeftOutConfigKeys leftOut)
        {
            // Build valid (entity, source) pairs from Registry
            var validPairs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var ctx in _registry.GetAll())
            {
                validPairs.Add(FormatPair(ctx.EntityKey, "*"));
                foreach (var src in ctx.Sources)
                    validPairs.Add(FormatPair(ctx.EntityKey, src.SOURCE_KEY));
            }

            // System keys are always valid
            validPairs.Add(FormatPair(LicenseStateKey, "*"));
            validPairs.Add(FormatPair(RegionStateKey, "*"));
            validPairs.Add(FormatPair("_METADATA_SYNC", "*"));
            validPairs.Add(FormatPair("_TIER1_SCHEMA", "*"));   // schema version — must NEVER be cleaned

            // Iterate the pre-loaded snapshot instead of querying per entity (N+1 → 1).
            int removed = 0;
            int rowsRemovedTotal = 0;
            foreach (var kvp in allStates)
            {
                var state = kvp.Value;

                // Internal bookkeeping records use a leading-underscore EntityKey
                // (e.g. _TIER1_SCHEMA, _METADATA_SYNC, _LICENSE_TIER, _USER_REGION).
                // These are NEVER orphan operational data and must never be cleaned.
                // BUG GUARD: deleting _TIER1_SCHEMA erases the stored schema fingerprint,
                // which makes EnsureTier1Tables perform a DESTRUCTIVE TIER-1 rebuild (DROP
                // TABLE) on the next startup — silently wiping all cached data. Offline can
                // never recover from that. Skipping every "_"-prefixed key future-proofs this.
                if (!string.IsNullOrEmpty(state.EntityKey) && state.EntityKey.StartsWith("_"))
                    continue;

                if (!validPairs.Contains(FormatPair(state.EntityKey, state.SourceKey)))
                {
                    // Its definition or source is left out (a Critical finding, #729, or a repeated SOURCE_KEY, #967),
                    // not removed: keep it.
                    if (leftOut.KeepsState(state.EntityKey, state.SourceKey))
                    {
                        _log.LogInfo($"Rows of '{state.EntityKey}' from source '{state.SourceKey}' kept: its config " +
                                     "row is left out this sync (a critical finding or a repeated SOURCE_KEY).", SourceName);
                        continue;
                    }

                    _db.DeleteSyncState(state.EntityKey, state.SourceKey);

                    // Defect #8: a removed/deactivated source's ROWS must go too, not just its state.
                    // Targeted, gated (this whole method runs only under AllowOrphanCleanup) delete by
                    // provenance — only rows this source wrote; NULL/legacy rows are never touched. The
                    // "*" schema-anchor state is always in validPairs, so it never reaches here.
                    int orphanRows = _db.DeleteRowsForSource(state.EntityKey, state.SourceKey);
                    if (orphanRows > 0)
                    {
                        rowsRemovedTotal += orphanRows;
                        // Destructive deletion — record it prominently in the developer log.
                        _log.LogWarning(
                            $"Orphan rows deleted: {orphanRows} row(s) from '{state.EntityKey}' whose source " +
                            $"'{state.SourceKey}' is no longer active.", SourceName);
                    }

                    _log.LogDebug(
                        $"Orphan state deleted: {state.EntityKey}/{state.SourceKey}.", SourceName);
                    removed++;
                }
            }

            if (rowsRemovedTotal > 0)
                _log.LogDebug($"Orphan-row cleanup: {rowsRemovedTotal} row(s) removed across removed sources.", SourceName);

            return removed;
        }

        // ── 3c: LICENSE ENFORCEMENT ───────────────────────────────

        private int EnforceLicense(LicenseTier currentTier, LeftOutConfigKeys leftOut)
        {
            try
            {
                var stored = _db.GetSyncState(LicenseStateKey);
                string prev = stored?.SourceVersion;

                LicenseTier previousTier;
                if (string.IsNullOrEmpty(prev) || !Enum.TryParse(prev, out previousTier))
                    return 0;

                if (currentTier == previousTier) return 0;

                _log.LogInfo($"License: {previousTier} → {currentTier}.", SourceName);

                // Downgrade or expiry → purge
                if ((int)currentTier < (int)previousTier)
                {
                    int purged = 0;
                    foreach (var ctx in _registry.GetAll())
                    {
                        if ((int)ctx.Definition.LICENSE_TIER > (int)currentTier)
                        {
                            _db.DropTable(ctx.EntityKey);
                            _db.ClearSyncState(ctx.EntityKey);

                            // Any entity with a download-URL role keeps FILES on disk (under
                            // LibraryDir/<display>) — delete them so out-of-license content does not linger,
                            // whether or not the entity is explicitly tagged ENTITY_TYPE=DOCUMENT_LIBRARY.
                            if (ctx.ColumnByRole.ContainsKey(SemanticRole.MENU_URL) ||
                                ctx.ColumnByRole.ContainsKey(SemanticRole.MENU_DRIVE_URL))
                                _library.DeleteLibraryFiles(ctx.DisplayName);

                            _log.LogInfo(
                                $"License purge: '{ctx.EntityKey}' (needs {ctx.Definition.LICENSE_TIER}).",
                                SourceName);
                            purged++;
                        }
                    }

                    // A table kept because its definition is left out this sync (#729) has no tier to compare:
                    // on a downgrade it goes, so no paid data outlives the licence. Fixing the row re-downloads it.
                    foreach (var def in leftOut.Definitions)
                    {
                        if (!_db.TableExists(def.Key)) continue;
                        _db.DropTable(def.Key);
                        _db.ClearSyncState(def.Key);
                        if (!string.IsNullOrWhiteSpace(def.Value)) _library.DeleteLibraryFiles(def.Value);
                        _log.LogInfo(
                            $"License purge: '{def.Key}' (its definition is left out this sync, so its tier is unknown).",
                            SourceName);
                        purged++;
                    }
                    return purged;
                }

                // Upgrade → clear sync states to force re-sync with new columns. Also truncate any leftover
                // TEASER placeholder row: for non-ReplaceAll strategies the re-sync insert is "OR IGNORE",
                // so the dummy teaser PK would silently block the real rows. Truncating (the re-sync
                // repopulates from the server) guarantees the real data replaces the teaser.
                foreach (var ctx in _registry.GetAll())
                {
                    if ((int)ctx.Definition.LICENSE_TIER > (int)previousTier &&
                        (int)ctx.Definition.LICENSE_TIER <= (int)currentTier)
                    {
                        if (_db.TableExists(ctx.EntityKey))
                            _db.TruncateTable(ctx.EntityKey);
                        _db.ClearSyncState(ctx.EntityKey);
                        _log.LogDebug(
                            $"License upgrade: '{ctx.EntityKey}' cleared (state + any teaser row) for re-sync.",
                            SourceName);
                    }
                }

                return 0;
            }
            catch (Exception ex)
            {
                _log.LogWarning($"License enforcement failed: {ex.Message}", SourceName);
                return 0;
            }
        }

        // ── 3d: REGION ENFORCEMENT ────────────────────────────────

        private int EnforceRegion(string currentRegion,
            Dictionary<string, SyncStateRecord> allStates, LeftOutConfigKeys leftOut)
        {
            try
            {
                var stored = _db.GetSyncState(RegionStateKey);
                string prevRegion = stored?.SourceVersion;

                if (string.IsNullOrEmpty(prevRegion)) return 0;
                if (string.Equals(prevRegion, currentRegion, StringComparison.OrdinalIgnoreCase))
                    return 0;

                _log.LogInfo($"Region: {prevRegion} → {currentRegion}.", SourceName);

                int purged = 0;
                // The registered tables, plus any kept because its definition is left out this sync (#729), so a
                // left-out table's other-region rows go like everyone else's.
                var tables = _registry.GetAll().Select(c => c.EntityKey)
                    .Concat(leftOut.Definitions.Select(d => d.Key))
                    .Distinct(StringComparer.OrdinalIgnoreCase);
                foreach (var table in tables)
                {
                    // Filter the pre-loaded snapshot instead of re-querying per entity.
                    var states = allStates.Values
                        .Where(s => string.Equals(s.EntityKey, table,
                            StringComparison.OrdinalIgnoreCase))
                        .Where(s => s.SourceKey != "*" && s.SyncStatus == "SYNCED")
                        .ToList();

                    // Region matching is delegated to the single source of truth (ISecurityContext),
                    // which also handles Admin/Global correctly — no reinvented copy that can diverge.
                    bool hasStaleData = states.Any(s =>
                        !string.IsNullOrEmpty(s.SourceRegion) &&
                        !_security.IsRegionMatch(s.SourceRegion));

                    if (hasStaleData && _db.TableExists(table))
                    {
                        _db.TruncateTable(table);
                        _db.ClearSyncState(table);
                        _log.LogInfo($"Region purge: '{table}'.", SourceName);
                        purged++;
                    }
                }

                return purged;
            }
            catch (Exception ex)
            {
                _log.LogWarning($"Region enforcement failed: {ex.Message}", SourceName);
                return 0;
            }
        }

        // ── SAVE/GET USER CONTEXT ─────────────────────────────────

        private void SaveUserContext(LicenseTier tier, string region)
        {
            _db.SetSyncState(new SyncStateRecord
            {
                EntityKey = LicenseStateKey,
                SourceKey = "*",
                SourceVersion = tier.ToString(),
                UserTier = tier.ToString(),
                SyncStatus = SyncStatus.LicenseCheck,
                SyncedAt = DateTime.UtcNow
            });

            _db.SetSyncState(new SyncStateRecord
            {
                EntityKey = RegionStateKey,
                SourceKey = "*",
                SourceVersion = region,
                UserRegion = region,
                SyncStatus = SyncStatus.RegionCheck,
                SyncedAt = DateTime.UtcNow
            });
        }

        /// <summary>The active user's region for enforcement — "EG" / "SA" / "GLOBAL" (inactive → GLOBAL).</summary>
        internal string GetCurrentUserRegion()
        {
            return _security.IsUserActive
                ? _security.GetCurrentRegion()
                : "GLOBAL";
        }

        internal static string FormatPair(string entity, string source)
            => $"{entity}|{source}";
    }
}
