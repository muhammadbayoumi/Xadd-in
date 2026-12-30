using mbiXaddin.Core;
using mbiXaddin.Core.UI;
using mbiXaddin.Infrastructure.Interop;
using mbiXaddin.Core.Logging;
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

        /// <summary>
        /// The consecutive-click window. Shared with the other four buttons (ClickThrottle); the phrase
        /// and log label are bound here, beside the button.
        /// </summary>
        private readonly ClickThrottle _throttle =
            new ClickThrottle("checked for updates", "Update check");

        public async Task ExecuteAsync()
        {
            var snap = _state.Snapshot;

            // A queued click must not turn an active transfer back into a check.
            if (snap.UpdateState == UpdateStatus.BackgroundReady || snap.UpdateState == UpdateStatus.Installing) return;

            // 1. Priority: restart
            if (snap.UpdateState == UpdateStatus.RestartRequired)
            {
                // Not awaited, because it is not asynchronous. See HandleExcelRestart's own note: it is
                // COM work that MUST stay on this thread, and it ends by terminating the process.
                HandleExcelRestart();
                return;
            }

            // 2. Guard against multiple clicks
            if (!await _gate.WaitAsync(0))
            {
                // Was a bare return with no log line at all — a swallowed click that left no trace
                // anywhere, which is the shape this whole surface review exists to remove.
                _logger?.LogWarning("Update click ignored — this button is already working.", TraceSource);
                return;
            }

            // THE GATE IS HELD FROM HERE. The try opens the moment it is taken, so the finally at the
            // bottom is the ONE place that releases it — on every path, including the throttle return
            // below. That return used to carry its own _gate.Release(), which was correct but left the
            // next early return anyone adds one line away from leaking the gate and killing the button
            // for the rest of the Excel session.
            try // [Modification] Wrap the entire operation in try to guarantee the finally
            {
                // The gate stops OVERLAPPING clicks, not CONSECUTIVE ones. An update check against an
                // unchanged server returns in well under a second, so without this a user can fire a
                // full network round trip as fast as they can click. Skipped once an update has been
                // FOUND: that click installs rather than re-checks, and throttling it would block the
                // whole point.
                //
                // Named, because the STAMP now happens further down — past the connectivity abort — and
                // has to know this was a check rather than an install when it gets there.
                bool clickIsAThrottledCheck = snap.UpdateState != UpdateStatus.UpdateAvailable;

                if (clickIsAThrottledCheck && _throttle.ShouldRefuse(out ClickRefusal refusal))
                {
                    _logger?.LogWarning(refusal.LogMessage, TraceSource);
                    DialogHelper.Say(refusal.Copy);
                    return;
                }
                _state.SetUpdateStatus(UpdateStatus.Checking);

                // The user action is declared HERE, around the whole operation — it used to be opened
                // only deep inside RunCheckSequence, so the probe scope below sat outside it and the
                // status bar handed back a SilentScope. Its "Validating server access..." line was
                // written on every click and never once reached a user. Ref-counted now, so the inner
                // scopes RunCheckSequence and RunInstallationSequence open are harmless.
                using (_state.BeginUserAction(BootLane.Update))
                {
                    bool online;
                    using (var scope = _statusBar.BeginScope("Network"))
                    {
                        scope.Update("Connectivity", "Validating server access...");
                        // 7A: no ConfigureAwait(false) — this is a UI-initiated flow that goes on to show
                        // dialogs (DialogHelper needs the Excel owner HWND) and drive UI state, so the
                        // continuation must stay on the UI thread. Heavy install work is pushed off the UI
                        // thread explicitly instead (see UpdateService.ExecuteFullInstallAsync, 14A).
                        await _network.RequestProbeAsync(userInvoked: true);

                        online = _state.Snapshot.IsOnline;
                        // Terminal text on BOTH paths. Letting the scope dispose without one blanks the
                        // bar, so a failed check and a completed one that has auto-cleared look identical.
                        scope.Complete(online ? "Connected." : "No connection.");
                    }

                    // [Improvement] Check internet connectivity while preserving the update state if one exists
                    if (!online)
                    {
                        // 1. Show the message to the user immediately because the request is manual
                        DialogHelper.Say(CommandDialogCopy.Offline("check for updates"));

                        // 2. Return the button to its previous state immediately
                        _state.SetUpdateStatus(ComputeFallbackStatus());
                        return;
                    }

                    // STAMP HERE: the run has PROCEEDED past the connectivity abort. IconCommand has
                    // always stamped here — only once a sync attempt actually goes ahead — and the other
                    // four stamped on entry, so a click turned away offline still started the clock and
                    // refused the user's next, legitimate click for a run that never happened. Worse, the
                    // refusal then said the button HAD just done the work. All five now stamp where the
                    // work begins. Still only for a check: an install click was never throttled.
                    if (clickIsAThrottledCheck) _throttle.Stamp();

                    // Smart logic: direct installation or a check
                    bool updateAlreadyFound = (snap.UpdateState == UpdateStatus.UpdateAvailable);
                    await RunCheckSequence(bypassConfirm: updateAlreadyFound);
                }
            }
            catch (Exception ex)
            {
                _logger?.LogError("Update execution failed", ex, TraceSource);
                _state.SetUpdateStatus(UpdateStatus.Error);
            }
            finally // [Essential modification] Ensure the lock is released and the state is cleaned up
            {
                if (_state.Snapshot.UpdateState == UpdateStatus.Checking)
                {
                    // Restore the state intelligently: if a version was discovered we keep it visible, otherwise we return to the normal state
                    _state.SetUpdateStatus(ComputeFallbackStatus());
                }
                _gate.Release(); // Always release the lock
            }
        }

        private async Task RunCheckSequence(bool bypassConfirm)
        {
            _state.SetUpdateStatus(UpdateStatus.Checking);

            using (_state.BeginUserAction(BootLane.Update))
            using (var scope = _statusBar.BeginScope("Updater"))
            {
                try
                {
                    scope?.Update("Downloader", "Checking for latest version...");

                    var result = await _updateService.CheckForUpdatesAsync();

                    if (result.BackgroundStarted)
                    {
                        scope?.Complete("Preparing update for the next Excel start.");
                        return;
                    }

                    if (result.IsUpdateAvailable)
                    {
                        scope?.Complete("Update found!");

                        // A previously announced update normally skips confirmation.
                        // Recovering from a background check always needs a new decision.
                        if (result.ManualPublisher != null)
                        {
                            bool changed = result.ManualStage.SignerChanged;
                            string reason = changed
                                ? $"Version {result.NewVersion} uses a different signing certificate."
                                : "The current installation could not be verified for background updates. " +
                                  $"Version {result.NewVersion} can be installed manually.";
                            var answer = DialogHelper.ShowConfirm(
                                reason + "\n\n" +
                                $"Certificate SHA-256\n{result.ManualPublisher}\n\n" +
                                "Verify the fingerprint with your publisher before continuing. " +
                                "The manual installer removes the old installation and Windows may ask for approval.\n\n" +
                                "Continue with manual installation?",
                                changed ? "Signing certificate changed" : "Manual update required",
                                MessageBoxButtons.YesNo);
                            if (answer == DialogResult.Yes)
                                await RunInstallationSequence(result);
                            else
                                _state.SetUpdateStatus(UpdateStatus.UpdateAvailable);
                            return;
                        }

                        if (bypassConfirm)
                        {
                            await RunInstallationSequence(result);
                        }
                        else
                        {
                            // Prepare the message content based on the update type
                            // Both titles are the ribbon button's own label (see UpdateLabels): the
                            // dialog, the button and the required-update pane must name one state one way.
                            string title = result.IsRequired
                                ? "🚀 " + UpdateLabels.Critical
                                : UpdateLabels.Available;
                            string body = $"A new version ({result.NewVersion}) is available.\n\n" +
                                          $"What's New:\n{result.ReleaseNotes}\n\n" +
                                          (result.IsRequired
                                            ? "IMPORTANT: This update is mandatory for security and stability."
                                            : "Would you like to install it now?");

                            var buttons = result.IsRequired ? MessageBoxButtons.OKCancel : MessageBoxButtons.YesNo;
                            var icon = result.IsRequired ? MessageBoxIcon.Warning : MessageBoxIcon.Information;

                            // The correct approach: invoke the dialog once and store the result
                            DialogResult userChoice = DialogHelper.ShowMessage(body, title, icon, buttons);

                            if (userChoice == DialogResult.Yes || userChoice == DialogResult.OK)
                            {
                                await RunInstallationSequence(result);
                            }
                            else
                            {
                                // If the user declines the update, we return the button to the Idle or Available state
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

                            // The product name comes from Identity.Product. This line hard-coded
                            // "MBI Add-in" — a THIRD spelling, matching neither Identity.Product
                            // ("mbiX add-in") nor the ribbon. The version proves the check reached the
                            // server rather than merely returning.
                            // plural: false — the template hard-coded "are", so this button shipped
                            // "Your add-in are current." on the most-clicked of the five.
                            DialogHelper.Say(CommandDialogCopy.UpToDate(
                                "add-in", Core.Identity.Version, "the published release",
                                plural: false));
                        }
                        else
                        {
                            scope?.Complete("Update check failed.");
                            DialogHelper.Say(CommandDialogCopy.Failed("check for updates", result.ErrorMessage));
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger?.LogError("Manual update sequence failed", ex, TraceSource);
                    // On error, we re-enable the button instead of leaving it Disabled
                    _state.SetUpdateStatus(UpdateStatus.Error);
                }
            }
        }

        private async Task RunInstallationSequence(UpdateCheckResult result)
        {
            _state.SetUpdateStatus(UpdateStatus.Installing);

            using (_state.BeginUserAction(BootLane.Update))
            using (var scope = _statusBar.BeginScope("Installer"))
            {
                try
                {
                    await _updateService.ExecuteFullInstallAsync(result, scope);
                    // No MessageBox here (the installation state is shown in the status bar only)
                }
                catch (Exception ex)
                {
                    _logger?.LogError("Installation failed", ex, TraceSource);
                    _state.SetUpdateError(ex.Message);

                    // A failed INSTALL said nothing at all — the user had just answered a dialog asking
                    // permission to install, and got silence plus a changed caption. The check failing
                    // is a shrug; the install failing is the one they consented to.
                    DialogHelper.Say(CommandDialogCopy.Failed("install the update", ex.Message));
                }
            }
        }

        /// <summary>
        /// SYNCHRONOUS, and deliberately so — the opposite conclusion to the boot-time SQLite prime,
        /// from the same audit.
        ///
        /// <para>
        /// It was declared <c>async Task</c> with no await, which was misleading in a way that mattered:
        /// this method walks the Excel Workbooks collection and calls Save() on COM RCWs, and COM objects
        /// are apartment-bound. Anyone reading `async Task` and "helpfully" moving the body onto the
        /// thread pool would get cross-apartment calls on the user's open workbooks. The signature now
        /// says what is true — this belongs on the UI thread and nowhere else — so the next reader is
        /// told rather than left to infer it.
        /// </para>
        /// </summary>
        private void HandleExcelRestart()
        {
            try
            {
                _logger?.LogInfo("Initiating Full Excel Relaunch Sequence...", TraceSource);

                // Declared here because this method is reached from paths where the origin has already
                // returned to Background, so this line was discarded and the user watched the add-in
                // force-save their workbooks and kill Excel with nothing on screen explaining it. No
                // scope: a scope auto-clears after three seconds and the process is about to end anyway
                // — the message needs to stay up until it does.
                using (_state.BeginUserAction(BootLane.Update))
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

                    if (result == DialogResult.Yes) return; // Stop to let the user save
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
            // No need for Post — AddinState.Notify guarantees execution on the UI Thread
            RefreshUi(snap);
        }


        private void RefreshUi(AddinSnapshot snap)
        {
            if (_btn == null) return;

            try
            {
                string lastCheck = snap.LastUpdateCheck > DateTime.MinValue
                    ? snap.LastUpdateCheck.ToLocalTime().ToString("dd MMM, hh:mm tt") : "Never";

                // 13A: the snapshot→phase priority ladder is now a pure, unit-tested resolver.
                // NotChecked (Idle while online/ready) is DISTINCT from UpToDate: the button only claims
                // "Up to Date" after a real server-verified no-update result (UpdateStatus.UpToDate).
                UpdateButtonPhase phase = UpdatePhaseResolver.Resolve(
                    snap.UpdateState, snap.IsUpdateReady, snap.IsOnline, snap.IsUpdateRequired);

                var view = UpdateButtonView.From(phase, snap.NewVersion, snap.CanUseUpdates);
                _applier.Apply(view, BuildUpdateSuperTip(snap, phase, lastCheck));
            }
            catch (Exception ex)
            {
                // Keep the LAST GOOD label rather than writing a fallback. "Update" belongs to no label
                // vocabulary and is not a StateIcons key, so it silently dropped the button to its
                // default icon — and because it wrote the Label without touching ScreenTip or SuperTip,
                // the tooltip went on describing whatever state was rendered before the failure. A
                // stale-but-coherent button beats a fresh-but-contradictory one. Data, Assets and
                // Licence already behave this way.
                _logger?.LogWarning(
                    $"UpdateCommand.RefreshUi failed — keeping the last rendered state: {ex.Message}", TraceSource);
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

                case UpdateButtonPhase.BackgroundReady:
                    return "You can keep working. The update takes effect when you close Excel and open it again.";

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
                    return $"🚀 {UpdateLabels.Critical} — VERSION {snap.NewVersion} IS READY.\n" +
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
