using mbiXaddin.Core;
using mbiXaddin.Features.Icons;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.UI;
using Microsoft.Office.Tools.Ribbon;
using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace mbiXaddin.UI.Commands
{
    public interface IIconCommand : IDisposable
    {
        Task ExecuteAsync();
        Task CheckSilentAsync();
    }

    public sealed class IconCommand : IIconCommand
    {
        private const string TraceSource = "IconCommand";
        private readonly RibbonButton _btn;
        private readonly IIconService _iconService;
        private readonly INetworkMonitor _network;
        private readonly IAddinState _state;
        private readonly IStatusBarService _statusBar;
        private readonly ILoggerService _logger;

        private readonly SynchronizationContext _uiContext;
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);

        // ─── Local tracking for richer tooltips ──────────────────────────────
        // These are not part of AddinState because they are purely UI
        // presentation data — bookkeeping for "what to show the user".
        //
        // _lastSuccessfulSync: timestamp of the last time IconState reached
        //   Succeeded or UpToDate. null = never verified this session.
        // _lastSyncOutcome: short label describing the last terminal result
        //   ("Updated", "Up-to-date", "Failed"). null = not terminated yet.
        // _hasEverSucceeded: once the icons have been applied at least once
        //   during this session, even a transient Offline state can note
        //   "cached icons remain available".
        private DateTime? _lastSuccessfulSync;
        private string _lastSyncOutcome;
        private bool _hasEverSucceeded;

        public IconCommand(
            RibbonButton button,
            IIconService iconService,
            INetworkMonitor network,
            IAddinState state,
            IStatusBarService statusBar,
            ILoggerService logger)
        {
            _btn = button ?? throw new ArgumentNullException(nameof(button));
            _iconService = iconService;
            _network = network;
            _state = state;
            _statusBar = statusBar;
            _logger = logger;

            _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();

            // الاشتراك في تغييرات الحالة المركزية
            _state.Changed += OnStateChanged;

            // التحديث الأولي للواجهة
            RefreshUi(_state.Snapshot);
        }

        public async Task ExecuteAsync()
        {
            if (!await _gate.WaitAsync(0)) return;

            try
            {
                var snap = _state.Snapshot;
                if (snap.IsIconBusy)
                {
                    _btn.Enabled = false;
                    _logger.LogDebug("Icon sync skipped — background sync already in progress.", TraceSource);
                    return;
                }

                _btn.Enabled = false;
                _state.SetIconSyncStatus(IconSyncStatus.Checking);

                _logger.LogInfo("Manual icon sync triggered by user.", TraceSource);

                // 1. فحص الشبكة أولاً
                using (var scope = _statusBar.BeginScope("Connectivity"))
                {
                    scope.Update("Network", "Validating access to icon repository...");
                    await _network.RequestProbeAsync(userInvoked: true).ConfigureAwait(false);
                }

                if (!_state.Snapshot.IsOnline)
                {
                    DialogHelper.ShowWarning(
                        "Internet connection is required to sync icons.\n\n" +
                        "The ribbon will use cached icons if available.",
                        "Connection Offline");
                    _state.SetIconSyncStatus(IconSyncStatus.Idle);
                    return;
                }

                // 2. تشغيل الـ Sync في ThreadPool — SynchronizationContext.Current يبقى null داخل Task.Run
                //    فلا تعلّق على UI thread حتى لو رفع IconService أحداث state.
                await Task.Run(async () => await _iconService.SyncIconsInBackgroundAsync()).ConfigureAwait(false);

                // ── Phase 3 / Decision 2-A ──
                // IconCommand يُبلّغ المستخدم فقط. لا يُطبّق الأيقونات ولا يُبطل الـ RibbonUI.
                // مصدر الحقيقة الوحيد لتحديث كل الـ Ribbon هو mbiXRibbon.HandleIconStateTransition
                // (عبر IconApplicationPolicy بعد القرار 1-A). ازدواجية الاستدعاءات التي كانت
                // موجودة هنا أُزيلت لمنع double-apply و COM contention.
                var postSnap = _state.Snapshot;

                if (postSnap.IconState == IconSyncStatus.Succeeded)
                {
                    DialogHelper.ShowInfo(
                        $"Icons have been updated to v.{postSnap.IconVersion}.\n\n" +
                        "The ribbon will refresh automatically.",
                        "Icons Updated");
                }
                else if (postSnap.IconState == IconSyncStatus.UpToDate)
                {
                    DialogHelper.ShowInfo(
                        $"You are already using the latest icon set (v.{postSnap.IconVersion}).",
                        "Icons Up to Date");
                }
                // else: Error/Idle — حالة الفشل تُعرَض عبر SyncIconsInBackgroundAsync نفسها.
            }
            catch (Exception ex)
            {
                _logger.LogError("Manual icon sync failed", ex, TraceSource);
                _state.SetIconSyncStatus(IconSyncStatus.Idle);
            }
            finally { _gate.Release(); }
        }

        public async Task CheckSilentAsync()
        {
            await _iconService.SyncIconsInBackgroundAsync();
        }

        private void OnStateChanged(AddinSnapshot snap)
        {
            // العودة لخيط الواجهة لتحديث الزر
            if (_uiContext != null)
                _uiContext.Post(s => RefreshUi((AddinSnapshot)s), snap);
            else
                RefreshUi(snap);
        }

        // ════════════════════════════════════════════════════════════════════
        // RefreshUi — الإصدار الجديد (post-hotfix3)
        //
        // التغييرات الرئيسية:
        //   • تتبُّع _lastSuccessfulSync + _lastSyncOutcome + _hasEverSucceeded
        //     للحصول على tooltips أدقّ عبر دورة حياة الجلسة.
        //   • تمييز "أول sync في الجلسة" عن "re-check لنفس النسخة".
        //   • Offline الآن يُخبر بـ "cached v.X available" بدل رسالة عامة.
        //   • Succeeded/UpToDate يعرضان إحصائيات النظام (Linked/Missing/Extras)
        //     بدل أن تكون في فرع واحد افتراضي فقط.
        //   • Idle (قبل أي sync) يُميَّز بوضوح: "Not Verified Yet".
        // ════════════════════════════════════════════════════════════════════
        private void RefreshUi(AddinSnapshot snap)
        {
            if (_btn == null) return;

            try
            {
                // تتبُّع آخر sync ناجح وذاكرة الجلسة
                TrackTerminalOutcome(snap.IconState);

                bool isBusy = snap.IsBusy || snap.IsIconBusy ||
                              snap.IconState == IconSyncStatus.Checking ||
                              snap.IconState == IconSyncStatus.Syncing;

                _btn.Enabled = !isBusy;

                string oldLabel = _btn.Label ?? "";
                string newLabel;
                string newScreenTip;
                string newSuperTip;

                // ترتيب الشروط: الأعلى أولويةً أولاً.
                // Busy states → Offline → Error → Ready (Succeeded/UpToDate) → Idle
                if (snap.IconState == IconSyncStatus.Checking)
                {
                    (newLabel, newScreenTip, newSuperTip) = BuildChecking(snap);
                }
                else if (snap.IconState == IconSyncStatus.Syncing)
                {
                    (newLabel, newScreenTip, newSuperTip) = BuildSyncing(snap);
                }
                else if (!snap.IsOnline)
                {
                    _btn.Enabled = true;   // Offline: allow user to click to re-probe
                    (newLabel, newScreenTip, newSuperTip) = BuildOffline(snap);
                }
                else if (snap.IconState == IconSyncStatus.Error)
                {
                    (newLabel, newScreenTip, newSuperTip) = BuildError(snap);
                }
                else if (snap.IconState == IconSyncStatus.Succeeded)
                {
                    (newLabel, newScreenTip, newSuperTip) = BuildSucceeded(snap);
                }
                else if (snap.IconState == IconSyncStatus.UpToDate)
                {
                    (newLabel, newScreenTip, newSuperTip) = BuildUpToDate(snap);
                }
                else
                {
                    // Idle — nothing has happened yet this session
                    (newLabel, newScreenTip, newSuperTip) = BuildIdle(snap);
                }

                _btn.Label = newLabel;
                _btn.ScreenTip = newScreenTip;
                _btn.SuperTip = newSuperTip;

                // ── Phase 3 / Decision 2-A ──
                // عند تغيُّر الـ Label فقط نُحدّث أيقونة هذا الزر الواحد (خفيف).
                // تحديث كل الـ Ribbon لم يعد مسؤولية IconCommand — mbiXRibbon يتولّاها
                // عبر IconApplicationPolicy.
                if (oldLabel != newLabel && _iconService != null && _iconService.IsManifestLoaded)
                {
                    _iconService.RefreshIconForControl(_btn, _btn.Name);
                }
            }
            catch (Exception ex)
            {
                // ── Decision 6-A: no silent swallow ──
                _logger?.LogDebug($"RefreshUi failure (non-fatal, button falls back to default label): {ex.Message}", TraceSource);
                _btn.Label = "Icons";
            }
        }

        // ════════════════════════════════════════════════════════════════════
        // Builders — كل حالة في دالة خاصة لسهولة القراءة والصيانة
        // ترجع (Label, ScreenTip, SuperTip)
        // ════════════════════════════════════════════════════════════════════

        private (string Label, string ScreenTip, string SuperTip) BuildChecking(AddinSnapshot snap)
        {
            string label = "Checking";
            string tip = "Checking for Icon Updates";
            string superTip =
                "Contacting the icon repository to compare versions...\n\n" +
                $"Current local version: v.{DisplayVersion(snap.IconVersion)}\n" +
                "This usually takes 1–3 seconds.";
            return (label, tip, superTip);
        }

        private (string Label, string ScreenTip, string SuperTip) BuildSyncing(AddinSnapshot snap)
        {
            int total = snap.IconsTotal;
            int done = snap.IconsDownloaded;
            int percent = total > 0 ? (done * 100) / total : 0;

            string label = "Syncing";
            string tip = $"Downloading Icons — {percent}%";
            string superTip =
                $"Progress: {done} of {total} files\n" +
                $"[{BuildProgressBar(percent)}] {percent}%\n\n" +
                $"Target version: v.{DisplayVersion(snap.IconVersion)}\n" +
                "Streaming directly to local storage — please wait.";
            return (label, tip, superTip);
        }

        private (string Label, string ScreenTip, string SuperTip) BuildOffline(AddinSnapshot snap)
        {
            string label = "Offline";
            string tip = "Network Connection Required";

            // If we've already applied icons this session, the cached
            // icons keep working even offline — tell the user that.
            string cachedNote = _hasEverSucceeded
                ? $"✓ Cached icons from v.{DisplayVersion(snap.IconVersion)} remain visible on the ribbon.\n\n"
                : "⚠ No icons have been synchronized yet this session.\n\n";

            string superTip =
                "The icon repository is currently unreachable.\n\n" +
                cachedNote +
                "• Check your Wi-Fi / Ethernet connection.\n" +
                "• Click this button to re-scan for connectivity.\n\n" +
                FormatLastCheck();

            return (label, tip, superTip);
        }

        private (string Label, string ScreenTip, string SuperTip) BuildError(AddinSnapshot snap)
        {
            string label = "Retry Sync";
            string tip = "Last Sync Interrupted";
            string superTip =
                "An error occurred during the last icon synchronization.\n\n" +
                "Common causes:\n" +
                "• Firewall blocking raw.githubusercontent.com\n" +
                "• Storage access denied (%AppData%\\mbiXaddin\\Icons)\n" +
                "• Partial download from poor connectivity\n\n" +
                (_hasEverSucceeded
                    ? $"✓ Cached icons from v.{DisplayVersion(snap.IconVersion)} remain active.\n\n"
                    : "") +
                FormatLastCheck() +
                "\nClick to retry manual synchronization.";
            return (label, tip, superTip);
        }

        private (string Label, string ScreenTip, string SuperTip) BuildSucceeded(AddinSnapshot snap)
        {
            string label = "Icons Updated";
            string tip = $"New Icons Applied — v.{DisplayVersion(snap.IconVersion)}";
            string superTip =
                $"Latest sync downloaded a new icon set.\n\n" +
                $"Version: v.{DisplayVersion(snap.IconVersion)}\n" +
                BuildIntegritySection(snap) +
                $"\n{FormatLastCheck()}";
            return (label, tip, superTip);
        }

        private (string Label, string ScreenTip, string SuperTip) BuildUpToDate(AddinSnapshot snap)
        {
            string label = "Icon Library";
            string tip = $"Icons Synchronized — v.{DisplayVersion(snap.IconVersion)}";
            string superTip =
                $"All icons are cached locally and applied to the ribbon.\n\n" +
                $"Version: v.{DisplayVersion(snap.IconVersion)}\n" +
                BuildIntegritySection(snap) +
                $"\n{FormatLastCheck()}\n\n" +
                "Click to check the repository for a newer icon set.";
            return (label, tip, superTip);
        }

        private (string Label, string ScreenTip, string SuperTip) BuildIdle(AddinSnapshot snap)
        {
            string label = "Sync Icons";
            string tip = "Icons Not Verified Yet";
            string superTip =
                "No icon synchronization has run in this session.\n\n" +
                $"Current local version: v.{DisplayVersion(snap.IconVersion)}\n\n" +
                "Click to check for updated icons now.";
            return (label, tip, superTip);
        }

        // ════════════════════════════════════════════════════════════════════
        // Helpers
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Updates session-local trackers when the icon state reaches a
        /// terminal outcome (Succeeded / UpToDate / Error).
        /// </summary>
        private void TrackTerminalOutcome(IconSyncStatus state)
        {
            if (state == IconSyncStatus.Succeeded)
            {
                _lastSuccessfulSync = DateTime.Now;
                _lastSyncOutcome = "Updated";
                _hasEverSucceeded = true;
            }
            else if (state == IconSyncStatus.UpToDate)
            {
                _lastSuccessfulSync = DateTime.Now;
                _lastSyncOutcome = "Up-to-date";
                _hasEverSucceeded = true;
            }
            else if (state == IconSyncStatus.Error)
            {
                // Don't touch _lastSuccessfulSync — we want to report the
                // *last successful* one, not the failed attempt.
                _lastSyncOutcome = "Failed";
            }
        }

        /// <summary>
        /// Builds the 3-line "System integrity" block:
        ///   Linked: 16   Missing: 13   Extras: 2
        /// </summary>
        private string BuildIntegritySection(AddinSnapshot snap)
        {
            return
                "System integrity:\n" +
                $"   •   Buttons linked: {snap.IconsFound}\n" +
                $"   •   Buttons missing: {snap.IconsMissing}\n" +
                $"   •   Extra icons: {snap.IconsOrphan}\n";
        }

        /// <summary>
        /// Formats the "Last verified" line. Uses session tracker when
        /// available; otherwise falls back to "never".
        /// </summary>
        private string FormatLastCheck()
        {
            if (_lastSuccessfulSync.HasValue)
            {
                string outcome = _lastSyncOutcome ?? "Verified";
                return $"Last {outcome.ToLower()}: {_lastSuccessfulSync.Value:dd MMM, hh:mm tt}";
            }
            return "Last verified: not yet this session";
        }

        /// <summary>
        /// Prettier version display — hides the "0.0" sentinel when the
        /// engine has not loaded a manifest yet.
        /// </summary>
        private static string DisplayVersion(string version)
        {
            if (string.IsNullOrWhiteSpace(version) || version == "0.0")
                return "unknown";
            return version;
        }

        /// <summary> دالة مساعدة لبناء شريط تقدم نصي احترافي داخل الـ SuperTip </summary>
        private static string BuildProgressBar(int percent)
        {
            int bars = percent / 10;
            if (bars < 0) bars = 0;
            if (bars > 10) bars = 10;
            return new string('■', bars) + new string('□', 10 - bars);
        }

        public void Dispose()
        {
            _state.Changed -= OnStateChanged;
            _gate.Dispose();
        }
    }
}