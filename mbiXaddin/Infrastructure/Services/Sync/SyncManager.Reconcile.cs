/* ========================================================================================================
 * FILE: SyncManager.Reconcile.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * Partial of SyncManager (god-class decomposition #10): STEP 3 — the reconciliation engine that makes SQLite
 * a perfect mirror of the live Registry after a metadata sync. Split out of the main file so the run
 * pipeline and the reconcile/enforce/cleanup logic stay separately readable. This is the SAME class — every
 * field (_log/_db/_registry/_security/…) and const it uses lives in the main file; a partial split keeps
 * behaviour identical by construction.
 *
 * Holds: Reconcile (orchestrates 3a-3d), CleanOrphanTables, CleanOrphanStates (+ #8 targeted row deletes),
 * EnforceLicense, EnforceRegion, SaveUserContext, GetUserRegion. All DESTRUCTIVE steps stay gated by the
 * ReconciliationGate passed in — an untrusted (cache/offline/unverified) run never deletes.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.Core;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Models;
using mbiXaddin.Core.Validation;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Engines;
using mbiXaddin.Infrastructure.Pipeline;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Security;
using mbiXaddin.Infrastructure.UI;
using mbiXaddin.Core.Security;

namespace mbiXaddin.Infrastructure.Services
{
    public partial class SyncManager
    {
        // ============================================================
        // STEP 3: RECONCILIATION ENGINE
        // ============================================================

        private void Reconcile(SyncReport report, ReconciliationGate gate, LicenseTier tierNow, MetadataOutcome metaOutcome)
        {
            var sw = Stopwatch.StartNew();
            _log.LogInfo($"Reconciliation starting... {gate}", SourceName);

            using (var session = _pipeLog.BeginSession("_RECONCILIATION"))
            {
                session.LogSyncStart("Reconciliation engine starting.");

                // tierNow is the run-scoped tier captured by RunAsync — no live re-read here, so the
                // gate decision and the enforcement below always see the SAME tier.
                string userRegion = GetUserRegion();

                // Load all sync states ONCE — avoids N+1 queries in the loops below.
                // Pre-loaded snapshot is safe here because Reconcile runs on a single
                // thread and no other sync operation can modify state during this method.
                var allStates = _db.GetAllSyncStates();

                // ── 3a/3b: Orphan cleanup — only when the Registry is authoritative (fresh server fetch).
                //           A stale offline snapshot could be missing server-valid tables and wrongly
                //           flag them as orphans, so we preserve everything on a non-fresh run.
                if (gate.AllowOrphanCleanup)
                {
                    report.OrphansRemoved = CleanOrphanTables() + CleanOrphanStates(allStates, session);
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
                    session.LogSyncSkip($"Orphan cleanup skipped — {reason}.");
                }

                // ── 3c: License enforcement — only on a verified tier. Never purge on the Free
                //        safe-default that a failed/absent license check leaves behind.
                if (gate.AllowLicenseEnforcement)
                {
                    report.LicensePurged = EnforceLicense(tierNow);
                }
                else
                {
                    _log.LogWarning(
                        "License enforcement SKIPPED: license not verified this session. Cached data " +
                        "preserved until a successful verification confirms a real tier change.", SourceName);
                    session.LogSyncSkip("License enforcement skipped — license unverified this session.");
                }

                // ── 3d: Region enforcement — shares the verified-license precondition (region comes
                //        from the verified user profile).
                if (gate.AllowRegionEnforcement)
                {
                    report.RegionPurged = EnforceRegion(userRegion, allStates);
                }
                else
                {
                    session.LogSyncSkip("Region enforcement skipped — license unverified this session.");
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

                // Log reconciliation summary to pipeline
                if (report.OrphansRemoved > 0)
                    session.LogInfo($"Orphan cleanup: {report.OrphansRemoved} table(s)/state(s) removed.");
                if (report.LicensePurged > 0)
                    session.LogWarning($"License enforcement: {report.LicensePurged} table(s) purged due to tier downgrade.");
                if (report.RegionPurged > 0)
                    session.LogWarning($"Region enforcement: {report.RegionPurged} table(s) purged due to region change.");

                sw.Stop();
                session.LogSyncEnd(true, null,
                    $"Reconciliation complete in {sw.ElapsedMilliseconds}ms: " +
                    $"Orphans={report.OrphansRemoved} LicPurge={report.LicensePurged} RegPurge={report.RegionPurged}.");
            }

            _log.LogInfo(
                $"Reconciliation done ({sw.ElapsedMilliseconds}ms): " +
                $"Orphans={report.OrphansRemoved} LicPurge={report.LicensePurged} " +
                $"RegPurge={report.RegionPurged}", SourceName);
        }

        // ── 3a: ORPHAN TABLES ─────────────────────────────────────

        private int CleanOrphanTables()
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
                    _db.DropTable(table);
                    _db.ClearSyncState(table);
                    _log.LogInfo($"Orphan table removed: '{table}'.", SourceName);
                    removed++;
                }
            }
            return removed;
        }

        // ── 3b: ORPHAN SOURCE STATES ──────────────────────────────

        private int CleanOrphanStates(Dictionary<string, SyncStateRecord> allStates, PipelineSession session)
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
                    _db.DeleteSyncState(state.EntityKey, state.SourceKey);

                    // Defect #8: a removed/deactivated source's ROWS must go too, not just its state.
                    // Targeted, gated (this whole method runs only under AllowOrphanCleanup) delete by
                    // provenance — only rows this source wrote; NULL/legacy rows are never touched. The
                    // "*" schema-anchor state is always in validPairs, so it never reaches here.
                    int orphanRows = _db.DeleteRowsForSource(state.EntityKey, state.SourceKey);
                    if (orphanRows > 0)
                    {
                        rowsRemovedTotal += orphanRows;
                        _log.LogInfo(
                            $"Orphan rows removed: {orphanRows} from '{state.EntityKey}' " +
                            $"(source '{state.SourceKey}' no longer active).", SourceName);
                        // Surface this destructive deletion in the LIVE ETL trace (owner notes 4/5), not
                        // just the dev log — a removed source's rows disappearing must be observable.
                        session?.LogWarning(
                            $"Orphan rows deleted: {orphanRows} row(s) from '{state.EntityKey}' whose source " +
                            $"'{state.SourceKey}' is no longer active.");
                    }

                    _log.LogDebug(
                        $"Orphan state deleted: {state.EntityKey}/{state.SourceKey}.", SourceName);
                    removed++;
                }
            }

            if (rowsRemovedTotal > 0)
                session?.LogInfo($"Orphan-row cleanup: {rowsRemovedTotal} row(s) removed across removed sources.");

            return removed;
        }

        // ── 3c: LICENSE ENFORCEMENT ───────────────────────────────

        private int EnforceLicense(LicenseTier currentTier)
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
                            // whether or not the entity is explicitly tagged ENTITY_TYPE=LIBRARY.
                            if (ctx.ColumnByRole.ContainsKey(SemanticRole.MENU_URL) ||
                                ctx.ColumnByRole.ContainsKey(SemanticRole.MENU_DRIVE_URL))
                                _download.DeleteLibraryFiles(ctx.DisplayName);

                            _log.LogInfo(
                                $"License purge: '{ctx.EntityKey}' (needs {ctx.Definition.LICENSE_TIER}).",
                                SourceName);
                            purged++;
                        }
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
            Dictionary<string, SyncStateRecord> allStates)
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
                foreach (var ctx in _registry.GetAll())
                {
                    // Filter the pre-loaded snapshot instead of re-querying per entity.
                    var states = allStates.Values
                        .Where(s => string.Equals(s.EntityKey, ctx.EntityKey,
                            StringComparison.OrdinalIgnoreCase))
                        .Where(s => s.SourceKey != "*" && s.SyncStatus == "SYNCED")
                        .ToList();

                    // Region matching is delegated to the single source of truth (ISecurityContext),
                    // which also handles Admin/Global correctly — no reinvented copy that can diverge.
                    bool hasStaleData = states.Any(s =>
                        !string.IsNullOrEmpty(s.SourceRegion) &&
                        !_security.IsRegionMatch(s.SourceRegion));

                    if (hasStaleData && _db.TableExists(ctx.EntityKey))
                    {
                        _db.TruncateTable(ctx.EntityKey);
                        _db.ClearSyncState(ctx.EntityKey);
                        _log.LogInfo($"Region purge: '{ctx.EntityKey}'.", SourceName);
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
                SyncStatus = "LICENSE_CHECK",
                SyncedAt = DateTime.UtcNow
            });

            _db.SetSyncState(new SyncStateRecord
            {
                EntityKey = RegionStateKey,
                SourceKey = "*",
                SourceVersion = region,
                UserRegion = region,
                SyncStatus = "REGION_CHECK",
                SyncedAt = DateTime.UtcNow
            });
        }

        private string GetUserRegion()
        {
            return _security.IsUserActive
                ? _security.GetCurrentRegion()   // ← "EG" أو "SA" أو "GLOBAL"
                : "GLOBAL";
        }
    }
}
