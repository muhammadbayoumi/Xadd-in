using mbiXaddin.Core;
using mbiXaddin.Core.UI;
using mbiXaddin.Infrastructure.Interop;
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
                    // 7A: no ConfigureAwait(false) — this is a UI-initiated flow that goes on to show
                    // dialogs (DialogHelper needs the Excel owner HWND) and drive UI state, so the
                    // continuation must stay on the UI thread. Heavy install work is pushed off the UI
                    // thread explicitly instead (see UpdateService.ExecuteFullInstallAsync, 14A).
                    await _network.RequestProbeAsync(userInvoked: true);
                }

                // [تحسين] التحقق من الإنترنت مع الحفاظ على حالة التحديث إذا كانت موجودة
                if (!_state.Snapshot.IsOnline)
                {
                    // 1. إظهار الرسالة فوراً للمستخدم لأن الطلب يدوي
                    DialogHelper.ShowWarning("Internet connection is required to check for updates.", "Connection Offline");

                    // 2. إعادة الزر لحالته السابقة فوراً
                    _state.SetUpdateStatus(ComputeFallbackStatus());
                    return;
                }

                // المنطق الذكي: التثبيت المباشر أو الفحص
                bool updateAlreadyFound = (snap.UpdateState == UpdateStatus.UpdateAvailable);
                await RunCheckSequence(bypassConfirm: updateAlreadyFound);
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
                    _state.SetUpdateStatus(ComputeFallbackStatus());
                }
                _gate.Release(); // فك القفل دائماً
            }
        }

        private async Task RunCheckSequence(bool bypassConfirm)
        {
            _state.SetUpdateStatus(UpdateStatus.Checking);

            using (_state.BeginUserAction())
            using (var scope = _statusBar.BeginScope("Updater"))
            {
                try
                {
                    scope?.Update("Downloader", "Checking for latest version...");

                    var result = await _updateService.CheckForUpdatesAsync();

                    if (result.IsUpdateAvailable)
                    {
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
                    else
                    {
                        // Manual check, no update returned. Do NOT reset the state here:
                        // CheckForUpdatesAsync already set the TRUTHFUL state — UpToDate on a genuine
                        // verified no-update, or Error on failure (FailResult). The old
                        // SetUpdateStatus(Idle) overrode UpToDate, so the button flashed "Up to Date"
                        // then reverted to "Check for Updates". Distinguish success from a failed check
                        // (FailResult sets ErrorMessage) so we never claim "latest version" on failure.
                        if (string.IsNullOrEmpty(result.ErrorMessage))
                        {
                            scope?.Complete("System up to date.");
                            DialogHelper.ShowInfo("You are currently using the latest version of MBI Add-in.",
                                "No Updates Found");
                        }
                        else
                        {
                            scope?.Complete("Update check failed.");
                            DialogHelper.ShowWarning(
                                "Could not check for updates right now.\n\n" +
                                $"Details: {result.ErrorMessage}\n\n" +
                                "Please try again later.",
                                "Update Check Failed");
                        }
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

                // 1. Save every workbook that has a known path, and detect never-saved (Book1) files in
                //    the SAME pass. 15A: the Workbooks collection and each Workbook are COM RCWs we
                //    obtained locally, so they are released via ComInterop (Rule 5 — never release
                //    _excelApp itself). This matters on the early-return path below, where the process
                //    is NOT killed and leaked RCWs would otherwise leave a ghost Excel.
                bool hasUnsavedNewFiles = false;
                Excel.Workbooks workbooks = _excelApp.Workbooks;
                try
                {
                    foreach (Excel.Workbook wb in workbooks)
                    {
                        try
                        {
                            // If it is modified and has a path (not a new Book1), save it.
                            if (!wb.Saved && !wb.ReadOnly && !string.IsNullOrEmpty(wb.Path))
                            {
                                _logger?.LogDebug($"Auto-saving workbook: {wb.Name}", TraceSource);
                                wb.Save();
                            }

                            // A never-saved new workbook has no path — its work would be lost on restart.
                            if (string.IsNullOrEmpty(wb.Path) && !wb.Saved)
                                hasUnsavedNewFiles = true;
                        }
                        catch (Exception ex)
                        {
                            _logger?.LogWarning($"Could not auto-save a workbook: {ex.Message}");
                        }
                        finally
                        {
                            ComInterop.Release(wb); // one Release per Get (Rule 5)
                        }
                    }
                }
                finally
                {
                    ComInterop.Release(workbooks);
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

                // 3. Resolve the Excel executable path (dispose the transient Process handle).
                string excelPath;
                int currentProcessId;
                using (var current = Process.GetCurrentProcess())
                {
                    excelPath = current.MainModule.FileName;
                    currentProcessId = current.Id;
                }

                // Use ShellExecute so the new instance is fully independent.
                var startInfo = new ProcessStartInfo(excelPath)
                {
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Normal
                };

                // 4. Close every OTHER Excel instance so the DLLs unlock (ClickOnce/VSTO require all
                //    running instances closed before the update can replace the files).
                _logger?.LogInfo("Killing all Excel processes for a clean update.", TraceSource);

                var allExcelProcesses = Process.GetProcessesByName("EXCEL");

                // Launch a fresh Excel before tearing down. The list above was captured beforehand, so
                // the new process is not in it and survives the loop.
                Process.Start(startInfo)?.Dispose();

                foreach (var proc in allExcelProcesses)
                {
                    try
                    {
                        // 4A: never handle our own process inside the loop — it is killed explicitly
                        // below, after the others. Previously currentProcessId was captured but never
                        // used, so the current process could be closed mid-loop before the clean exit.
                        if (proc.Id == currentProcessId) continue;

                        // Ask nicely first; force-kill if it does not exit within two seconds.
                        proc.CloseMainWindow();
                        if (!proc.WaitForExit(2000))
                            proc.Kill();
                    }
                    catch (Exception ex)
                    {
                        // 4A: previously an empty catch. The process may already have exited or be
                        // inaccessible — log it instead of swallowing silently.
                        _logger?.LogDebug($"Could not close an Excel process: {ex.Message}", TraceSource);
                    }
                    finally
                    {
                        proc.Dispose(); // 15A: release the Process handle
                    }
                }

                // Finally, kill our own process for a clean, total exit.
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
                string lastCheck = snap.LastUpdateCheck > DateTime.MinValue
                    ? snap.LastUpdateCheck.ToLocalTime().ToString("dd MMM, hh:mm tt") : "Never";

                // Map the snapshot to a coarse presentation phase (gated on the UPDATE lane only, 2-A).
                // NotChecked (Idle while online/ready) is DISTINCT from UpToDate: the button only claims
                // "Up to Date" after a real server-verified no-update result (UpdateStatus.UpToDate).
                UpdateButtonPhase phase;
                if (snap.UpdateState == UpdateStatus.Installing)
                    phase = UpdateButtonPhase.Installing;
                else if (!snap.IsUpdateReady || snap.UpdateState == UpdateStatus.Checking)
                    phase = UpdateButtonPhase.Synchronizing;
                else if (snap.UpdateState == UpdateStatus.RestartRequired)
                    phase = UpdateButtonPhase.RestartRequired;
                else if (!snap.IsOnline)
                    phase = UpdateButtonPhase.Offline;
                else if (snap.UpdateState == UpdateStatus.Error)
                    phase = UpdateButtonPhase.Error;
                else if (snap.UpdateState == UpdateStatus.UpdateAvailable)
                    phase = snap.IsUpdateRequired ? UpdateButtonPhase.CriticalUpdate : UpdateButtonPhase.UpdateAvailable;
                else if (snap.UpdateState == UpdateStatus.UpToDate)
                    phase = UpdateButtonPhase.UpToDate;
                else
                    phase = UpdateButtonPhase.NotChecked;

                var view = UpdateButtonView.From(phase, snap.NewVersion, snap.CanUseUpdates);
                _applier.Apply(view, BuildUpdateSuperTip(snap, phase, lastCheck));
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

        // Verbose SuperTip — kept command-side (dynamic: version, notes, last-check). Mirrors the same
        // phase order as UpdateButtonView.From so the tooltip always matches the rendered label.
        private string BuildUpdateSuperTip(AddinSnapshot snap, UpdateButtonPhase phase, string lastCheck)
        {
            switch (phase)
            {
                case UpdateButtonPhase.Installing:
                case UpdateButtonPhase.Synchronizing:
                    return "Please wait while the system processes your request.\n\n" +
                           "Check the Excel status bar for detailed progress.";

                case UpdateButtonPhase.RestartRequired:
                    return "🚀 INSTALLATION READY\n" +
                           "The update has been downloaded and is ready to be activated.\n\n" +
                           "Click this button to SAVE ALL workbooks and RELAUNCH Excel automatically.";

                case UpdateButtonPhase.Offline:
                    return "The update server is currently unreachable.\n\n" +
                           $"You are running v{Identity.Version}.\n\n" +
                           "Please reconnect and click to retry manually.\n\n" +
                           $"🕒 Last Checked: {lastCheck}";

                case UpdateButtonPhase.Error:
                    return $"An error occurred: {snap.UpdateError ?? "Unknown error"}\n\nClick to retry.\n\n" +
                           $"🕒 Last Attempt: {lastCheck}";

                case UpdateButtonPhase.CriticalUpdate:
                    return $"🚀 MANDATORY VERSION {snap.NewVersion} IS READY.\n" +
                           $"{snap.UpdateNotes ?? "Security and stability fixes."}\n\n" +
                           "This update contains critical security or stability fixes.\n\n" +
                           "Please click to install immediately to ensure the Add-in continues to function correctly.\n\n" +
                           $"🕒 Checked at: {lastCheck}";

                case UpdateButtonPhase.UpdateAvailable:
                    return $"🚀 Version {snap.NewVersion} is ready.\n" +
                           $"{snap.UpdateNotes ?? "Improvements and bug fixes."}\n\n" +
                           "Click to start installation now.\n\n" +
                           $"🕒 Checked at: {lastCheck}";

                case UpdateButtonPhase.UpToDate:
                    return $"You are running the latest version (v{Identity.Version}), verified with the update server.\n\n" +
                           $"🕒 Last Checked: {lastCheck}";

                case UpdateButtonPhase.NotChecked:
                default:
                    // Honest: no verification has completed this session (was previously masked as "Up to Date").
                    return "Updates have not been verified yet this session.\n\n" +
                           $"Current: v{Identity.Version}\n\n" +
                           "Click to check for updates now.";
            }
        }

        // 5A: the button's resting state when a check is aborted/fails — keep a discovered update
        // visible, otherwise fall back to Idle. Was duplicated in ExecuteAsync and its finally block.
        private UpdateStatus ComputeFallbackStatus()
            => string.IsNullOrEmpty(_state.Snapshot.NewVersion)
                ? UpdateStatus.Idle
                : UpdateStatus.UpdateAvailable;

        public void Dispose()
        {
            _state.Changed -= OnStateChanged;
            _gate.Dispose();
        }
    }
}