using mbiXaddin.Core;
using mbiXaddin.Core.Logging;
using mbiXaddin.Core.Setup;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Storage;
using mbiXaddin.Infrastructure.UI;
using Microsoft.Office.Core;
using Microsoft.Office.Tools.Ribbon;
using Newtonsoft.Json;
using Svg;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Image = System.Drawing.Image;
using mbiXaddin.Infrastructure.Interop;
using mbiXaddin.Infrastructure.Icon;

namespace mbiXaddin.Infrastructure.Icon
{
    // ════════════════════════════════════════════════════════════════════════════
    // PHASE 2 CHANGES — IconService internals (NO public API changes).
    //
    // 4-A  ─ Three parallel switches (GetControlLabel/GetControlSize/SetControlIcon)
    //        and the IconCapableTypes array all replaced by RibbonControlAccessor.
    //        Reflection field discovery now uses RibbonControlAccessor.SupportedTypes.
    //
    // 5-A  ─ FindIconPath now reads from a fully prebuilt _pathCache built by
    //        RebuildPathCache. The cache is rebuilt after InitializeAsync (always),
    //        and after every successful Sync. Uses atomic swap (Interlocked.Exchange
    //        of the whole dictionary reference) to avoid exposing an empty cache
    //        to a concurrent GetIcon call. Filename collisions across subfolders
    //        are logged as warnings.
    //
    // 12-A ─ map.Find(...) replaced with a prebuilt Dictionary<string, IconMapItem>
    //        keyed by ControlName (case-insensitive). Orphan count computed once
    //        after rebuild and cached; -1 means "needs recompute".
    //
    // 13-A ─ (superseded) Image-lifetime redesign: the cache holds MASTER images that callers
    //        BORROW (ribbon buttons AND dynamic menu items). Masters are never disposed mid-session
    //        (that races a live control), so FIFO-evict-and-Dispose was removed. A miss renders under
    //        _renderGate (GDI+ never touched concurrently); a re-download RETIRES the old master
    //        (freed on shutdown). MaxCachedImages is only a defensive cap that stops caching.
    //
    // 1-B  ─ IconApplicationPolicy extracted (new file) — consumed by Phase 3.
    //        Accessor Registry in RibbonControlAccessor (new file).
    //
    // Phase 1 guarantees preserved: CT propagation, bypassCache for icon GETs,
    // linked shutdown token, OperationCanceledException handling.
    // ════════════════════════════════════════════════════════════════════════════

    // NOTE: IconConfig / IconMapItem live in IconDomain.cs (with all other pure icon logic) so the
    // download-set planner (IconSyncPlanner) and its unit tests can be linked into the net8 test
    // project without dragging in IconService's VSTO/GDI+ dependencies.

    public interface IIconService
    {
        Task InitializeAsync(CancellationToken ct = default);
        Task SyncIconsInBackgroundAsync(CancellationToken ct = default);
        Image GetIcon(string fileName, bool isLarge);
        Task<List<IconMapItem>> GetCurrentMapAsync();
        void ApplyAndAuditIcons(RibbonBase ribbon);
        /// <param name="stateKey">
        /// Optional StateIcons key, used INSTEAD of the control's label to pick the variant. For a
        /// control whose caption is deliberately fixed, so its state cannot be read from the label.
        /// Null keeps the normal label-driven behaviour.
        /// </param>
        void RefreshIconForControl(object control, string controlName, string stateKey = null);

        /// <summary>
        /// Declares that this control's icon is chosen by DATA (its _SYS_RIBBON_CONTROLS ICON column),
        /// not by the manifest, so the bulk audit must leave it alone.
        ///
        /// Without this there is no precedence rule between the two writers and it is simply
        /// last-writer-wins, driven by unrelated lanes: the rebind runs on a registry rebuild or a
        /// region change, the audit on an icon-lane transition. The sheet edit appears to work and then
        /// silently un-works later in the same session. The conflict is invisible today only because
        /// the apply no-ops on an empty ICON column — i.e. it appears the moment the feature is used.
        /// </summary>
        void SetIconOwnedByData(string controlName, bool owned);

        bool IsManifestLoaded { get; }

        /// <summary>
        /// True once the bindable icons have been pre-rendered into the cache, so a Ribbon apply is a
        /// pure cache hit (no rendering on the UI thread). The Ribbon gates its initial apply on this.
        /// </summary>
        bool AreIconsReady { get; }

        /// <summary>
        /// 17-A: number of assets recorded in the local manifest's PendingRetryFiles ledger — files a
        /// previous partial sync could not download (usually a manifest defect: never-uploaded file or
        /// misspelled path). Non-zero is surfaced on the sync button's tooltip/dialog so the developer
        /// sees the defect without digging through the log. 0 when the last sync was clean.
        /// </summary>
        int PendingRetryCount { get; }

        /// <summary>
        /// Files the LAST sync failed on for a reason a retry could fix — no response, a timeout, 5xx, a
        /// refused disk write — as opposed to a file the repository does not have (404/410). A partial
        /// download still ends Succeeded by design, so the first-run setup reads this to tell "a file
        /// missing from the repository" (does not hold setup) from "files cut off by the network" (holds)
        /// (issue #30, ruling 3A). Set before the sync publishes its terminal status; 0 when none.
        /// </summary>
        int LastSyncRetryableFailures { get; }
    }

    public sealed class IconService : IIconService, IDisposable
    {
        private const string SourceName = "IconService";
        private const string MapFileName = "icons_map.json";

        /// <summary>
        /// Where the local icon manifest lives. One definition, read by the first-run setup's legacy rule:
        /// an install that HAS this file and no setup record predates the record (issue #30, ruling 1A).
        /// </summary>
        public static string LocalManifestPath => Path.Combine(Paths.IconsDir, MapFileName);

        // Logging contexts
        private const string CtxInit = "IconInit";
        private const string CtxSync = "IconSyncEngine";
        private const string CtxEngine = "IconEngine";
        private const string CtxAudit = "RibbonAudit";
        private const string CtxManifest = "LocalManifest";

        // ── Image-lifetime model (redesign) ──
        // The cache holds rendered MASTER images that callers BORROW (ribbon buttons AND dynamic
        // menu items all assign the shared instance to control.Image). Masters are therefore NEVER
        // disposed mid-session — disposing one while a live control/menu still shows it would crash
        // GDI+ (the root cause of the old FIFO-evict-and-Dispose hazard). The real icon set is small
        // (~50–150 files); this cap is only a defensive valve: beyond it we stop CACHING new masters
        // (render uncached) rather than evicting live ones. Everything is disposed once, on shutdown.
        private const int MaxCachedImages = 1000;

        // ── Phase 4 bonus: compiled regex for SVG stroke-width thickening ──
        // Compiled once at static-init instead of on every RenderSvg call.
        // RegexOptions.Compiled is heavier to create but much faster to run —
        // correct tradeoff since this regex executes for every SVG icon.
        private static readonly System.Text.RegularExpressions.Regex _svgStrokeWidthRegex =
            new System.Text.RegularExpressions.Regex(
                @"stroke-width=""([0-9.]+)""",
                System.Text.RegularExpressions.RegexOptions.Compiled);

        // 4-B: display scale (1.0 at 100%, 1.5 at 150%, ...) captured once. Icons are rendered at
        // logicalSize * scale PIXELS with DPI = 96*scale, so the LOGICAL ribbon size stays 16/32 while
        // the physical pixels match the screen — crisp on high-DPI instead of Office upscaling a 16px
        // bitmap. At 100% (scale = 1) this is a pure no-op: 16/32 px @ 96 DPI, exactly as before.
        private static readonly float _dpiScale = ComputeDpiScale();

        private static float ComputeDpiScale()
        {
            try
            {
                using (var g = Graphics.FromHwnd(IntPtr.Zero))
                    return Math.Min(4f, Math.Max(1f, g.DpiX / 96f));
            }
            catch (Exception ex)
            {
                // Runs in a STATIC field initializer — no ILoggerService exists yet, so the best
                // available sink is the debug trace. 1.0 (96 DPI, no scaling) is the safe fallback.
                System.Diagnostics.Debug.WriteLine($"[IconService] DPI scale probe failed, defaulting to 1.0x: {ex.Message}");
                return 1f;
            }
        }

        private readonly IHttpClientService _http;
        private readonly IStorageService _storage;
        private readonly ILoggerService _logger;
        private readonly IAddinState _state;
        private readonly IStatusBarService _statusBar;

        // Phase 1 / Decision 3-A1: service-level CTS cancelled on Dispose().
        private readonly CancellationTokenSource _shutdownCts = new CancellationTokenSource();

        private volatile IconConfig _localConfig;
        public bool IsManifestLoaded => _localConfig?.Icons?.Count > 0;

        /// <inheritdoc/>
        public int PendingRetryCount => _localConfig?.PendingRetryFiles?.Count ?? 0;

        private int _lastSyncRetryableFailures;
        public int LastSyncRetryableFailures => Volatile.Read(ref _lastSyncRetryableFailures);

        // True only AFTER the bindable icons (default + state variants, both sizes) have been rendered
        // into the cache. The Ribbon waits for this before applying, so the UI-thread apply is always
        // a pure cache hit (assignment only) and never renders — the hard no-hang guarantee.
        private volatile bool _iconsReady;
        public bool AreIconsReady => _iconsReady;

        // Reflection cache: icon-capable fields per ribbon type.
        private static readonly ConcurrentDictionary<Type, FieldInfo[]> _ribbonControlsCache
            = new ConcurrentDictionary<Type, FieldInfo[]>();

        // In-memory MASTER image cache. Lock-free reads (the hot path is a cache hit); a cache MISS
        // takes _renderGate so all GDI+ rendering is serialized (never touched from two threads at
        // once — e.g. the background prewarm vs. the UI-thread apply).
        private readonly ConcurrentDictionary<string, Image> _imageRamCache
            = new ConcurrentDictionary<string, Image>();
        private readonly object _renderGate = new object();

        // ── What the bulk audit must NOT decide for itself ────────────────────────────────────────
        // The audit re-applies every control's manifest icon on an icon-lane transition. That is right
        // for a control whose icon this service alone chooses, and wrong for the two cases below, where
        // someone else already made the decision. Both were silent reverts: the icon changed back and
        // nothing said so.

        /// <summary>Last explicit StateIcons key per control, so the audit re-resolves the same state.</summary>
        private readonly ConcurrentDictionary<string, string> _explicitStates
            = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);

        /// <summary>Controls whose icon comes from their _SYS_RIBBON_CONTROLS row — the audit skips them.</summary>
        private readonly ConcurrentDictionary<string, bool> _dataOwnedIcons
            = new ConcurrentDictionary<string, bool>(StringComparer.Ordinal);

        // Masters replaced by a re-download (new icon version) are RETIRED here instead of being
        // disposed immediately — a control may still be displaying the old one until the post-sync
        // re-apply swaps it. The retired set is disposed once, on shutdown.
        private readonly System.Collections.Generic.List<Image> _retiredImages
            = new System.Collections.Generic.List<Image>();

        // ── Decision 5-A ──
        // Prebuilt filename → full-path index, rebuilt atomically after each sync.
        // Volatile read via Interlocked.Exchange: callers never observe a half-built cache.
        private ConcurrentDictionary<string, string> _pathCache
            = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // ── Decision 12-A ──
        // Prebuilt ControlName → IconMapItem index. Atomic swap when rebuilt.
        private Dictionary<string, IconMapItem> _mapByControlName
            = new Dictionary<string, IconMapItem>(StringComparer.OrdinalIgnoreCase);

        // ── Decision 12-A ──
        // Orphan count cache. -1 means "needs recompute on next ApplyAndAuditIcons".
        private int _cachedOrphanCount = -1;

        // Binding validation: manifest version last checked for "ControlName → no such control" drift,
        // so the warning is logged once per version (set on the UI thread inside ApplyAndAuditIcons).
        private string _validatedBindingVersion;

        public IconService(
            IHttpClientService http,
            IStorageService storage,
            ILoggerService logger,
            IAddinState state,
            IStatusBarService statusBar)
        {
            _http = http;
            _storage = storage;
            _logger = logger;
            _state = state;
            _statusBar = statusBar;
        }

        /// <summary>
        /// The cache key for a request, built from the CANONICAL relative path rather than from whatever
        /// the caller spelled.
        ///
        /// <para>
        /// Both halves matter and neither works alone. Keying on the caller's raw spelling gave one file
        /// two cache slots — two renders, two masters, and a prewarm warming a key no menu asked for, so
        /// the icon rasterized on the UI thread when the menu opened. Keying on the basename fixed that
        /// by declaring two different files to be one, which is how <c>_library/GARB/plan.png</c> and
        /// <c>_library/EUROCODE/plan.png</c> would have become a single icon. Resolving the spelling
        /// through the index first gives both: every spelling of one file lands on one key, and no two
        /// files ever share one.
        /// </para>
        /// <para>
        /// A dictionary read, no I/O — safe on the UI thread, where this is called. Before the first
        /// index build, or for a path on no disk, it falls back to the caller's own spelling: a
        /// self-consistent key for something that will fail to resolve anyway.
        /// </para>
        /// </summary>
        private string GetCacheKey(string fileName, int size)
            => IconIdentity.CacheKey(CanonicalRelativePath(fileName) ?? fileName, size);

        /// <summary>The indexed relative path this spelling refers to, or null when nothing answers to it.</summary>
        private string CanonicalRelativePath(string fileName)
        {
            string spelling = IconIdentity.NormalizeRelative(fileName);
            if (spelling == null) return null;

            var cache = Volatile.Read(ref _pathCache);
            return cache.TryGetValue(spelling, out string full)
                ? IconIdentity.NormalizeRelative(RelativeIconPath(full))
                : null;
        }

        private CancellationTokenSource LinkWithShutdown(CancellationToken externalCt)
        {
            try
            {
                return CancellationTokenSource.CreateLinkedTokenSource(_shutdownCts.Token, externalCt);
            }
            catch (ObjectDisposedException)
            {
                // 4-A: _shutdownCts was disposed by Dispose() between the caller starting and this
                // link — we are mid-shutdown. Hand back an already-cancelled source so the caller's
                // first ThrowIfCancellationRequested exits via the normal cancellation path instead
                // of an unhandled ObjectDisposedException.
                var cancelled = CancellationTokenSource.CreateLinkedTokenSource(externalCt);
                cancelled.Cancel();
                return cancelled;
            }
        }

        // ═══════════════════════════════════════════════════════════
        // Initialization: load local manifest + rebuild indices
        // ═══════════════════════════════════════════════════════════
        public async Task InitializeAsync(CancellationToken ct = default)
        {
            _logger.LogInfo(">>> Phase 1: Initiating Local Asset Discovery <<<", CtxInit);

            using (var linked = LinkWithShutdown(ct))
            {
                var linkedCt = linked.Token;

                try
                {
                    _localConfig = await LoadLocalMapAsync(linkedCt).ConfigureAwait(false)
                                   ?? new IconConfig { Version = "0.0", Icons = new List<IconMapItem>() };

                    // ── Decision 5-A tweak (c): unconditional rebuild ──
                    // Rebuild the path + map indices to match reality on disk, THEN warm the RAM
                    // image cache INLINE (this runs on the background pipeline thread, never the UI
                    // thread). Doing it BEFORE we raise the readiness state below guarantees the
                    // UI-thread apply that the state event triggers only ever ASSIGNS cached images —
                    // it never renders on the UI thread, so icons can never stall/hang Excel.
                    RebuildIndices("InitializeAsync");
                    // Point the render cache at THIS manifest version (and drop every other) before
                    // warming, so the prewarm below reads last session's work instead of redoing it.
                    PrepareRenderCache(_localConfig?.Version);
                    PrewarmIconCache();

                    if (_localConfig.Icons.Count > 0)
                    {
                        _state.SetIconVersion(_localConfig.Version);
                        // Boot from local cache: icons are applied, but NOT yet verified with the server
                        // this session — Cached (not UpToDate) keeps the label honest until Stage-4 sync.
                        _state.SetIconSyncStatus(IconSyncStatus.Cached);
                        _logger.LogInfo($"Icon Engine Ready: v{_localConfig.Version} found with {_localConfig.Icons.Count} defined assets.", CtxInit);
                    }
                    else
                    {
                        _logger.LogWarning("Manifest Discovery: No local icons found. Engine will start in 'Standby' mode.", CtxInit);
                        _state.SetIconVersion("0.0");
                        _state.SetIconSyncStatus(IconSyncStatus.Idle);
                    }
                }
                catch (OperationCanceledException)
                {
                    _logger.LogInfo("Icon initialization cancelled (shutdown or external).", CtxInit);
                    throw;
                }
                catch (Exception ex)
                {
                    _logger.LogError("Critical failure during Icon Engine initialization.", ex, CtxInit);
                    _state.SetIconVersion("0.0");
                    _state.SetIconSyncStatus(IconSyncStatus.Error);
                }
                finally
                {
                    _logger.LogDebug("Phase 1 Complete: Asset Discovery logic finished.", CtxInit);
                }
            }
        }

        // ═══════════════════════════════════════════════════════════
        // Background sync with remote server
        // ═══════════════════════════════════════════════════════════
        public async Task SyncIconsInBackgroundAsync(CancellationToken ct = default)
        {
            _logger.LogInfo(">>> Initiating Global Icon Synchronization Pipeline <<<", CtxSync);

            using (var linked = LinkWithShutdown(ct))
            {
                var linkedCt = linked.Token;

                using (var scope = _statusBar.BeginScope("Icon Sync"))
                {
                    try
                    {
                        Volatile.Write(ref _lastSyncRetryableFailures, 0);
                        _state.SetIconSyncStatus(IconSyncStatus.Checking);
                        scope.Update("Server", "Checking for remote updates...");

                        if (!_state.Snapshot.IsOnline)
                        {
                            _logger.LogInfo("Sync Skipped: System is offline.", CtxSync);
                            // Offline: not server-verified. Cached (not UpToDate) → honest "Cached Icons".
                            _state.SetIconSyncStatus(IsManifestLoaded ? IconSyncStatus.Cached : IconSyncStatus.Idle);
                            scope.Complete("Offline — using cached icons");
                            return;
                        }

                        linkedCt.ThrowIfCancellationRequested();

                        var response = await _http.GetAsync(
                            Endpoints.IconsMapUri.ToString(), bypassCache: true, ct: linkedCt).ConfigureAwait(false);

                        if (!response.Success)
                        {
                            _logger.LogWarning("Sync Aborted: Remote manifest unreachable (Offline).", CtxSync);
                            // Repository unreachable while online: NOT verified. Cached (not UpToDate) so
                            // the button reads "Cached Icons" instead of falsely claiming a completed sync.
                            _state.SetIconSyncStatus(IsManifestLoaded ? IconSyncStatus.Cached : IconSyncStatus.Error);
                            scope.Complete("Sync suspended (Offline mode)");
                            return;
                        }

                        var remoteConfig = JsonConvert.DeserializeObject<IconConfig>(response.Data);
                        if (remoteConfig?.Icons == null)
                            throw new InvalidOperationException("Incompatible or corrupted remote manifest.");

                        bool versionMismatch = _localConfig == null || remoteConfig.Version != _localConfig.Version;
                        bool globalForce = remoteConfig.ForceRefresh;
                        bool hasIndividualForce = remoteConfig.Icons.Any(x => x.ForceRefresh);

                        // 3-A refined: assets recorded by a previous PARTIAL sync (human error in the
                        // manifest — file never uploaded / misspelled path). Non-empty must defeat the
                        // "versions match" fast-path so the missing files are retried on EVERY sync
                        // until the manifest is fixed; files already on disk are skipped by File.Exists.
                        var pendingRetry = _localConfig?.PendingRetryFiles;
                        bool hasPendingRetry = pendingRetry?.Count > 0;

                        _logger.LogInfo($"Version Check: Local[{_localConfig?.Version ?? "0"}] -> Remote[{remoteConfig.Version}]", CtxSync);

                        // A ForceRefresh left switched on costs every user a full re-download on every
                        // sync, silently, until somebody clears it. Warning level deliberately: the
                        // shipped build's file sink drops anything below Error, so only a Warning
                        // survives — through the breadcrumb ring attached to the next error report.
                        string standingForce = IconSyncPlanner.DescribeStandingForceRefresh(remoteConfig);
                        if (standingForce != null) _logger.LogWarning(standingForce, CtxSync);

                        if (!versionMismatch && !globalForce && !hasIndividualForce && !hasPendingRetry)
                        {
                            _logger.LogInfo("Sync Skipped: Versions match and no ForceRefresh flagged.", CtxSync);
                            _state.SetIconSyncStatus(IconSyncStatus.UpToDate);
                            scope.Complete("Up to date");
                            return;
                        }

                        if (!versionMismatch && !globalForce && !hasIndividualForce && hasPendingRetry)
                            _logger.LogWarning(
                                $"Retrying {pendingRetry.Count} asset(s) still missing from the previous sync: " +
                                string.Join(" | ", pendingRetry), CtxSync);

                        _state.SetIconSyncStatus(IconSyncStatus.Syncing);

                        // Decision 14-A: free the previous cycle's retired masters now (the prior apply
                        // has settled). Masters retired during THIS cycle are freed by the next one.
                        DisposeRetiredImages("pre-sync");

                        // Decision 10-A: build the ordered, de-duplicated download set (default icons +
                        // StateIcons variants + PreloadAssets) via the pure, unit-tested IconSyncPlanner.
                        var plan = IconSyncPlanner.BuildDownloadPlan(remoteConfig);
                        var icons = plan.Items;

                        foreach (var preloaded in plan.PreloadQueuedFiles)
                            _logger.LogDebug($"PreloadAsset queued: {preloaded}", CtxSync);
                        if (plan.PreloadQueuedFiles.Count > 0)
                            _logger.LogInfo($"PreloadAssets: {remoteConfig.PreloadAssets?.Count ?? 0} extra asset(s) queued for download.", CtxSync);

                        // ── Decision 5-A tweak (a): detect filename collisions ──
                        // When two assets in the manifest share a basename (e.g.
                        // "toolbar/save.png" and "menu/save.png"), the rebuilt
                        // path cache can only retain one; the other becomes
                        // unreachable via FindIconPath. Emit a loud warning.
                        LogFilenameCollisions(icons);

                        if (plan.DuplicatesRemoved > 0)
                            _logger.LogWarning($"Manifest contained {plan.DuplicatesRemoved} duplicate FileName(s). Deduplicated before sync.", CtxSync);

                        if (plan.ExpandedBeyondManifest > 0)
                            _logger.LogDebug($"StateIcons expanded download list by {plan.ExpandedBeyondManifest} additional asset(s).", CtxSync);

                        int total = icons.Count;
                        int processedCount = 0;
                        int downloadCount = 0;
                        int failedCount = 0;

                        // The subset of failedCount a retry could fix (issue #30, ruling 3A). A 404/410 is the
                        // repository's final word on a file; everything else — no response, a timeout, 5xx, a
                        // refused disk write — is the connection or the machine, and holds the first-run setup.
                        int retryableFailedCount = 0;

                        // 3-A refined: capture WHICH files failed (not just how many) — this feeds the
                        // developer alert and the persisted PendingRetryFiles ledger.
                        var failedFiles = new ConcurrentQueue<string>();

                        // The subset the REPOSITORY answered 404/410 for. Only these are a manifest defect
                        // that needs a developer; the rest of failedFiles were cut off by the connection or
                        // the machine. One alert used to call every failed file a "manifest defect (HTTP
                        // 404)" at Error level - so a held first run on a weak link sent the investigation to
                        // the repository for a network failure ruling 3A had already classified correctly.
                        var permanentFiles = new ConcurrentQueue<string>();

                        // Decision 13-A: coalesce per-file progress pushes to the shared AddinState.
                        // Each SetIconSyncProgress raises Changed → a UI-thread apply/tooltip rebuild;
                        // pushing once per file floods the UI thread (≈1 marshal per icon). We push
                        // only when the whole-percent bucket advances by ≥ this step (or at 100%),
                        // cutting ~150 pushes to ~20 with no visible loss of feedback. The status-bar
                        // scope below still updates per item (that channel is not marshalled per-push).
                        const int ProgressStepPercent = 5;
                        int lastReportedPercent = -1;   // benign cross-thread races only cost an extra push

                        using (var semaphore = new SemaphoreSlim(4))
                        {
                            var tasks = icons.Select(async icon =>
                            {
                                await semaphore.WaitAsync(linkedCt).ConfigureAwait(false);
                                try
                                {
                                    linkedCt.ThrowIfCancellationRequested();

                                    Interlocked.Increment(ref processedCount);
                                    int percent = (processedCount * 100) / total;
                                    scope.ReportProgress(percent, "Processing Assets", $"Item: {icon.FileName}");

                                    if (string.IsNullOrEmpty(icon.FileName) || !icon.FileName.Contains("."))
                                        return;

                                    if (icon.FileName.Trim() == ".png" || icon.FileName.Trim() == ".ico")
                                    {
                                        _logger.LogWarning($"Skipping invalid filename: {icon.FileName} for control {icon.ControlName}", CtxSync);
                                        return;
                                    }

                                    // Decision 1-A: confine the write strictly inside the icons directory.
                                    // The FileName comes from the remote manifest; a traversal value like
                                    // "..\..\evil.xll" would otherwise write outside IconsDir. This is a
                                    // permanent manifest defect (not a transient failure), so we skip it
                                    // WITHOUT incrementing failedCount — matching the invalid-filename skip.
                                    if (!IconPathGuard.TryResolveWithin(Paths.IconsDir, icon.FileName, out string localPath))
                                    {
                                        _logger.LogWarning($"Rejected unsafe icon path (escapes icons directory): {icon.FileName} for control {icon.ControlName}", CtxSync);
                                        return;
                                    }

                                    bool shouldDownload = globalForce || versionMismatch || icon.ForceRefresh || !File.Exists(localPath);

                                    if (!shouldDownload) return;

                                    string reason = globalForce ? "GlobalForce"
                                        : icon.ForceRefresh ? "ItemForce"
                                        : versionMismatch ? "NewVersion"
                                        : "MissingFile";

                                    _logger.LogDebug($"Downloading: {icon.FileName} (Reason: {reason})", CtxSync);

                                    try
                                    {
                                        var fileResponse = await _http.GetBytesAsync(
                                            Endpoints.IconsBaseUrl + icon.FileName,
                                            bypassCache: false,
                                            ct: linkedCt).ConfigureAwait(false);

                                        if (fileResponse.Success && fileResponse.Data?.Length > 0)
                                        {
                                            string localDir = Path.GetDirectoryName(localPath);
                                            if (!string.IsNullOrEmpty(localDir) && !Directory.Exists(localDir))
                                                Directory.CreateDirectory(localDir);

                                            // CHECKED. This used to be awaited and ignored: a storage
                                            // layer that refuses (full disk, denied permissions) wrote
                                            // nothing while the file was counted as downloaded, the
                                            // cache was evicted, and the manifest version advanced — so
                                            // the next session believed the icon was on disk.
                                            bool written = await _storage
                                                .WriteBytesAsync(localPath, fileResponse.Data, linkedCt)
                                                .ConfigureAwait(false);

                                            if (written)
                                            {
                                                Interlocked.Increment(ref downloadCount);
                                                EvictCachedImages(icon.FileName);
                                            }
                                            else
                                            {
                                                Interlocked.Increment(ref failedCount);
                                                Interlocked.Increment(ref retryableFailedCount);
                                                failedFiles.Enqueue(icon.FileName);
                                                _logger.LogWarning(
                                                    $"Downloaded '{icon.FileName}' but could not write it " +
                                                    "to disk — keeping the cached image and leaving the " +
                                                    "file pending for the next sync.", CtxSync);
                                            }
                                        }
                                        else
                                        {
                                            Interlocked.Increment(ref failedCount);
                                            if (!DownloadFailure.IsPermanent(fileResponse.StatusCode))
                                                Interlocked.Increment(ref retryableFailedCount);
                                            else
                                                permanentFiles.Enqueue(icon.FileName);
                                            failedFiles.Enqueue(icon.FileName);
                                            _logger.LogWarning($"Empty or failed response for: {icon.FileName}", CtxSync);
                                        }
                                    }
                                    catch (OperationCanceledException) when (linkedCt.IsCancellationRequested)
                                    {
                                        throw;
                                    }
                                    catch (Exception ex)
                                    {
                                        Interlocked.Increment(ref failedCount);
                                        Interlocked.Increment(ref retryableFailedCount);
                                        failedFiles.Enqueue(icon.FileName);
                                        _logger.LogWarning($"Failed to download asset: {icon.FileName}. Error: {ex.Message}", CtxSync);
                                    }
                                }
                                finally
                                {
                                    semaphore.Release();

                                    // Decision 13-A: throttled progress push (see lastReportedPercent above).
                                    int done = processedCount;   // int read is atomic
                                    int pct = total > 0 ? (done * 100) / total : 100;
                                    if (pct >= lastReportedPercent + ProgressStepPercent || pct >= 100)
                                    {
                                        lastReportedPercent = pct;   // benign race — worst case one extra push
                                        _state.SetIconSyncProgress(total, done);
                                    }
                                }
                            });

                            await Task.WhenAll(tasks).ConfigureAwait(false);
                        }

                        // Decision 13-A: guarantee the final (100%) progress is reflected even if the
                        // last throttled push was skipped.
                        _state.SetIconSyncProgress(total, total);

                        // BEFORE any terminal status below: the setup coordinator reads it when that status lands.
                        Volatile.Write(ref _lastSyncRetryableFailures, retryableFailedCount);

                        linkedCt.ThrowIfCancellationRequested();

                        // ── 3-A refined: human-error resilience ──
                        // A manifest that references files that were never uploaded (or misspelled →
                        // permanent 404) must NOT black-hole the whole icon set. Policy:
                        //   • TOTAL failure (nothing downloaded, nothing usable) → Error, keep the
                        //     previous manifest — there is nothing new worth applying.
                        //   • PARTIAL failure → commit and APPLY everything that DID succeed, and
                        //     persist the failed names in PendingRetryFiles so every future sync
                        //     retries just the missing assets. A loud LogError lists the exact files
                        //     for the developer to fix in icons_map.json / the remote Icons folder.
                        if (failedCount >= total && total > 0)
                        {
                            _logger.LogError(
                                $"Icon sync failed completely — none of the {total} asset(s) could be downloaded. " +
                                "Keeping the previous manifest and version.",
                                null, CtxSync);
                            _state.SetIconSyncStatus(IconSyncStatus.Error);
                            scope.Complete("Sync failed (no assets downloadable)");
                            return;
                        }

                        var missingFiles = failedCount > 0
                            ? failedFiles.Distinct(StringComparer.OrdinalIgnoreCase).ToList()
                            : null;
                        remoteConfig.PendingRetryFiles = missingFiles;

                        // A pure FAILED RETRY: the ledger forced this sync past the fast-path, nothing
                        // new was downloaded and the failures persist — the icon set is UNCHANGED. This
                        // must end UpToDate, NOT Succeeded (the button read "Icons Updated" on every
                        // failed retry). versionMismatch/force runs stay Succeeded even with 0 downloads
                        // because the manifest content (bindings) may still have changed.
                        bool nothingChanged = missingFiles != null && downloadCount == 0
                                              && !versionMismatch && !globalForce && !hasIndividualForce;

                        // Atomic commit — persist manifest first, then swap in-memory reference.
                        // On a clean sync we persist the pristine remote payload; on a partial sync we
                        // re-serialize so the PendingRetryFiles ledger rides inside the local copy
                        // (kept up to date even on a no-change retry — the failure set can drift).
                        string mapPath = LocalManifestPath;
                        string manifestJson = missingFiles == null
                            ? response.Data
                            : JsonConvert.SerializeObject(remoteConfig, Formatting.Indented);
                        await _storage.WriteTextAsync(mapPath, manifestJson, linkedCt).ConfigureAwait(false);

                        _localConfig = remoteConfig;

                        if (!nothingChanged)
                        {
                            // ── Decisions 5-A + 12-A ──
                            // Rebuild both indices so GetIcon/FindIconPath and ApplyAndAuditIcons
                            // reflect the newly-synced state. This is the single point where
                            // downstream callers become eligible to see the new manifest.
                            // Skipped on a no-change retry: no file on disk moved, nothing to warm.
                            RebuildIndices("PostSync");

                            // Warm the RAM image cache INLINE (we are on the background sync thread)
                            // BEFORE signaling Succeeded, so the UI-thread apply triggered by that
                            // state event only ASSIGNS cached images and never renders on the UI thread.
                            // Point the render cache at THIS manifest version (and drop every other) before
                    // warming, so the prewarm below reads last session's work instead of redoing it.
                    PrepareRenderCache(_localConfig?.Version);
                    PrewarmIconCache();
                        }

                        _state.SetIconVersion(remoteConfig.Version);

                        if (missingFiles != null)
                        {
                            var defects = permanentFiles.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                            var cutOff = missingFiles.Except(defects, StringComparer.OrdinalIgnoreCase).ToList();

                            // DEVELOPER ALERT — only the files the repository said are not there (404/410):
                            // a manifest defect, human error, exact list so the fix is a copy-paste job.
                            if (defects.Count > 0)
                                _logger.LogError(
                                    "ICON MANIFEST DEFECT — developer action needed: " +
                                    $"{defects.Count} of {total} asset(s) are not on the server: " +
                                    string.Join(" | ", defects) +
                                    ". Most likely the file was never uploaded to the remote Icons/ folder, or its " +
                                    "path in icons_map.json is misspelled (HTTP 404/410). They are recorded " +
                                    "in PendingRetryFiles and retried on every sync until the manifest is fixed.",
                                    null, CtxSync);

                            // Cut off by the connection or the machine: no developer action, and no manifest
                            // defect. Retried on the next sync.
                            if (cutOff.Count > 0)
                                _logger.LogWarning(
                                    $"{cutOff.Count} of {total} asset(s) could not be downloaded this time " +
                                    "(no response, a timeout, a server error or a refused disk write): " +
                                    string.Join(" | ", cutOff) + ". They are retried on the next sync.",
                                    CtxSync);
                        }

                        if (nothingChanged)
                        {
                            _state.SetIconSyncStatus(IconSyncStatus.UpToDate);
                            _logger.LogInfo($"Sync Finished (retry, no change). Total: {total}, New: 0, Still missing: {missingFiles.Count}", CtxSync);
                            scope.Complete($"Up to date — {missingFiles.Count} asset(s) still missing (see log)");
                        }
                        else if (missingFiles != null)
                        {
                            _state.SetIconSyncStatus(IconSyncStatus.Succeeded);
                            _logger.LogInfo($"Sync Finished (partial). Total: {total}, New: {downloadCount}, Failed: {missingFiles.Count}", CtxSync);
                            scope.Complete($"Applied {total - missingFiles.Count}/{total} — {missingFiles.Count} missing (see log)");
                        }
                        else
                        {
                            _state.SetIconSyncStatus(IconSyncStatus.Succeeded);
                            _logger.LogInfo($"Sync Finished. Total: {total}, New: {downloadCount}, Failed: {failedCount}", CtxSync);
                            scope.Complete($"Sync Success (v{remoteConfig.Version})");
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        _logger.LogInfo("Icon sync cancelled (shutdown or external).", CtxSync);
                        scope.Complete("Sync cancelled");
                        throw;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError("Critical Failure in Sync Pipeline", ex, CtxSync);
                        _state.SetIconSyncStatus(IconSyncStatus.Error);

                        // Per-lane, not the global origin. Boot and reconnect run four services at once;
                        // the global flag only says SOME user action is in flight, so a click on any
                        // other button during that window let this box interrupt the user about an icon
                        // sync they never started.
                        if (_state.Snapshot.IsUserActionFor(BootLane.Icon))
                        {
                            DialogHelper.ShowMessage(
                                "Icon synchronization failed. Some icons might not appear correctly.",
                                "Interface Update",
                                MessageBoxIcon.Warning);
                        }

                        scope.Complete("Sync failed.");
                    }
                }
            }
        }

        // ═══════════════════════════════════════════════════════════
        // Icon retrieval
        // ═══════════════════════════════════════════════════════════
        public Image GetIcon(string fileName, bool isLarge) => GetIcon(fileName, isLarge, cacheOnly: false);

        /// <param name="cacheOnly">
        /// When true, a cache MISS returns null WITHOUT rendering. The UI-thread apply path uses this
        /// so it can only ever ASSIGN already-rendered images — all rendering is done by the
        /// background prewarm. This is the hard guarantee that icon work never blocks the UI thread.
        /// </param>
        private Image GetIcon(string fileName, bool isLarge, bool cacheOnly)
        {
            if (string.IsNullOrEmpty(fileName)) return null;
            if (StudyMockFirstRun) return null;   // MOCK (#225): as if the file had not been downloaded

            string ext = Path.GetExtension(fileName).ToLowerInvariant();
            int targetSize = (isLarge || ext == ".svg") ? 32 : 16;
            string cacheKey = GetCacheKey(fileName, targetSize);

            // Null means the request names no file at all (a bare directory, or whitespace). The old key
            // builder could not return null, so this branch is new: without it a null key would reach
            // ConcurrentDictionary and throw from a ribbon callback.
            if (cacheKey == null) return null;

            // Hot path: lock-free cache hit. The caller BORROWS this shared master — it must NOT
            // dispose it (the cache owns every master and frees them once, on shutdown).
            if (_imageRamCache.TryGetValue(cacheKey, out Image hit))
                return hit;

            // UI apply path: never render here. The icon will be rendered by the prewarm and applied
            // by the post-prewarm apply pass instead.
            if (cacheOnly) return null;

            string path = FindIconPath(fileName);
            if (path == null)
            {
                _logger.LogWarning($"Physical Asset Missing: {fileName} (searched all subfolders)", CtxEngine);
                return null;
            }

            // Miss: serialize rendering under _renderGate so GDI+ is never touched from two threads
            // at once (background prewarm vs. UI-thread apply). Double-check inside the lock.
            lock (_renderGate)
            {
                if (_imageRamCache.TryGetValue(cacheKey, out Image hit2))
                    return hit2;

                Image processedImage = null;
                try
                {
                    switch (ext)
                    {
                        case ".ico":
                            // 4-B/2-A: extract at physical pixels, then stamp a consistent DPI.
                            int icoPx = Math.Max(1, (int)Math.Round(targetSize * _dpiScale));
                            using (var tempIcon = new System.Drawing.Icon(path, new Size(icoPx, icoPx)))
                            {
                                var icoBmp = tempIcon.ToBitmap();
                                icoBmp.SetResolution(96f * _dpiScale, 96f * _dpiScale);
                                processedImage = icoBmp;
                            }
                            break;

                        case ".svg":
                            processedImage = RenderSvg(path, targetSize);
                            if (processedImage == null)
                            {
                                _logger.LogWarning($"SVG render failed: {fileName}", CtxEngine);
                                return null;
                            }
                            break;

                        default: // .png, .jpg, .bmp, .gif
                            byte[] fileBytes = _storage.ReadBytes(path);
                            if (fileBytes == null || fileBytes.Length == 0) return null;

                            using (var ms = new MemoryStream(fileBytes))
                            using (var rawImg = Image.FromStream(ms))
                                processedImage = ResizeImage(rawImg, targetSize);
                            break;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError($"Critical failure rendering {fileName}", ex, CtxEngine);
                    return null;
                }

                if (processedImage == null) return null;

                // Cache the master unless the defensive cap is hit — we never evict/dispose a live
                // master (a control or open menu may be displaying it). Over the cap we serve it
                // uncached rather than risk disposing something in use.
                if (_imageRamCache.Count < MaxCachedImages)
                {
                    _imageRamCache[cacheKey] = processedImage;
                    _logger.LogDebug($"Rendered + cached: [{fileName}] @ {targetSize}px.", CtxEngine);
                }
                else
                {
                    _logger.LogWarning(
                        $"Image cache cap ({MaxCachedImages}) reached — serving [{fileName}] uncached.", CtxEngine);
                }

                return processedImage;
            }
        }

        public async Task<List<IconMapItem>> GetCurrentMapAsync()
        {
            if (_localConfig == null)
            {
                _logger.LogDebug("Map requested but not loaded. Attempting emergency local load...", SourceName);
                _localConfig = await LoadLocalMapAsync(CancellationToken.None).ConfigureAwait(false);

                // Rebuild indices if the emergency load actually produced something.
                if (_localConfig?.Icons?.Count > 0)
                    RebuildIndices("EmergencyLoad");
            }
            return _localConfig?.Icons ?? new List<IconMapItem>();
        }

        // ═══════════════════════════════════════════════════════════
        // ApplyAndAuditIcons — uses prebuilt indices + accessor registry
        // ═══════════════════════════════════════════════════════════
        // MOCK (#225, stage 4; branch mock/237-bar-lines never merges): with %TEMP%\mbix-mock-firstrun.txt
        // present, no icon is drawn, as on a first run before setup has downloaded the icons, so the study can
        // draw what Office shows in their place. GetIcon answers as for a file that is not there, and the audit
        // paints nothing. The manifest stays loaded, so nothing is downloaded or written. Read once per session.
        private static readonly bool StudyMockFirstRun = ReadStudyMockFirstRun();

        private static bool ReadStudyMockFirstRun()
        {
            try { return File.Exists(Path.Combine(Path.GetTempPath(), "mbix-mock-firstrun.txt")); }
            catch { return false; }
        }

        public void ApplyAndAuditIcons(RibbonBase ribbon)
        {
            _logger.LogInfo($">>> Starting Global Icon Audit for ribbon: {ribbon.GetType().Name} <<<", CtxAudit);

            if (StudyMockFirstRun)
            {
                _logger.LogWarning("MOCK #225: first-run look - the icon audit paints nothing.", CtxAudit);
                return;
            }

            try
            {
                var map = _localConfig?.Icons;
                if (map == null)
                {
                    _logger.LogWarning("Audit Aborted: No icon manifest (map) is loaded in memory.", CtxAudit);
                    return;
                }

                // Decision 4-A: discover icon-capable fields using Accessor Registry
                // instead of the old static IconCapableTypes array.
                var ribbonType = ribbon.GetType();
                var fields = _ribbonControlsCache.GetOrAdd(ribbonType, type =>
                    type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                        .Where(f => RibbonControlAccessor.SupportedTypes.Any(t => t.IsAssignableFrom(f.FieldType)))
                        .ToArray());

                int foundCount = 0;
                int brokenCount = 0;                      // configured but the file is absent / failed to render — the real problem
                int dataOwnedCount = 0;                   // painted from a data row — NOT by this pass, see below
                var unconfigured = new List<string>();    // controls with NO manifest entry — usually intentional

                // Snapshot the index dictionary reference once. RebuildIndices swaps
                // the reference atomically, so this local copy is always consistent.
                var mapIndex = Volatile.Read(ref _mapByControlName);

                foreach (var field in fields)
                {
                    var control = field.GetValue(ribbon);
                    if (control == null) continue;

                    // 3-A: a control with NO manifest entry is "unconfigured" (it simply carries no
                    // custom icon — usually deliberate), NOT "missing". Only a CONFIGURED icon whose
                    // file is absent is broken. Conflating the two produced the alarming "Missing: 12".
                    if (!mapIndex.TryGetValue(field.Name, out var iconEntry))
                    {
                        unconfigured.Add(field.Name);
                        continue;
                    }

                    // The icon on this control was chosen from its data row, not from the manifest.
                    // Re-applying the manifest default here is the "sheet edit that silently un-works"
                    // — it worked at the rebind and reverted on the next icon-lane transition, with no
                    // log line naming the conflict. The data row is the more specific decision and wins.
                    if (_dataOwnedIcons.ContainsKey(field.Name))
                    {
                        // Its OWN tally, not foundCount. Folding these in made "Found: 25, Missing: 0"
                        // unable to say whether a control was painted by this pass or merely delegated
                        // to someone else — so a data row with an empty ICON cell left a blank control
                        // that the audit reported as healthy. The two facts are now separable in the log.
                        dataOwnedCount++;
                        continue;
                    }

                    try
                    {
                        // cacheOnly: the bulk apply runs on the UI thread, so it may ONLY assign
                        // already-rendered images — never render here (prewarm did all rendering).
                        //
                        // The explicit state is REPLAYED, not re-derived. Without it this audit falls
                        // back to matching the control's LABEL, which is exactly wrong for the controls
                        // that carry their state in the icon alone (btnSyncAssets, mnuNotifications):
                        // their StateIcons keys are lowercase state names, never labels, so every audit
                        // silently reverted them to the default icon — permanently, because the owner's
                        // "already applied" cache still matched and it never repainted.
                        _explicitStates.TryGetValue(field.Name, out string explicitState);

                        bool applied = ApplyIconToControl(control, iconEntry, field.Name, CtxAudit,
                                                          cacheOnly: true, explicitState: explicitState);
                        if (applied)
                            foundCount++;
                        else
                            brokenCount++;
                    }
                    catch (COMException comEx) when (InteropConstants.IsExcelBusy(comEx))
                    {
                        brokenCount++;
                        _logger.LogWarning($"   -> Skipped {field.Name}: Excel remained busy after retry timeout.", CtxAudit);
                    }
                    catch (Exception ex)
                    {
                        brokenCount++;
                        _logger.LogError($"Critical failure applying icon to {field.Name}", ex, CtxAudit);
                    }
                }

                // 3-A: list the unconfigured controls ONCE so it is clear whether the count is a real
                // gap or just controls that intentionally have no custom icon.
                if (unconfigured.Count > 0)
                    _logger.LogDebug(
                        $"Controls without an icon config ({unconfigured.Count}): {string.Join(", ", unconfigured)}",
                        CtxAudit);

                // Binding validation: surface manifest entries that target a control which does NOT
                // exist / is not icon-capable (silent name drift). Logged once per manifest version.
                ValidateBindingsOnce(map, fields);

                // Decision 12-A: orphan count cached post-rebuild; only recomputed when invalidated.
                int orphanCount = GetOrComputeOrphanCount(map, CtxAudit);

                // Separate line, because the two numbers answer different questions. The user-facing
                // count below is "how many controls carry an icon", which data-owned ones do; this is
                // "how many THIS pass painted", which is what matters when the ribbon looks wrong.
                if (dataOwnedCount > 0)
                    _logger.LogDebug(
                        $"Audit painted {foundCount}, delegated {dataOwnedCount} to _SYS_RIBBON_CONTROLS " +
                        "rows (their ICON cell decides, and an empty one leaves the control blank).",
                        CtxAudit);

                // "Missing" reported to the UI now means BROKEN (configured but file absent) — the
                // actionable number — not "no config". Data-owned controls are added back here on
                // purpose: this number is what the tooltip calls "Buttons linked", and those buttons
                // are linked — just by a different authority.
                _state.SetIconStats(foundCount + dataOwnedCount, brokenCount, orphanCount);

                InvalidateRibbon(ribbon, foundCount + dataOwnedCount, brokenCount, orphanCount, CtxAudit);
            }
            catch (Exception ex)
            {
                _logger.LogError("Global Audit Pipeline Crashed", ex, CtxAudit);
            }
        }

        /// <summary>
        /// Flags manifest icon bindings whose ControlName matches NO icon-capable ribbon control —
        /// i.e. a control that was renamed/removed in the designer, or a typo. Such bindings are
        /// otherwise silently ignored (the apply loop only visits existing controls). Runs once per
        /// manifest version to avoid log spam. The inverse checks already exist: unconfigured controls
        /// (control with no binding) and orphan files (file not referenced by the manifest).
        /// </summary>
        private void ValidateBindingsOnce(List<IconMapItem> map, FieldInfo[] fields)
        {
            if (map == null || fields == null) return;

            string version = _localConfig?.Version ?? "";
            if (string.Equals(version, _validatedBindingVersion, StringComparison.Ordinal)) return;
            _validatedBindingVersion = version;

            var controlNames = new HashSet<string>(fields.Select(f => f.Name), StringComparer.OrdinalIgnoreCase);

            var orphanBindings = map
                .Where(i => !string.IsNullOrEmpty(i.ControlName) && !controlNames.Contains(i.ControlName))
                .Select(i => i.ControlName)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (orphanBindings.Count > 0)
                _logger.LogWarning(
                    $"Manifest binding drift: {orphanBindings.Count} icon binding(s) target a ribbon control " +
                    $"that does not exist or is not icon-capable (renamed, removed, or a typo) — these icons " +
                    $"will never apply: {string.Join(", ", orphanBindings)}",
                    CtxAudit);
            else
                _logger.LogDebug("Binding validation: every manifest icon binding maps to a ribbon control.", CtxAudit);
        }

        public void SetIconOwnedByData(string controlName, bool owned)
        {
            if (string.IsNullOrEmpty(controlName)) return;

            if (owned) _dataOwnedIcons[controlName] = true;
            else _dataOwnedIcons.TryRemove(controlName, out _);
        }

        public void RefreshIconForControl(object control, string controlName, string stateKey = null)
        {
            if (control == null || string.IsNullOrEmpty(controlName)) return;

            var mapIndex = Volatile.Read(ref _mapByControlName);
            if (!mapIndex.TryGetValue(controlName, out var iconEntry)) return;

            // Remember the caller's state key so the BULK AUDIT can re-resolve with it later. The audit
            // walks every ribbon field and re-applies from the manifest; it only ever knew the
            // label-driven rule, so for a control that names its state explicitly it fell back to the
            // default icon and quietly undid this call. Worse, the owner could not recover: its own
            // "already applied this state" cache still matched, so it never repainted.
            if (string.IsNullOrEmpty(stateKey)) _explicitStates.TryRemove(controlName, out _);
            else _explicitStates[controlName] = stateKey;

            try
            {
                ApplyIconToControl(control, iconEntry, controlName, "DirectRefresh", explicitState: stateKey);

                if (control is RibbonControl ribbonCtrl && ribbonCtrl.Ribbon != null)
                {
                    ribbonCtrl.Ribbon.RibbonUI?.InvalidateControl(controlName);
                }
            }
            catch (COMException comEx) when (InteropConstants.IsExcelBusy(comEx))
            {
                _logger.LogDebug($"Deferred icon update for {controlName} — Excel is busy.", CtxEngine);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Failed to refresh icon for {controlName}.", ex, CtxEngine);
            }
        }

        // ═══════════════════════════════════════════════════════════
        // Private Helpers
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// Applies an icon entry to a ribbon control via the Accessor Registry.
        /// Returns true if an icon was successfully applied.
        /// Decision 4-A: no more per-method switch statements.
        /// </summary>
        /// <param name="explicitState">
        /// A StateIcons key chosen by the caller, used INSTEAD of the control's label. For controls
        /// whose caption is fixed on purpose and whose state therefore cannot be inferred from it.
        /// </param>
        private bool ApplyIconToControl(object control, IconMapItem iconEntry, string fieldName, string context,
                                        bool cacheOnly = false, string explicitState = null)
        {
            var accessor = RibbonControlAccessor.For(control);
            if (accessor == null)
            {
                _logger.LogDebug($"   -> No accessor registered for {control.GetType().Name} ({fieldName})", context);
                return false;
            }

            // 1. Default filename for the control
            string target = iconEntry.FileName;

            // 2. StateIcons override. The key is normally the control's current LABEL, which works for
            //    every control whose caption already names its state ("Sync Failed", "Premium").
            //
            //    A control may instead name its state EXPLICITLY via explicitState. That exists because
            //    label-matching cannot serve a control whose caption is deliberately fixed — the
            //    notification menu keeps one label so the ribbon group never re-flows, and carries its
            //    state in the icon alone. Without this the only way to vary that icon was to bypass the
            //    manifest and hard-code filenames in the caller, which takes the map out of the loop
            //    and leaves an editor changing icons_map.json wondering why nothing happens.
            //
            //    An EMPTY StateIcons value means "no specific icon for this state" — fall back to the
            //    FileName default rather than blanking the icon. That is what lets every button show
            //    its default at boot while its state keys are still unassigned in the manifest.
            string stateKey = !string.IsNullOrEmpty(explicitState)
                ? explicitState
                : accessor.GetLabel(control);

            if (!string.IsNullOrEmpty(stateKey) &&
                iconEntry.StateIcons != null &&
                iconEntry.StateIcons.TryGetValue(stateKey, out string stateIconFileName) &&
                !string.IsNullOrEmpty(stateIconFileName))
            {
                target = stateIconFileName;
                _logger.LogDebug(
                    $"   -> {(string.IsNullOrEmpty(explicitState) ? "Label" : "State")} Match Found: " +
                    $"Using {target} for '{stateKey}'", context);
            }

            if (string.IsNullOrEmpty(target)) return false;

            bool isInternal = !target.Contains(".");

            if (isInternal)
            {
                accessor.SetIcon(control, image: null, officeImageId: target);
                _logger.LogDebug($"   -> Applied OfficeID: {target} to {fieldName}", context);
                return true;
            }

            bool isLarge = accessor.GetSize(control) == RibbonControlSize.RibbonControlSizeLarge;
            var processedImage = GetIcon(target, isLarge, cacheOnly);

            if (processedImage != null)
            {
                // Borrow the shared master (no clone). The cache never disposes a master mid-session,
                // so a control safely holds it; reassigning to a different master leaks nothing (the
                // old master stays owned by the cache). This is the SAME model dynamic menu items use
                // — one consistent, race-free ownership rule across the whole icon system.
                accessor.SetIcon(control, image: processedImage, officeImageId: null);
                return true;
            }

            // cacheOnly miss = not rendered yet (the post-prewarm apply pass will pick it up) — this
            // is NOT a missing asset, so don't warn.
            if (cacheOnly) return false;

            _logger.LogWarning($"   -> Missing Asset File: {target} for {fieldName}", context);
            return false;
        }

        /// <summary>
        /// Invalidates the cached renders for a filename after a fresh download (new icon version),
        /// so the next GetIcon re-renders from the new file. The old master is NOT disposed here — a
        /// control may still be displaying it until the post-sync re-apply swaps it — it is RETIRED
        /// and freed later (Decision 14-A: at the start of the NEXT sync cycle, by which point the
        /// prior cycle's apply has run and any dynamic menu has rebuilt), or on shutdown.
        /// Path cache is rebuilt separately by RebuildIndices (5-A).
        /// </summary>
        private void EvictCachedImages(string fileName)
        {
            int[] sizes = { 16, 32 };
            lock (_renderGate)
            {
                foreach (int size in sizes)
                {
                    string key = GetCacheKey(fileName, size);
                    if (key == null) continue;   // names no file — nothing could have been cached under it

                    if (_imageRamCache.TryRemove(key, out Image old) && old != null)
                        _retiredImages.Add(old);

                    // The DISK render must go too. A ForceRefresh at the SAME manifest version
                    // re-downloads the source and evicts RAM — but the persisted bitmap is keyed by
                    // version, so it would survive and be adopted on the next warm. The user would then
                    // be looking at the OLD icon with nothing anywhere reporting a fault: a wrong answer
                    // that is believed, which is exactly the risk this cache had to be worth.
                    string rendered = RenderCachePath(fileName, size);
                    if (rendered != null && File.Exists(rendered))
                    {
                        try { File.Delete(rendered); }
                        catch (Exception ex)
                        {
                            // Failing to delete would silently serve the stale render forever, so this
                            // one is reported rather than swallowed.
                            _logger?.LogWarning(
                                $"Could not evict stale render for {fileName} @ {size}px — it may be " +
                                $"reused next session: {ex.Message}", CtxEngine);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Decision 14-A: disposes masters retired by a PREVIOUS sync cycle, freeing them mid-session
        /// instead of only at shutdown (previously they accumulated for the whole session). Called at
        /// the top of a new sync: by now the prior cycle's post-sync apply has swapped every ribbon
        /// control to a current master, and dynamic menus rebuild on open, so no live control still
        /// references these. Masters retired DURING the current cycle are added after this runs and
        /// are freed by the next cycle (or shutdown) — never disposed while potentially on screen.
        /// </summary>
        private void DisposeRetiredImages(string trigger)
        {
            lock (_renderGate)
            {
                if (_retiredImages.Count == 0) return;

                int freed = 0;
                foreach (var retired in _retiredImages)
                {
                    try { retired?.Dispose(); freed++; }
                    catch (Exception ex)
                    {
                        _logger?.LogDebug($"Retired image dispose failed ({trigger}): {ex.Message}", CtxEngine);
                    }
                }
                _retiredImages.Clear();
                _logger?.LogDebug($"Freed {freed} retired icon master(s) ({trigger}).", CtxEngine);
            }
        }

        /// <summary>
        /// Decision 12-A: returns the cached orphan count, recomputing only
        /// when the cache has been invalidated (-1 sentinel).
        /// </summary>
        private int GetOrComputeOrphanCount(List<IconMapItem> map, string context)
        {
            int cached = Volatile.Read(ref _cachedOrphanCount);
            if (cached >= 0) return cached;

            int computed = ComputeOrphanFiles(map, context);
            Volatile.Write(ref _cachedOrphanCount, computed);
            return computed;
        }

        /// <summary>
        /// Fallback orphan count that scans the directory itself. Used only when the count was never
        /// primed by RebuildIndices (the -1 sentinel). The hot path reuses RebuildIndices' scan (16-A).
        /// </summary>
        private int ComputeOrphanFiles(IReadOnlyList<IconMapItem> map, string context)
        {
            try
            {
                if (!Directory.Exists(Paths.IconsDir)) return 0;
                return CountOrphans(
                    Directory.GetFiles(Paths.IconsDir, "*", SearchOption.AllDirectories), map);
            }
            catch (Exception ex)
            {
                _logger.LogDebug($"Orphan calc failed: {ex.Message}", context);
                return 0;
            }
        }

        /// <summary>
        /// Counts icon files on disk (from an already-enumerated file list) that aren't referenced
        /// anywhere in the manifest. Pure over its inputs so RebuildIndices and ComputeOrphanFiles
        /// share a single directory scan (Decision 16-A). A null manifest reports 0 (prior behavior).
        /// </summary>
        private static int CountOrphans(IReadOnlyList<string> allFullPaths, IReadOnlyList<IconMapItem> icons)
        {
            if (icons == null || allFullPaths == null) return 0;

            var filesInMap = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in icons)
            {
                if (item == null) continue;

                if (!string.IsNullOrEmpty(item.FileName))
                    filesInMap.Add(item.FileName.Replace('\\', '/'));

                if (item.StateIcons != null)
                    foreach (var stateFile in item.StateIcons.Values)
                        if (!string.IsNullOrEmpty(stateFile))
                            filesInMap.Add(stateFile.Replace('\\', '/'));
            }

            int count = 0;
            foreach (var full in allFullPaths)
            {
                string rel = full.Substring(Paths.IconsDir.Length)
                                 .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                                 .Replace(Path.DirectorySeparatorChar, '/');

                if (rel.Equals(MapFileName, StringComparison.OrdinalIgnoreCase)) continue;
                if (!filesInMap.Contains(rel)) count++;
            }
            return count;
        }

        private void InvalidateRibbon(RibbonBase ribbon, int found, int missing, int orphans, string context)
        {
            if (ribbon.RibbonUI == null) return;

            try
            {
                ribbon.RibbonUI.Invalidate();
                _logger.LogInfo($"Ribbon Audit Complete. Found: {found}, Missing: {missing}, Orphans: {orphans}", context);
            }
            catch (COMException comEx) when (InteropConstants.IsExcelBusy(comEx))
            {
                _logger.LogWarning($"Ribbon Audit Done (Invalidate deferred — Excel busy). Found: {found}, Missing: {missing}, Orphans: {orphans}", context);
            }
        }

        /// <summary>
        /// Renders a source image into a square icon of the given LOGICAL size (16/32), applying:
        ///   1-A  progressive high-quality downscale (halve repeatedly) — sharp small icons from huge
        ///        sources (e.g. 512→16) instead of a soft single-pass bicubic;
        ///   2-A  a fixed output DPI (96 * scale) so inconsistent source DPI (72/90/768) can't skew
        ///        the rendered size;
        ///   3-A  aspect-ratio preservation — non-square sources are fit + centered + transparently
        ///        padded instead of stretched;
        ///   4-B  DPI-aware physical pixels (logicalSize * scale) so icons stay crisp on scaled
        ///        displays. At 100% scale this is identical to a plain 16/32 px @ 96 DPI render.
        /// </summary>
        private Image ResizeImage(Image img, int logicalSize)
        {
            int renderPx = Math.Max(1, (int)Math.Round(logicalSize * _dpiScale));

            // 3-A: fit the source inside the square canvas, centered.
            double ratio = Math.Min((double)renderPx / img.Width, (double)renderPx / img.Height);
            int fitW = Math.Max(1, (int)Math.Round(img.Width * ratio));
            int fitH = Math.Max(1, (int)Math.Round(img.Height * ratio));
            int offX = (renderPx - fitW) / 2;
            int offY = (renderPx - fitH) / 2;

            // 1-A: progressively halve until within ~2x of the fit size before the final draw.
            Image working = img;
            bool ownWorking = false;
            try
            {
                while (working.Width / 2 >= fitW && working.Height / 2 >= fitH)
                {
                    int hw = working.Width / 2, hh = working.Height / 2;
                    var half = new Bitmap(hw, hh, PixelFormat.Format32bppPArgb);
                    using (var hg = Graphics.FromImage(half))
                    {
                        hg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        hg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        hg.DrawImage(working, 0, 0, hw, hh);
                    }
                    if (ownWorking) working.Dispose();
                    working = half;
                    ownWorking = true;
                }

                var destImage = new Bitmap(renderPx, renderPx, PixelFormat.Format32bppPArgb);
                destImage.SetResolution(96f * _dpiScale, 96f * _dpiScale); // 2-A + 4-B: logical size stays 16/32

                using (var graphics = Graphics.FromImage(destImage))
                {
                    ApplyHighQualityRendering(graphics);
                    graphics.Clear(Color.Transparent);

                    using (var wrapMode = new ImageAttributes())
                    {
                        wrapMode.SetWrapMode(WrapMode.TileFlipXY);
                        graphics.DrawImage(working, new Rectangle(offX, offY, fitW, fitH),
                            0, 0, working.Width, working.Height, GraphicsUnit.Pixel, wrapMode);
                    }
                }

                _logger.LogDebug($"Resize Complete: logical {logicalSize}px → {renderPx}px @ {_dpiScale:0.##}x (fit {fitW}x{fitH})", "ImageEngine");
                return destImage;
            }
            finally
            {
                if (ownWorking) working.Dispose();
            }
        }

        /// <summary>
        /// The one place the icon render-quality profile is defined (shared by ResizeImage and
        /// RenderSvg so raster and SVG icons can never drift apart visually).
        /// </summary>
        private static void ApplyHighQualityRendering(Graphics g)
        {
            g.CompositingMode = CompositingMode.SourceOver;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        }

        private Image RenderSvg(string path, int targetSize)
        {
            try
            {
                string svgText = File.ReadAllText(path);
                svgText = svgText.Replace("currentColor", "#000000");

                if (targetSize <= 32)
                {
                    // Phase 4 bonus: use the compiled regex (static readonly field above).
                    svgText = _svgStrokeWidthRegex.Replace(
                        svgText,
                        m =>
                        {
                            if (!double.TryParse(m.Groups[1].Value,
                                System.Globalization.NumberStyles.Any,
                                System.Globalization.CultureInfo.InvariantCulture, out double w))
                                return m.Value;

                            double newW = targetSize <= 16 ? Math.Max(w, 2.5) : Math.Max(w, 1.8);
                            return $"stroke-width=\"{newW.ToString(System.Globalization.CultureInfo.InvariantCulture)}\"";
                        });
                }

                SvgDocument svgDoc;
                using (var ms = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(svgText)))
                {
                    svgDoc = SvgDocument.Open<SvgDocument>(ms);
                }

                if (svgDoc == null) return null;

                if (svgDoc.ViewBox.Equals(SvgViewBox.Empty))
                {
                    if (svgDoc.Width.Value > 0 && svgDoc.Height.Value > 0)
                        svgDoc.ViewBox = new SvgViewBox(0, 0, svgDoc.Width.Value, svgDoc.Height.Value);
                    else
                        svgDoc.ViewBox = new SvgViewBox(0, 0, 24, 24);
                }

                // 4-B: render at physical pixels (logical * scale) and 4x supersample of THAT, so a
                // vector icon is crisp on high-DPI; the output DPI keeps the logical size at 16/32.
                int renderPx = Math.Max(1, (int)Math.Round(targetSize * _dpiScale));
                int superSize = renderPx * 4;
                svgDoc.Width = new SvgUnit(SvgUnitType.Pixel, superSize);
                svgDoc.Height = new SvgUnit(SvgUnitType.Pixel, superSize);

                using (var largeBitmap = svgDoc.Draw(superSize, superSize))
                {
                    if (largeBitmap == null) return null;

                    var final = new Bitmap(renderPx, renderPx, PixelFormat.Format32bppPArgb);
                    final.SetResolution(96f * _dpiScale, 96f * _dpiScale);

                    using (var g = Graphics.FromImage(final))
                    {
                        ApplyHighQualityRendering(g);
                        g.Clear(Color.Transparent);

                        using (var wrapMode = new ImageAttributes())
                        {
                            wrapMode.SetWrapMode(WrapMode.TileFlipXY);

                            var destRect = new Rectangle(0, 0, renderPx, renderPx);
                            g.DrawImage(largeBitmap, destRect, 0, 0, largeBitmap.Width, largeBitmap.Height, GraphicsUnit.Pixel, wrapMode);
                        }
                    }
                    _logger?.LogDebug($"SVG Render: {Path.GetFileName(path)} → {superSize}px → {renderPx}px @ {_dpiScale:0.##}x", "IconEngine");
                    return final;
                }
            }
            catch (Exception ex)
            {
                _logger?.LogWarning($"SVG render error for {Path.GetFileName(path)}: {ex.Message}", "IconEngine");
                return null;
            }
        }

        private async Task<IconConfig> LoadLocalMapAsync(CancellationToken ct)
        {
            string path = LocalManifestPath;

            try
            {
                if (!_storage.FileExists(path))
                {
                    _logger.LogDebug("Local manifest does not exist (First run or cleared).", CtxManifest);
                    return null;
                }

                string json = await _storage.ReadTextAsync(path, ct).ConfigureAwait(false);

                if (string.IsNullOrWhiteSpace(json))
                {
                    _logger.LogWarning("Local manifest is empty. Deleting to trigger fresh sync.", CtxManifest);
                    _storage.DeleteFile(path);
                    return null;
                }

                try
                {
                    var config = JsonConvert.DeserializeObject<IconConfig>(json);

                    if (config?.Icons == null)
                        throw new JsonException("Parsed manifest resulted in a null object.");

                    _logger.LogDebug($"Manifest parsed successfully: v{config.Version} with {config.Icons.Count} definitions.", CtxManifest);
                    return config;
                }
                catch (JsonException jex)
                {
                    _logger.LogError("Manifest file is corrupted. Wiping file to prevent persistent failures.", jex, CtxManifest);
                    _storage.DeleteFile(path);
                    return null;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError("Critical error during local manifest discovery.", ex, CtxManifest);
                return null;
            }
        }

        // ═══════════════════════════════════════════════════════════
        // Index rebuild (Decisions 5-A + 12-A)
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// Deletes the stale copies behind a filename collision, so the path the manifest actually
        /// names is the one that resolves.
        ///
        /// WHY THIS IS NEEDED. FindIconPath keys on BASENAME alone — the folder inside a manifest path
        /// is decorative. When the same basename exists twice on disk, whichever the directory scan
        /// reaches first wins, and the other is permanently unreachable. That is how a runtime folder
        /// ends up with 33 collisions after a reorganisation like "one folder per control": the old
        /// root-level copies are still there, still winning, and updating the properly-placed file has
        /// no effect at all. Harmless only while the copies happen to be identical.
        ///
        /// SAFETY. A copy is deleted ONLY when the manifest unambiguously names one of the colliding
        /// paths — that one survives and the rest go. If the manifest names none of them, or more than
        /// one, nothing is deleted and the collision is just reported as before: an ambiguous case is
        /// not one to resolve by guessing. Deletion is confined to the managed icons directory, every
        /// removal is logged, and a file that cannot be deleted (open, read-only) is skipped without
        /// failing the rebuild — the next sync re-downloads anything removed in error.
        /// </summary>
        private void ResolveCollisions(
            Dictionary<string, List<string>> collisions,
            ConcurrentDictionary<string, string> pathCache)
        {
            var declared = BuildDeclaredPathSet();

            foreach (var kvp in collisions)
            {
                string basename = kvp.Key;
                var paths = kvp.Value;

                // Every one of these is reachable now — the index is keyed by relative path, so each
                // file answers to its own. Nothing is deleted: a duplicated basename used to mean one
                // file was permanently unfetchable, and the deletion was the workaround for that. The
                // limitation is gone, so removing a downloaded file over it would be pure loss.
                int named = paths.Count(p => declared.Contains(RelativeIconPath(p)));

                _logger?.LogDebug(
                    $"Shared basename: '{basename}' names {paths.Count} files — " +
                    string.Join(" | ", paths.Select(RelativeIconPath)) +
                    $". All are reachable by their full relative path ({named} named by the manifest); " +
                    "only a lookup by the bare name is ambiguous, and that one resolves to nothing.",
                    CtxSync);
            }
        }

        /// <summary>
        /// Every relative path the manifest names: control defaults, state variants and PreloadAssets.
        /// Normalised to backslashes so it can be compared against on-disk relative paths.
        /// </summary>
        private HashSet<string> BuildDeclaredPathSet()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var config = _localConfig;
            if (config == null) return set;

            void AddIfFile(string p)
            {
                // An entry with no dot is an Office image id, not a file on disk.
                if (!string.IsNullOrEmpty(p) && p.Contains("."))
                    set.Add(p.Replace('/', '\\'));
            }

            if (config.Icons != null)
            {
                foreach (var item in config.Icons)
                {
                    AddIfFile(item.FileName);
                    if (item.StateIcons != null)
                        foreach (var v in item.StateIcons.Values) AddIfFile(v);
                }
            }

            if (config.PreloadAssets != null)
                foreach (var p in config.PreloadAssets) AddIfFile(p);

            return set;
        }

        /// <summary>An absolute icon path as the manifest would write it, relative to the icons root.</summary>
        private static string RelativeIconPath(string fullPath)
            => fullPath.Length > Paths.IconsDir.Length && fullPath.StartsWith(Paths.IconsDir, StringComparison.OrdinalIgnoreCase)
                ? fullPath.Substring(Paths.IconsDir.Length).TrimStart('\\', '/')
                : fullPath;

        /// <summary>
        /// Rebuilds ALL derived indices in one shot:
        ///   • _pathCache      (filename → full path, from disk scan)
        ///   • _mapByControlName (ControlName → IconMapItem, from _localConfig)
        ///   • _cachedOrphanCount invalidated (recomputed on next Apply)
        ///
        /// Uses atomic Interlocked.Exchange so concurrent GetIcon / ApplyAndAuditIcons
        /// calls never observe a half-built index. Logs a filename-collision
        /// warning if two assets on disk share a basename across different subfolders.
        /// </summary>
        private void RebuildIndices(string trigger)
        {
            // Decision 16-A: enumerate the icons directory ONCE and reuse the result for BOTH the
            // path cache and the orphan count, instead of scanning the whole tree twice (here, then
            // again lazily in ComputeOrphanFiles on the UI thread during the audit).
            string[] allFiles = Directory.Exists(Paths.IconsDir)
                ? Directory.GetFiles(Paths.IconsDir, "*", SearchOption.AllDirectories)
                : Array.Empty<string>();

            // ── Rebuild path cache ──
            var freshPathCache = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            var collisions = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

            // PASS 1 — the real key: the manifest-relative path. Two files that share a basename in
            // different folders are two entries here, so both stay reachable. Under the old
            // basename-only index one of them could never be fetched at all: the manifest could name it,
            // the sync could download it, and FindIconPath would hand back the other file's bytes.
            foreach (var file in allFiles)
            {
                string basename = Path.GetFileName(file);
                if (string.IsNullOrEmpty(basename)) continue;

                // Skip the manifest file itself — it's not an icon asset.
                if (string.Equals(basename, MapFileName, StringComparison.OrdinalIgnoreCase))
                    continue;

                string relative = IconIdentity.NormalizeRelative(RelativeIconPath(file));
                if (relative == null) continue;

                freshPathCache[relative] = file;

                // Tally every SHORTER spelling of this file. Two authors write the same icon two ways
                // (see IconIdentity.Spellings), so a suffix must resolve — but only when exactly one
                // file answers to it.
                foreach (string spelling in IconIdentity.Spellings(relative))
                {
                    if (string.Equals(spelling, relative, StringComparison.Ordinal)) continue;

                    if (!collisions.TryGetValue(spelling, out var paths))
                    {
                        paths = new List<string>();
                        collisions[spelling] = paths;
                    }
                    paths.Add(file);
                }
            }

            // PASS 2 — register the unambiguous short spellings. TryAdd, not [], so a real file whose
            // own relative path happens to equal another's suffix always wins its own name.
            foreach (var kvp in collisions)
                if (kvp.Value.Count == 1) freshPathCache.TryAdd(kvp.Key, kvp.Value[0]);

            // An ambiguous short spelling is registered NOWHERE, so it resolves to nothing: a missing
            // icon is visible and the audit reports it, while the wrong icon looks like a working
            // add-in. Only those are worth a report.
            foreach (var single in collisions.Where(c => c.Value.Count == 1).Select(c => c.Key).ToList())
                collisions.Remove(single);

            if (collisions.Count > 0)
                ResolveCollisions(collisions, freshPathCache);

            Interlocked.Exchange(ref _pathCache, freshPathCache);

            // ── Rebuild map index ──
            var freshMapIndex = new Dictionary<string, IconMapItem>(StringComparer.OrdinalIgnoreCase);
            var icons = _localConfig?.Icons;
            if (icons != null)
            {
                foreach (var item in icons)
                {
                    if (!string.IsNullOrEmpty(item.ControlName))
                    {
                        // First-wins on ControlName duplicates (matches map.Find() legacy behavior).
                        if (!freshMapIndex.ContainsKey(item.ControlName))
                            freshMapIndex.Add(item.ControlName, item);
                    }
                }
            }

            Interlocked.Exchange(ref _mapByControlName, freshMapIndex);

            // ── Orphan count ──
            // Decision 16-A: compute it here from the SAME directory enumeration (off the UI thread),
            // instead of leaving -1 and re-scanning the whole tree lazily during the UI-thread audit.
            Volatile.Write(ref _cachedOrphanCount, CountOrphans(allFiles, icons));

            _logger?.LogDebug(
                $"Indices rebuilt ({trigger}): paths={freshPathCache.Count}, controls={freshMapIndex.Count}",
                CtxEngine);
        }

        /// <summary>
        /// 1-A: pre-renders the bindable icons (those carrying a ControlName) into the RAM cache on a
        /// background thread, so the UI-thread ApplyAndAuditIcons hits the cache and never renders
        /// SVG/PNG synchronously while the Ribbon is on screen. The bindable set is small (only the
        /// ribbon controls), well under the cache cap, so warming both sizes is safe. Best-effort and
        /// cancellation-aware. Rendering is serialized with the UI thread via _renderGate (GetIcon).
        /// </summary>
        private void PrewarmIconCache()
        {
            try
            {
                var icons = _localConfig?.Icons;
                if (icons == null) return;

                foreach (var item in icons)
                {
                    if (_shutdownCts.IsCancellationRequested) return;

                    // Warm the default icon AND every state-variant (Online/Offline/Premium/…), at BOTH
                    // sizes, so whatever the UI-thread apply asks for is already cached. The control's
                    // size and current label are only known on the UI thread, so we cover all of them.
                    //
                    // No ControlName filter: an entry without one is still a renderable file, and it is
                    // exactly the kind an icon authored in _SYS_RIBBON_CONTROLS.ICON or a library's
                    // MENU_ICON column produces. Skipping those left the ONE path that can rasterize on
                    // the UI thread — a dynamic menu building its rows — permanently cold.
                    WarmOne(item.FileName);
                    if (item.StateIcons != null)
                        foreach (var stateFile in item.StateIcons.Values)
                            WarmOne(stateFile);
                }

                // PreloadAssets are downloaded by IconSyncPlanner but were never rendered, so they sat
                // on disk and still cost a UI-thread rasterize at first use. This is the supported way
                // to pre-render an icon that no control declares — put a data-driven icon name here and
                // it is both fetched and warmed.
                var preload = _localConfig?.PreloadAssets;
                if (preload != null)
                {
                    foreach (var assetFile in preload)
                    {
                        if (_shutdownCts.IsCancellationRequested) return;
                        WarmOne(assetFile);
                    }
                }

                // Signal readiness only when there is actually something cached to apply.
                if (_localConfig?.Icons?.Count > 0)
                    _iconsReady = true;
            }
            catch (Exception ex)
            {
                _logger?.LogDebug($"Icon cache prewarm skipped: {ex.Message}", CtxEngine);
            }
        }

        /// <summary>Renders one icon file at both sizes into the cache (skips internal Office ids).</summary>
        /// <summary>
        /// Renders both sizes of one file from a SINGLE decode.
        ///
        /// <para>
        /// This used to be two independent GetIcon calls, and each of them opened the file, read every
        /// byte, and ran Image.FromStream from scratch before resizing. The decode is the expensive half
        /// — resizing an already-decoded bitmap is cheap — so half of the entire prewarm was spent
        /// decoding the same 62 files a second time. On the machine that reported the add-in as slow,
        /// that is over a second of startup with nothing to show for it.
        /// </para>
        /// <para>
        /// Raster formats only. An .ico is extracted at a size and an .svg is rasterised at a size, so
        /// neither has a shared decoded intermediate to reuse — they keep the simple path.
        /// </para>
        /// </summary>
        private void WarmOne(string fileName)
        {
            if (string.IsNullOrEmpty(fileName) || !fileName.Contains(".")) return; // internal id — nothing to render

            string ext = Path.GetExtension(fileName).ToLowerInvariant();
            if (ext == ".svg" || ext == ".ico")
            {
                // .svg is forced to 32 by GetIcon, so the second call is already a cache hit.
                GetIcon(fileName, isLarge: true);
                GetIcon(fileName, isLarge: false);
                return;
            }

            if (!WarmBothSizesFromOneDecode(fileName))
            {
                // Anything unexpected — a missing file, an unreadable image — falls back to the original
                // path so a warm failure can never be worse than not having tried.
                GetIcon(fileName, isLarge: true);
                GetIcon(fileName, isLarge: false);
            }
        }

        /// <summary>
        /// Decodes once and caches 32px and 16px masters from that one bitmap. Returns false if it could
        /// not do so, leaving the caller to fall back.
        /// </summary>
        private bool WarmBothSizesFromOneDecode(string fileName)
        {
            string key32 = GetCacheKey(fileName, 32);
            string key16 = GetCacheKey(fileName, 16);
            if (key32 == null || key16 == null) return false;

            bool need32 = !_imageRamCache.ContainsKey(key32);
            bool need16 = !_imageRamCache.ContainsKey(key16);
            if (!need32 && !need16) return true;   // already warm

            // Disk cache first: a master rendered by a PREVIOUS session under this same manifest version
            // costs a file read instead of a decode plus a resize. This is the whole point of the cache
            // — the work never changes between sessions, so it should not be repeated between them.
            if (need32 && TryAdoptRendered(key32, fileName, 32)) need32 = false;
            if (need16 && TryAdoptRendered(key16, fileName, 16)) need16 = false;
            if (!need32 && !need16) return true;

            string path = FindIconPath(fileName);
            if (path == null) return false;

            try
            {
                byte[] fileBytes = _storage.ReadBytes(path);
                if (fileBytes == null || fileBytes.Length == 0) return false;

                // Same render gate as GetIcon: GDI+ is never touched from two threads at once.
                lock (_renderGate)
                {
                    using (var ms = new MemoryStream(fileBytes))
                    using (var rawImg = Image.FromStream(ms))
                    {
                        // Re-check inside the lock — GetIcon may have rendered one of these meanwhile.
                        if (need32 && !_imageRamCache.ContainsKey(key32)) CacheMaster(key32, fileName, 32, rawImg);
                        if (need16 && !_imageRamCache.ContainsKey(key16)) CacheMaster(key16, fileName, 16, rawImg);
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogWarning($"Single-decode warm failed for {fileName}: {ex.Message}", CtxEngine);
                return false;
            }
        }

        // ═══════════════════════════════════════════════════════════
        // Rendered-bitmap disk cache (Issue 16)
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// Where this session's renders live, or null when there is no manifest version to key them by
        /// (a first run) — in which case nothing is written and nothing is read. Resolved once per
        /// sync so a version bump moves the whole cache to a new folder rather than editing one.
        /// </summary>
        private string _renderCacheDir;

        /// <summary>
        /// Points the render cache at the current manifest version and deletes every other version's
        /// folder. Called after the indices are rebuilt, on the background thread.
        ///
        /// <para>
        /// Deleting the OTHER folders is what keeps this bounded: without it the cache grows by one full
        /// icon set on every manifest bump, forever, in a directory nobody ever looks at.
        /// </para>
        /// </summary>
        private void PrepareRenderCache(string manifestVersion)
        {
            _renderCacheDir = null;
            if (string.IsNullOrWhiteSpace(manifestVersion)) return;

            try
            {
                string folder = RenderCachePolicy.FolderNameFor(manifestVersion);
                string dir = Path.Combine(Paths.RenderCacheDir, folder);
                Directory.CreateDirectory(dir);

                if (Directory.Exists(Paths.RenderCacheDir))
                    foreach (string stale in Directory.GetDirectories(Paths.RenderCacheDir))
                    {
                        if (string.Equals(Path.GetFileName(stale), folder, StringComparison.Ordinal)) continue;

                        // Per-folder try: one undeletable leftover (a file still open, a lock) must not
                        // stop the cache from working for the version that matters.
                        try { Directory.Delete(stale, recursive: true); }
                        catch (Exception ex)
                        {
                            _logger?.LogDebug(
                                $"Could not delete stale render cache '{Path.GetFileName(stale)}': {ex.Message}",
                                CtxEngine);
                        }
                    }

                _renderCacheDir = dir;
            }
            catch (Exception ex)
            {
                // A render cache that cannot be prepared is a slower start, not a failure. Everything
                // below is written so that _renderCacheDir == null simply means "render as before".
                _logger?.LogWarning($"Render cache unavailable — rendering every session: {ex.Message}", CtxEngine);
                _renderCacheDir = null;
            }
        }

        /// <summary>The on-disk file for one master, or null when the cache is unavailable.</summary>
        private string RenderCachePath(string fileName, int size)
        {
            if (_renderCacheDir == null) return null;

            string key = IconIdentity.CacheKey(fileName, size);
            if (key == null) return null;

            // The identity key already collapses spellings and case, so it is a safe, stable file name.
            return Path.Combine(_renderCacheDir, key + ".png");
        }

        /// <summary>
        /// Loads a previously rendered master, or null. A corrupt or half-written file is deleted and
        /// treated as a miss — the source is still on disk, so re-rendering always recovers.
        /// </summary>
        private Image TryLoadRendered(string fileName, int size)
        {
            string path = RenderCachePath(fileName, size);
            if (path == null || !File.Exists(path)) return null;

            try
            {
                // Read the bytes and decode from memory: Image.FromFile keeps the file locked for the
                // lifetime of the Image, which would stop the next version's cleanup from deleting it.
                byte[] bytes = File.ReadAllBytes(path);
                using (var ms = new MemoryStream(bytes))
                using (var decoded = Image.FromStream(ms))   // `using`: this used to leak one Image per adopt
                {
                    var master = new Bitmap(decoded);

                    // Restore the DPI stamp ResizeImage applies (see the SetResolution in ResizeImage).
                    // PNG round-trips the PIXELS faithfully and the stamp not at all — GDI+ hands every
                    // decode back at 96 dpi. On a 150% display a 32px logical icon is rendered at 48
                    // real pixels, so an adopted master would come back claiming to BE 48 logical px:
                    // every icon inflated by the scale factor, and only from the SECOND session onward,
                    // because session one renders and never reads the cache. Dormant at 100%, which is
                    // exactly how it would have shipped unnoticed.
                    master.SetResolution(96f * _dpiScale, 96f * _dpiScale);
                    return master;
                }
            }
            catch (Exception ex)
            {
                _logger?.LogDebug($"Discarding unreadable render cache entry for {fileName}: {ex.Message}", CtxEngine);
                try { File.Delete(path); } catch { /* Best effort: the next write overwrites it anyway. */ }
                return null;
            }
        }

        /// <summary>Writes a rendered master for the next session. Best effort — never fails a render.</summary>
        private void TrySaveRendered(string fileName, int size, Image master)
        {
            string path = RenderCachePath(fileName, size);
            if (path == null || master == null) return;

            try
            {
                // Write to a temp name and move, so a session that dies mid-write cannot leave a
                // truncated PNG that the next start would read as a real icon.
                //
                // The temp name is UNIQUE per write. It was `path + ".tmp"`, one fixed name in a folder
                // two Excel instances share: open a second workbook while the first is warming and both
                // write the same temp file and race the Delete/Move pair, so one of them saves a
                // half-written PNG over the other's finished one — or throws and loses the render. The
                // cost was never a wrong icon (a bad file is discarded on read) but it defeated the
                // cache precisely when two workbooks are open, which is the normal way this add-in is used.
                string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                master.Save(temp, System.Drawing.Imaging.ImageFormat.Png);

                // Move can still lose to the other instance publishing first. Its file is as good as
                // ours — same pixels, same version — so losing the race is not an error; drop our temp
                // and let theirs stand.
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
            }
            catch (Exception ex)
            {
                _logger?.LogDebug($"Could not persist render for {fileName}: {ex.Message}", CtxEngine);
            }
        }

        /// <summary>
        /// Puts a master rendered by a previous session straight into the RAM cache. Returns false on a
        /// miss, so the caller decodes as before — the disk cache is an optimisation, never a dependency.
        /// </summary>
        private bool TryAdoptRendered(string cacheKey, string fileName, int size)
        {
            var cached = TryLoadRendered(fileName, size);
            if (cached == null) return false;

            lock (_renderGate)
            {
                // Another thread may have rendered it while this one was reading the file. Keep theirs
                // and dispose ours: the cache owns exactly one master per key, and a second one would be
                // handed to a control that nobody would ever free.
                if (_imageRamCache.ContainsKey(cacheKey)) { cached.Dispose(); return true; }

                if (_imageRamCache.Count >= MaxCachedImages) { cached.Dispose(); return false; }

                _imageRamCache[cacheKey] = cached;
            }

            _logger.LogDebug($"Reused cached render: [{fileName}] @ {size}px.", CtxEngine);
            return true;
        }

        /// <summary>Resizes the shared decoded image into one master and caches it. Caller holds _renderGate.</summary>
        private void CacheMaster(string cacheKey, string fileName, int size, Image decoded)
        {
            if (_imageRamCache.Count >= MaxCachedImages)
            {
                _logger.LogWarning(
                    $"Image cache cap ({MaxCachedImages}) reached — skipping warm of [{fileName}] @ {size}px.",
                    CtxEngine);
                return;
            }

            // ResizeImage always returns a NEW bitmap, so the two masters never alias each other or the
            // shared decoded source — which is disposed with the using block above.
            var master = ResizeImage(decoded, size);
            if (master == null) return;

            _imageRamCache[cacheKey] = master;
            _logger.LogDebug($"Rendered + cached: [{fileName}] @ {size}px.", CtxEngine);

            // Persist for the NEXT session. Best effort by design: a failure here costs a slower start
            // once, never a wrong icon, because a missing entry simply renders again.
            TrySaveRendered(fileName, size, master);
        }

        /// <summary>
        /// Decision 5-A tweak (a): emits a warning for every manifest entry whose
        /// FileName shares a basename with another entry's FileName (across any
        /// subfolder). This catches manifest-level collisions before the physical
        /// disk collision manifests in RebuildIndices.
        /// </summary>
        private void LogFilenameCollisions(IReadOnlyList<IconMapItem> icons)
        {
            var groups = icons
                .Where(x => !string.IsNullOrEmpty(x.FileName))
                .GroupBy(x => Path.GetFileName(x.FileName), StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Count() > 1)
                .ToList();

            foreach (var g in groups)
            {
                _logger?.LogWarning(
                    $"Manifest filename collision: '{g.Key}' is used by {g.Count()} distinct paths: " +
                    string.Join(" | ", g.Select(x => x.FileName)) +
                    ". Icons in this set may overwrite each other in the path cache.",
                    CtxSync);
            }
        }

        /// <summary>
        /// Fast O(1) lookup of an icon file by its basename. Returns null if not found.
        /// Decision 5-A: the cache is always fully prebuilt by RebuildIndices; this
        /// method never performs a filesystem scan itself.
        /// </summary>
        private string FindIconPath(string fileName)
        {
            var cache = Volatile.Read(ref _pathCache);

            // One lookup: the index already holds the full relative path AND every unambiguous shorter
            // spelling of it, so this answers "EUROCODE/symbol.png" and "_library/EUROCODE/symbol.png"
            // alike — and answers an AMBIGUOUS short spelling with nothing, which is the honest reply.
            string spelling = IconIdentity.NormalizeRelative(fileName);
            if (spelling == null) return null;

            return cache.TryGetValue(spelling, out string full) && File.Exists(full) ? full : null;
        }

        public void Dispose()
        {
            try
            {
                try
                {
                    if (!_shutdownCts.IsCancellationRequested)
                        _shutdownCts.Cancel();
                }
                catch (ObjectDisposedException)
                {
                    // Already disposed — expected under race.
                }

                // Free every master (never disposed mid-session — shutdown is the single place they
                // are released) plus any retired images the last sync cycle left behind (14-A frees
                // earlier cycles mid-session; whatever remains is cleaned up here).
                lock (_renderGate)
                {
                    foreach (var kvp in _imageRamCache)
                    {
                        try { kvp.Value?.Dispose(); }
                        catch (Exception ex)
                        {
                            _logger?.LogDebug($"Image dispose during shutdown failed for {kvp.Key}: {ex.Message}", CtxEngine);
                        }
                    }
                    _imageRamCache.Clear();
                }

                DisposeRetiredImages("shutdown");

                // Swap to empty sentinel dictionaries — safer than clearing in-place
                // in case some other thread has a stale reference.
                Interlocked.Exchange(ref _pathCache,
                    new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase));
                Interlocked.Exchange(ref _mapByControlName,
                    new Dictionary<string, IconMapItem>(StringComparer.OrdinalIgnoreCase));

                _localConfig = null;

                _shutdownCts.Dispose();

                _logger?.LogDebug("IconService disposed and GDI+ resources released.", SourceName);
            }
            catch (Exception ex)
            {
                _logger?.LogWarning($"Error while disposing IconService: {ex.Message}", SourceName);
            }
        }
    }
}