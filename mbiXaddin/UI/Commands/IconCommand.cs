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
        private void RefreshUi(AddinSnapshot snap)
        {
            if (_btn == null) return;

            try
            {
                bool isBusy = snap.IsBusy || snap.IsIconBusy ||
                              snap.IconState == IconSyncStatus.Checking ||
                              snap.IconState == IconSyncStatus.Syncing;

                _btn.Enabled = !isBusy;
                string lastCheck = DateTime.Now.ToLocalTime().ToString("dd MMM, hh:mm tt");

                string oldLabel = _btn.Label ?? "";
                string newLabel = oldLabel;
                string newScreenTip = _btn.ScreenTip ?? "";
                string newSuperTip = _btn.SuperTip ?? "";

                if (snap.IconState == IconSyncStatus.Checking)
                {
                    newLabel = "Icons map";
                    newScreenTip = "Synchronizing Icons";
                    newSuperTip = "Checking GitHub for new icon assets...\n\nPlease wait.";
                }
                else if (snap.IconState == IconSyncStatus.Syncing)
                {
                    int total = snap.IconsTotal;
                    int done = snap.IconsDownloaded;
                    int percent = total > 0 ? (done * 100) / total : 0;

                    newLabel = "Syncing";
                    newScreenTip = $"Downloading Assets ({percent}%)";
                    newSuperTip = $"Progress: {done} of {total} files downloaded.\n" +
                                   $"[{BuildProgressBar(percent)}] {percent}%\n" +
                                   $"Status: Streaming icons directly to LocalStorage.";
                }
                else if (!snap.IsOnline)
                {
                    _btn.Enabled = true;
                    newLabel = "Offline";
                    newScreenTip = "Network Connection Required";
                    newSuperTip = "The icon repository is currently unreachable because your system is offline.\n\n" +
                                   "• Please check your Wi-Fi or Ethernet connection.\n" +
                                   "• Click this button to manually re-scan for connectivity.\n\n" +
                                   $"Last Verified: {lastCheck}";
                }
                else if (snap.IconState == IconSyncStatus.Error)
                {
                    newLabel = "Icons Error";
                    newScreenTip = "Sync Interrupted";
                    newSuperTip = "An error occurred during the last icon synchronization.\n\n" +
                                   "Common causes:\n" +
                                   "• Firewall blocking raw.githubusercontent.com\n" +
                                   "• Storage access permission denied\n\n" +
                                   "Click to retry manual synchronization.";
                }
                else if (snap.IconState == IconSyncStatus.Succeeded)
                {
                    newLabel = "Icons Updated";
                    newScreenTip = "Sync Completed Successfully";
                    newSuperTip = $"New icons have been downloaded (v.{snap.IconVersion}).\n\n" +
                                   $"The ribbon refreshes automatically.\n\n" +
                                   $"Finished at: {lastCheck}";
                }
                else
                {
                    newLabel = "Icon Library";
                    newScreenTip = $"Icons Metadata: v.{snap.IconVersion}";
                    newSuperTip = $"All icons are synchronized and cached locally.\n" +
                               $"SYSTEM INTEGRITY:\n" +
                               $"   •   Buttons Linked: {snap.IconsFound}\n" +
                               $"   •   Buttons Missing: {snap.IconsMissing}\n" +
                               $"   •   Extra Icons: {snap.IconsOrphan}\n" +
                               $"Last verified: {lastCheck}";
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
        
        /// <summary> دالة مساعدة لبناء شريط تقدم نصي احترافي داخل الـ SuperTip </summary>
        private string BuildProgressBar(int percent)
        {
            int bars = percent / 10;
            return new string('■', bars) + new string('□', 10 - bars);
        }

        public void Dispose()
        {
            _state.Changed -= OnStateChanged;
            _gate.Dispose();
        }
    }
}