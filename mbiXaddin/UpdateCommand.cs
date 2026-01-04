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

            // الاشتراك في أحداث تغيير الحالة لضمان استجابة الواجهة فوراً
            _state.Changed += OnStateChanged;

            // التحديث الأولي للزر عند التحميل
            RefreshUi(_state.Snapshot);
        }

        public async Task ExecuteAsync()
        {
            // منع الضغط المزدوج
            if (!await _gate.WaitAsync(0)) return;

            try
            {
                var snap = _state.Snapshot;

                // إذا كان هناك تحديث متاح مسبقاً، ننتقل فوراً للتثبيت
                if (snap.UpdateState == UpdateStatus.UpdateAvailable && !string.IsNullOrEmpty(snap.DownloadUrl))
                {
                    await RunInstallationSequence(snap.DownloadUrl);
                }
                else
                {
                    // في أي حالة أخرى (OK, Error, Offline)، نقوم بعملية فحص يدوية قسرية
                    await RunCheckSequence(isSilent: false);
                }
            }
            finally { _gate.Release(); }
        }

        public async Task CheckSilentAsync() => await RunCheckSequence(isSilent: true);

        private async Task RunCheckSequence(bool isSilent)
        {
            // استخدام UserAction لإظهار التفاصيل في شريط الحالة إذا لم يكن صامتاً
            using (!isSilent ? _state.BeginUserAction() : null)
            {
                using (var scope = _statusBar.BeginScope("Updater"))
                {
                    try
                    {
                        if (!isSilent) scope.Update("Network", "Searching for updates...");

                        // استدعاء الخدمة (التي تقوم بتحديث الـ State داخلياً)
                        await _updateService.CheckForUpdatesAsync();

                        var result = _state.Snapshot;

                        if (result.UpdateState == UpdateStatus.UpdateAvailable)
                        {
                            scope.Complete("New version found!");
                            if (!isSilent)
                            {
                                var msg = $"Version {result.NewVersion} is available.\n\nNotes: {result.UpdateNotes}\n\nWould you like to install it now?";
                                if (MessageBox.Show(msg, "Software Update", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                                {
                                    await RunInstallationSequence(result.DownloadUrl);
                                }
                            }
                        }
                        else if (result.UpdateState == UpdateStatus.Error)
                        {
                            scope.Complete("Update check failed.");
                        }
                        else
                        {
                            scope.Complete("System is up to date.");
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger?.LogError("Manual update check crashed", ex, TraceSource);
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
                    // تنفيذ التثبيت (الخدمة ستتولى تحديث الـ StatusBar والـ State)
                    await _updateService.ExecuteFullInstallAsync(url, scope);
                }
                catch (Exception ex)
                {
                    _logger?.LogError("Installation pipeline failed", ex, TraceSource);
                    MessageBox.Show("Installation failed: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void OnStateChanged(AddinSnapshot snap)
        {
            // ضمان التنفيذ على خيط الواجهة لتجنب الـ COM Exceptions في الريبون
            if (_uiContext != null)
                _uiContext.Post(s => RefreshUi((AddinSnapshot)s), snap);
            else
                RefreshUi(snap);
        }

        private void RefreshUi(AddinSnapshot snap)
        {
            try
            {
                // 1. التعطيل (Disable) إذا كان النظام مشغولاً (Checking, Installing, Connectivity Checking)
                _btn.Enabled = !snap.IsBusy;

                // 2. تحديد الـ Label (الأسماء المختصرة فقط كما طلبت)
                _btn.Label = DetermineLabel(snap);

                // 3. بناء الـ SuperTip العظيم (لغة الحوار المفصلة)
                _btn.SuperTip = BuildDetailedSuperTip(snap);

                _btn.ScreenTip = "MBI Software Update Center";
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Ribbon Update Error: " + ex.Message);
            }
        }

        private string DetermineLabel(AddinSnapshot snap)
        {
            // الأولوية 1: حالة الانشغال (Label ثابت)
            if (snap.UpdateState == UpdateStatus.Checking) return "Checking...";
            if (snap.UpdateState == UpdateStatus.Installing) return "Updating...";

            // الأولوية 2: حالة الخطأ
            if (snap.UpdateState == UpdateStatus.Error) return "Error";

            // الأولوية 3: حالة عدم الاتصال
            if (!snap.IsOnline) return $"Ver: {Identity.Version} (Offline)";

            // الأولوية 4: حالة وجود تحديث متاح
            if (snap.UpdateState == UpdateStatus.UpdateAvailable) return $"Update ({snap.NewVersion})";

            // الأولوية 5: الحالة الطبيعية
            return $"Ver: {Identity.Version} (OK)";
        }

        private string BuildDetailedSuperTip(AddinSnapshot snap)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"{Identity.ToolName} - Version Management");
            sb.AppendLine("--------------------------------------------------");
            sb.AppendLine($"Installed: v{Identity.Version}");

            string lastCheck = snap.LastUpdateCheck == DateTime.MinValue
                ? "Never"
                : snap.LastUpdateCheck.ToLocalTime().ToString("dd MMM, hh:mm tt");
            sb.AppendLine($"Last Check: {lastCheck}");
            sb.AppendLine();

            switch (snap.UpdateState)
            {
                case UpdateStatus.Checking:
                    sb.AppendLine("🔎 STATUS: Searching for updates...");
                    sb.AppendLine("Connecting to secure server to verify version metadata.");
                    break;

                case UpdateStatus.Installing:
                    sb.AppendLine("🚀 STATUS: Installation in progress...");
                    sb.AppendLine("Please wait while we prepare the new version.");
                    sb.AppendLine("Details are visible in the Excel status bar below.");
                    break;

                case UpdateStatus.UpdateAvailable:
                    sb.AppendLine("⭐ STATUS: New Version Available!");
                    sb.AppendLine($"New Release: v{snap.NewVersion}");
                    sb.AppendLine();
                    sb.AppendLine("Release Notes:");
                    sb.AppendLine(string.IsNullOrWhiteSpace(snap.UpdateNotes) ? "- General improvements." : snap.UpdateNotes);
                    sb.AppendLine();
                    sb.AppendLine(">>> CLICK TO DOWNLOAD AND INSTALL NOW <<<");
                    break;

                case UpdateStatus.Error:
                    sb.AppendLine("❌ STATUS: Update Check Failed");
                    sb.AppendLine($"Message: {snap.UpdateError ?? "Unknown error occurred."}");
                    sb.AppendLine();
                    sb.AppendLine("Click here to attempt a manual retry.");
                    break;

                default:
                    if (!snap.IsOnline)
                    {
                        sb.AppendLine("⚠️ STATUS: Offline");
                        sb.AppendLine("Unable to reach the update server. Please check your internet connection.");
                    }
                    else
                    {
                        sb.AppendLine("✅ STATUS: Up to Date");
                        sb.AppendLine("You are using the latest stable version of MBI Add-in.");
                        sb.AppendLine();
                        sb.AppendLine("Click to force a fresh check from the server.");
                    }
                    break;
            }

            return sb.ToString();
        }

        public void Dispose()
        {
            _state.Changed -= OnStateChanged;
            _gate.Dispose();
        }
    }
}