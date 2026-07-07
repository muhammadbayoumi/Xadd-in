using mbiXaddin.Core;
using mbiXaddin.Core.UI;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.UI;
using mbiXaddin.Infrastructure.Update;
using Microsoft.Office.Tools.Ribbon;
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Excel = Microsoft.Office.Interop.Excel;
using mbiXaddin.Infrastructure.Icon;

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
        private readonly INetworkMonitor _network;
        private readonly IAddinState _state;
        private readonly IStatusBarService _statusBar;
        private readonly ILoggerService _logger;
        private readonly Excel.Application _excelApp;
        private readonly IIconService _iconService;

        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);

        // Single COM adapter for this button — shared icon-assignment path (7-A).
        private readonly RibbonButtonApplier _applier;

        public UpdateCommand(
            RibbonButton button,
            IUpdateService updateService,
            INetworkMonitor network,
            IAddinState state,
            IStatusBarService statusBar,
            ILoggerService logger,
            Excel.Application excelApp,
            IIconService iconService)
        {
            _btn = button ?? throw new ArgumentNullException(nameof(button));
            _updateService = updateService;
            _network = network;
            _state = state;
            _statusBar = statusBar;
            _logger = logger;
            _excelApp = excelApp;
            _iconService = iconService;

            _applier = new RibbonButtonApplier(_btn, _btn.Name, _iconService, _logger);

            _state.Changed += OnStateChanged;
            RefreshUi(_state.Snapshot);
        }

        public async Task ExecuteAsync()
        {
            var snap = _state.Snapshot;

            // 1. الأولوية: إعادة التشغيل
            if (snap.UpdateState == UpdateStatus.RestartRequired)
            {
                await HandleExcelRestart();
                return;
            }

            // 2. حماية من النقرات المتعددة
            if (!await _gate.WaitAsync(0)) return;

            try // [تعديل] تغليف العملية بالكامل بـ try لضمان الـ finally
            {
                _state.SetUpdateStatus(UpdateStatus.Checking);

                using (var scope = _statusBar.BeginScope("Network"))
                {
                    scope.Update("Connectivity", "Validating server access...");
                    await _network.RequestProbeAsync(userInvoked: true).ConfigureAwait(false);
                }

                // [تحسين] التحقق من الإنترنت مع الحفاظ على حالة التحديث إذا كانت موجودة
                if (!_state.Snapshot.IsOnline)
                {
                    // 1. إظهار الرسالة فوراً للمستخدم لأن الطلب يدوي
                    DialogHelper.ShowWarning("Internet connection is required to check for updates.", "Connection Offline");

                    // 2. إعادة الزر لحالته السابقة فوراً
                    var fallback = string.IsNullOrEmpty(_state.Snapshot.NewVersion)
                                   ? UpdateStatus.Idle
                                   : UpdateStatus.UpdateAvailable;
                    _state.SetUpdateStatus(fallback);
                    return;
                }

                // المنطق الذكي: التثبيت المباشر أو الفحص
                bool updateAlreadyFound = (snap.UpdateState == UpdateStatus.UpdateAvailable);
                await RunCheckSequence(isSilent: false, bypassConfirm: updateAlreadyFound);
            }
            catch (Exception ex)
            {
                _logger?.LogError("Update execution failed", ex, TraceSource);
                _state.SetUpdateStatus(UpdateStatus.Error);
            }
            finally // [تعديل جوهري] ضمان فك القفل وتنظيف الحالة
            {
                if (_state.Snapshot.UpdateState == UpdateStatus.Checking)
                {
                    // استعادة الحالة بذكاء: إذا كان هناك نسخة مكتشفة نتركها ظاهرة، وإلا نعود للوضع العادي
                    var fallback = string.IsNullOrEmpty(_state.Snapshot.NewVersion)
                                   ? UpdateStatus.Idle
                                   : UpdateStatus.UpdateAvailable;
                    _state.SetUpdateStatus(fallback);
                }
                _gate.Release(); // فك القفل دائماً
            }
        }

        public async Task CheckSilentAsync() => await RunCheckSequence(isSilent: true, bypassConfirm: false);

        private async Task RunCheckSequence(bool isSilent, bool bypassConfirm)
        {
            // 1. تعيين الحالة للفحص إذا لم يكن صامتاً
            if (!isSilent) _state.SetUpdateStatus(UpdateStatus.Checking);

            using (isSilent ? null : _state.BeginUserAction())
            using (var scope = _statusBar.BeginScope("Updater"))
            {
                try
                {
                    if (!isSilent) scope?.Update("Downloader", "Checking for latest version...");

                    var result = await _updateService.CheckForUpdatesAsync();

                    if (result.IsUpdateAvailable)
                    {
                        // إذا كان الفحص صامتاً (عند الإقلاع)، نتوقف هنا ليظهر الزر "✨ Update" فقط
                        if (isSilent) return;

                        scope?.Complete("Update found!");

                        // المنطق الذكي: التثبيت الفوري أو طلب الإذن
                        if (bypassConfirm)
                        {
                            await RunInstallationSequence(result);
                        }
                        else
                        {
                            // إعداد بيانات الرسالة بناءً على نوع التحديث
                            string title = result.IsRequired ? "🚀 Critical Update Required" : "Update Available";
                            string body = $"A new version ({result.NewVersion}) is available.\n\n" +
                                          $"What's New:\n{result.ReleaseNotes}\n\n" +
                                          (result.IsRequired
                                            ? "IMPORTANT: This update is mandatory for security and stability."
                                            : "Would you like to install it now?");

                            var buttons = result.IsRequired ? MessageBoxButtons.OKCancel : MessageBoxButtons.YesNo;
                            var icon = result.IsRequired ? MessageBoxIcon.Warning : MessageBoxIcon.Information;

                            // الحل الصحيح: استدعاء الرسالة مرة واحدة وتخزين النتيجة
                            DialogResult userChoice = DialogHelper.ShowMessage(body, title, icon, buttons);

                            if (userChoice == DialogResult.Yes || userChoice == DialogResult.OK)
                            {
                                await RunInstallationSequence(result);
                            }
                            else
                            {
                                // إذا رفض المستخدم التحديث، نعيد الزر لحالة Idle أو Available
                                _state.SetUpdateStatus(UpdateStatus.UpdateAvailable);
                            }
                        }
                    }
                    else if (!isSilent)
                    {
                        // هذه الرسالة تظهر فقط عند الضغط اليدوي وعدم وجود تحديث
                        scope?.Complete("System up to date.");
                        DialogHelper.ShowInfo("You are currently using the latest version of MBI Add-in.",
                            "No Updates Found");

                        // التأكد من عودة الزر لحالة Idle
                        _state.SetUpdateStatus(UpdateStatus.Idle);
                    }
                }
                catch (Exception ex)
                {
                    _logger?.LogError("Manual update sequence failed", ex, TraceSource);
                    // في حالة الخطأ، نعيد الزر للعمل بدلاً من بقائه Disable
                    _state.SetUpdateStatus(UpdateStatus.Error);
                }
            }
        }

        private async Task RunInstallationSequence(UpdateCheckResult result)
        {
            _state.SetUpdateStatus(UpdateStatus.Installing);

            using (_state.BeginUserAction())
            using (var scope = _statusBar.BeginScope("Installer"))
            {
                try
                {
                    await _updateService.ExecuteFullInstallAsync(result, scope);
                    SilentUpdateTracker.Reset();
                    // لا توجد MessageBox هنا (تظهر حالة التثبيت في شريط الحالة فقط)
                }
                catch (Exception ex)
                {
                    _logger?.LogError("Installation failed", ex, TraceSource);
                    _state.SetUpdateError(ex.Message);
                }
            }
        }

        private async Task HandleExcelRestart()
        {
            try
            {
                _logger?.LogInfo("Initiating Full Excel Relaunch Sequence...", TraceSource);
                _statusBar.SetMessage("System", "Saving workbooks and forcing restart...");

                // 1. الدبلوماسية: محاولة حفظ كافة الملفات التي لها مسار معروف
                foreach (Excel.Workbook wb in _excelApp.Workbooks)
                {
                    try
                    {
                        // إذا كان الملف معدلاً وله مسار (ليس Book1)، نقوم بحفظه
                        if (!wb.Saved && !wb.ReadOnly && !string.IsNullOrEmpty(wb.Path))
                        {
                            _logger?.LogDebug($"Auto-saving workbook: {wb.Name}", TraceSource);
                            wb.Save();
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger?.LogWarning($"Could not auto-save {wb.Name}: {ex.Message}");
                    }
                }

                // 2. التحقق من وجود ملفات "Book1" (ملفات جديدة لم تحفظ أبداً)
                bool hasUnsavedNewFiles = false;
                foreach (Excel.Workbook wb in _excelApp.Workbooks)
                {
                    if (string.IsNullOrEmpty(wb.Path) && !wb.Saved)
                    {
                        hasUnsavedNewFiles = true;
                        break;
                    }
                }

                if (hasUnsavedNewFiles)
                {
                    var result = DialogHelper.ShowConfirm(
                        "You have new unsaved workbooks that will be lost if you continue.\n\n" +
                        "Would you like to save them before restarting?",
                        "Unsaved Work Detected",
                        MessageBoxButtons.YesNo);

                    if (result == DialogResult.Yes) return; // توقف للسماح للمستخدم بالحفظ
                }

                // 3. التحضير لعملية الإطلاق الجديد
                string excelPath = Process.GetCurrentProcess().MainModule.FileName;

                // نستخدم ShellExecute لضمان أن العملية الجديدة مستقلة تماماً
                var startInfo = new ProcessStartInfo(excelPath)
                {
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Normal
                };

                // 4. الحزم: إغلاق كافة عمليات إكسيل لضمان استبدال ملفات الـ DLL
                // ملاحظة: ClickOnce و VSTO يحتاجان إغلاق كافة الحالات لفك القفل عن الملفات
                _logger?.LogInfo("Killing all Excel processes for a clean update.", TraceSource);

                var currentProcessId = Process.GetCurrentProcess().Id;
                var allExcelProcesses = Process.GetProcessesByName("EXCEL");

                // إطلاق نسخة جديدة من إكسيل قبل إغلاق الحالي
                Process.Start(startInfo);

                // إغلاق كافة العمليات الأخرى فوراً
                foreach (var proc in allExcelProcesses)
                {
                    try
                    {
                        // نحاول الإغلاق بهدوء أولاً
                        proc.CloseMainWindow();

                        // إذا لم يستجب في غضون ثانيتين، نقتله بالقوة
                        if (!proc.WaitForExit(2000))
                        {
                            proc.Kill();
                        }
                    }
                    catch { /* تجاهل الأخطاء إذا كانت العملية قد أغلقت بالفعل */ }
                }

                // أخيراً، قتل العملية الحالية لضمان الخروج التام
                Process.GetCurrentProcess().Kill();
            }
            catch (Exception ex)
            {
                _logger?.LogError("Critical error during restart sequence", ex, TraceSource);
                DialogHelper.ShowError(
                    "Automatic restart could not be completed.\n\n" +
                    "Please save your work and restart Excel manually to apply the update.",
                    "Restart Failed");
            }
        }

        private void OnStateChanged(AddinSnapshot snap)
        {
            // لا حاجة لـ Post — AddinState.Notify يضمن التنفيذ على UI Thread
            RefreshUi(snap);
        }


        private void RefreshUi(AddinSnapshot snap)
        {
            if (_btn == null) return;

            try
            {
                // Gate on the Update LANE only (2-A) — enables as soon as the update check finishes,
                // independent of the other boot lanes. Enabled is applied via the shared applier below.
                string lastCheck = snap.LastUpdateCheck > DateTime.MinValue
                    ? snap.LastUpdateCheck.ToLocalTime().ToString("dd MMM, hh:mm tt") : "Never";

                // Start from the current button text; each state branch overrides as needed.
                string newLabel = _btn.Label ?? "";
                string newScreenTip = _btn.ScreenTip ?? "";
                string newSuperTip = _btn.SuperTip ?? "";

                // 2. تحديد النصوص الجديدة وتعديل المتغيرات فقط (بدون return)
                // Gate the "synchronizing" label on the UPDATE LANE only (matches the 2-A Enabled gate),
                // NOT the global boot flag. Otherwise the label kept reading "Version / Synchronizing"
                // (like the Data button) until the WHOLE pipeline finished, making the button look tied to
                // license/data even though it was already clickable. Once Lane B is done it falls through
                // to the real-state labels. NOTE: label text is unchanged (it is an icon StateIcons key).
                if (!snap.IsUpdateReady || snap.UpdateState == UpdateStatus.Checking || snap.UpdateState == UpdateStatus.Installing)
                {
                    newLabel = (snap.UpdateState == UpdateStatus.Installing) ? "Updating..." : "Version";
                    newScreenTip = (snap.UpdateState == UpdateStatus.Installing) ? "Downloading update package" : "Synchronizing with server";
                    newSuperTip = "Please wait while the system processes your request.\n\nCheck the Excel status bar for detailed progress.";
                }
                else if (snap.UpdateState == UpdateStatus.RestartRequired)
                {
                    newLabel = "Restart Excel";
                    newScreenTip = "Update Ready for Activation";
                    newSuperTip = "🚀 INSTALLATION READY\n" +
                                   "The update has been downloaded and is ready to be activated.\n\n" +
                                   "Click this button to SAVE ALL workbooks and RELAUNCH Excel automatically.";
                }
                else if (!snap.IsOnline)
                {
                    newLabel = "Check for Updates";
                    newScreenTip = "Network Connection Required";
                    newSuperTip = $"The update server is currently unreachable.\n\n" +
                                   $"You are running v{Identity.Version}.\n\n" +
                                   "Please reconnect and click to retry manually.\n\n" +
                                   $"🕒 Last Checked: {lastCheck}";
                }
                else if (snap.UpdateState == UpdateStatus.Error)
                {
                    newLabel = "Update Error";
                    newScreenTip = "Sync Cycle Interrupted";
                    newSuperTip = $"An error occurred: {snap.UpdateError ?? "Unknown error"}\n\nClick to retry.\n\n" +
                                   $"🕒 Last Attempt: {lastCheck}";
                }
                else if (snap.UpdateState == UpdateStatus.UpdateAvailable)
                {
                    if (snap.IsUpdateRequired)
                    {
                        newLabel = "Critical Update";
                        newScreenTip = "Action Required: Critical Update";
                        newSuperTip = $"🚀 MANDATORY VERSION {snap.NewVersion} IS READY.\n" +
                                       $"{snap.UpdateNotes ?? "Security and stability fixes."}\n\n" +
                                       "This update contains critical security or stability fixes.\n\n" +
                                       "Please click to install immediately to ensure the Add-in continues to function correctly.\n\n" +
                                       $"🕒 Checked at: {lastCheck}";

                    }
                    else
                    {
                        newLabel = "Update Available"; // 💡 نص ثابت ليتعرف عليه الـ JSON
                        newScreenTip = $"New Version Available: v{snap.NewVersion}"; // وضعنا رقم الإصدار هنا
                        newSuperTip = $"🚀 Version {snap.NewVersion} is ready.\n" +
                                       $"{snap.UpdateNotes ?? "Improvements and bug fixes."}\n\n" +
                                       $"Click to start installation now.\n\n" +
                                       $"🕒 Checked at: {lastCheck}";
                    }

                }
                else
                {
                    // الحالة المثالية (Up to Date)
                    newLabel = "Up to Date";
                    newScreenTip = "Add-in Up to Date";
                    newSuperTip = "You are using the latest stable version.\n\n" +
                                   $"Current: v{Identity.Version}\n" +
                                   $"🕒 Last Checked: {lastCheck}";
                }

                // Apply through the shared applier: writes the properties and refreshes the icon on a
                // label change — same icon-assignment path as the License/Data buttons (7-A).
                _applier.Apply(new RibbonButtonView(newLabel, newScreenTip, snap.CanUseUpdates), newSuperTip);
            }
            catch (Exception ex)
            {
                _logger?.LogDebug($"UpdateCommand.RefreshUi failed: {ex.Message}", TraceSource);
                try { _btn.Label = "Update"; }
                catch (Exception labelEx)
                {
                    _logger?.LogDebug($"Update fallback label set failed: {labelEx.Message}", TraceSource);
                }
            }
        }
        public void Dispose()
        {
            _state.Changed -= OnStateChanged;
            _gate.Dispose();
        }
    }
}