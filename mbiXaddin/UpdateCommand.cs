using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.UI;
using mbiXaddin.Infrastructure.Update;
using Microsoft.Office.Tools.Ribbon;
using System;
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

            // الاشتراك في تغييرات الحالة لتحديث الزر تلقائياً
            _state.Changed += OnStateChanged;

            // التحديث الأولي لشكل الزر
            RefreshUi(_state.Snapshot);
        }

        public async Task ExecuteAsync()
        {
            if (!await _gate.WaitAsync(0)) return;
            try
            {
                var snap = _state.Snapshot;
                // إذا وجدنا رابط تحميل في الـ Extra، فهذا يعني أننا في حالة "تثبيت"
                string downloadUrl = snap.Extra.ContainsKey("Update.Url") ? snap.Extra["Update.Url"] : null;

                if (!string.IsNullOrEmpty(downloadUrl))
                {
                    await RunInstallationSequence(downloadUrl);
                }
                else
                {
                    await RunCheckSequence(isSilent: false);
                }
            }
            finally { _gate.Release(); }
        }

        public async Task CheckSilentAsync() => await RunCheckSequence(isSilent: true);

        private async Task RunCheckSequence(bool isSilent)
        {
            // 1. إعلام النظام أن هذا إجراء يدوي من المستخدم (لإلغاء وضع الصمت)
            using (_state.BeginUserAction())
            {
                // 2. فتح نطاق (Scope) في شريط الحالة ليظهر فوراً للمستخدم
                using (var scope = _statusBar.BeginScope("Updater"))
                {
                    if (!isSilent) scope.Update("Contacting server...");

                    var result = await _updateService.CheckForUpdatesAsync();

                    string timestamp = DateTime.Now.ToString("hh:mm:tt");

                    // تخزين النتائج في الـ State (لتحديث الزر تلقائياً)
                    _state.SetExtra("Update.Available", result.IsUpdateAvailable ? "True" : "False");
                    _state.SetExtra("Update.Error", result.ErrorMessage ?? "");
                    _state.SetExtra("Update.Version", result.NewVersion ?? "");
                    _state.SetExtra("Update.Url", result.DownloadUrl ?? "");
                    _state.SetExtra("Update.Notes", result.ReleaseNotes ?? "");
                    _state.SetExtra("Update.LastCheck", timestamp);

                    if (result.IsUpdateAvailable)
                    {
                        // إذا وجد تحديث، ننهي الـ Scope برسالة نجاح
                        scope.Complete("Update Found!");

                        if (!isSilent)
                        {
                            var msg = $"Version {result.NewVersion} is available.\n\nNotes: {result.ReleaseNotes}\n\nInstall now?";
                            if (MessageBox.Show(msg, "Update Found", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                            {
                                await RunInstallationSequence(result.DownloadUrl);
                            }
                        }
                    }
                    else
                    {
                        // إذا لم يوجد تحديث
                        if (!isSilent)
                        {
                            scope.Complete("System is up to date.");
                            if (string.IsNullOrEmpty(result.ErrorMessage))
                                MessageBox.Show("You are using the latest version.", "Up to Date");
                            else
                                MessageBox.Show($"Check failed: {result.ErrorMessage}");
                        }
                    }
                }
            }
        }

        private async Task RunInstallationSequence(string url)
        {
            using (var scope = _statusBar.BeginScope("Installer"))
            {
                try
                {
                    _state.SetExtra("Update.Step", "Installing...");
                    await _updateService.ExecuteFullInstallAsync(url, scope);
                    _state.SetExtra("Update.Step", "Restart Excel");
                }
                catch (Exception ex)
                {
                    _logger?.LogError("Installation failed", ex);
                    _state.SetExtra("Update.Step", "Retry Install");
                    MessageBox.Show("Installation failed: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void OnStateChanged(AddinSnapshot snap)
        {
            // ضمان تحديث واجهة المستخدم من خلال خيط الـ UI
            _uiContext.Post(s => RefreshUi((AddinSnapshot)s), snap);
        }

        private void RefreshUi(AddinSnapshot snap)
        {
            try
            {
                bool isBusy = snap.IsBusy;
                _btn.Enabled = !isBusy;

                // 1. جلب البيانات من الـ State
                bool hasUpdate = snap.Extra.ContainsKey("Update.Available") && snap.Extra["Update.Available"] == "True";
                string newVer = snap.Extra.ContainsKey("Update.Version") ? snap.Extra["Update.Version"] : "";
                string lastCheck = snap.Extra.ContainsKey("Update.LastCheck") ? snap.Extra["Update.LastCheck"] : "Never";
                string currentStep = snap.Extra.ContainsKey("Update.Step") ? snap.Extra["Update.Step"] : "";
                string error = snap.Extra.ContainsKey("Update.Error") ? snap.Extra["Update.Error"] : "";

                // 2. منطق تحديد النصوص بناءً على "هرم الأولويات"

                // --- أ. حالة النظام مشغول (Checking / Installing) ---
                if (isBusy)
                {
                    _btn.Label = string.IsNullOrEmpty(currentStep) ? "Checking..." : currentStep;
                    _btn.ScreenTip = "Please wait...";
                    return;
                }

                // --- ب. حالة انقطاع الإنترنت (Offline) ---
                if (!snap.IsOnline)
                {
                    _btn.Label = $"Ver: {Identity.Version} (Offline)";
                    _btn.ScreenTip = "Network Connection Required";
                    _btn.SuperTip = $"Cannot reach update server.{Environment.NewLine}" +
                                   $"Status: Offline ❌{Environment.NewLine}{Environment.NewLine}" +
                                   $"Please check your internet connection and click to retry.{Environment.NewLine}{Environment.NewLine}" +
                                   $"🕒 Last Check: {lastCheck}";
                    return;
                }

                // --- ج. حالة فشل التحقق (Server Error / Parsing Error) ---
                if (!string.IsNullOrEmpty(error))
                {
                    _btn.Label = $"Ver: {Identity.Version} (Retry)";
                    _btn.ScreenTip = "Update Check Failed";
                    _btn.SuperTip = $"An error occurred while contacting the server.{Environment.NewLine}" +
                                   $"Details: {error}{Environment.NewLine}{Environment.NewLine}" +
                                   $"Click to try again manually.{Environment.NewLine}{Environment.NewLine}" +
                                   $"🕒 Last Attempt: {lastCheck}";
                    return;
                }

                // --- د. حالة وجود تحديث متاح ---
                if (hasUpdate)
                {
                    _btn.Label = $"New Ver: {newVer} (Update!)";
                    _btn.ScreenTip = "Update Available";
                    _btn.SuperTip = $"A newer version ({newVer}) is available.{Environment.NewLine}" +
                                   $"Current Version: {Identity.Version}{Environment.NewLine}{Environment.NewLine}" +
                                   $"--- Release Notes ---{Environment.NewLine}{snap.Extra["Update.Notes"]}{Environment.NewLine}{Environment.NewLine}" +
                                   $">>> Click to Install <<<{Environment.NewLine}{Environment.NewLine}" +
                                   $"🕒 Last Check: {lastCheck}";
                }
                // --- هـ. الحالة الطبيعية (النظام محدث) ---
                else
                {
                    _btn.Label = $"Ver: {Identity.Version} (OK)";
                    _btn.ScreenTip = "System Up to Date";
                    _btn.SuperTip = $"You are using the latest version.{Environment.NewLine}" +
                                   $"Current Version: {Identity.Version}{Environment.NewLine}" +
                                   "No updates found on server." +
                                   $"{Environment.NewLine}{Environment.NewLine}🕒 Last Check: {lastCheck}";
                }
            }
            catch { }
        }

        public void Dispose()
        {
            _state.Changed -= OnStateChanged;
            _gate.Dispose();
        }
    }
}