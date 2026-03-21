using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.UI;
using mbiXaddin.Features.Icons;
using Microsoft.Office.Tools.Ribbon;
using System;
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
                // ── Guard: Bootstrapper reconnect might be running ──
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
                    DialogHelper.ShowWarning("Internet connection is required to sync icons.", "Offline Mode");
                    _state.SetIconSyncStatus(IconSyncStatus.Idle);

                    return;
                }

                // 2. تشغيل المزامنة (الخدمة ستقوم بتحديث الـ State داخلياً)
                await _iconService.SyncIconsInBackgroundAsync();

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
            // فحص صامت في الخلفية (يستخدم عند الإقلاع)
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
                //string lastCheck = DateTime.Now.ToString("hh:mm tt");
                string lastCheck = DateTime.Now.ToLocalTime().ToString("dd MMM, hh:mm tt");

                // --- الحالة 1: جاري الفحص (Checking) ---
                if (snap.IconState == IconSyncStatus.Checking)
                {
                    _btn.Enabled = false;
                    _btn.Label = "🔄 Icons map";
                    _btn.ScreenTip = "Synchronizing Icons";
                    _btn.SuperTip = "Checking GitHub for new icon assets...\n\nPlease wait.";
                    return;
                }

                // --- الحالة 2: جاري التحميل (Syncing) ---
                if (snap.IconState == IconSyncStatus.Syncing)
                {
                    _btn.Enabled = false;
                    int total = snap.IconsTotal;
                    int done = snap.IconsDownloaded;
                    int percent = total > 0 ? (done * 100) / total : 0;

                    _btn.Label = $"⏳ Syncing ({percent}%)";
                    _btn.ScreenTip = "Downloading Assets";
                    _btn.SuperTip = $"Progress: {done} of {total} files downloaded.\n" +
                                   $"--------------------------------------------------\n" +
                                   $"[{BuildProgressBar(percent)}] {percent}%\n" +
                                   $"Status: Streaming icons directly to LocalStorage.";
                    return;
                }
                if (!snap.IsOnline)
                {
                    _btn.Enabled = true; // نتركه مفعلاً ليعمل كـ "Retry"
                    _btn.Label = "📡 Offline";
                    _btn.ScreenTip = "Network Connection Required";
                    _btn.SuperTip = "The icon repository is currently unreachable because your system is offline.\n\n" +
                                   "--------------------------------------------------\n" +
                                   "• Please check your Wi-Fi or Ethernet connection.\n" +
                                   "• Click this button to manually re-scan for connectivity.\n\n" +
                                   $"🕒 Last Verified: {lastCheck}";
                    return;
                }
                    // --- الحالة 3: خطأ (Error) ---
                    if (snap.IconState == IconSyncStatus.Error)
                {
                    _btn.Label = "⚠️ Icons Error";
                    _btn.ScreenTip = "Sync Interrupted";
                    _btn.SuperTip = "An error occurred during the last icon synchronization.\n\n" +
                                   "Common causes:\n" +
                                   "• Firewall blocking raw.githubusercontent.com\n" +
                                   "• Storage access permission denied\n\n" +
                                   "Click to retry manual synchronization.";
                    return;
                }

                // --- الحالة 4: نجاح المزامنة (Success) ---
                if (snap.IconState == IconSyncStatus.Succeeded)
                {
                    _btn.Label = "📌 Icons Updated";
                    _btn.ScreenTip = "Sync Completed Successfully";
                    _btn.SuperTip = $"New icons have been downloaded v.{snap.IconVersion}.\n" +
                                   $"--------------------------------------------------\n" +
                                   $"🚀 RESTART REQUIRED\n" +
                                   $"Please restart Excel to apply the new icons to the Ribbon controls.\n\n" +
                                   $"🕒 Finished at: {lastCheck}";
                    return;
                }

                // --- الحالة 5: الوضع الطبيعي (Idle / Up to Date) --- ImageMso
                _btn.Label = "📦 Icon Library";
                _btn.ScreenTip = $"Icons Metadata: v.{snap.IconVersion}";
                _btn.SuperTip = $"All icons are synchronized and cached locally.\n" +
                               $"--------------------------------------------------\n" +
                               $"SYSTEM INTEGRITY:\n" +
                               $"   •   Buttons Linked: {snap.IconsFound}\n" +
                               $"   •   Buttons Missing: {snap.IconsMissing}\n" +
                               $"   •   Extra Icons: {snap.IconsOrphan}\n" +
                               $"--------------------------------------------------\n" +
                               $"🕒 Last verified: {lastCheck}";
            }
            catch { _btn.Label = "Icons"; }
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