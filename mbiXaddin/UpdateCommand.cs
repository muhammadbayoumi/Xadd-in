using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.UI;
using mbiXaddin.Infrastructure.Update;
using Microsoft.Office.Tools.Ribbon;
using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace mbiXaddin.UI.Commands
{
    public interface IUpdateCommand : IDisposable
    {
        Task ExecuteAsync();
        Task CheckSilentAsync();
    }

    public sealed class UpdateCommand : IUpdateCommand
    {
        private const string TraceSource = "UpdateCommand";
        private readonly RibbonButton _btn;
        private readonly IUpdateService _updateService;
        private readonly INetworkMonitor _network; // تمت الإضافة للتحقق من الشبكة
        private readonly IAddinState _state;
        private readonly IStatusBarService _statusBar;
        private readonly ILoggerService _logger;

        private readonly SynchronizationContext _uiContext;
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);

        public UpdateCommand(
            RibbonButton button,
            IUpdateService updateService,
            INetworkMonitor network, // حقن خدمة الشبكة
            IAddinState state,
            IStatusBarService statusBar,
            ILoggerService logger)
        {
            _btn = button ?? throw new ArgumentNullException(nameof(button));
            _updateService = updateService;
            _network = network;
            _state = state;
            _statusBar = statusBar;
            _logger = logger;

            _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();

            // الاشتراك في أحداث تغيير الحالة لضمان استجابة الزر فوراً لأي تحديث خلفي
            _state.Changed += OnStateChanged;

            // التحديث الأولي لواجهة الزر
            RefreshUi(_state.Snapshot);
        }

        public async Task ExecuteAsync()
        {
            // تعيين حالة البدء لتعطيل الزر فوراً (Instant Feedback)
            _state.SetUpdateStatus(UpdateStatus.Checking);

            // 1. منع النقرات المتعددة
            if (!await _gate.WaitAsync(0)) return;

            try
            {
                // 2. فحص الشبكة العمیق (مثل زر الاشتراك تماماً)
                using (var scope = _statusBar.BeginScope("Network"))
                {
                    scope.Update("Connectivity", "Validating update server access...");
                    await _network.RequestProbeAsync(userInvoked: true).ConfigureAwait(false);
                }

                var snap = _state.Snapshot;

                // 3. التحقق من النتيجة
                if (!snap.IsOnline)
                {
                    _state.SetUpdateStatus(UpdateStatus.Idle); // إعادة الزر لحالته
                    MessageBox.Show(
                        "Unable to reach the update server. Please verify your internet connection and try again.",
                        "Network Error",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    return;
                }

                // 4. اتخاذ القرار بناءً على الحالة الحالية
                if (snap.UpdateState == UpdateStatus.UpdateAvailable && !string.IsNullOrEmpty(snap.DownloadUrl))
                {
                    await RunInstallationSequence(snap.DownloadUrl);
                }
                else
                {
                    // فحص يدوي قسري
                    await RunCheckSequence(isSilent: false);
                }
            }
            catch (Exception ex)
            {
                _logger?.LogError("Manual update execution failed", ex, TraceSource);
                _state.SetUpdateStatus(UpdateStatus.Error);
            }
            finally { _gate.Release(); }
        }

        public async Task CheckSilentAsync() => await RunCheckSequence(isSilent: true);

        private async Task RunCheckSequence(bool isSilent)
        {
            if (!isSilent) _state.SetUpdateStatus(UpdateStatus.Checking);

            using (isSilent ? null : _state.BeginUserAction())
            {
                using (var scope = _statusBar.BeginScope("Updater"))
                {
                    try
                    {
                        if (!isSilent) scope?.Update("Downloader", "Fetching version metadata...");

                        // استدعاء الخدمة (التي تستخدم Cache Buster داخلياً الآن)
                        var result = await _updateService.CheckForUpdatesAsync();

                        if (result.IsUpdateAvailable)
                        {
                            scope?.Complete("New version found!");
                            if (!isSilent)
                            {
                                var msg = $"A new version ({result.NewVersion}) is available.\n\n" +
                                          $"Release Notes:\n{result.ReleaseNotes}\n\n" +
                                          $"Would you like to install it now?";

                                if (MessageBox.Show(msg, "Update Found", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                                {
                                    await RunInstallationSequence(result.DownloadUrl);
                                }
                            }
                        }
                        else if (!string.IsNullOrEmpty(result.ErrorMessage))
                        {
                            if (!isSilent) MessageBox.Show($"Update check failed: {result.ErrorMessage}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                        else
                        {
                            if (!isSilent)
                            {
                                scope?.Complete("System up to date.");
                                MessageBox.Show("You are currently using the latest version of MBI Add-in.", "No Updates Needed");
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger?.LogError("Update pipeline crashed", ex, TraceSource);
                    }
                }
            }
        }

        private async Task RunInstallationSequence(string url)
        {
            _state.SetUpdateStatus(UpdateStatus.Installing);

            using (_state.BeginUserAction())
            using (var scope = _statusBar.BeginScope("Installer"))
            {
                try
                {
                    await _updateService.ExecuteFullInstallAsync(url, scope);

                    // إظهار رسالة النجاح النهائية للمستخدم
                    MessageBox.Show(
                        "The update has been downloaded and the installer is running.\n\n" +
                        "IMPORTANT:\n" +
                        "1. Follow the installation wizard steps.\n" +
                        "2. You MUST restart Excel for changes to take effect.",
                        "Installation Started",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    _logger?.LogError("Installation failed", ex, TraceSource);
                    MessageBox.Show($"Installation failed: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void OnStateChanged(AddinSnapshot snap)
        {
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
                // الزر يتعطل فقط في حالات الانشغال المباشرة بالتحديث أو فحص الشبكة
                _btn.Enabled = !snap.IsUpdateBusy && !snap.IsBusy;

                string lastCheckStr = snap.LastUpdateCheck > DateTime.MinValue
                    ? snap.LastUpdateCheck.ToLocalTime().ToString("dd MMM, hh:mm tt")
                    : "Never";

                // 1. حالة الانشغال (Checking / Installing)
                if (snap.IsUpdateBusy)
                {
                    _btn.Label = (snap.UpdateState == UpdateStatus.Installing) ? "⏳ Updating..." : "🔄 Checking...";
                    _btn.ScreenTip = (snap.UpdateState == UpdateStatus.Installing) ? "Downloading update package" : "Synchronizing with server";
                    _btn.SuperTip = "Please wait while the system processes your request.\n\nCheck the Excel status bar for detailed progress.";
                    return;
                }

                // 2. حالة طلب إعادة التشغيل (Restart Required)
                if (snap.UpdateState == UpdateStatus.RestartRequired)
                {
                    _btn.Label = "✅ Restart Excel";
                    _btn.ScreenTip = "Update Ready for Activation";
                    _btn.SuperTip = "🚀 INSTALLATION IN PROGRESS\n" +
                                   "The installer has been launched successfully.\n\n" +
                                   "--------------------------------------------------\n" +
                                   "Required Actions:\n" +
                                   "1. Complete the installation wizard windows.\n" +
                                   "2. Save your work and CLOSE Excel entirely.\n" +
                                   "3. Re-open Excel to use the new version.\n" +
                                   "--------------------------------------------------\n\n" +
                                   "Click again to re-launch the installer if it was closed.";
                    return;
                }

                // 3. حالة انقطاع الإنترنت (Offline 🛰️)
                if (!snap.IsOnline)
                {
                    _btn.Label = $"Ver: {Identity.Version} (Offline)";
                    _btn.ScreenTip = "Network Connection Required";
                    _btn.SuperTip = "The update server is currently unreachable.\n\n" +
                                   "Reasons:\n" +
                                   "• Internet connection lost ❌\n" +
                                   "• Request blocked by Firewall\n\n" +
                                   "Please reconnect and click to retry manually.\n\n" +
                                   $"🕒 Last Check: {lastCheckStr}";
                    return;
                }

                // 4. حالة وجود خطأ (Error ⚠️)
                if (snap.UpdateState == UpdateStatus.Error)
                {
                    _btn.Label = "⚠️ Update Error";
                    _btn.ScreenTip = "Check Cycle Interrupted";
                    _btn.SuperTip = $"An error occurred: {snap.UpdateError ?? "Unknown error"}\n\n" +
                                   "Click to attempt a fresh manual synchronization.\n\n" +
                                   $"🕒 Last Attempt: {lastCheckStr}";
                    return;
                }

                // 5. حالة وجود تحديث متاح (Sparkles ✨)
                if (snap.UpdateState == UpdateStatus.UpdateAvailable)
                {
                    _btn.Label = $"✨ Update ({snap.NewVersion})";
                    _btn.ScreenTip = "New Version Available!";
                    _btn.SuperTip = $"🚀 Version {snap.NewVersion} is ready.\n" +
                                   $"-----------------------------------\n" +
                                   $"Highlights:\n{snap.UpdateNotes}\n" +
                                   $"-----------------------------------\n\n" +
                                   $">>> Click to start installation <<<\n\n" +
                                   $"🕒 Checked at: {lastCheckStr}";
                    return;
                }

                // 6. الحالة المثالية (OK ✅)
                _btn.Label = $"✅ Ver: {Identity.Version}";
                _btn.ScreenTip = "Add-in Up to Date";
                _btn.SuperTip = "You are using the latest stable version.\n\n" +
                               $"Current: v{Identity.Version}\n" +
                               "Status: Fully synchronized ✅\n\n" +
                               $"🕒 Last Check: {lastCheckStr}";
            }
            catch { _btn.Label = "Update"; }
        }

        public void Dispose()
        {
            _state.Changed -= OnStateChanged;
            _gate.Dispose();
        }
    }
}