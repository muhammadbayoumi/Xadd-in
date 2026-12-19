/* ========================================================================================================
 * FILE: DataIngestionService.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * PIPELINE (per source):
 *   Gate 1 → Table security     (CanOpenTable)
 *   Gate 2 → Source security    (CanSyncSource)
 *   Step 0 → Decision check     (_SYS_SYNC_STATE — skip if nothing changed)
 *   Step 1 → EnsurePhysicalSchema (SchemaHash drift detection)
 *   Step 2 → Stream TSV to disk  (HttpClientService.DownloadToFileAsync — bounded memory, defect #7)
 *   Step 3 → Read header         (StreamingTsvReader; rows streamed lazily in Phase 2)
 *   Step 4 → BuildExecutionPlan  (compiled once per source)
 *   Step 5 → ExecuteMapping      (transform + cast per row)
 *   Step 6 → ApplySourceWrite    (atomic SourceWriteSession — transactional BulkInsert)
 *   Step 7 → SaveSyncState       (decision snapshot, stamped inside the same write transaction)
 *
 * FIXES APPLIED:
 *   P0-3  → EnsurePhysicalSchema uses ALL PersistedColumns (no IS_VISIBLE filter)
 *   P1-2  → Fingerprint replaced by DecisionHash (no license tier in source fingerprint)
 *   P1-3  → Empty row detection optimized (sample first 3 cells, not All())
 *   NEW   → Uses _SYS_SYNC_STATE + SchemaHash for drift detection
 * ======================================================================================================== */

using mbiXaddin.Core;
using mbiXaddin.Core.Constants;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Models;
using mbiXaddin.Core.Security;
using mbiXaddin.Core.Setup;
using mbiXaddin.Core.Utils;
using mbiXaddin.Core.Validation;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Core.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.UI;
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace mbiXaddin.Infrastructure.Services
{
    // Result and entitlement value types (SkipReason / IngestionResult / RunEntitlement) live in
    // IngestionResult.cs — extracted so this file holds orchestration only.

    // ============================================================
    // SERVICE
    // ============================================================

    // Split across files (god-class decomposition #10): the row-mapping methods (BuildExecutionPlan /
    // ExecuteMapping / ValidateRawSample / MapRow) live in DataIngestionService.Mapping.cs. Same class —
    // this file keeps the two-phase orchestration; the partial keeps the mapping hot path.
    public partial class DataIngestionService
    {
        private const string SourceName = "Ingestion";
        private const int MaxErrorLogs = 50;

        // Sampled raw-row validation: cap how many rows per source get the full per-cell
        // ValidateRawRow pass, so the hot-path cost stays flat regardless of row count. The
        // all-rows failure picture is already captured by MapRow's per-column diagnostics;
        // this sample adds the structured per-cell findings (ErrorCode + mandatory-empty).
        private const int MaxValidateSampleRows = 50;
        // Placeholder written into a masked (higher-tier) cell during ingest (GATE 3), so premium data
        // never touches SQLite for a lower-tier user. Display is handled at render time by ExportEngine.
        private const string TeaserText = "Upgrade Required";

        // ── Parallel HTTP download limit ──────────────────────────────
        // Caps how many sources download in parallel inside IngestEntityAsync. Balances:
        //   - faster sync for multi-source tables (5-10x vs sequential)
        //   - not flooding the server with concurrent requests (rate-limit protection)
        // Defect #7: each download now STREAMS to a staging file (peak ~one HTTP buffer, not ~1x the TSV),
        // so memory is no longer the reason for the cap — it is purely rate-limit/connection courtesy now.
        // The 2-on-32-bit / 3-on-64-bit split is kept as a conservative default (no server-flooding risk).
        // Used by PrepareSourceAsync via _httpSemaphore.
        private static readonly int MaxParallelDownloads = Environment.Is64BitProcess ? 3 : 2;

        // Defect #7 (disk safety guard): with end-to-end streaming, peak memory is one batch regardless of
        // source size, so the old OOM-motivated character cap is gone. What remains is a DISK-fill backstop:
        // a misconfigured/wrong URL returning gigabytes would otherwise fill the staging disk. The ceiling
        // is set FAR above any legitimate source (reference data stays well under this), so it never rejects
        // a real source — it only trips on a pathological response. Bitness-independent (disk, not memory).
        private const long MaxSourceBytes = 1L * 1024 * 1024 * 1024; // 1 GiB on disk

        // Rows mapped-and-inserted per batch in the streamed write (defect #13). One batch sits in memory
        // at a time inside a single transaction, so this trades a little insert overhead for bounded peak.
        private const int MappingBatchSize = 5000;

        private readonly ILoggerService _log;
        private readonly IHttpClientService _http;
        private readonly LocalDbManager _db;
        private readonly SqlBuilderService _sql;
        private readonly IStatusBarService _statusBar;
        private readonly ISecurityContext _security;
        private readonly ValidationOrchestrator _validator;

        // Hoisted once so the per-cell DataSanitizer.ApplyTransformChain call does not allocate a fresh
        // warning closure for every transformed cell (SourceName is a const, _log is readonly).
        private readonly Action<string> _sanitizerWarn;

        // Shared semaphore — throttles parallel HTTP downloads across ALL IngestEntityAsync calls.
        // Sharing this semaphore across all entities guarantees that the maximum concurrent requests
        // is MaxParallelDownloads at the whole-application level, not per-entity.
        private static readonly SemaphoreSlim _httpSemaphore =
            new SemaphoreSlim(MaxParallelDownloads, MaxParallelDownloads);


        public DataIngestionService(
            ILoggerService log,
            IHttpClientService http,
            LocalDbManager db,
            SqlBuilderService sql,
            IStatusBarService statusBar,
            ISecurityContext security,
            ValidationOrchestrator validator)
        {
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _http = http ?? throw new ArgumentNullException(nameof(http));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _sql = sql ?? throw new ArgumentNullException(nameof(sql));
            _statusBar = statusBar ?? throw new ArgumentNullException(nameof(statusBar));
            _security = security ?? throw new ArgumentNullException(nameof(security));
            _validator = validator ?? throw new ArgumentNullException(nameof(validator));

            _sanitizerWarn = msg => _log.LogWarning(msg, SourceName);
        }

        // ============================================================
        // PUBLIC API
        // ============================================================

        public async Task<List<IngestionResult>> IngestEntityAsync(
            TableMetadataContext context,
            IStatusScope parentScope = null,
            bool forceSync = false,
            bool isUserAction = false,
            CancellationToken ct = default)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));

            var results = new List<IngestionResult>();

            // ONE immutable entitlement per entity ingest — every gate, mask and stamp below reads
            // THIS snapshot, never the live volatile static (see RunEntitlement doc).
            var ent = RunEntitlement.Capture(_security);

            // ── GATE 1: Table-level security ──
            bool tableAllowed = context.Definition.LICENSE_TIER == LicenseTier.Free
                ? context.IsActive
                : ent.Allows(context.Definition.LICENSE_TIER) && context.IsActive;

            if (!tableAllowed)
            {
                // TEASER (TASK-006) is now RENDER-TIME: ExportEngine shows the locked columns (🔒) and
                // synthesises placeholder rows on demand from metadata. So we do NOT sync a higher-tier
                // entity or store a fake teaser row here — that kept premium tables out of SQLite and
                // avoids the teaser-row-blocks-real-data trap entirely.
                _log.LogInfo(
                    $"'{context.EntityKey}' not synced (requires {context.Definition.LICENSE_TIER}); rendered as a teaser on open.",
                    SourceName);
                return results;
            }

            if (!context.HasActiveSources)
            {
                if (_db.TableExists(context.EntityKey))
                {
                    _db.TruncateTable(context.EntityKey);
                    _log.LogError(
                        $"[CONFIG ERROR] Table '{context.EntityKey}' exists in Metadata but has ZERO active sources in 'DataSource' sheet. " +
                        $"This table will appear EMPTY in Excel until a source is linked.",
                        null,
                        SourceName);
                }
                return results;
            }

            // ── Schema check once per entity ──
            EnsurePhysicalSchema(context);

            // Defect #8: ensure the row-provenance column exists (idempotent, additive) so every write
            // below can stamp which source produced each row — enabling precise deletion of a removed
            // source's rows during reconciliation. Runs after the table is guaranteed to exist.
            _db.EnsureProvenanceColumn(context.EntityKey);

            // ── Clear a lingering TEASER before real ingestion ──
            // A prior run may have written a teaser (dummy PK row + SourceKey="TEASER" state) while this
            // entity was locked. Now that it is allowed, that dummy row must go FIRST: non-ReplaceAll
            // strategies insert with "OR IGNORE", so the dummy PK would silently block the real rows and
            // the user would keep seeing "Upgrade Required". (The license-upgrade path also truncates in
            // SyncManager.EnforceLicense; this covers transitions where the TEASER state survives to here.)
            var teaserState = _db.GetSyncState(context.EntityKey, "TEASER");
            if (teaserState != null &&
                string.Equals(teaserState.SyncStatus, "TEASER", StringComparison.OrdinalIgnoreCase))
            {
                if (_db.TableExists(context.EntityKey))
                    _db.TruncateTable(context.EntityKey);
                _db.DeleteSyncState(context.EntityKey, "TEASER");
                _log.LogInfo($"Cleared stale teaser data for '{context.EntityKey}' before real ingestion.", SourceName);
            }

            // ── ReplaceAll state ──
            var replaceState = new ReplaceAllState();

            // ══════════════════════════════════════════════════════════════
            // PHASE 1: PARALLEL PREPARATION
            // ──────────────────────────────────────────────────────────────
            // Each source is downloaded, parsed, and bound to its mappings in parallel.
            // The semaphore caps concurrent operations at 3 maximum (MaxParallelDownloads).
            // The I/O (HTTP download) is the main bottleneck — parallelism here gives a 5-10x speedup
            // for tables with 3-5 sources.
            //
            // Each PrepareSourceAsync is fully independent:
            //   - does not write to the DB (prevents data races)
            //   - opens its own PipelineSession
            //   - any single source's failure does not stop the others (internal try/catch)
            // ══════════════════════════════════════════════════════════════

            // Batch-load every source's sync state ONCE, instead of a GetSyncState per source in Phase 1
            // and again in the coherence sweep below (an N+1 read pattern). The non-written sources'
            // states are untouched this run, so this snapshot stays valid for the coherence check too.
            var entityStates = _db.GetEntitySyncStates(context.EntityKey)
                .ToDictionary(s => s.SourceKey, s => s, StringComparer.OrdinalIgnoreCase);

            // Multi-source ReplaceAll rebuild decision (defect #9-full): if ANY eligible source's content
            // changed (tier/fingerprint — checked WITHOUT downloading), the whole entity is rebuilt
            // atomically, so EVERY eligible source (even an unchanged one) is force-ingested to refill the
            // truncated table. When nothing changed, no source is forced — no download — and the entity is
            // simply skipped. This replaces the old interim guardrail that refused partial rebuilds.
            bool isMultiReplaceAll =
                context.Definition.STORAGE_STRATEGY == UpdateStrategy.ReplaceAll && context.Sources.Count > 1;
            bool rebuildAll = isMultiReplaceAll && context.Sources.Any(s =>
                IsSourceEligible(s, ent) &&
                SourceNeedsReingest(context, s,
                    entityStates.TryGetValue(s.SOURCE_KEY, out var st0) ? st0 : null, ent));

            var prepTasks = context.Sources.Select(source =>
                PrepareSourceAsync(context, source, ent, entityStates, forceSync, isUserAction, parentScope, ct,
                    forceIngest: rebuildAll)).ToList();

            PreparedSource[] prepared;
            try
            {
                prepared = await Task.WhenAll(prepTasks).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Cancelled sources dispose their own session; sources that completed BEFORE the
                // cancellation hit would leak theirs (WhenAll throws away the results) — close them.
                foreach (var t in prepTasks)
                    if (t.Status == TaskStatus.RanToCompletion)
                        t.Result.Dispose();
                throw;
            }

            // Cancellation checkpoint — BEFORE any DB write. Phase 2 itself is not cancellable on
            // purpose: aborting between the ReplaceAll truncate and the writes would leave a partially
            // written table, while the writes themselves are local and fast.
            if (ct.IsCancellationRequested)
            {
                foreach (var prep in prepared) prep.Dispose();
                ct.ThrowIfCancellationRequested();
            }

            // ══════════════════════════════════════════════════════════════
            // MULTI-SOURCE ReplaceAll: ATOMIC ENTITY-LEVEL REBUILD (defect #9-full)
            // ──────────────────────────────────────────────────────────────
            // When a rebuild was triggered every eligible source was force-ingested, so the whole entity
            // is truncated ONCE and all sources' rows + states are written in ONE transaction — all-or-
            // nothing (a single source's failure keeps the previous generation intact). This replaces the
            // interim guardrail: a "partial" set (some changed, some unchanged) can no longer occur here,
            // because ANY change forces ALL eligible sources to (re)write together. When nothing changed,
            // rebuildAll is false and every source skipped Unchanged — the normal loop just records skips.
            if (rebuildAll)
            {
                results.AddRange(RebuildEntityReplaceAll(context, prepared, ent, parentScope));
                return results;
            }

            // ══════════════════════════════════════════════════════════════
            // PHASE 2: SEQUENTIAL DATABASE WRITES
            // ──────────────────────────────────────────────────────────────
            // Writing to SQLite must stay sequential for critical reasons:
            //   1. ReplaceAll state (Truncate only once before the first successful write)
            //   2. _activeTransaction in LocalDbManager is shared — parallelism breaks it
            //   3. SQLite locking overhead under parallel writes
            //
            // Each source in the loop:
            //   - if it failed/was skipped in Phase 1 → record the result and continue
            //   - if it succeeded → Truncate (if needed), then ApplySourceWrite, then SaveSyncState
            //   - any crash here is logged and does not stop the remaining sources
            // ══════════════════════════════════════════════════════════════

            foreach (var prep in prepared)
            {
                // --- Cases that do not need a DB write ---
                if (prep.EarlyResult != null)
                {
                    results.Add(prep.EarlyResult);
                    _log.LogInfo(prep.EarlyResult.ToString(), SourceName);
                    prep.Dispose();
                    continue;
                }

                // --- Successful write: Truncate + Write + SaveState ---
                parentScope?.Update("Sync",
                    $"{context.DisplayName} ← {prep.Source.DISPLAY_LABEL ?? prep.Source.PROFILE_KEY}");

                var result = FinalizeSourceWrite(context, prep,
                    context.Definition.STORAGE_STRATEGY == UpdateStrategy.ReplaceAll,
                    replaceState, ent);

                results.Add(result);
                _log.LogInfo(result.ToString(), SourceName);
                prep.Dispose();
            }

            // ── ReplaceAll coherence: a truncate wiped rows belonging to EVERY source of this
            // entity — including sources skipped THIS run (license/region/failure) whose stored
            // SYNCED state now describes rows that no longer exist. Left alone, those sources
            // would read "Unchanged" forever after recovery (hash and tier both match) with an
            // empty table behind them. Dropping their state forces a re-download on the next
            // eligible run.
            if (replaceState.Truncated)
            {
                var writtenKeys = new HashSet<string>(
                    results.Where(r => r.Success && !r.IsSkipped).Select(r => r.SourceKey),
                    StringComparer.OrdinalIgnoreCase);

                foreach (var src in context.Sources)
                {
                    if (writtenKeys.Contains(src.SOURCE_KEY)) continue;

                    if (entityStates.TryGetValue(src.SOURCE_KEY, out var stale) && stale != null &&
                        string.Equals(stale.SyncStatus, "SYNCED", StringComparison.OrdinalIgnoreCase))
                    {
                        _db.DeleteSyncState(context.EntityKey, src.SOURCE_KEY);
                        _log.LogInfo(
                            $"[{src.SOURCE_KEY}] Sync state cleared: '{context.EntityKey}' was truncated (ReplaceAll) " +
                            "without this source being re-written — next eligible run will re-download it.",
                            SourceName);
                    }
                }
            }

            return results;
        }

        /// <summary>
        /// Atomic multi-source ReplaceAll rebuild (defect #9-full): truncate the entity ONCE and write
        /// EVERY eligible source's rows + sync state in ONE transaction. All-or-nothing — if any source
        /// failed to prepare, or any batch write fails, the whole rebuild rolls back and the previous
        /// generation stays intact (no partial union). Security-blocked sources are excluded (not a
        /// failure). Called only when the pre-scan forced a rebuild, so every eligible source is prepared.
        /// </summary>
        private List<IngestionResult> RebuildEntityReplaceAll(
            TableMetadataContext context, PreparedSource[] prepared, RunEntitlement ent, IStatusScope parentScope)
        {
            var results = new List<IngestionResult>();

            var writers = prepared.Where(p => p.EarlyResult == null).ToList();
            var failures = prepared.Where(p => p.EarlyResult != null && !p.EarlyResult.IsSkipped).ToList();

            // (a) Any source FAILED to prepare (download/parse) → abort the whole rebuild, keep old data.
            if (failures.Count > 0)
            {
                _log.LogError(
                    $"[REBUILD ABORT] '{context.EntityKey}': {failures.Count} source(s) failed to prepare — " +
                    "atomic ReplaceAll rebuild aborted; existing data kept.", null, SourceName);
                // Permanent only when EVERY failure behind the abort is: a 404 on one source makes every
                // retry abort the rebuild identically, so its healthy siblings must not hold the first-run
                // setup as "retryable" (ruling 3A). A network failure on any of them keeps them retryable.
                return FinishAbortedRebuild(prepared, results, context.EntityKey,
                    "Rebuild aborted: another source in this ReplaceAll entity failed to prepare.",
                    permanent: failures.All(f => f.EarlyResult.IsPermanentFailure));
            }

            // (b) No eligible writers (every source blocked/skipped) → nothing to rebuild; keep old data.
            if (writers.Count == 0)
            {
                foreach (var p in prepared) { results.Add(p.EarlyResult); p.Dispose(); }
                return results;
            }

            // (c) One transaction: truncate once, stream every writer, stamp every state, commit.
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var writerCounts = new Dictionary<string, (int mapped, int skipped)>(StringComparer.OrdinalIgnoreCase);

            // #951: one tracker for the whole rebuild, so a key repeated across two sources is named too.
            PrimaryKeyRepeatTracker pkRepeats;

            using (var session = _db.BeginSourceWrite(context.EntityKey, truncateFirst: true, replaceOnConflict: false))
            {
                if (!session.Started)
                {
                    _log.LogError(
                        $"[REBUILD ABORT] '{context.EntityKey}': write session not started (transaction conflict).",
                        null, SourceName);
                    return FinishAbortedRebuild(prepared, results, context.EntityKey,
                        "Rebuild not started (transaction conflict).");
                }

                pkRepeats = NewPkRepeatTracker(context, session);

                foreach (var p in writers)
                {
                    parentScope?.Update("Sync",
                        $"{context.DisplayName} ← {p.Source.DISPLAY_LABEL ?? p.Source.PROFILE_KEY}");

                    var mr = StreamSourceIntoSession(context, p, session, pkRepeats);

                    if (mr.writeFailed)
                    {
                        _log.LogError(
                            $"[REBUILD ABORT] '{context.EntityKey}': streamed write failed for '{p.Source.SOURCE_KEY}' — rolled back.",
                            null, SourceName);
                        return FinishAbortedRebuild(prepared, results, context.EntityKey,
                            "Rebuild rolled back (a source's write failed).");
                    }

                    // Same data-integrity guard the single-source path applies before committing: rows were
                    // parsed and every one was dropped, so this source's mapping is broken. Without this the
                    // rebuild committed anyway, truncating the entity down to whatever the sibling sources
                    // contributed AND stamping this source's new DECISION_HASH with ROW_COUNT 0 — after which
                    // the fingerprint reports "unchanged" and the source never retries.
                    if (mr.totalMapped == 0 && p.TotalRowsParsed > 0)
                    {
                        _log.LogError(
                            $"[REBUILD ABORT] '{context.EntityKey}': source '{p.Source.SOURCE_KEY}' processed " +
                            $"{p.TotalRowsParsed} raw rows but ZERO were valid — rolled back. " +
                            $"Profile='{p.Source.PROFILE_KEY}'. Check: mapping alignment, mandatory columns, type matches.",
                            null, SourceName);
                        // Permanent: the rows are parsed and every one is dropped, so a retry downloads the
                        // same sheet and rolls back the same way (ruling 3A). Left retryable, one broken
                        // mapping held every new user's setup behind "Retry setup" with no way past it.
                        return FinishAbortedRebuild(prepared, results, context.EntityKey,
                            $"Rebuild rolled back (source '{p.Source.SOURCE_KEY}' produced no valid rows).",
                            permanent: true);
                    }

                    writerCounts[p.Source.SOURCE_KEY] = (mr.totalMapped, mr.skipped);
                    session.StampState(BuildSyncStateRecord(
                        context, p.Source, mr.totalMapped, p.NewDecisionHash, isTeaser: false, stampTier: ent.Tier));
                }

                var outcome = session.Commit(allowEmptySnapshot: false);
                if (!outcome.Committed)
                {
                    _log.LogError(
                        $"[REBUILD ABORT] '{context.EntityKey}': rebuild not committed ({outcome.FailureCode}).",
                        null, SourceName);
                    return FinishAbortedRebuild(prepared, results, context.EntityKey,
                        $"Rebuild not committed ({outcome.FailureCode}).");
                }
            }

            LogPkRepeats(pkRepeats);

            // Committed. Report each source: writers OK, blocked sources keep their skip result.
            int totalRows = 0;
            foreach (var p in prepared)
            {
                if (p.EarlyResult != null)
                {
                    results.Add(p.EarlyResult);
                }
                else
                {
                    var c = writerCounts[p.Source.SOURCE_KEY];
                    totalRows += c.mapped;
                    _log.LogDebug($"Source '{p.Source.SOURCE_KEY}' rebuilt: {c.mapped} row(s), {c.skipped} skipped.", SourceName);
                    results.Add(IngestionResult.Ok(p.Source.SOURCE_KEY, context.EntityKey, c.mapped, c.skipped, sw.Elapsed));
                }
                p.Dispose();
            }

            _log.LogInfo(
                $"[REBUILD] '{context.EntityKey}': atomic ReplaceAll rebuild committed — {writers.Count} source(s), {totalRows} rows.",
                SourceName);
            return results;
        }

        // #951: a tracker over the table's IS_PK columns, in key order, for one write. It takes the conflict
        // mode from the open session itself, so the mode the warning describes is the mode the SQL ran. A
        // table with no key gets a tracker that tracks nothing.
        private static PrimaryKeyRepeatTracker NewPkRepeatTracker(
            TableMetadataContext context, LocalDbManager.SourceWriteSession session)
            => new PrimaryKeyRepeatTracker(
                context.EntityKey,
                context.PersistedColumns.Where(c => c.IS_PK).OrderBy(c => c.ORDINAL_POS).Select(c => c.ATTRIBUTE_KEY),
                session.ReplaceOnConflict,
                session.TruncatesFirst);

        // #951: after a committed write, one Warning per repeated key and a summary line with the counts.
        private void LogPkRepeats(PrimaryKeyRepeatTracker pkRepeats)
        {
            if (pkRepeats == null) return;
            foreach (var line in pkRepeats.BuildWarnings())
                _log.LogWarning(line, SourceName);
        }

        // Shared tail for an aborted rebuild: the write session's Dispose already rolled the transaction
        // back (old data intact). Report each source — preserve an existing skip, mark a writer with the
        // abort reason — and close its pipeline session.
        //
        // permanent: whether every retry would abort this rebuild the same way. Only the caller knows - a
        // write failure or a transaction conflict is the machine; a source whose rows all fail mapping is
        // the sheet - so it is a required decision at each call site, defaulted to retryable.
        private List<IngestionResult> FinishAbortedRebuild(
            PreparedSource[] prepared, List<IngestionResult> results, string entityKey, string reason,
            bool permanent = false)
        {
            foreach (var p in prepared)
            {
                results.Add(p.EarlyResult ?? (permanent
                    ? IngestionResult.FailPermanent(p.Source.SOURCE_KEY, entityKey, reason)
                    : IngestionResult.Fail(p.Source.SOURCE_KEY, entityKey, reason)));
                _log.LogDebug($"Source '{p.Source.SOURCE_KEY}' rebuild aborted: {reason}", SourceName);
                p.Dispose();
            }
            return results;
        }

        // ============================================================
        // CORE: TWO-PHASE SOURCE PIPELINE
        // ────────────────────────────────────────────────────────────
        // Design: each source goes through two separate phases:
        //
        //   Phase 1 — PrepareSourceAsync (parallel)
        //     • Security gates + SyncFreq + DecisionHash check
        //     • HTTP download (throttled by _httpSemaphore)
        //     • Parse TSV + Map rows
        //     • No DB write
        //     • Produces a PreparedSource carrying the result
        //
        //   Phase 2 — FinalizeSourceWrite (sequential)
        //     • Truncate (ReplaceAll, if needed)
        //     • ApplySourceWrite (atomic SourceWriteSession — SQLite BulkInsert)
        //     • SaveSyncState (decision hash snapshot)
        //     • Closes the PipelineSession
        // ============================================================

        // RunEntitlement (the per-run license snapshot) lives in IngestionResult.cs.

        /// <summary>
        /// Phase 1 result — carries either (a) a final result (skip/fail) with no write,
        /// or (b) mapped rows ready to be written in Phase 2.
        /// </summary>
        private sealed class PreparedSource : IDisposable
        {
            public DataSourceEntity Source { get; set; }
            public System.Diagnostics.Stopwatch Stopwatch { get; set; }

            // --- EarlyResult: if present, Phase 2 skips the write ---
            //     (skip due to security/freq/unchanged, or fail due to download/parse)
            public IngestionResult EarlyResult { get; set; }

            // --- Prepared payload (if EarlyResult == null): ready to write ---
            // Defect #7: Phase 1 STREAMS the source to a staging file and carries only its handle + the
            // compiled plan (not the parsed rows). Phase 2 reads that file row-by-row and maps+writes in
            // bounded batches, so neither the raw text nor the parsed/mapped rows are ever fully in memory.
            public StagedSourceFile StagedFile { get; set; }
            public List<MappingAction> Plan { get; set; }
            public int SkipRows { get; set; }
            public int TotalRowsParsed { get; set; }   // set during the Phase-2 streaming pass
            public string NewDecisionHash { get; set; }
            public IStatusScope Scope { get; set; }

            private bool _disposed;

            /// <summary>
            /// Releases the pipeline session AND deletes the staging file. Called at every terminal point for
            /// this source (write done, skip, failure, cancellation) so the temp file never leaks. Idempotent.
            /// The status scope is owned/disposed separately by FinalizeSourceWrite.
            /// </summary>
            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                StagedFile?.Dispose();
            }
        }

        /// <summary>
        /// Phase 1 — runs in parallel across all sources.
        /// Fully independent: does not write to the DB, does not share state with other sources.
        /// HTTP is throttled via _httpSemaphore (3 concurrent requests maximum).
        /// </summary>
        // Source-level eligibility (pinned tier, active flag, live region). A blocked source is excluded
        // from the table — it is NOT a failure. Shared by the pre-scan and the security gate below.
        private bool IsSourceEligible(DataSourceEntity source, RunEntitlement ent)
            => source.MIN_LICENSE_REQ == LicenseTier.Free
                ? source.IS_ACTIVE && _security.IsRegionMatch(source.SOURCE_REGION)
                : ent.Allows(source.MIN_LICENSE_REQ) && source.IS_ACTIVE &&
                  _security.IsRegionMatch(source.SOURCE_REGION);

        /// <summary>
        /// Whether a source's CONTENT would re-ingest (tier-stale or a v2-fingerprint change) — computed
        /// WITHOUT downloading, so the multi-source ReplaceAll pre-scan can decide "rebuild the whole
        /// entity" before any network I/O (defect #9-full). Mirrors the skip gate in PrepareSourceAsync.
        /// </summary>
        private bool SourceNeedsReingest(
            TableMetadataContext context, DataSourceEntity source, SyncStateRecord storedState, RunEntitlement ent)
        {
            int? storedTierWeight = storedState?.TierWeight();

            if (storedState != null &&
                IngestionSkipPolicy.ShouldForceResync(storedTierWeight, (int)ent.Tier, ent.Verified))
                return true;

            var migration = FingerprintMigrationPolicy.Decide(
                storedState?.DecisionHash, IngestionFingerprint.BuildDecisionHashV1(context, source), IngestionFingerprint.BuildDecisionHashV2(context, source));
            return migration == FingerprintMigrationDecision.Reingest;
        }

        private async Task<PreparedSource> PrepareSourceAsync(
            TableMetadataContext context,
            DataSourceEntity source,
            RunEntitlement ent,
            IReadOnlyDictionary<string, SyncStateRecord> entityStates,
            bool forceSync,
            bool isUserAction,
            IStatusScope parentScope,
            CancellationToken ct = default,
            bool forceIngest = false)
        {
            var prep = new PreparedSource
            {
                Source = source,
                Stopwatch = System.Diagnostics.Stopwatch.StartNew()
            };

            try
            {
                ct.ThrowIfCancellationRequested();

                // ── GATE 2: Source-level security (pinned tier, live region) ──
                bool sourceAllowed = IsSourceEligible(source, ent);

                if (!sourceAllowed)
                {
                    var (why, skipReason) = ClassifySkipReason(source);
                    _log.LogWarning($"[{source.SOURCE_KEY}] Skipped. {skipReason}", SourceName);

                    prep.EarlyResult = IngestionResult.Skip(source.SOURCE_KEY, context.EntityKey, skipReason, why);
                    return prep;
                }

                // ── TIER-RESYNC CHECK (defect-② root fix) — MUST precede the SyncFreq and hash
                //    skips, or a stale-tier source hides behind "Not due"/"Unchanged" forever.
                //    Compares the tier the stored rows were INGESTED FOR (persisted UserTier)
                //    against this run's pinned tier via the pure IngestionSkipPolicy: upgrades
                //    always re-ingest (heals "Upgrade Required"-masked cells); downgrades only
                //    when the license was VERIFIED this session (golden rule).
                entityStates.TryGetValue(source.SOURCE_KEY, out var storedState);

                int? storedTierWeight = storedState?.TierWeight();

                bool forceTierResync = storedState != null &&
                    IngestionSkipPolicy.ShouldForceResync(storedTierWeight, (int)ent.Tier, ent.Verified);

                if (forceTierResync && string.IsNullOrWhiteSpace(source.SOURCE_URI))
                {
                    // Cache-built registry: SOURCE_URI is never persisted to SQLite, so the heal's
                    // download is impossible right now. Defer honestly — SyncManager forces a live
                    // metadata fetch whenever a heal is pending and the network is up, so this
                    // branch only remains on genuinely-offline runs.
                    _log.LogWarning(
                        $"[TIER-RESYNC] {context.EntityKey}/{source.SOURCE_KEY}: heal DEFERRED — cached metadata " +
                        "holds no download URL (offline registry). Will heal on the next live metadata fetch.",
                        SourceName);
                    forceTierResync = false;
                }

                if (forceTierResync)
                {
                    _log.LogInfo(
                        $"[TIER-RESYNC] {context.EntityKey}/{source.SOURCE_KEY}: stored tier " +
                        $"'{storedState.UserTier ?? "NULL"}' ≠ effective '{ent.Tier}' (verified={ent.Verified}) — " +
                        "forcing re-ingest to heal tier-stale rows.", SourceName);
                }

                // ── DECISION INPUTS: compute the fingerprint FIRST (defect #4) ──
                // A changed version/fingerprint must ALWAYS win over the SyncFreq schedule, so the
                // change detection runs before the schedule gate rather than after it.
                string newHash = IngestionFingerprint.BuildDecisionHashV2(context, source);
                string storedHash = storedState?.DecisionHash;

                // v1→v2 migration (defect #5): the frozen v1 recompute distinguishes a legacy hash whose
                // inputs are unchanged (restamp, no re-download) from a genuine change (re-ingest).
                var migration = FingerprintMigrationPolicy.Decide(
                    storedHash, IngestionFingerprint.BuildDecisionHashV1(context, source), newHash);
                // forceIngest (defect #9-full): a multi-source ReplaceAll rebuild must (re)write EVERY
                // eligible source — even an unchanged one — because the shared table is truncated first.
                bool inputsChanged = forceIngest || forceTierResync ||
                    migration == FingerprintMigrationDecision.Reingest;

                // Lazy self-heal: an unchanged source still on a legacy v1 hash gets it upgraded to v2
                // in place — no download, no masking (safe for offline/expired users). Done before the
                // SyncFreq gate so even a "Not due" source still migrates promptly.
                if (!inputsChanged && migration == FingerprintMigrationDecision.SkipRestampToV2)
                {
                    RestampDecisionHash(storedState, newHash);
                    _log.LogInfo(
                        $"[{source.SOURCE_KEY}] Fingerprint upgraded v1→v2 (inputs unchanged; no re-download).",
                        SourceName);
                }

                // ── SyncFreq gate (manual clicks only) — applies ONLY when nothing changed ──
                // A version or fingerprint change is never held back by the schedule; the gate only
                // throttles re-checks of an unchanged source. Reported as NotDue, not Unchanged.
                if (!inputsChanged && !forceSync && isUserAction)
                {
                    var freq = source.CONTEXT_PROPS?.SyncFreq ?? SyncFrequency.Manual;
                    if (freq != SyncFrequency.Manual && storedState?.SyncedAt != null)
                    {
                        TimeSpan elapsed = DateTime.UtcNow - storedState.SyncedAt.Value;
                        TimeSpan interval = GetSyncInterval(freq);

                        if (elapsed < interval)
                        {
                            string nextDue = (storedState.SyncedAt.Value + interval).ToString("yyyy-MM-dd HH:mm");
                            _log.LogDebug(
                                $"[{source.SOURCE_KEY}] SyncFreq={freq}: last synced {elapsed.TotalHours:F0}h ago. " +
                                $"Next due: {nextDue}. Not due.", SourceName);
                            prep.EarlyResult = IngestionResult.Skip(source.SOURCE_KEY, context.EntityKey,
                                $"Not due ({freq}, next: {nextDue})", SkipReason.NotDue);
                            return prep;
                        }
                    }
                }

                // ── Nothing changed (and the schedule, if any, allowed a check) → decision inputs are
                //    unchanged. This does NOT verify the source bytes — only the declared inputs. ──
                if (!inputsChanged)
                {
                    _log.LogDebug($"[{source.SOURCE_KEY}] No changes. Skipped.", SourceName);
                    prep.EarlyResult = IngestionResult.Skip(source.SOURCE_KEY, context.EntityKey,
                        $"No changes (v={source.VERSION_TAG}).", SkipReason.Unchanged);
                    return prep;
                }

                prep.NewDecisionHash = newHash;

                _log.LogDebug(
                    $"Source '{source.SOURCE_KEY}' starting sync for '{context.EntityKey}'. " +
                    $"Strategy={context.Definition.STORAGE_STRATEGY}, Profile={source.PROFILE_KEY}, " +
                    $"Version={source.VERSION_TAG ?? "null"}, Region={source.SOURCE_REGION ?? "GLOBAL"}.", SourceName);

                // ── Per-source status scope (owned by prep, disposed by caller) ──
                prep.Scope = _statusBar.BeginScope(context.DisplayName ?? context.EntityKey);

                // Validate the URL before starting
                if (string.IsNullOrWhiteSpace(source.SOURCE_URI))
                {
                    // An EMPTY URI usually means a cache-built registry (URIs are excluded from
                    // SQLite persistence) — a deferral, NOT a sheet misconfiguration; blaming the
                    // sheet here would raise a false config error on every offline run. The other
                    // possibility (the SYS_DATA_SOURCES row genuinely has an empty URL) is named
                    // too, and keeps being retried against a live fetch until the sheet is fixed.
                    _log.LogWarning(
                        $"[{source.SOURCE_KEY}] Download deferred: no URL available — offline cached metadata " +
                        "(heals on the next live fetch) or an empty SOURCE_URI cell in SYS_DATA_SOURCES.",
                        SourceName);
                    prep.EarlyResult = IngestionResult.Skip(source.SOURCE_KEY, context.EntityKey,
                        "No download URL available.", SkipReason.DeferredNoUrl);
                    return prep;
                }

                if (!source.SOURCE_URI.StartsWith("http"))
                {
                    _log.LogError($"[CONFIG ERROR] Source '{source.SOURCE_KEY}' has an INVALID URL: '{source.SOURCE_URI}'.", null, SourceName);
                    prep.EarlyResult = IngestionResult.FailPermanent(source.SOURCE_KEY, context.EntityKey, "Invalid Source URL");
                    return prep;
                }

                // ── Step 1: Fetch — STREAM the source to a staging file (defect #7) ──
                // The download goes straight to disk (peak ~one HTTP buffer), never a full in-memory string,
                // so source size no longer drives memory. The StagedSourceFile owns the temp file and deletes
                // it when this PreparedSource is disposed (every exit path — write done / skip / fail / cancel).
                prep.Scope.Update("Sync", "Downloading...");
                string stagedPath = Path.Combine(
                    Paths.IngestStagingDir, "src_" + Guid.NewGuid().ToString("N") + ".tsv");
                prep.StagedFile = new StagedSourceFile(stagedPath,
                    ex => _log.LogWarning(
                        $"Could not delete staged file for '{source.SOURCE_KEY}': {ex.GetType().Name}", SourceName));

                ApiResponse dl;
                await _httpSemaphore.WaitAsync(ct).ConfigureAwait(false);
                try
                {
                    dl = await _http.DownloadToFileAsync(
                        source.SOURCE_URI, stagedPath, prep.Scope, ct: ct).ConfigureAwait(false);
                }
                finally
                {
                    _httpSemaphore.Release();
                }

                if (!dl.Success)
                {
                    _log.LogWarning($"Source '{source.SOURCE_KEY}' download failed: {dl.ErrorMessage}", SourceName);

                    // A 404/410 is the server's final word on this link; anything else (no response, a
                    // timeout, 5xx, 403) is worth a retry. The first-run setup waits only on the second
                    // kind (issue #30, ruling 3A).
                    string reason = dl.ErrorMessage ?? "Download failed.";
                    prep.EarlyResult = DownloadFailure.IsPermanent(dl.StatusCode)
                        ? IngestionResult.FailPermanent(source.SOURCE_KEY, context.EntityKey, reason)
                        : IngestionResult.Fail(source.SOURCE_KEY, context.EntityKey, reason);
                    return prep;
                }

                long sourceBytes = new FileInfo(stagedPath).Length;

                if (sourceBytes == 0)
                {
                    _log.LogWarning($"Source '{source.SOURCE_KEY}' returned empty response from server.", SourceName);
                    prep.EarlyResult = IngestionResult.Fail(source.SOURCE_KEY, context.EntityKey, "Empty response.");
                    return prep;
                }

                // ── Disk safety guard (defect #7): reject a pathologically large response (a wrong/mis-
                //    configured URL) so it can't fill the staging disk. Ceiling is far above any real source. ──
                if (sourceBytes > MaxSourceBytes)
                {
                    string sizeMsg =
                        $"Source '{source.SOURCE_KEY}' is too large " +
                        $"({sourceBytes / (1024.0 * 1024.0):F0} MB; limit {MaxSourceBytes / (1024 * 1024)} MB). " +
                        "Aborting — verify SOURCE_URI points at the intended sheet.";
                    _log.LogError($"[SIZE GUARD] {sizeMsg}", null, SourceName);
                    prep.EarlyResult = IngestionResult.FailPermanent(source.SOURCE_KEY, context.EntityKey, "Source exceeds size limit.");
                    return prep;
                }

                // ── Payload-shape guard: reject a markup document BEFORE it reaches the TSV parser ──
                // A Google Sheets URL missing '?output=tsv' returns the sheet's HTML *viewer page* with HTTP
                // 200. That payload downloads fine, is non-empty and under the size ceiling, and the TSV
                // reader happily parses '<!DOCTYPE html>…' as a one-column header — after which every header
                // mapping misses and the run writes all-null rows over real data. Sniffing the first bytes
                // stops it at the source and names the actual fix. Deliberately independent of SkipRows: the
                // document opening is at byte 0 no matter how many metadata rows the profile skips.
                using (var sniffStream = File.OpenRead(stagedPath))
                {
                    if (SourceIntegrityGate.SniffLooksLikeMarkup(sniffStream))
                    {
                        string markupMsg =
                            $"🔴 Fatal Error: Source '{source.SOURCE_KEY}' returned a web page, not data.\n" +
                            $"   The server replied with an HTML/XML document where tab-separated values were expected,\n" +
                            $"   so NOTHING was imported and the existing data for '{context.EntityKey}' was left untouched.\n\n" +
                            $"   Most likely cause: SOURCE_URI is missing the export parameter.\n" +
                            $"   Action Required:\n" +
                            $"   1. Open SYS_DATA_SOURCES in the Google Sheet.\n" +
                            $"   2. Check SOURCE_URI for '{source.SOURCE_KEY}' — it must contain '?output=tsv' or '&output=tsv'.\n" +
                            $"   3. If the URL is correct, confirm the sheet is shared as 'Anyone with the link' " +
                            $"(a sign-in page is also HTML).";

                        _log.LogError($"[PAYLOAD GUARD] Source '{source.SOURCE_KEY}' returned markup, not TSV.\n{markupMsg}",
                            null, SourceName);
                        // Permanent: ingestion only runs after the metadata sheets downloaded as TSV
                        // over this same connection, so a captive portal would already have failed that
                        // step. A web page HERE means this source's link is wrong (issue #30, ruling 3A).
                        prep.EarlyResult = IngestionResult.FailPermanent(source.SOURCE_KEY, context.EntityKey,
                            "Source returned a web page, not TSV (check '?output=tsv').");
                        return prep;
                    }
                }

                // ── Step 2: Read the header only (Phase 1) — the row body is streamed in Phase 2 ──
                prep.Scope.Update("Sync", "Preparing...");
                int skipRows = source.CONTEXT_PROPS?.SkipRows ?? 0;

                // Validate BEFORE opening the staged file: StreamingTsvReader throws on a negative skipRows,
                // and the call site below evaluates File.OpenRead(...) first — so letting it throw there
                // orphans the FileStream and names neither the setting nor the source in the message.
                if (skipRows < 0)
                {
                    string skipMsg =
                        $"Source '{source.SOURCE_KEY}': CONTEXT_PROPS.SkipRows is {skipRows}, but it must be " +
                        "an integer >= 0 (the count of leading metadata rows ABOVE the header row). " +
                        "Correct the SkipRows value in SYS_DATA_SOURCES.CONTEXT_PROPS.";
                    _log.LogError($"[CONFIG] {skipMsg}", null, SourceName);
                    prep.EarlyResult = IngestionResult.FailPermanent(source.SOURCE_KEY, context.EntityKey, skipMsg);
                    return prep;
                }

                string[] headers;
                using (var headerReader = StreamingTsvReader.FromStream(
                    File.OpenRead(stagedPath), skipRows: skipRows))
                    headers = headerReader.Headers;

                _log.LogDebug(
                    $"Prepared source with {headers.Length} columns. " +
                    $"Headers: [{string.Join(", ", headers.Take(10))}]{(headers.Length > 10 ? "..." : "")}", SourceName);

                // ── Step 3: Load mappings ──
                // Profile resolution: null/"DEFAULT" → target entity (DataSourceEntity.ResolveProfileKey).
                string profile = source.ResolveProfileKey();

                var mappings = context.GetMappings(profile);
                if (mappings == null || mappings.Count == 0)
                {
                    _log.LogWarning(
                        $"No mappings found for PROFILE_KEY='{profile}' " +
                        $"(original='{source.PROFILE_KEY}') in SYS_DATA_MAP. " +
                        $"All columns will be empty. Add mapping rows to SYS_DATA_MAP.", SourceName);
                    prep.EarlyResult = IngestionResult.FailPermanent(source.SOURCE_KEY, context.EntityKey,
                        $"No mappings for profile '{profile}'.");
                    return prep;
                }

                // ── Step 4: Execution plan + integrity checks ──
                var plan = BuildExecutionPlan(headers, mappings, context, ent);

                bool integrityOk = ValidateMappingCompleteness(context, plan, mappings);
                if (!integrityOk)
                {
                    prep.EarlyResult = IngestionResult.FailPermanent(source.SOURCE_KEY, context.EntityKey,
                        "Critical mapping issues — check PK and mandatory columns.");
                    return prep;
                }

                // ── Step 5: Defer the STREAMED map+write to Phase 2 (defects #7 + #13) ──
                // Phase 2 reads the staging file row-by-row and maps+inserts in bounded batches within one
                // atomic transaction — neither the raw text nor the parsed/mapped rows are ever fully in
                // memory, so a large source no longer risks OutOfMemory (critical on 32-bit Office). A
                // header-only source (zero data rows) is NOT rejected here: the Phase-2 zero-valid-rows guard
                // preserves the existing data without advancing the version.
                prep.Plan = plan;
                prep.SkipRows = skipRows;
                return prep;
            }
            catch (OperationCanceledException)
            {
                // User cancellation is NOT a source failure — close this source's session/scope
                // and let the cancellation propagate so the whole run reports "Cancelled".
                prep.Dispose();               // delete the (partial) staging file
                prep.Scope?.Complete("Cancelled");
                throw;
            }
            catch (Exception ex)
            {
                // Phase 1 crash — log and return as EarlyResult (Phase 2 will skip write)
                _log.LogError($"Preparation failed: '{source.SOURCE_KEY}'.", ex, SourceName);
                prep.Scope?.Complete("Sync failed");
                prep.EarlyResult = IngestionResult.Fail(source.SOURCE_KEY, context.EntityKey, ex.Message);
                return prep;
            }
        }

        /// <summary>
        /// Reads a prepared source's staging file row-by-row (defect #7) and streams the mapped, provenance-
        /// stamped rows (defect #8) into an ALREADY OPEN write session in bounded batches — only one batch is
        /// ever in memory. Shared by the single-source FinalizeSourceWrite and the multi-source atomic entity
        /// rebuild (defect #9-full). A read/open failure returns writeFailed=true so the caller rolls the
        /// transaction back, and never lets an I/O exception escape mid-transaction. Sets TotalRowsParsed.
        /// </summary>
        private (int totalMapped, int skipped, bool writeFailed) StreamSourceIntoSession(
            TableMetadataContext context, PreparedSource prep, LocalDbManager.SourceWriteSession session,
            PrimaryKeyRepeatTracker pkRepeats)
        {
            string sourceKey = prep.Source.SOURCE_KEY;
            try
            {
                using (var reader = StreamingTsvReader.FromStream(
                    File.OpenRead(prep.StagedFile.FilePath), skipRows: prep.SkipRows))
                {
                    var result = ExecuteMapping(
                        reader.ReadDataRows(), prep.Plan, context.EntityKey, context.Columns,
                        sourceKey, prep.SkipRows,
                        MappingBatchSize,
                        batch =>
                        {
                            for (int i = 0; i < batch.Count; i++)
                                batch[i][LocalDbManager.ProvenanceColumn] = sourceKey;
                            return session.WriteBatch(batch);
                        },
                        pkRepeats,
                        () => reader.LastRowNumber);

                    // Every row seen was either mapped or skipped, so this equals the old parsed-row count.
                    prep.TotalRowsParsed = result.totalMapped + result.skipped;
                    return result;
                }
            }
            catch (Exception ex)
            {
                // A staged-file open/read failure (the file was just downloaded, so this is rare) must not
                // escape while a transaction is open — signal writeFailed so the caller rolls back.
                _log.LogError($"Streamed read/map failed for '{sourceKey}' — rolling back.", ex, SourceName);
                return (0, 0, true);
            }
        }

        /// <summary>
        /// Phase 2 — runs sequentially, writes the prepared data to SQLite.
        /// Called only if Phase 1 succeeded (prep.EarlyResult == null).
        /// </summary>
        private IngestionResult FinalizeSourceWrite(
            TableMetadataContext context,
            PreparedSource prep,
            bool isReplaceAll,
            ReplaceAllState replaceState,
            RunEntitlement ent)
        {
            string sourceKey = prep.Source.SOURCE_KEY;
            try
            {
                // ── Steps 5+6+7 as ONE atomic, STREAMED mutation (defects #6/#7 + #13) ──
                // (Optional ReplaceAll truncate) + map-and-write in bounded batches + sync-state stamp,
                // all inside a single transaction that commits or rolls back together — the version/hash
                // NEVER advances on unwritten data, and the full mapped-row set is never held in memory.
                bool truncateFirst = isReplaceAll && !replaceState.Truncated;
                bool replaceOnConflict = context.Definition.STORAGE_STRATEGY == UpdateStrategy.MergeUpsert;

                prep.Scope?.Update("Sync", "Saving rows (streamed)...");

                int totalMapped = 0, skipped = 0;
                bool writeFailed = false;
                WriteOutcome outcome = WriteOutcome.Failed(WriteFailureCode.WriteFailed);
                PrimaryKeyRepeatTracker pkRepeats;

                using (var writeSession = _db.BeginSourceWrite(context.EntityKey, truncateFirst, replaceOnConflict))
                {
                    if (!writeSession.Started)
                    {
                        prep.Stopwatch.Stop();
                        _log.LogError(
                            $"Streamed write not started for '{sourceKey}' — a transaction is already active.",
                            null, SourceName);
                        prep.Scope?.Complete("Sync failed");
                        return IngestionResult.Fail(sourceKey, context.EntityKey, "Write not started (transaction conflict).");
                    }

                    pkRepeats = NewPkRepeatTracker(context, writeSession);

                    // Map the parsed rows and stream them into the open transaction in batches (shared
                    // with the multi-source entity rebuild via StreamSourceIntoSession).
                    var mapResult = StreamSourceIntoSession(context, prep, writeSession, pkRepeats);

                    totalMapped = mapResult.totalMapped;
                    skipped = mapResult.skipped;
                    writeFailed = mapResult.writeFailed;

                    if (writeFailed)
                    {
                        // A batch write failed → leaving the using-scope rolls the whole transaction back.
                        prep.Stopwatch.Stop();
                        _log.LogError($"Streamed write failed mid-stream for '{sourceKey}'; rolled back.", null, SourceName);
                        prep.Scope?.Complete("Sync failed");
                        return IngestionResult.Fail(sourceKey, context.EntityKey, "Streamed write failed (rolled back).");
                    }

                    if (totalMapped == 0)
                    {
                        // Zero valid rows: do NOT commit (Dispose rolls back any truncate). The existing
                        // data is preserved and the version is not advanced — matches the prior behavior.
                        prep.Stopwatch.Stop();

                        // Two very different situations reach this point, and they must not report alike:
                        //   • rows were parsed and ALL were dropped → the source or its mapping is broken
                        //     (this is the shape the SkipRows header defect produced: 12 raw, 0 valid).
                        //   • nothing was parsed at all → a header-only/empty sheet, which is not an error.
                        // Returning Ok for the first case made SyncManager count it in SourcesSynced, so the
                        // ribbon reported "Data Updated" and the report showed a bare [OK] after ingesting
                        // nothing — the exact symptom the operator needed to see.
                        if (prep.TotalRowsParsed > 0)
                        {
                            string integrityMsg =
                                $"Processed {prep.TotalRowsParsed} raw rows but ZERO were valid — table not updated.";
                            _log.LogError(
                                $"[DATA INTEGRITY FAIL] Table '{context.EntityKey}': {integrityMsg} " +
                                $"Profile='{prep.Source.PROFILE_KEY}'. Check: mapping alignment, mandatory columns, type matches.",
                                null, SourceName);
                            prep.Scope?.Complete("No valid rows");
                            // Permanent (ruling 3A): this comment's own first bullet says the source or its
                            // mapping is broken, and the sibling check one phase earlier - "Critical mapping
                            // issues" - already returns FailPermanent. A retry repeats this exactly.
                            return IngestionResult.FailPermanent(sourceKey, context.EntityKey, integrityMsg);
                        }

                        _log.LogWarning(
                            $"Table '{context.EntityKey}': the source contained no data rows below its header. " +
                            "Existing data preserved and the version not advanced.", SourceName);
                        prep.Scope?.Complete("No rows in source");
                        return IngestionResult.Ok(sourceKey, context.EntityKey, 0, skipped, prep.Stopwatch.Elapsed);
                    }

                    var state = BuildSyncStateRecord(
                        context, prep.Source, totalMapped, prep.NewDecisionHash, isTeaser: false, stampTier: ent.Tier);
                    outcome = writeSession.Commit(state, allowEmptySnapshot: false);
                }

                if (!outcome.Committed)
                {
                    prep.Stopwatch.Stop();
                    _log.LogError(
                        $"Streamed write not committed for '{sourceKey}': {outcome.FailureCode}. " +
                        "Existing data and sync state left unchanged.", null, SourceName);
                    prep.Scope?.Complete("Sync failed");
                    return IngestionResult.Fail(sourceKey, context.EntityKey,
                        $"Write not committed ({outcome.FailureCode}).");
                }

                LogPkRepeats(pkRepeats);

                // Truncate committed as part of this source's atomic write — mark it so the rest of a
                // multi-source ReplaceAll run does not truncate again.
                if (truncateFirst)
                {
                    replaceState.Truncated = true;
                    _log.LogInfo($"Truncated '{context.EntityKey}' (ReplaceAll, atomic).", SourceName);
                }

                prep.Stopwatch.Stop();

                _log.LogDebug(
                    $"Source '{sourceKey}' completed: {totalMapped} rows ingested, " +
                    $"{skipped} dropped, {prep.TotalRowsParsed} total from source. Duration={prep.Stopwatch.Elapsed.TotalSeconds:F1}s.", SourceName);

                prep.Scope?.Complete($"Synced {totalMapped} records");
                return IngestionResult.Ok(sourceKey, context.EntityKey,
                    totalMapped, skipped, prep.Stopwatch.Elapsed);
            }
            catch (Exception ex)
            {
                prep.Stopwatch.Stop();
                _log.LogError($"Write failed: '{prep.Source.SOURCE_KEY}'.", ex, SourceName);
                prep.Scope?.Complete("Sync failed");
                return IngestionResult.Fail(prep.Source.SOURCE_KEY, context.EntityKey, ex.Message);
            }
            finally
            {
                // Dispose scope (but NOT session — caller disposes session)
                prep.Scope?.Dispose();
            }
        }

        private static TimeSpan GetSyncInterval(SyncFrequency freq)
        {
            switch (freq)
            {
                case SyncFrequency.Hourly: return TimeSpan.FromHours(1);
                case SyncFrequency.Daily: return TimeSpan.FromHours(24);
                case SyncFrequency.Weekly: return TimeSpan.FromDays(7);
                case SyncFrequency.Monthly: return TimeSpan.FromDays(30);
                default: return TimeSpan.MaxValue;
            }
        }




        // ============================================================
        // EXECUTION PLAN + STREAMED MAPPING
        // ============================================================
        // BuildExecutionPlan / ExecuteMapping / ValidateRawSample / MapRow live in the partial
        // DataIngestionService.Mapping.cs (god-class decomposition #10, step 3b). Same class — the
        // orchestration stays here, the mapping hot path is split out for readability.

        // ============================================================
        // TEASER MODE — removed (now render-time)
        // ============================================================
        // Teasing moved to ExportEngine (TASK-006): a higher-tier entity is not synced at all (GATE 1
        // returns early), and the export path renders locked columns (🔒) + placeholder rows on open.
        // This removed the fabricated-teaser-row that previously blocked real data on non-ReplaceAll
        // "OR IGNORE" inserts after an upgrade.

        // ============================================================
        // SCHEMA DRIFT DETECTION (uses SchemaHash)
        // ============================================================

        /// <summary>
        /// Compares physical SQLite schema against current metadata using SchemaHash.
        ///
        /// P0-3 FIX: Uses ALL PersistedColumns (includes IS_VISIBLE=false).
        /// Physical table must contain every persisted column, regardless of visibility.
        /// Visibility filtering is for Excel display only — not for SQLite schema.
        /// </summary>
        private void EnsurePhysicalSchema(TableMetadataContext context)
        {
            try
            {
                string currentHash = SqlBuilderService.BuildSchemaHash(context);

                if (!_db.TableExists(context.EntityKey))
                {
                    // Table doesn't exist — create it
                    string setupSql = _sql.BuildFullSetupScript(context);
                    if (!string.IsNullOrWhiteSpace(setupSql))
                    {
                        _db.ExecuteNonQuery(setupSql);
                        _log.LogInfo($"[NEW TABLE] Created physical schema for '{context.EntityKey}' with {context.PersistedColumns.Count()} columns.", SourceName);
                    }
                    // Save schema hash for future comparison
                    _db.StampSchemaFingerprint(context.EntityKey, currentHash, "SCHEMA_CREATED");

                    return;
                }

                // Table exists — compare schema hash
                var storedState = _db.GetSyncState(context.EntityKey, "*");
                string storedHash = storedState?.SchemaHash;

                if (storedHash == currentHash) return; // No drift
                int colCount = context.PersistedColumns.Count();
                _log.LogWarning(
                    $"[SCHEMA DRIFT] Table '{context.EntityKey}' structure changed! " +
                    $"OldHash=[{storedHash?.Substring(0, 8) ?? "NULL"}] -> NewHash=[{currentHash.Substring(0, 8)}]. " +
                    $"Rebuilding SQLite table with {colCount} columns to maintain data integrity.",
                    SourceName);

                // DROP + recreate
                _db.DropTable(context.EntityKey);

                // Clear ALL sync states for this entity (forces full re-sync)
                _db.ClearSyncState(context.EntityKey);

                string rebuildSql = _sql.BuildFullSetupScript(context);
                if (!string.IsNullOrWhiteSpace(rebuildSql))
                    _db.ExecuteNonQuery(rebuildSql);

                // Save new schema hash
                _db.StampSchemaFingerprint(context.EntityKey, currentHash, "SCHEMA_REBUILT");
            }
            catch (Exception ex)
            {
                _log.LogWarning(
                    $"Schema check failed for '{context.EntityKey}': {ex.Message}", SourceName);
            }
        }

        // ============================================================
        // DECISION HASH (replaces old fingerprint system)
        // ============================================================

        /// <summary>
        /// Builds a deterministic hash capturing everything that would trigger a re-sync.
        /// Does NOT include the user's tier BY DESIGN: tier changes are handled by the explicit
        /// tier-resync check in PrepareSourceAsync (IngestionSkipPolicy vs the persisted UserTier),
        /// which is asymmetric (upgrades always resync, downgrades only when verified) — folding
        /// the tier into this hash would make an unverified Free session destructively rewrite
        /// premium rows with masked ones.
        /// </summary>
        // The pure decision-fingerprint builders (BuildDecisionHashV1/V2, BuildColumnFacets, BuildMapFacets)
        // live in IngestionFingerprint.cs — extracted for cohesion and unit-testing.

        /// <summary>
        /// Lazy v1→v2 migration (defect #5): upgrade an unchanged source's stored DecisionHash to v2
        /// in place. Metadata-only — the rows are already correct and unchanged, so this touches NO
        /// data and preserves SyncedAt/RowCount/tier; it is NOT stamping a version over unwritten data
        /// (the phantom-version class #6/#7 guards against), so it needs no atomic data transaction.
        /// </summary>
        private void RestampDecisionHash(SyncStateRecord storedState, string v2Hash)
        {
            storedState.DecisionHash = v2Hash;
            _db.SetSyncState(storedState);
        }

        // ============================================================
        // SYNC STATE PERSISTENCE
        // ============================================================

        /// <summary>
        /// Builds the _SYS_SYNC_STATE snapshot for a source. Returned to the caller so it can be
        /// committed INSIDE the same atomic transaction as the data (via ApplySourceWrite) — the state
        /// is never written independently, which is what let a failed write stamp a phantom version.
        /// </summary>
        private SyncStateRecord BuildSyncStateRecord(
            TableMetadataContext context,
            DataSourceEntity source,
            int rowCount,
            string decisionHash,
            bool isTeaser,
            LicenseTier stampTier)
        {
            return new SyncStateRecord
            {
                EntityKey = context.EntityKey,
                SourceKey = source.SOURCE_KEY,
                SchemaHash = SqlBuilderService.BuildSchemaHash(context),
                SourceVersion = source.VERSION_TAG,
                SourceRegion = source.SOURCE_REGION,
                SourceActive = source.IS_ACTIVE,
                MinLicense = source.MIN_LICENSE_REQ.ToString(),
                // The run-pinned tier the rows were actually masked/gated for — NEVER a live
                // re-read, which could disagree with the mask decision after a mid-run verdict.
                UserTier = stampTier.ToString(),
                UserRegion = _security.GetCurrentRegion(),
                SyncStatus = isTeaser ? SyncStatus.Teaser : SyncStatus.Synced,
                RowCount = rowCount,
                SyncedAt = DateTime.UtcNow,
                DecisionHash = decisionHash
            };
        }

        // ============================================================
        // HEADER RESOLUTION
        // ============================================================

        // Header resolution (ResolveHeaderIndex/FindHeader/IsFuzzyMatch) lives in MappingHelpers — pure and
        // unit-tested there.

        // ============================================================
        // RAW VALUE RESOLUTION
        // ============================================================

        private string ResolveRawValue(string[] cells, MappingAction action)
        {
            switch (action.Map.SOURCE_TYPE)
            {
                case MapSourceType.Header:
                    return action.SourceIndex >= 0 && action.SourceIndex < cells.Length
                        ? cells[action.SourceIndex] : null;

                case MapSourceType.Constant:
                    return action.Map.SOURCE_EXPRESSION;

                case MapSourceType.Index:
                    return int.TryParse(action.Map.SOURCE_EXPRESSION, out int idx) && idx < cells.Length
                        ? cells[idx] : null;

                case MapSourceType.Context:
                    return ResolveContextKey(action.Map.SOURCE_EXPRESSION);

                default:
                    return null;
            }
        }

        private string ResolveContextKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return null;
            switch (key.Trim().ToUpperInvariant())
            {
                case "SYNC_DATE":
                case "SYNCTIMESTAMP": return DateTime.Now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
                case "SYNCTIME": return DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
                case "CURRENTTIER": return _security.GetCurrentTier().ToString();
                default: return null;
            }
        }

        // ============================================================
        // SKIP REASON CLASSIFICATION
        // ============================================================

        private (SkipReason why, string message) ClassifySkipReason(DataSourceEntity source)
        {
            if (!source.IS_ACTIVE)
                return (SkipReason.Inactive, "Source is inactive.");

            if (!_security.IsRegionMatch(source.SOURCE_REGION))
                return (SkipReason.RegionMismatch, $"Region mismatch. Source={source.SOURCE_REGION}.");

            return (SkipReason.LicenseInsufficient, $"License insufficient. Required={source.MIN_LICENSE_REQ}.");
        }

        // ============================================================
        // ERROR THROTTLING
        // ============================================================

        private void LogError(StringBuilder errBuf, string colKey, string reason, string entityKey, ref int errCount, int lineNum)
        {
            errBuf.Append(colKey).Append(':').Append(reason).Append(';');
            errCount++;

            // Capped to MaxErrorLogs per sync so a fully-broken source cannot flood the log.
            if (errCount <= MaxErrorLogs)
            {
                _log.LogWarning($"Row {lineNum} dropped [{entityKey}]: {errBuf}", SourceName);
            }
            else if (errCount == MaxErrorLogs + 1)
            {
                _log.LogWarning($"[{entityKey}] Error logging suppressed after {MaxErrorLogs} entries.", SourceName);
            }
        }

        // ============================================================
        // INNER TYPES
        // ============================================================

        /// <summary>
        /// Per-mapping-run accumulator for column-level lineage reported as AGGREGATES (one pipeline
        /// event per column, not one per cell) — keeping trace volume bounded by column count, not row
        /// count. Currently tracks configured-default substitutions (P5.5).
        /// </summary>
        private sealed class MapDiagnostics
        {
            public readonly Dictionary<string, int> DefaultUsed =
                new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            public readonly Dictionary<string, string> DefaultValue =
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            // Per-column failure tallies with a first-occurrence sample (count + sample, so one
            // aggregated pipeline event per column instead of one per failing cell).
            public readonly Dictionary<string, ColFailure> TransformFailed =
                new Dictionary<string, ColFailure>(StringComparer.OrdinalIgnoreCase);
            public readonly Dictionary<string, ColFailure> ConvertFailed =
                new Dictionary<string, ColFailure>(StringComparer.OrdinalIgnoreCase);

            public void RecordDefault(string column, string value)
            {
                DefaultUsed.TryGetValue(column, out int n);
                DefaultUsed[column] = n + 1;
                DefaultValue[column] = value;
            }

            public void RecordTransformFail(string column, string chain, string raw, string error)
            {
                var f = GetOrAdd(TransformFailed, column);
                if (f.Count == 0) { f.SampleInfo = chain; f.SampleRaw = raw; f.SampleError = error; }
                f.Count++;
            }

            public void RecordConvertFail(string column, string raw, string targetType)
            {
                var f = GetOrAdd(ConvertFailed, column);
                if (f.Count == 0) { f.SampleInfo = targetType; f.SampleRaw = raw; }
                f.Count++;
            }

            private static ColFailure GetOrAdd(Dictionary<string, ColFailure> map, string column)
            {
                if (!map.TryGetValue(column, out var f)) { f = new ColFailure(); map[column] = f; }
                return f;
            }

            public sealed class ColFailure
            {
                public int Count;
                public string SampleRaw;
                public string SampleInfo;    // transform chain, or target data type
                public string SampleError;   // transform exception message (null for convert)
            }
        }

        private sealed class ReplaceAllState
        {
            public bool Truncated;
        }

        private sealed class MappingAction
        {
            public DataMapEntity Map;
            public SchemaRuleEntity Column;
            public int SourceIndex = -1;
            public bool IsMasked;
            public bool IsCritical;
            public string DataTypeName = string.Empty;
        }

        /// <summary>
        /// Sanitizes all key fields: Trim + replace internal spaces with underscore.
        /// Logs a clear warning for each correction so data entry staff can fix the source.
        /// </summary>
        private static string SanitizeKey(string value, string fieldName, string entityKey,
            ILoggerService log)
        {
            if (string.IsNullOrEmpty(value)) return value;

            string original = value;
            string cleaned = value.Trim();

            // Internal spaces → underscore
            if (cleaned.Contains(" "))
            {
                cleaned = cleaned.Replace(" ", "_");
                string msg =
                    $"🟡 Warning: Field '{fieldName}' contains internal spaces.\n" +
                    $"   Original Value: '{original}'\n" +
                    $"   Auto-corrected to: '{cleaned}'\n" +
                    $"   Action Required: Update the value in the Google Sheet to avoid this warning.";

                log?.LogWarning($"[{entityKey}] {msg}", SourceName);
            }
            else if (original != cleaned)
            {
                // Trailing/leading spaces only
                string msg =
                    $"🟡 Warning: Field '{fieldName}' contains leading or trailing spaces.\n" +
                    $"   Original Value: '{original}' (Length={original.Length})\n" +
                    $"   Auto-corrected to: '{cleaned}' (Length={cleaned.Length})\n" +
                    $"   Action Required: Remove extra spaces in the Google Sheet.";

                log?.LogWarning($"[{entityKey}] {msg}", SourceName);
            }

            return cleaned;
        }

        /// <summary>
        /// Post-plan integrity checks — validates mapping completeness and warns about issues.
        /// All messages are designed for data entry staff, not developers.
        /// </summary>
        private bool ValidateMappingCompleteness(
            TableMetadataContext context,
            List<MappingAction> plan,
            IReadOnlyList<DataMapEntity> mappings)
        {
            string ek = context.EntityKey;
            bool hasFatalError = false;

            // ── CHECK 0: does the source's header row match this profile AT ALL? ──
            // The structural backstop. If the profile declares N header-bound columns and not ONE of them is
            // present in the file, the file is not the file we think it is (wrong tab, wrong URL, or a web
            // page served instead of data) and every row it produces would be entirely null. This is FATAL
            // for every storage strategy: the downstream zero-valid-rows guard counts rows, and all-null rows
            // still count, so a ReplaceAll table would otherwise truncate real data and commit the nulls.
            // Crucially this check does not depend on a PK, so it also protects a table that has none —
            // the case CHECK 1 structurally cannot cover.
            var bindings = new List<SourceIntegrityGate.HeaderBinding>(plan.Count);
            foreach (var a in plan)
                bindings.Add(new SourceIntegrityGate.HeaderBinding(
                    a.Map.TARGET_ATTRIBUTE_KEY, a.Map.SOURCE_TYPE, a.SourceIndex));

            if (SourceIntegrityGate.IsTotalHeaderMismatch(bindings, out int declaredHeaderBindings))
            {
                string msg =
                    $"🔴 Fatal Error: The data file does not match the mapping for table '{ek}'.\n" +
                    $"   All {declaredHeaderBindings} mapped column(s) were expected in the file's header row, " +
                    $"but NOT ONE of them was found.\n" +
                    $"   Importing would overwrite the existing data with empty rows, so the sync was stopped " +
                    $"and nothing was changed.\n\n" +
                    $"   Possible Causes:\n" +
                    $"   • SOURCE_URI points at the wrong sheet or the wrong tab (check the 'gid=' parameter).\n" +
                    $"   • The URL returns a web page instead of data (SOURCE_URI must contain 'output=tsv').\n" +
                    $"   • Every column in the sheet was renamed, or SKIP_ROWS is set wrong so the header row is " +
                    $"not where it is expected.\n\n" +
                    $"   Action Required: Open the SOURCE_URI in a browser and confirm the first line lists the " +
                    $"column names in SYS_DATA_MAP.";

                _log.LogError(
                    $"[{ek}] FATAL: header mismatch — 0 of {declaredHeaderBindings} mapped column(s) found in the source.\n{msg}",
                    null, SourceName);
                hasFatalError = true;
            }

            // ── CHECK 1: PK mapped? ──
            var pkCol = context.PrimaryKeyColumn;
            if (pkCol != null)
            {
                bool pkMapped = plan.Any(a =>
                    string.Equals(a.Map.TARGET_ATTRIBUTE_KEY, pkCol.ATTRIBUTE_KEY,
                        StringComparison.OrdinalIgnoreCase) &&
                    (a.SourceIndex >= 0 || a.Map.SOURCE_TYPE == MapSourceType.Constant));

                if (!pkMapped)
                {
                    if (context.Definition.STORAGE_STRATEGY == UpdateStrategy.MergeUpsert)
                    {
                        // MergeUpsert without PK is fatal (causes duplicates)
                        string msg =
                            $"🔴 Fatal Error: The Primary Key (PK) '{pkCol.ATTRIBUTE_KEY}' is missing from the source data.\n" +
                            $"   Table '{ek}' uses the MergeUpsert strategy, which requires a PK to prevent duplicates.\n" +
                            $"   Without a PK, every sync will create duplicate rows.\n\n" +
                            $"   Action Required:\n" +
                            $"   1. Open SYS_DATA_MAP in the Google Sheet.\n" +
                            $"   2. Add a mapping row for the column '{pkCol.ATTRIBUTE_KEY}'.\n" +
                            $"   3. Ensure SOURCE_EXPRESSION matches the column name in your data file.";

                        _log.LogError($"[{ek}] FATAL: PK '{pkCol.ATTRIBUTE_KEY}' not mapped.\n{msg}", null, SourceName);
                        hasFatalError = true;
                    }
                    else
                    {
                        // ReplaceAll without PK works but needs a warning
                        string msg =
                            $"🟡 Warning: The Primary Key (PK) '{pkCol.ATTRIBUTE_KEY}' is missing from the source data.\n" +
                            $"   Table '{ek}' uses ReplaceAll, so it will proceed. However, without a PK, specific rows cannot be updated in the future.\n" +
                            $"   It is recommended to add a mapping for '{pkCol.ATTRIBUTE_KEY}' in SYS_DATA_MAP.";

                        _log.LogWarning($"[{ek}] PK '{pkCol.ATTRIBUTE_KEY}' not mapped (ReplaceAll — non-fatal).\n{msg}", SourceName);
                    }
                }
            }

            // ── CHECK 2: Mandatory columns without mapping ──
            // "Mapped" means the mapping can actually PRODUCE a value, not merely that a SYS_DATA_MAP row
            // exists: a header-bound mapping whose header was not found in the file delivers nothing. The
            // old presence-only test let a mandatory column with a missing header pass this gate, and the
            // failure only surfaced far downstream as every row being dropped on the critical-null check.
            var mappedTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var b in bindings)
                if (b.IsBound) mappedTargets.Add(b.TargetKey);

            foreach (var col in context.PersistedColumns)
            {
                if (mappedTargets.Contains(col.ATTRIBUTE_KEY)) continue;

                if (col.IS_MANDATORY)
                {
                    // Distinguish "no SYS_DATA_MAP row at all" from "a row exists but its header was not
                    // found in the file" — the fix is different, and telling someone to add a row that is
                    // already there sends them looking in the wrong place.
                    bool hasMapRow = mappings.Any(m =>
                        string.Equals(m.TARGET_ATTRIBUTE_KEY, col.ATTRIBUTE_KEY, StringComparison.OrdinalIgnoreCase));

                    string action = hasMapRow
                        ? $"   Action Required:\n" +
                          $"   1. Open SYS_DATA_MAP in the Google Sheet.\n" +
                          $"   2. The mapping row for '{col.ATTRIBUTE_KEY}' exists, but its SOURCE_EXPRESSION does not " +
                          $"match any column in the data file.\n" +
                          $"   3. Correct SOURCE_EXPRESSION to the exact column name in the file (see the " +
                          $"'[MAPPING ERROR]' entry above for the columns that were found)."
                        : $"   Action Required:\n" +
                          $"   1. Open SYS_DATA_MAP in the Google Sheet.\n" +
                          $"   2. Add a mapping row: TARGET_ATTRIBUTE_KEY='{col.ATTRIBUTE_KEY}'.\n" +
                          $"   3. Set SOURCE_EXPRESSION to the exact column name in your data file.";

                    string msg =
                        $"🔴 Error: The mandatory field '{col.ATTRIBUTE_KEY}' ({col.DISPLAY_HEADER}) is missing from the data file.\n" +
                        $"   This field is required (IS_MANDATORY=true). Without it, all rows will be rejected.\n\n" +
                        action;

                    _log.LogError(
                        $"[{ek}] Mandatory column '{col.ATTRIBUTE_KEY}' " +
                        $"{(hasMapRow ? "is mapped but its header was not found in the source" : "has no mapping")}.\n{msg}",
                        null, SourceName);
                    hasFatalError = true;
                }
                else
                {
                    string msg =
                        $"🟡 Warning: The field '{col.ATTRIBUTE_KEY}' ({col.DISPLAY_HEADER}) is missing from the data file.\n" +
                        $"   It will be left empty (NULL) in the system. This is acceptable if the field is optional.\n" +
                        $"   If this data is important, please add a mapping in SYS_DATA_MAP.";

                    _log.LogDebug($"[{ek}] {msg}", SourceName);
                }
            }

            // ── CHECK 3: Summary ──
            int unmapped = context.PersistedColumns.Count() - mappedTargets.Count;
            if (unmapped > 0)
            {
                _log.LogDebug(
                    $"📊 [{ek}] Coverage Summary: {mappedTargets.Count} out of {context.PersistedColumns.Count()} fields mapped " +
                    $"({unmapped} fields have no data and will remain empty).", SourceName);
            }

            return !hasFatalError;
        }

        // Row filter (EvaluateRowFilter) lives in MappingHelpers — pure operator table, unit-tested.
    }
}
