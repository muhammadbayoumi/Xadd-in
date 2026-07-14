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
 *   Step 6 → WriteToDatabase     (transactional BulkInsert)
 *   Step 7 → SaveSyncState       (decision snapshot)
 *
 * FIXES APPLIED:
 *   P0-3  → EnsurePhysicalSchema uses ALL PersistedColumns (no IS_VISIBLE filter)
 *   P1-2  → Fingerprint replaced by DecisionHash (no license tier in source fingerprint)
 *   P1-3  → Empty row detection optimized (sample first 3 cells, not All())
 *   P2-2  → CreateTeaserAsync no longer wraps sync code in Task.Run
 *   NEW   → Uses _SYS_SYNC_STATE + SchemaHash for drift detection
 * ======================================================================================================== */

using mbiXaddin.Core;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Models;
using mbiXaddin.Core.Security;
using mbiXaddin.Core.Utils;
using mbiXaddin.Core.Validation;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Pipeline;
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
    // ============================================================
    // RESULT TYPES
    // ============================================================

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

        public static IngestionResult Ok(string src, string entity, int rows, int skipped, TimeSpan dur, bool teaser = false)
            => new IngestionResult { SourceKey = src, EntityKey = entity, Success = true, IsTeaser = teaser, RowsIngested = rows, RowsSkipped = skipped, Duration = dur };

        public static IngestionResult Fail(string src, string entity, string error)
            => new IngestionResult { SourceKey = src, EntityKey = entity, Success = false, ErrorMessage = error };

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

    // ============================================================
    // SERVICE
    // ============================================================

    public class DataIngestionService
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
        private readonly PipelineLogger _pipeLog;
        private readonly ISecurityContext _security;
        private readonly ValidationOrchestrator _validator;

        // Shared semaphore — throttles parallel HTTP downloads across ALL IngestEntityAsync calls.
        // مشاركة هذا الـ semaphore بين كل الـ entities يضمن أن الحد الأقصى للطلبات المتزامنة
        // هو MaxParallelDownloads على مستوى التطبيق كاملاً، وليس per-entity.
        private static readonly SemaphoreSlim _httpSemaphore =
            new SemaphoreSlim(MaxParallelDownloads, MaxParallelDownloads);


        public DataIngestionService(
            ILoggerService log,
            IHttpClientService http,
            LocalDbManager db,
            SqlBuilderService sql,
            IStatusBarService statusBar,
            PipelineLogger pipeLog,
            ISecurityContext security,
            ValidationOrchestrator validator)
        {
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _http = http ?? throw new ArgumentNullException(nameof(http));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _sql = sql ?? throw new ArgumentNullException(nameof(sql));
            _statusBar = statusBar ?? throw new ArgumentNullException(nameof(statusBar));
            _pipeLog = pipeLog ?? throw new ArgumentNullException(nameof(pipeLog));
            _security = security ?? throw new ArgumentNullException(nameof(security));
            _validator = validator ?? throw new ArgumentNullException(nameof(validator));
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
            // كل مصدر يُحمَّل ويُحلَّل ويُربَط بالـ mappings بشكل متوازٍ.
            // الـ semaphore يحدد 3 عمليات متزامنة كحد أقصى (MaxParallelDownloads).
            // الـ I/O (HTTP download) هو الخانق الرئيسي — التوازي هنا يعطي 5-10x تسريع
            // لجداول 3-5 مصادر.
            //
            // كل PrepareSourceAsync مستقلة تماماً:
            //   - لا تكتب للـ DB (منع data races)
            //   - تفتح PipelineSession خاصة بها
            //   - أي فشل في مصدر لا يوقف الباقين (try/catch داخلي)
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
            // الكتابة للـ SQLite يجب أن تبقى متسلسلة لأسباب حرجة:
            //   1. ReplaceAll state (Truncate مرة واحدة فقط قبل أول كتابة ناجحة)
            //   2. _activeTransaction في LocalDbManager مشترك — التوازي يكسره
            //   3. SQLite locking overhead عند الكتابة المتوازية
            //
            // كل مصدر في الـ loop:
            //   - إذا فشل/تُخُطِّي في Phase 1 → سجّل النتيجة واستمر
            //   - إذا نجح → Truncate (إن لزم) ثم WriteToDatabase ثم SaveSyncState
            //   - أي crash هنا يُسجَّل ولا يوقف باقي المصادر
            // ══════════════════════════════════════════════════════════════

            foreach (var prep in prepared)
            {
                // --- حالات لا تحتاج كتابة للـ DB ---
                if (prep.EarlyResult != null)
                {
                    results.Add(prep.EarlyResult);
                    _log.LogInfo(prep.EarlyResult.ToString(), SourceName);
                    prep.Dispose();
                    continue;
                }

                // --- كتابة ناجحة: Truncate + Write + SaveState ---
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
                return FinishAbortedRebuild(prepared, results, context.EntityKey,
                    "Rebuild aborted: another source in this ReplaceAll entity failed to prepare.");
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

                foreach (var p in writers)
                {
                    parentScope?.Update("Sync",
                        $"{context.DisplayName} ← {p.Source.DISPLAY_LABEL ?? p.Source.PROFILE_KEY}");

                    var mr = StreamSourceIntoSession(context, p, session);

                    if (mr.writeFailed)
                    {
                        _log.LogError(
                            $"[REBUILD ABORT] '{context.EntityKey}': streamed write failed for '{p.Source.SOURCE_KEY}' — rolled back.",
                            null, SourceName);
                        return FinishAbortedRebuild(prepared, results, context.EntityKey,
                            "Rebuild rolled back (a source's write failed).");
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
                    p.Session?.LogIngest(c.mapped, c.skipped, p.TotalRowsParsed, sw.ElapsedMilliseconds);
                    p.Session?.LogSyncEnd(true, c.mapped, $"Source '{p.Source.SOURCE_KEY}' rebuilt: {c.mapped} rows.");
                    results.Add(IngestionResult.Ok(p.Source.SOURCE_KEY, context.EntityKey, c.mapped, c.skipped, sw.Elapsed));
                }
                p.Dispose();
            }

            _log.LogInfo(
                $"[REBUILD] '{context.EntityKey}': atomic ReplaceAll rebuild committed — {writers.Count} source(s), {totalRows} rows.",
                SourceName);
            return results;
        }

        // Shared tail for an aborted rebuild: the write session's Dispose already rolled the transaction
        // back (old data intact). Report each source — preserve an existing skip, mark a writer with the
        // abort reason — and close its pipeline session.
        private List<IngestionResult> FinishAbortedRebuild(
            PreparedSource[] prepared, List<IngestionResult> results, string entityKey, string reason)
        {
            foreach (var p in prepared)
            {
                results.Add(p.EarlyResult ?? IngestionResult.Fail(p.Source.SOURCE_KEY, entityKey, reason));
                p.Session?.LogSyncEnd(false, 0, reason);
                p.Dispose();
            }
            return results;
        }

        // ============================================================
        // CORE: TWO-PHASE SOURCE PIPELINE
        // ────────────────────────────────────────────────────────────
        // التصميم: كل مصدر يمر بمرحلتين منفصلتين:
        //
        //   Phase 1 — PrepareSourceAsync (parallel)
        //     • Security gates + SyncFreq + DecisionHash check
        //     • HTTP download (throttled by _httpSemaphore)
        //     • Parse TSV + Map rows
        //     • لا كتابة للـ DB
        //     • يُنتج PreparedSource يحمل النتيجة
        //
        //   Phase 2 — FinalizeSourceWrite (sequential)
        //     • Truncate (ReplaceAll, إذا لزم)
        //     • WriteToDatabase (SQLite BulkInsert)
        //     • SaveSyncState (decision hash snapshot)
        //     • يُغلق PipelineSession
        // ============================================================

        /// <summary>
        /// Entitlement snapshot captured ONCE per IngestEntityAsync call and threaded through
        /// GATE 1 → GATE 2 → column masking → tier-resync check → SaveSyncState stamp. This kills
        /// the mid-run TOCTOU where a license verdict lands between Phase 1 (mask decision) and
        /// Phase 2 (state stamp): rows masked at Free but stamped Premium would satisfy the
        /// tier-aware unchanged check forever — re-creating the exact deadlock this fixes.
        /// Region checks stay live on ISecurityContext (the region axis is session-stable).
        /// </summary>
        private readonly struct RunEntitlement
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

        /// <summary>
        /// نتيجة Phase 1 — تحمل إما (أ) نتيجة نهائية (skip/fail) بدون كتابة،
        /// أو (ب) صفوف mapped جاهزة للكتابة في Phase 2.
        /// </summary>
        private sealed class PreparedSource : IDisposable
        {
            public DataSourceEntity Source { get; set; }
            public PipelineSession Session { get; set; }
            public System.Diagnostics.Stopwatch Stopwatch { get; set; }

            // --- EarlyResult: إذا موجود، Phase 2 يتجاوز الكتابة ---
            //     (skip بسبب security/freq/unchanged، أو fail بسبب download/parse)
            public IngestionResult EarlyResult { get; set; }

            // --- Prepared payload (إذا EarlyResult == null): جاهز للكتابة ---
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
                Session?.Dispose();
                StagedFile?.Dispose();
            }
        }

        /// <summary>
        /// Phase 1 — يُنفَّذ بالتوازي عبر كل المصادر.
        /// مستقل تماماً: لا يكتب للـ DB، لا يشارك state مع مصادر أخرى.
        /// الـ HTTP throttled عبر _httpSemaphore (3 طلبات متزامنة كحد أقصى).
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
            int? storedTierWeight = null;
            if (!string.IsNullOrEmpty(storedState?.UserTier) &&
                Enum.TryParse(storedState.UserTier, true, out LicenseTier storedTier))
                storedTierWeight = (int)storedTier;

            if (storedState != null &&
                IngestionSkipPolicy.ShouldForceResync(storedTierWeight, (int)ent.Tier, ent.Verified))
                return true;

            var migration = FingerprintMigrationPolicy.Decide(
                storedState?.DecisionHash, BuildDecisionHashV1(context, source), BuildDecisionHashV2(context, source));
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
                Stopwatch = System.Diagnostics.Stopwatch.StartNew(),
                Session = _pipeLog.BeginSession(context.EntityKey, source.SOURCE_KEY)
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

                    if (why == SkipReason.LicenseInsufficient)
                        prep.Session.LogAccessBlocked(source.SOURCE_KEY,
                            $"License insufficient. Required={source.MIN_LICENSE_REQ}, Current={ent.Tier}.");
                    else if (why == SkipReason.RegionMismatch)
                        prep.Session.LogRegionBlocked(source.SOURCE_KEY,
                            $"Source region={source.SOURCE_REGION}, User region={_security.GetCurrentRegion()}.");
                    else if (why == SkipReason.Inactive)
                        prep.Session.LogSyncSkip($"Source '{source.SOURCE_KEY}' is inactive (IS_ACTIVE=false).");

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

                int? storedTierWeight = null;
                if (!string.IsNullOrEmpty(storedState?.UserTier) &&
                    Enum.TryParse(storedState.UserTier, true, out LicenseTier storedTier))
                    storedTierWeight = (int)storedTier;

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
                    prep.Session.LogSyncSkip(
                        "Tier heal deferred — no download URL available from cached metadata (offline).");
                    forceTierResync = false;
                }

                if (forceTierResync)
                {
                    _log.LogInfo(
                        $"[TIER-RESYNC] {context.EntityKey}/{source.SOURCE_KEY}: stored tier " +
                        $"'{storedState.UserTier ?? "NULL"}' ≠ effective '{ent.Tier}' (verified={ent.Verified}) — " +
                        "forcing re-ingest to heal tier-stale rows.", SourceName);
                    prep.Session.LogInfo(
                        $"Tier resync forced: rows were ingested for '{storedState.UserTier ?? "NULL"}', " +
                        $"session tier is '{ent.Tier}'.");
                }

                // ── DECISION INPUTS: compute the fingerprint FIRST (defect #4) ──
                // A changed version/fingerprint must ALWAYS win over the SyncFreq schedule, so the
                // change detection runs before the schedule gate rather than after it.
                string newHash = BuildDecisionHashV2(context, source);
                string storedHash = storedState?.DecisionHash;

                // v1→v2 migration (defect #5): the frozen v1 recompute distinguishes a legacy hash whose
                // inputs are unchanged (restamp, no re-download) from a genuine change (re-ingest).
                var migration = FingerprintMigrationPolicy.Decide(
                    storedHash, BuildDecisionHashV1(context, source), newHash);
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
                    prep.Session.LogInfo("Fingerprint upgraded v1→v2 (inputs unchanged; no re-download).");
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
                            prep.Session.LogSyncSkip(
                                $"SyncFreq={freq}: synced {elapsed.TotalHours:F0}h ago, " +
                                $"interval={interval.TotalHours:F0}h. Not due yet.");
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
                    prep.Session.LogSyncSkip(
                        $"No changes detected (VERSION_TAG={source.VERSION_TAG ?? "null"}, DecisionHash={newHash}). " +
                        $"Decision inputs are identical to last sync — skipping download.");
                    prep.EarlyResult = IngestionResult.Skip(source.SOURCE_KEY, context.EntityKey,
                        $"No changes (v={source.VERSION_TAG}).", SkipReason.Unchanged);
                    return prep;
                }

                prep.NewDecisionHash = newHash;

                prep.Session.LogSyncStart(
                    $"Source '{source.SOURCE_KEY}' starting sync for '{context.EntityKey}'. " +
                    $"Strategy={context.Definition.STORAGE_STRATEGY}, Profile={source.PROFILE_KEY}, " +
                    $"Version={source.VERSION_TAG ?? "null"}, Region={source.SOURCE_REGION ?? "GLOBAL"}.");

                // ── Per-source status scope (owned by prep, disposed by caller) ──
                prep.Scope = _statusBar.BeginScope(context.DisplayName ?? context.EntityKey);

                // تحقق من صحة الرابط قبل البدء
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
                    prep.Session.LogSyncSkip(
                        "No download URL available (offline cached metadata, or empty SOURCE_URI in the sheet) — deferred.");
                    prep.EarlyResult = IngestionResult.Skip(source.SOURCE_KEY, context.EntityKey,
                        "No download URL available.", SkipReason.DeferredNoUrl);
                    return prep;
                }

                if (!source.SOURCE_URI.StartsWith("http"))
                {
                    _log.LogError($"[CONFIG ERROR] Source '{source.SOURCE_KEY}' has an INVALID URL: '{source.SOURCE_URI}'.", null, SourceName);
                    prep.Session.LogError($"Source '{source.SOURCE_KEY}' has an INVALID SOURCE_URI. Cannot fetch data.");
                    prep.Session.LogSyncEnd(false, 0, $"Aborted: invalid SOURCE_URI.");
                    prep.EarlyResult = IngestionResult.Fail(source.SOURCE_KEY, context.EntityKey, "Invalid Source URL");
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
                    prep.Session.LogError($"Source '{source.SOURCE_KEY}' download failed: {dl.ErrorMessage}");
                    prep.Session.LogSyncEnd(false, 0, "Aborted: download failed.");
                    prep.EarlyResult = IngestionResult.Fail(source.SOURCE_KEY, context.EntityKey,
                        dl.ErrorMessage ?? "Download failed.");
                    return prep;
                }

                long sourceBytes = new FileInfo(stagedPath).Length;

                if (sourceBytes == 0)
                {
                    prep.Session.LogError($"Source '{source.SOURCE_KEY}' returned empty response from server.");
                    prep.Session.LogSyncEnd(false, 0, "Aborted: empty response.");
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
                    prep.Session.LogError(sizeMsg);
                    prep.Session.LogSyncEnd(false, 0, "Aborted: source exceeds size guard.");
                    prep.EarlyResult = IngestionResult.Fail(source.SOURCE_KEY, context.EntityKey, "Source exceeds size limit.");
                    return prep;
                }

                // ── Step 2: Read the header only (Phase 1) — the row body is streamed in Phase 2 ──
                prep.Scope.Update("Sync", "Preparing...");
                int skipRows = source.CONTEXT_PROPS?.SkipRows ?? 0;

                string[] headers;
                using (var headerReader = StreamingTsvReader.FromStream(File.OpenRead(stagedPath)))
                    headers = headerReader.Headers;

                prep.Session.LogInfo(
                    $"Prepared source with {headers.Length} columns. " +
                    $"Headers: [{string.Join(", ", headers.Take(10))}]{(headers.Length > 10 ? "..." : "")}");

                // ── Step 3: Load mappings ──
                // Profile resolution: null/"DEFAULT" → target entity (DataSourceEntity.ResolveProfileKey).
                string profile = source.ResolveProfileKey();

                var mappings = context.GetMappings(profile);
                if (mappings == null || mappings.Count == 0)
                {
                    prep.Session.LogError(
                        $"No mappings found for PROFILE_KEY='{profile}' " +
                        $"(original='{source.PROFILE_KEY}') in SYS_DATA_MAP. " +
                        $"All columns will be empty. Add mapping rows to SYS_DATA_MAP.");
                    prep.Session.LogSyncEnd(false, 0, $"Aborted: no mappings for profile '{profile}'.");
                    prep.EarlyResult = IngestionResult.Fail(source.SOURCE_KEY, context.EntityKey,
                        $"No mappings for profile '{profile}'.");
                    return prep;
                }

                // ── Step 4: Execution plan + integrity checks ──
                var plan = BuildExecutionPlan(headers, mappings, context, ent, prep.Session);

                bool integrityOk = ValidateMappingCompleteness(context, plan, mappings, prep.Session);
                if (!integrityOk)
                {
                    prep.Session?.LogSyncEnd(false, 0,
                        $"Aborted: critical mapping issues detected for '{context.EntityKey}'.");
                    prep.EarlyResult = IngestionResult.Fail(source.SOURCE_KEY, context.EntityKey,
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
                prep.Session?.LogSyncEnd(false, 0, "Cancelled by user.");
                prep.Dispose();               // release session + delete the (partial) staging file
                prep.Scope?.Complete("Cancelled");
                throw;
            }
            catch (Exception ex)
            {
                // Phase 1 crash — log and return as EarlyResult (Phase 2 will skip write)
                _log.LogError($"Preparation failed: '{source.SOURCE_KEY}'.", ex, SourceName);
                prep.Session?.LogError(
                    $"Preparation CRASHED for source '{source.SOURCE_KEY}': {ex.Message}",
                    $"{{\"exception\":\"{ex.GetType().Name}\"}}");
                prep.Session?.LogSyncEnd(false, 0, $"Crashed: {ex.Message}");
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
            TableMetadataContext context, PreparedSource prep, LocalDbManager.SourceWriteSession session)
        {
            string sourceKey = prep.Source.SOURCE_KEY;
            try
            {
                using (var reader = StreamingTsvReader.FromStream(File.OpenRead(prep.StagedFile.FilePath)))
                {
                    var result = ExecuteMapping(
                        reader.ReadDataRows(prep.SkipRows), prep.Plan, context.EntityKey, context.Columns,
                        sourceKey, prep.SkipRows, prep.Session,
                        MappingBatchSize,
                        batch =>
                        {
                            for (int i = 0; i < batch.Count; i++)
                                batch[i][LocalDbManager.ProvenanceColumn] = sourceKey;
                            return session.WriteBatch(batch);
                        });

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
                prep.Session?.LogError($"Streamed read failed for '{sourceKey}': {ex.Message}");
                return (0, 0, true);
            }
        }

        /// <summary>
        /// Phase 2 — يُنفَّذ بالتسلسل، يكتب البيانات المُحضَّرة للـ SQLite.
        /// يُستدعى فقط إذا Phase 1 نجحت (prep.EarlyResult == null).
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

                using (var writeSession = _db.BeginSourceWrite(context.EntityKey, truncateFirst, replaceOnConflict))
                {
                    if (!writeSession.Started)
                    {
                        prep.Stopwatch.Stop();
                        _log.LogError(
                            $"Streamed write not started for '{sourceKey}' — a transaction is already active.",
                            null, SourceName);
                        prep.Session.LogSyncEnd(false, 0, "Write not started: transaction conflict.");
                        prep.Scope?.Complete("Sync failed");
                        return IngestionResult.Fail(sourceKey, context.EntityKey, "Write not started (transaction conflict).");
                    }

                    // Map the parsed rows and stream them into the open transaction in batches (shared
                    // with the multi-source entity rebuild via StreamSourceIntoSession).
                    var mapResult = StreamSourceIntoSession(context, prep, writeSession);

                    totalMapped = mapResult.totalMapped;
                    skipped = mapResult.skipped;
                    writeFailed = mapResult.writeFailed;

                    if (writeFailed)
                    {
                        // A batch write failed → leaving the using-scope rolls the whole transaction back.
                        prep.Stopwatch.Stop();
                        _log.LogError($"Streamed write failed mid-stream for '{sourceKey}'; rolled back.", null, SourceName);
                        prep.Session.LogSyncEnd(false, 0, "Streamed write failed — rolled back.");
                        prep.Scope?.Complete("Sync failed");
                        return IngestionResult.Fail(sourceKey, context.EntityKey, "Streamed write failed (rolled back).");
                    }

                    if (totalMapped == 0)
                    {
                        // Zero valid rows: do NOT commit (Dispose rolls back any truncate). The existing
                        // data is preserved and the version is not advanced — matches the prior behavior.
                        prep.Stopwatch.Stop();
                        _log.LogError(
                            $"[DATA INTEGRITY FAIL] Table '{context.EntityKey}': processed {prep.TotalRowsParsed} raw rows but ZERO valid.",
                            null, SourceName);
                        prep.Session.LogError(
                            $"DATA INTEGRITY FAILURE: {prep.TotalRowsParsed} raw rows processed but ZERO valid rows produced. " +
                            $"Profile='{prep.Source.PROFILE_KEY}'. Check: mapping alignment, mandatory columns, type matches.");
                        prep.Session.LogSyncEnd(false, 0, "All rows dropped — zero valid.");
                        prep.Scope?.Complete("No valid rows");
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
                    prep.Session.LogSyncEnd(false, 0, $"Write not committed: {outcome.FailureCode}.");
                    prep.Scope?.Complete("Sync failed");
                    return IngestionResult.Fail(sourceKey, context.EntityKey,
                        $"Write not committed ({outcome.FailureCode}).");
                }

                // Truncate committed as part of this source's atomic write — mark it so the rest of a
                // multi-source ReplaceAll run does not truncate again.
                if (truncateFirst)
                {
                    replaceState.Truncated = true;
                    _log.LogInfo($"Truncated '{context.EntityKey}' (ReplaceAll, atomic).", SourceName);
                    prep.Session.LogInfo($"Table '{context.EntityKey}' truncated (STORAGE_STRATEGY=ReplaceAll).");
                }

                prep.Stopwatch.Stop();

                prep.Session.LogIngest(totalMapped, skipped, prep.TotalRowsParsed, prep.Stopwatch.ElapsedMilliseconds);
                prep.Session.LogSyncEnd(true, totalMapped,
                    $"Source '{sourceKey}' completed: {totalMapped} rows ingested, " +
                    $"{skipped} dropped, {prep.TotalRowsParsed} total from source. Duration={prep.Stopwatch.Elapsed.TotalSeconds:F1}s.");

                prep.Scope?.Complete($"Synced {totalMapped} records");
                return IngestionResult.Ok(sourceKey, context.EntityKey,
                    totalMapped, skipped, prep.Stopwatch.Elapsed);
            }
            catch (Exception ex)
            {
                prep.Stopwatch.Stop();
                _log.LogError($"Write failed: '{prep.Source.SOURCE_KEY}'.", ex, SourceName);
                prep.Session.LogError(
                    $"DB write CRASHED for source '{prep.Source.SOURCE_KEY}': {ex.Message}",
                    $"{{\"exception\":\"{ex.GetType().Name}\"}}");
                prep.Session.LogSyncEnd(false, 0, $"Crashed: {ex.Message}");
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
        // EXECUTION PLAN (compiled once per source)
        // ============================================================

        private List<MappingAction> BuildExecutionPlan(
            string[] headers,
            IReadOnlyList<DataMapEntity> mappings,
            TableMetadataContext context,
            RunEntitlement ent,
            PipelineSession session = null)
        {
            var plan = new List<MappingAction>(mappings.Count);

            foreach (var map in mappings)
            {
                // 0. Sanitize key before lookup
                string targetKey = SanitizeKey(
                    map.TARGET_ATTRIBUTE_KEY, "TARGET_ATTRIBUTE_KEY",
                    context.EntityKey, session, _log, _pipeLog);
                map.TARGET_ATTRIBUTE_KEY = targetKey;

                // 1. يجب جلب العمود أولاً
                var col = context.GetColumn(targetKey);

                // 2. الآن نفحصه: إذا كان null (غير موجود في SchemaRules) نتخطاه فوراً
                if (col == null)
                {
                    string msg =
                        $"🟡 Warning: The field '{map.TARGET_ATTRIBUTE_KEY}' exists in SYS_DATA_MAP but is not defined in SYS_SCHEMA_RULES.\n" +
                        $"   It has been automatically ignored to prevent database errors.\n\n" +
                        $"   Possible Causes:\n" +
                        $"   • Typo in TARGET_ATTRIBUTE_KEY (ensure it exactly matches the ATTRIBUTE_KEY in SYS_SCHEMA_RULES).\n" +
                        $"   • The column was removed from SYS_SCHEMA_RULES but not deleted from SYS_DATA_MAP.\n" +
                        $"   • The column belongs to a different table (incorrect ENTITY_KEY).\n\n" +
                        $"   Action Required: Verify the exact field name or delete this mapping row from SYS_DATA_MAP.";

                    _log.LogWarning($"[{context.EntityKey}] Orphan mapping: '{map.TARGET_ATTRIBUTE_KEY}' — not in schema.", SourceName);
                    session?.LogMapFail(map.TARGET_ATTRIBUTE_KEY, map.SOURCE_EXPRESSION ?? "", msg);
                    _pipeLog.LogPersistentAlert(context.EntityKey, null, PipelineSeverity.Warn,
                        PipelineEvent.AlertOrphanMapping, $"Orphan mapping: '{map.TARGET_ATTRIBUTE_KEY}' not in schema.");
                    continue;
                }                // 3. إذا وصلنا هنا، فالعمود موجود ونكمل العمل بأمان

                // Pinned-tier equivalent of _security.IsColumnAllowed — the mask decision must use
                // the SAME entitlement snapshot the sync state will be stamped with (see RunEntitlement).
                bool masked = col != null &&
                              col.LICENSE_TIER != LicenseTier.Free &&
                              !(ent.Allows(col.LICENSE_TIER) && col.IS_VISIBLE);

                var action = new MappingAction
                {
                    Map = map,
                    Column = col,
                    SourceIndex = ResolveHeaderIndex(headers, map, _log),
                    IsMasked = masked,
                    IsCritical = col != null && (col.IS_PK || col.IS_MANDATORY),
                    DataTypeName = col?.DATA_TYPE.ToString() ?? string.Empty
                };


                if (action.SourceIndex < 0 && map.SOURCE_TYPE == MapSourceType.Header)
                {
                    string availableHeaders = string.Join(", ", headers.Select(h => $"'{h}'"));
                    _log.LogError(
                        $"[MAPPING ERROR] Table '{context.EntityKey}': Target '{map.TARGET_ATTRIBUTE_KEY}' " +
                        $"expects header '{map.SOURCE_EXPRESSION}' (Mode={map.MATCH_MODE}) but it was NOT FOUND. " +
                        $"Found columns: [{availableHeaders}].",
                        null, SourceName);
                    session?.LogMapFail(map.TARGET_ATTRIBUTE_KEY, map.SOURCE_EXPRESSION,
                        $"Header '{map.SOURCE_EXPRESSION}' not found in source TSV (MatchMode={map.MATCH_MODE}). Column will be NULL.");
                }
                else if (map.SOURCE_TYPE == MapSourceType.Header)
                {
                    session?.LogMapResolve(map.TARGET_ATTRIBUTE_KEY, map.SOURCE_EXPRESSION,
                        map.MATCH_MODE.ToString(), "Header");
                }
                else if (map.SOURCE_TYPE == MapSourceType.Constant)
                {
                    session?.LogMapConstant(map.TARGET_ATTRIBUTE_KEY, map.SOURCE_EXPRESSION);
                }
                else
                {
                    session?.LogMapResolve(map.TARGET_ATTRIBUTE_KEY, map.SOURCE_EXPRESSION ?? "",
                        "N/A", map.SOURCE_TYPE.ToString());
                }

                plan.Add(action);
            }

            return plan;
        }

        // ============================================================
        // EXECUTE MAPPING (performance hot path)
        // ============================================================

        /// <summary>
        /// Maps parsed rows to DB rows and STREAMS them to <paramref name="writeBatch"/> in chunks of
        /// <paramref name="batchSize"/> (defect #13), so the full mapped-row set is never held in memory.
        /// All the per-source state (line numbers, sampled validation, aggregated lineage diagnostics) is
        /// maintained across batches because this remains ONE pass over the rows. Returns the totals plus
        /// a writeFailed flag — true means a batch write failed and the caller must roll the transaction
        /// back (the pass stops early).
        /// </summary>
        private (int totalMapped, int skipped, bool writeFailed) ExecuteMapping(
            IEnumerable<string[]> rows,
            List<MappingAction> plan,
            string entityKey,
            IReadOnlyList<SchemaRuleEntity> schema,
            string sourceKey,
            int skipRows,
            PipelineSession session,
            int batchSize,
            Func<List<Dictionary<string, object>>, bool> writeBatch)
        {
            int skipped = 0;
            int totalMapped = 0;
            int errCount = 0;
            bool writeFailed = false;
            var errBuf = new StringBuilder();
            var diag = new MapDiagnostics();

            // Source-scoped schema for the sampled raw-row validation: only the columns THIS
            // source actually maps, so a column owned by another source is never wrongly flagged
            // as a missing mandatory value.
            List<SchemaRuleEntity> validateSchema = null;
            int validatedRows = 0;
            if (schema != null && schema.Count > 0)
            {
                var mappedKeys = new HashSet<string>(
                    plan.Select(a => a.Map.TARGET_ATTRIBUTE_KEY), StringComparer.OrdinalIgnoreCase);
                var scoped = schema.Where(c => mappedKeys.Contains(c.ATTRIBUTE_KEY)).ToList();
                validateSchema = scoped.Count > 0 ? scoped : null;
            }

            // حساب رقم أول سطر بيانات في شيت جوجل:
            // +1 للهيدر، +1 لأن العداد يبدأ من 1 وليس 0
            int currentLine = skipRows + 2;

            // Batches are flushed to the writer as they fill — only one batch of mapped rows is ever in
            // memory (the accumulator reuses its buffer). A failed flush aborts the pass.
            var batcher = new BatchAccumulator<Dictionary<string, object>>(batchSize, writeBatch);

            foreach (var cells in rows)
            {
                // P1-3 FIX: sample first 3 cells instead of cells.All()
                if (IsEmptyRow(cells))
                {
                    skipped++;
                    currentLine++;
                    continue;
                }

                // T3: sampled per-cell raw-row validation — the richest human-data-entry detector.
                // Findings flow to the pipeline trace/alerts via ValidationAlertBridge, not the dev log.
                if (validateSchema != null && validatedRows < MaxValidateSampleRows)
                {
                    ValidateRawSample(cells, plan, validateSchema, entityKey, sourceKey, currentLine);
                    validatedRows++;
                }

                errBuf.Clear();
                var row = MapRow(cells, plan, entityKey, errBuf, ref errCount, currentLine, session, diag);

                if (row == null)
                {
                    skipped++;
                    currentLine++;
                    continue;
                }

                totalMapped++;
                currentLine++;

                if (!batcher.Add(row)) { writeFailed = true; break; }
            }

            // Flush the final partial batch.
            if (!writeFailed && !batcher.Complete())
                writeFailed = true;

            if (skipped > 0)
            {
                _log.LogInfo($"'{entityKey}': {totalMapped} mapped | {skipped} skipped.", SourceName);
                session?.LogWarning(
                    $"{skipped} row(s) dropped during mapping. {totalMapped} valid row(s) produced from {totalMapped + skipped} source rows.");
            }

            // P5.5 / P5.2 / P5.3: surface column-level lineage as events, aggregated per column so the
            // trace volume stays bounded by column count, not row count.
            if (session != null)
            {
                foreach (var kv in diag.DefaultUsed)
                    session.LogDefaultUsed(kv.Key, diag.DefaultValue[kv.Key], kv.Value);

                foreach (var kv in diag.TransformFailed)
                    session.LogTransformFail(kv.Key, kv.Value.SampleInfo, kv.Value.SampleRaw,
                        $"{kv.Value.Count} row(s) failed; e.g. {kv.Value.SampleError}");

                foreach (var kv in diag.ConvertFailed)
                    session.LogTypeConvertFail(kv.Key, kv.Value.SampleRaw, kv.Value.SampleInfo,
                        $"{kv.Value.Count} row(s) could not be parsed; cell(s) stored as NULL");
            }

            return (totalMapped, skipped, writeFailed);
        }

        /// <summary>
        /// T3 — runs the full per-cell ValidateRawRow on one raw source row (sampled by the caller) and
        /// routes every non-Info finding to the pipeline via the shared ValidationAlertBridge, so the
        /// column + code structured identity and dedup are preserved. Observability must never break
        /// ingestion, so all failures are swallowed.
        /// </summary>
        private void ValidateRawSample(
            string[] cells,
            List<MappingAction> plan,
            List<SchemaRuleEntity> schema,
            string entityKey,
            string sourceKey,
            int lineNum)
        {
            try
            {
                var rawRow = new Dictionary<string, string>(plan.Count, StringComparer.OrdinalIgnoreCase);
                foreach (var action in plan)
                    rawRow[action.Map.TARGET_ATTRIBUTE_KEY] = ResolveRawValue(cells, action);

                var report = _validator.ValidateRawRow(entityKey, rawRow, schema, lineNum);
                foreach (var result in report.Results)
                    ValidationAlertBridge.Raise(_pipeLog, entityKey, sourceKey, result);
            }
            catch (Exception ex)
            {
                _log.LogDebug($"ValidateRawSample failed at line {lineNum}: {ex.Message}", SourceName);
            }
        }

        /// <summary>
        /// Fast empty-row detection: checks first 3 cells as sample.
        /// Avoids O(n) scan on every row.
        /// </summary>
        private static bool IsEmptyRow(string[] cells)
        {
            if (cells == null || cells.Length == 0) return true;

            int check = Math.Min(cells.Length, 3);
            for (int i = 0; i < check; i++)
            {
                if (!string.IsNullOrWhiteSpace(cells[i]))
                    return false;
            }

            // All sampled cells empty — do a full check only if row is short
            if (cells.Length <= 3) return true;

            for (int i = 3; i < cells.Length; i++)
            {
                if (!string.IsNullOrWhiteSpace(cells[i]))
                    return false;
            }

            return true;
        }

        private Dictionary<string, object> MapRow(
            string[] cells,
            List<MappingAction> plan,
            string entityKey,
            StringBuilder errBuf,
            ref int errCount,
            int lineNum,
            PipelineSession session = null,
            MapDiagnostics diag = null)
        {
            var row = new Dictionary<string, object>(plan.Count, StringComparer.OrdinalIgnoreCase);

            foreach (var action in plan)
            {
                string colKey = action.Map.TARGET_ATTRIBUTE_KEY;

                // ── GATE 3: masked column ──
                if (action.IsMasked)
                {
                    row[colKey] = TeaserText;
                    continue;
                }

                // ── Resolve raw value ──
                string raw = ResolveRawValue(cells, action);

                // ── AutoTrim ──
                var cfg = action.Map.PROCESS_CONFIG;
                if (cfg.AutoTrim && raw != null) raw = raw.Trim();

                // ── Null strategy ──
                if (string.IsNullOrEmpty(raw))
                {
                    switch (cfg.NullStrategy)
                    {
                        case "UseDefault":
                            raw = cfg.DefaultValue;
                            if (!string.IsNullOrEmpty(raw)) diag?.RecordDefault(colKey, raw);
                            break;
                        case "Fail":
                            if (action.IsCritical)
                            {
                                LogError(errBuf, colKey, "NULL_CRITICAL", entityKey, ref errCount, lineNum, session);
                                return null;
                            }
                            break;
                    }
                }

                // ── Transform chain ──
                object value = null;
                if (!string.IsNullOrEmpty(raw))
                {
                    try
                    {
                        value = DataSanitizer.ApplyTransformChain(
                            raw,
                            action.Map.TRANSFORM_CHAIN,
                            logWarning: msg => _log.LogWarning(msg, SourceName));
                    }
                    catch (Exception ex)
                    {
                        // P5.3: record the transform failure as lineage (aggregated per column below),
                        // independent of the error strategy applied next.
                        diag?.RecordTransformFail(colKey, action.Map.TRANSFORM_CHAIN, raw, ex.Message);
                        switch (cfg.ErrorStrategy)
                        {
                            case "UseDefault":
                                value = cfg.DefaultValue;
                                if (!string.IsNullOrEmpty(cfg.DefaultValue)) diag?.RecordDefault(colKey, cfg.DefaultValue);
                                break;
                            case "Fail":
                                LogError(errBuf, colKey, "TRANSFORM_FAIL", entityKey, ref errCount, lineNum, session);
                                return null;
                        }
                    }
                }

                // ── Type cast ──
                if (value != null && !string.IsNullOrEmpty(action.DataTypeName))
                {
                    string beforeCast = value.ToString();
                    value = SmartConverter.ParseToDbValue(beforeCast, action.DataTypeName);
                    // P5.2: a non-empty value that parses to null is a type-conversion failure
                    // (the cell is stored as NULL). Aggregated per column below.
                    if (value == null && !string.IsNullOrEmpty(beforeCast))
                        diag?.RecordConvertFail(colKey, beforeCast, action.DataTypeName);
                }

                // ── ROW FILTER (config-driven row exclusion) ──
                if (!string.IsNullOrEmpty(cfg.RowFilter))
                {
                    if (!EvaluateRowFilter(value, cfg.RowFilter))
                    {
                        LogError(errBuf, colKey, "FILTERED", entityKey, ref errCount, lineNum, session);
                        return null;  // ← entire row dropped
                    }
                }


                // ── Critical null check ──
                if (value == null && action.IsCritical)
                {
                    LogError(errBuf, colKey, "NULL_CRITICAL_FINAL", entityKey, ref errCount, lineNum, session);
                    return null;
                }

                row[colKey] = value;
            }

            if (row.Count > 0) return row;

            // No column produced a value (all masked/empty/filtered away) — record the drop too,
            // routed through the same capped logger so it reaches both the dev log and the trace.
            LogError(errBuf, "(row)", "NO_VALUES_PRODUCED", entityKey, ref errCount, lineNum, session);
            return null;
        }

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
                    _db.SetSyncState(new SyncStateRecord
                    {
                        EntityKey = context.EntityKey,
                        SourceKey = "*",
                        SchemaHash = currentHash,
                        SyncStatus = "SCHEMA_CREATED",
                        SyncedAt = DateTime.UtcNow
                    });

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

                // Log schema drift to pipeline for forensic review
                using (var driftSession = _pipeLog.BeginSession(context.EntityKey))
                {
                    driftSession.LogSchemaDrift(storedHash?.Substring(0, 8), currentHash.Substring(0, 8), colCount);
                }
                // DROP + recreate
                _db.DropTable(context.EntityKey);

                // Clear ALL sync states for this entity (forces full re-sync)
                _db.ClearSyncState(context.EntityKey);

                string rebuildSql = _sql.BuildFullSetupScript(context);
                if (!string.IsNullOrWhiteSpace(rebuildSql))
                    _db.ExecuteNonQuery(rebuildSql);

                // Save new schema hash
                _db.SetSyncState(new SyncStateRecord
                {
                    EntityKey = context.EntityKey,
                    SourceKey = "*",
                    SchemaHash = currentHash,
                    SyncStatus = "SCHEMA_REBUILT",
                    SyncedAt = DateTime.UtcNow
                });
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
        /// <summary>
        /// FROZEN legacy 32-bit fingerprint (v1) — DO NOT CHANGE. It is kept ONLY to recognize a
        /// pre-v2 stored hash during the one-time v1→v2 migration (FingerprintMigrationPolicy): if this
        /// recompute still matches the stored value, the v1 inputs are unchanged and we restamp to v2
        /// in place instead of re-downloading. Every NEW write is a v2 hash (BuildDecisionHashV2).
        /// </summary>
        private static string BuildDecisionHashV1(TableMetadataContext context, DataSourceEntity source)
        {
            // Format: "VERSION_TAG|ACTIVE|REGION|MIN_LICENSE|SCHEMA_HASH"
            var sb = new StringBuilder(100);
            sb.Append(source.VERSION_TAG ?? "0").Append('|');
            sb.Append(source.IS_ACTIVE ? '1' : '0').Append('|');
            sb.Append((source.SOURCE_REGION ?? "").ToUpperInvariant().Trim()).Append('|');
            sb.Append(source.MIN_LICENSE_REQ).Append('|');
            sb.Append(SqlBuilderService.BuildSchemaHash(context));

            // Simple hash — not cryptographic, just for comparison
            int hash = 0;
            for (int i = 0; i < sb.Length; i++)
                hash = (hash * 31) + sb[i];

            return hash.ToString("X8");
        }

        /// <summary>
        /// The canonical SHA-256 data-decision fingerprint (v2, defect #5): "v2:&lt;64hex&gt;" over every
        /// input that determines this source's STORED data — the source fields, its resolved-profile
        /// mappings + transforms, and the entity's full column set + storage strategy. Unlike v1, a
        /// changed mapping / transform / column order / format / logic / semantic role is detected.
        /// The context-stable part is memoized on the context (identical for all the entity's sources).
        /// </summary>
        private static string BuildDecisionHashV2(TableMetadataContext context, DataSourceEntity source)
        {
            string ctxHash = context.CachedDecisionColumnsHash
                ?? (context.CachedDecisionColumnsHash = DecisionFingerprint.ContextStableHash(
                        context.Definition.STORAGE_STRATEGY.ToString(),
                        BuildColumnFacets(context.Columns)));

            string profile = source.ResolveProfileKey();
            var maps = context.Maps.TryGetValue(profile, out var profileMaps)
                ? BuildMapFacets(profileMaps)
                : null;

            return DecisionFingerprint.Build(
                source.VERSION_TAG,
                source.IS_ACTIVE,
                source.SOURCE_REGION,
                source.MIN_LICENSE_REQ.ToString(),
                profile,
                source.SOURCE_URI,
                source.CONTEXT_PROPS?.SkipRows ?? 0,
                ctxHash,
                maps);
        }

        private static List<DecisionFingerprint.ColumnFacet> BuildColumnFacets(
            IReadOnlyList<SchemaRuleEntity> columns)
        {
            var list = new List<DecisionFingerprint.ColumnFacet>(columns.Count);
            foreach (var c in columns)
                list.Add(new DecisionFingerprint.ColumnFacet
                {
                    AttributeKey = c.ATTRIBUTE_KEY,
                    DataType = c.DATA_TYPE.ToString(),
                    OrdinalPos = c.ORDINAL_POS,
                    IsPk = c.IS_PK,
                    IsMandatory = c.IS_MANDATORY,
                    IsVisible = c.IS_VISIBLE,
                    IsVirtual = c.IS_VIRTUAL,
                    LicenseTier = c.LICENSE_TIER.ToString(),
                    SemanticRole = c.SEMANTIC_ROLE.ToString(),
                    DisplayHeader = c.DISPLAY_HEADER,
                    UxConfigRaw = c.UX_CONFIG_RAW,
                    LogicConfigRaw = c.LOGIC_CONFIG_RAW
                });
            return list;
        }

        private static List<DecisionFingerprint.MapFacet> BuildMapFacets(
            IReadOnlyList<DataMapEntity> maps)
        {
            var list = new List<DecisionFingerprint.MapFacet>(maps.Count);
            foreach (var m in maps)
                list.Add(new DecisionFingerprint.MapFacet
                {
                    TargetAttributeKey = m.TARGET_ATTRIBUTE_KEY,
                    SourceType = m.SOURCE_TYPE.ToString(),
                    MatchMode = m.MATCH_MODE.ToString(),
                    SourceExpression = m.SOURCE_EXPRESSION,
                    TransformChain = m.TRANSFORM_CHAIN
                });
            return list;
        }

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
                SyncStatus = isTeaser ? "TEASER" : "SYNCED",
                RowCount = rowCount,
                SyncedAt = DateTime.UtcNow,
                DecisionHash = decisionHash
            };
        }

        // ============================================================
        // HEADER RESOLUTION
        // ============================================================

        private static int ResolveHeaderIndex(string[] headers, DataMapEntity map, ILoggerService log = null)
        {
            if (map.SOURCE_TYPE != MapSourceType.Header) return -1;
            if (string.IsNullOrWhiteSpace(map.SOURCE_EXPRESSION)) return -1;
            return FindHeader(headers, map.SOURCE_EXPRESSION, map.MATCH_MODE, log);
        }

        private static int FindHeader(string[] headers, string expr, MapMatchMode mode, ILoggerService log = null)
        {
            for (int i = 0; i < headers.Length; i++)
            {
                string h = headers[i]?.Trim() ?? string.Empty;
                bool match;

                switch (mode)
                {
                    case MapMatchMode.Contains:
                        match = h.IndexOf(expr, StringComparison.OrdinalIgnoreCase) >= 0;
                        break;
                    case MapMatchMode.StartsWith:
                        match = h.StartsWith(expr, StringComparison.OrdinalIgnoreCase);
                        break;
                    case MapMatchMode.Regex:
                        try { match = Regex.IsMatch(h, expr, RegexOptions.IgnoreCase); }
                        catch (ArgumentException rex)
                        {
                            // Invalid user-supplied regex (e.g. unclosed '['): log it so the mapping error
                            // is diagnosable, instead of silently surfacing later as a "header NOT FOUND".
                            log?.LogWarning($"Invalid regex mapping pattern '{expr}': {rex.Message}. Treating as no-match.", SourceName);
                            match = false;
                        }
                        break;
                    case MapMatchMode.Fuzzy:
                        match = IsFuzzyMatch(h, expr);
                        break;
                    default:
                        match = string.Equals(h, expr, StringComparison.OrdinalIgnoreCase);
                        break;
                }

                if (match) return i;
            }
            return -1;
        }

        private static bool IsFuzzyMatch(string a, string b, int tolerance = 2)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            a = a.ToUpperInvariant();
            b = b.ToUpperInvariant();
            if (Math.Abs(a.Length - b.Length) > tolerance) return false;   // cheap early-out

            return TextDistance.Levenshtein(a, b) <= tolerance;   // shared two-row implementation
        }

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
                case "SYNCTIMESTAMP": return DateTime.Now.ToString("yyyy-MM-dd");
                case "SYNCTIME": return DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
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

        private void LogError(StringBuilder errBuf, string colKey, string reason, string entityKey, ref int errCount, int lineNum, PipelineSession session = null)
        {
            errBuf.Append(colKey).Append(':').Append(reason).Append(';');
            errCount++;

            // Capped to MaxErrorLogs per sync so a fully-broken source cannot flood either sink.
            if (errCount <= MaxErrorLogs)
            {
                _log.LogWarning($"Row {lineNum} dropped [{entityKey}]: {errBuf}", SourceName);
                // P5.4: also record the drop as a STRUCTURED data-lineage event in the pipeline trace
                // (previously a dropped row reached only the add-in dev log, never _SYS_PIPELINE_LOG).
                session?.LogRowDrop(lineNum, $"column '{colKey}' — {reason}");
            }
            else if (errCount == MaxErrorLogs + 1)
            {
                _log.LogWarning($"[{entityKey}] Error logging suppressed after {MaxErrorLogs} entries.", SourceName);
                session?.LogRowDrop(lineNum, $"further drops suppressed after {MaxErrorLogs} entries");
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
            PipelineSession session, ILoggerService log, PipelineLogger pipeLog = null)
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
                session?.LogWarning(msg);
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
                session?.LogWarning(msg);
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
            IReadOnlyList<DataMapEntity> mappings,
            PipelineSession session)
        {
            string ek = context.EntityKey;
            bool hasFatalError = false;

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

                        _log.LogError($"[{ek}] FATAL: PK '{pkCol.ATTRIBUTE_KEY}' not mapped.", null, SourceName);
                        session?.LogError(msg);
                        _pipeLog.LogPersistentAlert(ek, null, PipelineSeverity.Error,
                            PipelineEvent.AlertPkMissing, $"PK '{pkCol.ATTRIBUTE_KEY}' not mapped in DataMap.");
                        hasFatalError = true;
                    }
                    else
                    {
                        // ReplaceAll without PK works but needs a warning
                        string msg =
                            $"🟡 Warning: The Primary Key (PK) '{pkCol.ATTRIBUTE_KEY}' is missing from the source data.\n" +
                            $"   Table '{ek}' uses ReplaceAll, so it will proceed. However, without a PK, specific rows cannot be updated in the future.\n" +
                            $"   It is recommended to add a mapping for '{pkCol.ATTRIBUTE_KEY}' in SYS_DATA_MAP.";

                        _log.LogWarning($"[{ek}] PK '{pkCol.ATTRIBUTE_KEY}' not mapped (ReplaceAll — non-fatal).", SourceName);
                        session?.LogWarning(msg);
                    }
                }
            }

            // ── CHECK 2: Mandatory columns without mapping ──
            var mappedTargets = new HashSet<string>(
                plan.Select(a => a.Map.TARGET_ATTRIBUTE_KEY),
                StringComparer.OrdinalIgnoreCase);

            foreach (var col in context.PersistedColumns)
            {
                if (mappedTargets.Contains(col.ATTRIBUTE_KEY)) continue;

                if (col.IS_MANDATORY)
                {
                    string msg =
                        $"🔴 Error: The mandatory field '{col.ATTRIBUTE_KEY}' ({col.DISPLAY_HEADER}) is missing from the data file.\n" +
                        $"   This field is required (IS_MANDATORY=true). Without it, all rows will be rejected.\n\n" +
                        $"   Action Required:\n" +
                        $"   1. Open SYS_DATA_MAP in the Google Sheet.\n" +
                        $"   2. Add a mapping row: TARGET_ATTRIBUTE_KEY='{col.ATTRIBUTE_KEY}'.\n" +
                        $"   3. Set SOURCE_EXPRESSION to the exact column name in your data file.";

                    _log.LogError($"[{ek}] Mandatory column '{col.ATTRIBUTE_KEY}' has no mapping.", null, SourceName);
                    session?.LogError(msg);
                    _pipeLog.LogPersistentAlert(ek, null, PipelineSeverity.Error,
                        PipelineEvent.AlertMandatoryUnmapped, $"Mandatory column '{col.ATTRIBUTE_KEY}' has no mapping.");
                    hasFatalError = true;
                }
                else
                {
                    string msg =
                        $"🟡 Warning: The field '{col.ATTRIBUTE_KEY}' ({col.DISPLAY_HEADER}) is missing from the data file.\n" +
                        $"   It will be left empty (NULL) in the system. This is acceptable if the field is optional.\n" +
                        $"   If this data is important, please add a mapping in SYS_DATA_MAP.";

                    session?.LogInfo(msg);
                }
            }

            // ── CHECK 3: Summary ──
            int unmapped = context.PersistedColumns.Count() - mappedTargets.Count;
            if (unmapped > 0)
            {
                session?.LogInfo(
                    $"📊 Coverage Summary: {mappedTargets.Count} out of {context.PersistedColumns.Count()} fields mapped " +
                    $"({unmapped} fields have no data and will remain empty).");
            }

            return !hasFatalError;
        }

        // ============================================================
        // ROW FILTER (config-driven row exclusion)
        // ============================================================

        /// <summary>
        /// Evaluates a row filter expression against a mapped value.
        /// Returns true = keep row, false = drop row.
        /// Format: "OPERATOR:value" or "OPERATOR" (for NOT_EMPTY/EMPTY)
        /// Supported: EQ, NEQ, GT, LT, GTE, LTE, CONTAINS, NOT_CONTAINS,
        ///            NOT_EMPTY, EMPTY, IN, NOT_IN
        /// </summary>
        private static bool EvaluateRowFilter(object value, string filter)
        {
            if (string.IsNullOrWhiteSpace(filter)) return true;

            string op, expected;
            int colonIdx = filter.IndexOf(':');
            if (colonIdx > 0)
            {
                op = filter.Substring(0, colonIdx).Trim().ToUpperInvariant();
                expected = filter.Substring(colonIdx + 1).Trim();
            }
            else
            {
                op = filter.Trim().ToUpperInvariant();
                expected = "";
            }

            string actual = value?.ToString()?.Trim() ?? "";

            // Operator list MUST stay in sync with ConfigVocabulary.RowFilterOperators —
            // DataMapEntity.Validate flags unknown operators at fetch time (default: keep the row).
            switch (op)
            {
                case "EQ":
                    return string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);

                case "NEQ":
                    return !string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);

                case "GT":
                    return decimal.TryParse(actual, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal gv)
                        && decimal.TryParse(expected, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal ge)
                        && gv > ge;

                case "LT":
                    return decimal.TryParse(actual, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal lv)
                        && decimal.TryParse(expected, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal le)
                        && lv < le;

                case "GTE":
                    return decimal.TryParse(actual, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal gtev)
                        && decimal.TryParse(expected, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal gtee)
                        && gtev >= gtee;

                case "LTE":
                    return decimal.TryParse(actual, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal ltev)
                        && decimal.TryParse(expected, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal ltee)
                        && ltev <= ltee;

                case "CONTAINS":
                    return actual.IndexOf(expected, StringComparison.OrdinalIgnoreCase) >= 0;

                case "NOT_CONTAINS":
                    return actual.IndexOf(expected, StringComparison.OrdinalIgnoreCase) < 0;

                case "NOT_EMPTY":
                    return !string.IsNullOrWhiteSpace(actual);

                case "EMPTY":
                    return string.IsNullOrWhiteSpace(actual);

                case "IN":
                    var allowed = expected.Split(',');
                    return allowed.Any(a => string.Equals(a.Trim(), actual, StringComparison.OrdinalIgnoreCase));

                case "NOT_IN":
                    var blocked = expected.Split(',');
                    return !blocked.Any(a => string.Equals(a.Trim(), actual, StringComparison.OrdinalIgnoreCase));

                default:
                    return true;
            }
        }
    }
}