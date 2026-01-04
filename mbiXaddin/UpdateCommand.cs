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
        private readonly IAddinState _state;
        private readonly IStatusBarService _statusBar;
        private readonly ILoggerService _logger;

        private readonly SynchronizationContext _uiContext;
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);

        public UpdateCommand(
            RibbonButton button,
            IUpdateService updateService,
            IAddinState state,
            IStatusBarService statusBar,
            ILoggerService logger)
        {
            _btn = button ?? throw new ArgumentNullException(nameof(button));
            _updateService = updateService;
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
            // 1. منع النقرات المتعددة
            if (!await _gate.WaitAsync(0)) return;

            try
            {
                var snap = _state.Snapshot;

                // 2. التحقق من حالة الاتصال (لغة تواصل قوية مع المستخدم)
                if (!snap.IsOnline)
                {
                    MessageBox.Show(
                        "Internet connection is required to check for updates.\n\nPlease verify your network settings and try again.",
                        "Connection Required",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    return;
                }

                // 3. اتخاذ القرار بناءً على حالة التحديث (UpdateAvailable تعني أنه اكتشف في الإقلاع)
                if (snap.UpdateState == UpdateStatus.UpdateAvailable && !string.IsNullOrEmpty(snap.DownloadUrl))
                {
                    await RunInstallationSequence(snap.DownloadUrl);
                }
                else
                {
                    // إعادة الفحص يدوياً للتأكد من وجود أي إصدار جديد (Manual Force)
                    await RunCheckSequence(isSilent: false);
                }
            }
            catch (Exception ex)
            {
                _logger?.LogError("Manual update execution failed", ex, TraceSource);
            }
            finally { _gate.Release(); }
        }

        public async Task CheckSilentAsync() => await RunCheckSequence(isSilent: true);

        private async Task RunCheckSequence(bool isSilent)
        {
            // إذا كان الفحص يدوياً، نعطي استجابة فورية للواجهة
            if (!isSilent) _state.SetUpdateStatus(UpdateStatus.Checking);

            using (isSilent ? null : _state.BeginUserAction())
            {
                using (var scope = _statusBar.BeginScope("Updater"))
                {
                    try
                    {
                        if (!isSilent) scope?.Update("Network", "Searching for newer versions...");

                        // استدعاء الخدمة (التي تقوم بتحديث الـ State داخلياً)
                        var result = await _updateService.CheckForUpdatesAsync();

                        if (result.IsUpdateAvailable)
                        {
                            scope?.Complete("New Version Found!");
                            if (!isSilent)
                            {
                                var msg = $"A new version ({result.NewVersion}) is available.\n\n" +
                                          $"What's New:\n{result.ReleaseNotes}\n\n" +
                                          $"Would you like to download and install it now?";

                                if (MessageBox.Show(msg, "Update Available", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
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
                                MessageBox.Show("You are currently using the most recent version of MBI Add-in.", "No Updates Found");
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger?.LogError("Update pipeline crashed", ex, TraceSource);
                        if (!isSilent) MessageBox.Show("An unexpected error occurred during the update process.", "System Error");
                    }
                }
            }
        }

        private async Task RunInstallationSequence(string url)
        {
            using (_state.BeginUserAction())
            using (var scope = _statusBar.BeginScope("Installer"))
            {
                try
                {
                    // التنفيذ (الخدمة ستتولى تحديث الـ State لحظياً إلى Installing)
                    await _updateService.ExecuteFullInstallAsync(url, scope);
                }
                catch (Exception ex)
                {
                    _logger?.LogError("Installation failed", ex, TraceSource);
                    MessageBox.Show($"Installation failed: {ex.Message}\n\nPlease contact support if this persists.",
                        "Installation Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
                // استخدام الخصائص المستقلة لضمان عدم تعطيل زر الرخصة
                // الزر يتعطل فقط إذا كان التحديث مشغولاً أو الشبكة قيد الفحص الأولي
                _btn.Enabled = !snap.IsUpdateBusy && !snap.IsBusy;

                string lastCheckStr = snap.LastUpdateCheck > DateTime.MinValue
                    ? snap.LastUpdateCheck.ToLocalTime().ToString("dd MMM, hh:mm tt")
                    : "Never";

                // --- أولاً: حالة الانشغال (Checking / Installing) ---
                if (snap.IsUpdateBusy)
                {
                    _btn.Label = (snap.UpdateState == UpdateStatus.Installing) ? "⏳ Updating..." : "🔄 Checking...";
                    _btn.ScreenTip = (snap.UpdateState == UpdateStatus.Installing) ? "Downloading & Preparing Assets" : "Contacting Update Server";
                    _btn.SuperTip = "Please wait while the system communicates with the update server.\n\nDetailed progress is shown in the Excel status bar below.";
                    return;
                }

                // --- ثانياً: حالة انقطاع الإنترنت (Satellite Icon 🛰️) ---
                if (!snap.IsOnline)
                {
                    _btn.Label = $"Ver: {Identity.Version} (Offline)";
                    _btn.ScreenTip = "Satellite Connection Lost";
                    _btn.SuperTip = "The update server is currently unreachable.\n\n" +
                                   "Possible Reasons:\n" +
                                   "• No internet connection ❌\n" +
                                   "• Firewall blocking the request\n" +
                                   "• Server maintenance\n\n" +
                                   "Please reconnect and click to retry manually.\n\n" +
                                   $"🕒 Last Attempt: {lastCheckStr}";
                    return;
                }

                // --- ثالثاً: حالة وجود خطأ تقني (Warning Icon ⚠️) ---
                if (snap.UpdateState == UpdateStatus.Error)
                {
                    _btn.Label = "⚠️ Update Error";
                    _btn.ScreenTip = "Server Handshake Failed";
                    _btn.SuperTip = $"An error occurred during the last synchronization.\n\n" +
                                   $"Details: {snap.UpdateError ?? "Sync Error"}\n\n" +
                                   "Click this button to try again manually.\n\n" +
                                   $"🕒 Attempted at: {lastCheckStr}";
                    return;
                }

                // --- رابعاً: حالة وجود تحديث متاح (Sparkles Icon ✨) ---
                if (snap.UpdateState == UpdateStatus.UpdateAvailable)
                {
                    _btn.Label = $"✨ Update ({snap.NewVersion})";
                    _btn.ScreenTip = "New Version Available!";
                    _btn.SuperTip = $"A newer version of MBI Add-in is ready for installation.\n\n" +
                                   $"🚀 Version: {snap.NewVersion}\n" +
                                   $"-----------------------------------\n" +
                                   $"What's New:\n{snap.UpdateNotes}\n" +
                                   $"-----------------------------------\n\n" +
                                   $">>> Click to start installation <<<\n\n" +
                                   $"🕒 Checked at: {lastCheckStr}";
                    return;
                }

                // --- خامساً: الحالة المثالية - النظام محدث (Check Icon ✅) ---
                _btn.Label = $"✅ Ver: {Identity.Version}";
                _btn.ScreenTip = "System Synchronized";
                _btn.SuperTip = "Your MBI Add-in is up to date.\n\n" +
                               $"Current Version: {Identity.Version}\n" +
                               "Status: All systems functional ✅\n\n" +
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