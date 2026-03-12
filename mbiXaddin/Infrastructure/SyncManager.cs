/* ========================================================================================================
 * FILE: SyncManager.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * المُحرِّك الرئيسي لعملية المزامنة الكاملة.
 * يُنسِّق بين كل الخدمات لتحقيق هدف واحد:
 *   "جلب آخر البيانات من Google Sheets وتخزينها محلياً بشكل آمن ومتسق"
 *
 * RESPONSIBILITIES:
 *   ① Online check          → يتحقق من الاتصال قبل أي عملية
 *   ② Metadata sync         → يُحدِّث تعريفات الجداول والأعمدة
 *   ③ License change guard  → يكتشف تغيير الرخصة ويُنظِّف البيانات
 *   ④ Validation gate       → يتحقق من اكتمال كل context قبل الـ ingest
 *   ⑤ Data ingestion        → يستدعي DataIngestionService لكل جدول
 *   ⑥ State management      → يُحدِّث IAddinState طوال العملية
 *   ⑦ Result reporting      → يُعيد SyncReport شاملاً
 *
 * PIPELINE:
 *   RunAsync()
 *     ├─ CheckNetwork
 *     ├─ SyncMetadata          (MetadataOrchestrator)
 *     ├─ DetectLicenseChange
 *     │    └─ PurgeDowngradedData  (إذا انخفضت الرخصة)
 *     └─ foreach visible context
 *          ├─ ValidateContext
 *          └─ IngestEntityAsync  (DataIngestionService)
 *
 * CALLED BY:
 *   mbiXRibbon → SyncCommand (زر المزامنة)
 *   Bootstrapper → عند أول تشغيل
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.Core;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Models;
using mbiXaddin.Core.Security;
using mbiXaddin.Core.Validation;
using mbiXaddin.Infrastructure.Services;   // SkipReason
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.UI;
using SecurityContext = mbiXaddin.Core.Security.SecurityContext;

namespace mbiXaddin.Infrastructure.Services
{
    // ============================================================
    // RESULT TYPES
    // ============================================================

    /// <summary>نتيجة مزامنة جدول واحد — تحمل تفاصيل كل مصدر.</summary>
    public sealed class EntitySyncResult
    {
        public string EntityKey { get; set; }
        public bool Success { get; set; }
        public bool Skipped { get; set; }   // كل المصادر كانت skip
        public bool IsTeaser { get; set; }
        public int RowsIngested { get; set; }
        public string FailReason { get; set; }
        public TimeSpan Duration { get; set; }

        // ── تفصيل مصادر الجدول ──
        public int SourcesTotal { get; set; }
        public int SourcesSynced { get; set; }   // تم sync فعلي (بيانات جديدة)
        public int SourcesFailed { get; set; }   // خطأ حقيقي
        public int SourcesUnchanged { get; set; }   // fingerprint لم يتغير
        public int SourcesBlocked { get; set; }   // license أو region
        public int SourcesInactive { get; set; }   // IS_ACTIVE=false

        public override string ToString()
        {
            if (!Success && !Skipped)
                return string.Format("[FAIL]   {0} — {1}", EntityKey, FailReason);
            if (IsTeaser)
                return string.Format("[TEASER] {0}", EntityKey);
            if (Skipped)
                return string.Format("[SKIP]   {0} — {1}", EntityKey, FailReason);
            return string.Format(
                "[OK]     {0} — {1} rows | synced={2} unchanged={3} blocked={4} inactive={5} failed={6} | {7:F1}s",
                EntityKey, RowsIngested,
                SourcesSynced, SourcesUnchanged, SourcesBlocked, SourcesInactive, SourcesFailed,
                Duration.TotalSeconds);
        }
    }

    /// <summary>تقرير شامل لعملية مزامنة كاملة.</summary>
    public sealed class SyncReport
    {
        private readonly List<EntitySyncResult> _results = new List<EntitySyncResult>();

        public DateTime StartedAt { get; } = DateTime.Now;
        public DateTime? FinishedAt { get; private set; }
        public bool WasOnline { get; set; }
        public bool MetadataSynced { get; set; }
        public bool LicenseChanged { get; set; }
        public string FailReason { get; set; }

        public IReadOnlyList<EntitySyncResult> Results => _results;

        // ── إحصاء على مستوى الجداول ──
        public int TotalEntities => _results.Count;
        public int Passed => _results.Count(r => r.Success && !r.Skipped && !r.IsTeaser);
        public int Failed => _results.Count(r => !r.Success && !r.Skipped);
        public int Skipped => _results.Count(r => r.Skipped);
        public int Teasers => _results.Count(r => r.IsTeaser);

        // ── إحصاء على مستوى المصادر (مجموع كل الجداول) ──
        public int TotalSources => _results.Sum(r => r.SourcesTotal);
        public int SourcesSynced => _results.Sum(r => r.SourcesSynced);
        public int SourcesFailed => _results.Sum(r => r.SourcesFailed);
        public int SourcesUnchanged => _results.Sum(r => r.SourcesUnchanged);
        public int SourcesBlocked => _results.Sum(r => r.SourcesBlocked);
        public int SourcesInactive => _results.Sum(r => r.SourcesInactive);

        public bool AllDone => Failed == 0 && SourcesFailed == 0;
        public bool IsAborted => !string.IsNullOrEmpty(FailReason);

        public TimeSpan Duration =>
            FinishedAt.HasValue ? FinishedAt.Value - StartedAt : TimeSpan.Zero;

        internal void Add(EntitySyncResult r) { if (r != null) _results.Add(r); }
        internal void Complete() { FinishedAt = DateTime.Now; }

        public override string ToString()
        {
            // سطر ملخص واحد مضغوط للـ Log
            return string.Format(
                "[SyncReport] {0} | " +
                "Sources={1} Synced={2} Unchanged={3} Blocked={4} Inactive={5} Failed={6} Teasers={7} | " +
                "{8:F1}s{9}",
                AllDone && !IsAborted ? "SUCCESS" : "PARTIAL",
                TotalSources, SourcesSynced, SourcesUnchanged,
                SourcesBlocked, SourcesInactive, SourcesFailed, Teasers,
                Duration.TotalSeconds,
                IsAborted ? " | ABORTED: " + FailReason : string.Empty);
        }

        /// <summary>سطر مختصر للـ StatusBar.</summary>
        public string ToStatusBarString()
        {
            var parts = new System.Text.StringBuilder();
            if (SourcesSynced > 0) parts.AppendFormat("{0} synced | ", SourcesSynced);
            if (SourcesUnchanged > 0) parts.AppendFormat("{0} unchanged | ", SourcesUnchanged);
            if (SourcesBlocked > 0) parts.AppendFormat("{0} blocked | ", SourcesBlocked);
            if (SourcesInactive > 0) parts.AppendFormat("{0} inactive | ", SourcesInactive);
            if (SourcesFailed > 0) parts.AppendFormat("{0} failed | ", SourcesFailed);
            if (Teasers > 0) parts.AppendFormat("{0} teaser | ", Teasers);
            if (parts.Length > 3) parts.Length -= 3;  // remove trailing " | "
            return parts.Length > 0 ? parts.ToString() : "Nothing to sync";
        }
    }

    // ============================================================
    // SYNC MANAGER
    // ============================================================

    /// <summary>
    /// المُحرِّك الرئيسي لعملية المزامنة.
    /// Singleton — يمنع تشغيل أكثر من sync واحد في نفس الوقت.
    /// </summary>
    public class SyncManager
    {
        // --------------------------------------------------------
        // CONSTANTS
        // --------------------------------------------------------

        private const string SourceName = "SyncManager";

        // --------------------------------------------------------
        // FIELDS
        // --------------------------------------------------------

        private readonly ILoggerService _log;
        private readonly IStatusBarService _statusBar;
        private readonly IAddinState _addinState;
        private readonly INetworkMonitor _network;
        private readonly MetadataOrchestrator _metaOrchestrator;
        private readonly MetadataRegistry _registry;
        private readonly DataIngestionService _ingestion;
        private readonly ValidationOrchestrator _validator;
        private readonly LocalDbManager _db;

        // Concurrency guard — 0 = idle, 1 = running
        private int _isRunning = 0;

        // --------------------------------------------------------
        // CONSTRUCTOR
        // --------------------------------------------------------

        public SyncManager(
            ILoggerService log,
            IStatusBarService statusBar,
            IAddinState addinState,
            INetworkMonitor network,
            MetadataOrchestrator metaOrchestrator,
            MetadataRegistry registry,
            DataIngestionService ingestion,
            ValidationOrchestrator validator,
            LocalDbManager db)
        {
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _statusBar = statusBar ?? throw new ArgumentNullException(nameof(statusBar));
            _addinState = addinState ?? throw new ArgumentNullException(nameof(addinState));
            _network = network ?? throw new ArgumentNullException(nameof(network));
            _metaOrchestrator = metaOrchestrator ?? throw new ArgumentNullException(nameof(metaOrchestrator));
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _ingestion = ingestion ?? throw new ArgumentNullException(nameof(ingestion));
            _validator = validator ?? throw new ArgumentNullException(nameof(validator));
            _db = db ?? throw new ArgumentNullException(nameof(db));
        }

        // ============================================================
        // PUBLIC API
        // ============================================================

        /// <summary>
        /// يُشغِّل دورة مزامنة كاملة.
        /// آمن للاستدعاء من UI thread — كل العمليات الثقيلة على background thread.
        /// </summary>
        /// <param name="forceMetaRefresh">
        ///   true  → يُعيد جلب الـ metadata حتى لو كانت محفوظة في cache.
        ///   false → يستخدم cache إذا كانت صالحة.
        /// </param>
        public async Task<SyncReport> RunAsync(bool forceMetaRefresh = false)
        {
            // ── منع التشغيل المتزامن ─────────────────────────────
            if (Interlocked.CompareExchange(ref _isRunning, 1, 0) != 0)
            {
                _log.LogWarning(
                    $"[{SourceName}] Sync already running. Request ignored.", SourceName);
                var busy = new SyncReport();
                busy.FailReason = "Another sync is already in progress.";
                busy.Complete();
                return busy;
            }

            var report = new SyncReport();

            using (var scope = _statusBar.BeginScope("Sync"))
            {
                _addinState.SetDataSync(DataSyncStatus.Running);

                try
                {
                    // ── STEP 1: Network check ─────────────────────
                    scope.Update(SourceName, "Checking network...");
                    report.WasOnline = _network.Current.IsOnline;

                    if (!report.WasOnline)
                    {
                        _log.LogWarning(
                            $"[{SourceName}] No network connection. Attempting offline load.",
                            SourceName);

                        bool offline = await TryOfflineLoadAsync().ConfigureAwait(false);
                        if (!offline)
                        {
                            report.FailReason = "No network connection and no cached data available.";
                            scope.Complete("Offline — no data");
                            return report;
                        }

                        // إذا نجح الـ offline load، نعيد النتيجة مباشرة
                        report.MetadataSynced = false;
                        scope.Complete("Loaded from cache (offline)");
                        return report;
                    }

                    // ── STEP 2: Sync Metadata ─────────────────────
                    scope.Update(SourceName, "Syncing metadata definitions...");
                    bool metaOk = await SyncMetadataAsync(forceMetaRefresh, scope)
                        .ConfigureAwait(false);

                    report.MetadataSynced = metaOk;

                    if (!metaOk || _registry.Count == 0)
                    {
                        report.FailReason = "Metadata sync failed or returned empty registry.";
                        scope.Complete("Metadata unavailable");
                        return report;
                    }

                    // ── STEP 3: License change detection ──────────
                    scope.Update(SourceName, "Checking license...");
                    var tierNow = SecurityContext.GetCurrentTier();
                    bool changed = DetectAndHandleLicenseChange(tierNow);
                    report.LicenseChanged = changed;

                    if (changed)
                        _log.LogInfo(
                            $"[{SourceName}] License change handled. Tier now: {tierNow}",
                            SourceName);

                    // ── STEP 4: Ingest all visible entities ────────
                    var contexts = _registry.GetVisible(tierNow);
                    int total = contexts.Count;
                    int done = 0;

                    _log.LogInfo(
                        $"[{SourceName}] Starting data ingestion: {total} entities.",
                        SourceName);

                    foreach (var context in contexts)
                    {
                        done++;
                        scope.Update(SourceName,
                            $"[{done}/{total}] {context.DisplayName ?? context.EntityKey}");

                        var entityResult = await IngestEntityAsync(context, scope)
                            .ConfigureAwait(false);
                        report.Add(entityResult);
                    }

                    // ── STEP 5: Complete ───────────────────────────
                    _addinState.SetDataSync(
                        report.Failed == 0 ? DataSyncStatus.Succeeded : DataSyncStatus.Failed,
                        report.Failed > 0
                            ? string.Format("{0} entity/entities failed.", report.Failed)
                            : null);

                    scope.Complete(string.Format(
                        "Done ({0:F1}s) — {1}",
                        report.Duration.TotalSeconds,
                        report.ToStatusBarString()));

                    _log.LogInfo(report.ToString(), SourceName);
                }
                catch (Exception ex)
                {
                    report.FailReason = ex.Message;
                    _addinState.SetDataSync(DataSyncStatus.Failed, ex.Message);
                    _log.LogError($"[{SourceName}] Unhandled exception.", ex, SourceName);
                    scope.Complete("Sync failed");
                }
                finally
                {
                    report.Complete();
                    Interlocked.Exchange(ref _isRunning, 0);
                }
            }

            return report;
        }

        /// <summary>
        /// يُشغِّل مزامنة جدول واحد فقط (للتحديث الجزئي).
        /// </summary>
        public async Task<EntitySyncResult> SyncEntityAsync(string entityKey)
        {
            if (string.IsNullOrWhiteSpace(entityKey))
                throw new ArgumentNullException(nameof(entityKey));

            var context = _registry.Get(entityKey);
            if (context == null)
            {
                _log.LogWarning(
                    $"[{SourceName}] SyncEntity: '{entityKey}' not found in registry.",
                    SourceName);
                return new EntitySyncResult
                {
                    EntityKey = entityKey,
                    Skipped = true,
                    FailReason = "Not found in registry."
                };
            }

            using (var scope = _statusBar.BeginScope(context.DisplayName ?? entityKey))
                return await IngestEntityAsync(context, scope).ConfigureAwait(false);
        }

        // ============================================================
        // STEP 2: METADATA SYNC
        // ============================================================

        private async Task<bool> SyncMetadataAsync(bool force, IStatusScope scope)
        {
            try
            {
                await _metaOrchestrator.SyncMetadataAsync(force, scope)
                    .ConfigureAwait(false);
                return true;
            }
            catch (Exception ex)
            {
                _log.LogError(
                    $"[{SourceName}] MetadataOrchestrator failed.", ex, SourceName);

                // fallback: محاولة تحميل من cache
                try
                {
                    bool loaded = await _metaOrchestrator.LoadFromCacheAsync()
                        .ConfigureAwait(false);

                    if (loaded)
                        _log.LogWarning(
                            $"[{SourceName}] Metadata loaded from cache (fallback).", SourceName);

                    return loaded;
                }
                catch
                {
                    return false;
                }
            }
        }

        // ============================================================
        // STEP 3: LICENSE CHANGE GUARD
        // ============================================================

        /// <summary>
        /// يكتشف تغيير الرخصة ويتخذ الإجراء المناسب.
        ///
        /// الآلية:
        ///   يقرأ آخر رخصة محفوظة من _Sys_Versions (Table_Key = "_LicenseTier")
        ///   يقارنها بالرخصة الحالية من SecurityContext
        ///   إذا انخفضت الرخصة (Downgrade) → يحذف الجداول التي تجاوزت الحد
        ///   إذا ارتفعت الرخصة (Upgrade)   → لا يحذف شيئاً (DataIngestionService سيُحدِّث)
        ///   في كل الأحوال يُحدِّث القيمة المحفوظة
        /// </summary>
        private bool DetectAndHandleLicenseChange(LicenseTier currentTier)
        {
            try
            {
                var stored = _db.GetTableState("_LicenseTier");
                string storedTierStr = stored.Version;

                LicenseTier previousTier = LicenseTier.Free;  // C# 7.3: must initialize before out use
                bool hadPrevious = !string.IsNullOrEmpty(storedTierStr) &&
                                   Enum.TryParse(storedTierStr, out previousTier);

                // حفظ الرخصة الحالية دائماً
                _db.SetTableState("_LicenseTier", currentTier.ToString());

                if (!hadPrevious) return false;   // أول تشغيل

                if (currentTier == previousTier) return false;  // لا تغيير

                _log.LogInfo(
                    $"[{SourceName}] License change: {previousTier} → {currentTier}.", SourceName);

                // Downgrade فقط يحتاج تنظيف
                if ((int)currentTier < (int)previousTier)
                    PurgeDowngradedData(currentTier);

                return true;
            }
            catch (Exception ex)
            {
                _log.LogWarning(
                    $"[{SourceName}] License change check failed: {ex.Message}", SourceName);
                return false;
            }
        }

        /// <summary>
        /// يحذف الجداول التي تجاوزت حد الرخصة الجديدة.
        /// البيانات تُحذف فيزيائياً من SQLite — لا تسرب ممكن.
        /// </summary>
        private void PurgeDowngradedData(LicenseTier newTier)
        {
            _log.LogInfo(
                $"[{SourceName}] Purging data above tier '{newTier}'...", SourceName);

            int purged = 0;

            foreach (var context in _registry.GetAll())
            {
                // الجدول يتجاوز الرخصة الجديدة؟
                if ((int)context.Definition.LICENSE_TIER > (int)newTier)
                {
                    if (_db.DropTable(context.EntityKey))
                    {
                        _log.LogInfo(
                            $"[{SourceName}] Purged table '{context.EntityKey}' " +
                            $"(Required={context.Definition.LICENSE_TIER}, Current={newTier}).",
                            SourceName);
                        purged++;
                    }
                }
            }

            _log.LogInfo(
                $"[{SourceName}] Purge complete: {purged} table(s) removed.", SourceName);
        }

        // ============================================================
        // STEP 4: INGEST SINGLE ENTITY
        // ============================================================

        private async Task<EntitySyncResult> IngestEntityAsync(
            TableMetadataContext context,
            IStatusScope scope)
        {
            var sw = Stopwatch.StartNew();

            // ── Validation gate ───────────────────────────────────
            var validationReport = _validator.ValidateContext(context);
            if (!validationReport.IsValid)
            {
                _log.LogWarning(
                    $"[{SourceName}] '{context.EntityKey}' failed validation. " +
                    $"Errors={validationReport.ErrorCount}. Skipping.",
                    SourceName);

                return new EntitySyncResult
                {
                    EntityKey = context.EntityKey,
                    Skipped = true,
                    FailReason = string.Format(
                        "Validation failed ({0} error(s)): {1}",
                        validationReport.ErrorCount,
                        validationReport.ToString())
                };
            }

            // ── Ingest ────────────────────────────────────────────
            try
            {
                var ingestionResults = await _ingestion
                    .IngestEntityAsync(context, scope)
                    .ConfigureAwait(false);

                sw.Stop();

                if (ingestionResults == null || ingestionResults.Count == 0)
                {
                    return new EntitySyncResult
                    {
                        EntityKey = context.EntityKey,
                        Skipped = true,
                        FailReason = "No active sources found.",
                        Duration = sw.Elapsed
                    };
                }

                // ── Classify results ──────────────────────────────────
                // Priority: any real FAIL > any real OK > all SKIP
                var realResults = ingestionResults.Where(r => !r.IsSkipped).ToList();
                // ── Granular source counters ─────────────────────────
                int cSynced = ingestionResults.Count(r => r.Success && !r.IsSkipped && !r.IsTeaser);
                int cFailed = ingestionResults.Count(r => !r.Success && !r.IsSkipped);
                int cUnchanged = ingestionResults.Count(r => r.IsSkipped && r.SkipReason == SkipReason.Unchanged);
                int cBlocked = ingestionResults.Count(r => r.IsSkipped &&
                                    (r.SkipReason == SkipReason.LicenseInsufficient ||
                                     r.SkipReason == SkipReason.RegionMismatch));
                int cInactive = ingestionResults.Count(r => r.IsSkipped && r.SkipReason == SkipReason.Inactive);
                int cTeaser = ingestionResults.Count(r => r.IsTeaser);
                int totalRows = ingestionResults.Sum(r => r.RowsIngested);

                bool allSkipped = cSynced == 0 && cFailed == 0 && cTeaser == 0;
                bool anyFail = cFailed > 0;
                bool allTeaser = cTeaser > 0 && cSynced == 0 && cFailed == 0;

                string failMsg = anyFail
                    ? string.Join(" | ", ingestionResults
                        .Where(r => !r.Success && !r.IsSkipped)
                        .Select(r => r.ErrorMessage))
                    : null;

                string skipMsg = allSkipped
                    ? string.Join(" | ", ingestionResults
                        .Where(r => r.IsSkipped)
                        .Select(r => r.ErrorMessage))
                    : null;

                return new EntitySyncResult
                {
                    EntityKey = context.EntityKey,
                    Success = !anyFail,
                    Skipped = allSkipped,
                    IsTeaser = allTeaser,
                    RowsIngested = totalRows,
                    FailReason = allSkipped ? skipMsg : failMsg,
                    Duration = sw.Elapsed,
                    SourcesTotal = ingestionResults.Count,
                    SourcesSynced = cSynced,
                    SourcesFailed = cFailed,
                    SourcesUnchanged = cUnchanged,
                    SourcesBlocked = cBlocked,
                    SourcesInactive = cInactive,
                };
            }
            catch (Exception ex)
            {
                sw.Stop();
                _log.LogError(
                    $"[{SourceName}] Ingestion threw for '{context.EntityKey}'.",
                    ex, SourceName);

                return new EntitySyncResult
                {
                    EntityKey = context.EntityKey,
                    Success = false,
                    FailReason = ex.Message,
                    Duration = sw.Elapsed
                };
            }
        }

        // ============================================================
        // OFFLINE FALLBACK
        // ============================================================

        private async Task<bool> TryOfflineLoadAsync()
        {
            try
            {
                _log.LogInfo($"[{SourceName}] Attempting offline load from cache.", SourceName);
                return await _metaOrchestrator.LoadFromCacheAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _log.LogWarning(
                    $"[{SourceName}] Offline load failed: {ex.Message}", SourceName);
                return false;
            }
        }
    }
}

/*
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * USER GUIDE — SyncManager
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * REGISTRATION:
 *   تلقائي عبر RegisterByConvention (namespace: mbiXaddin.Infrastructure)
 *
 * ── USAGE من الـ Ribbon ──────────────────────────────────────────────────────
 *   // في SyncCommand.cs أو مباشرة من mbiXRibbon
 *   var syncManager = AddinServices.Get<SyncManager>();
 *   var report      = await syncManager.RunAsync();
 *   MessageBox.Show(report.ToString());
 *
 * ── FULL SYNC ────────────────────────────────────────────────────────────────
 *   var report = await syncManager.RunAsync();               // cache إذا صالحة
 *   var report = await syncManager.RunAsync(forceMetaRefresh: true);  // إعادة جلب كل شيء
 *
 * ── SINGLE ENTITY SYNC ───────────────────────────────────────────────────────
 *   var result = await syncManager.SyncEntityAsync("MATERIALS");
 *   if (!result.Success) MessageBox.Show(result.FailReason);
 *
 * ── LICENSE CHANGE FLOW ──────────────────────────────────────────────────────
 *   Upgrade   → الجداول الجديدة تُجلب تلقائياً في STEP 4 (GetVisible بعد upgrade)
 *   Downgrade → PurgeDowngradedData() يحذف الجداول فيزيائياً قبل STEP 4
 *               DataIngestionService.EnsurePhysicalSchema() تُزيل الأعمدة الزائدة
 *               النتيجة: صفر تسرب بيانات
 *
 * ── CONCURRENCY ──────────────────────────────────────────────────────────────
 *   Interlocked.CompareExchange يمنع تشغيل sync مزدوج
 *   إذا كان يعمل بالفعل → SyncReport فاري مع FailReason فوراً
 *
 * ── OFFLINE ──────────────────────────────────────────────────────────────────
 *   بدون اتصال → يحاول LoadFromCacheAsync()
 *   إذا فشل   → يُعيد SyncReport فارغ مع FailReason
 *
 * ── ADDIN STATE TRANSITIONS ──────────────────────────────────────────────────
 *   بداية   → DataSyncStatus.Running
 *   نجاح    → DataSyncStatus.Succeeded
 *   فشل جزئي → DataSyncStatus.Failed + رسالة
 *   استثناء → DataSyncStatus.Failed + ex.Message
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 */