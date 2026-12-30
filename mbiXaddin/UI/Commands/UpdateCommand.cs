using mbiXaddin.Core;
using mbiXaddin.Core.UI;
using mbiXaddin.Core.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.UI;
using mbiXaddin.Infrastructure.Update;
using Microsoft.Office.Tools.Ribbon;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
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
            IIconService iconService)
        {
            _btn = button ?? throw new ArgumentNullException(nameof(button));
            _updateService = updateService;
            _network = network;
            _state = state;
            _statusBar = statusBar;
            _logger = logger;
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

            if (snap.UpdateState == UpdateStatus.BackgroundReady || snap.UpdateState == UpdateStatus.Installing)
                return;
            if (snap.UpdateState == UpdateStatus.RestartRequired)
            {
                ShowRestartInstructions();
                return;
            }

            // Guard against multiple clicks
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
                bool installRequested = snap.UpdateState == UpdateStatus.UpdateAvailable ||
                    (snap.UpdateState == UpdateStatus.Error && snap.IsUpdateRequired);
                bool clickIsAThrottledCheck = !installRequested;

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
                        // continuation must stay on the UI thread. The deployment runs on a worker.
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
                        if (_state.Snapshot.UpdateState == UpdateStatus.Checking)
                            _state.SetUpdateStatus(snap.UpdateState);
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
                    await RunCheckSequence(bypassConfirm: installRequested);
                }
            }
            catch (Exception ex)
            {
                _logger?.LogError("Update execution failed", ex, TraceSource);
                _state.SetUpdateError(ex.Message);
            }
            finally // [Essential modification] Ensure the lock is released and the state is cleaned up
            {
                if (_state.Snapshot.UpdateState == UpdateStatus.Checking)
                {
                    _state.SetUpdateStatus(snap.UpdateState);
                }
                _gate.Release(); // Always release the lock
            }
        }

        private async Task RunCheckSequence(bool bypassConfirm)
        {
            using (_state.BeginUserAction(BootLane.Update))
            using (var scope = _statusBar.BeginScope("Updater"))
            {
                try
                {
                    scope?.Update("Downloader", "Checking for latest version...");

                    var result = await _updateService.CheckForUpdatesAsync();

                    if (result.PendingRestart)
                    {
                        scope?.Complete(RequiredUpdateCopy.RestartInstructions);
                        ShowRestartInstructions();
                        return;
                    }

                    if (result.BackgroundStarted)
                    {
                        scope?.Complete("Preparing update for the next Excel start.");
                        return;
                    }

                    if (result.IsUpdateAvailable)
                    {
                        scope?.Complete("Update found!");

                        // Smart logic: immediate installation or requesting permission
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
                    _state.SetUpdateError(ex.Message);
                }
            }
        }

        private async Task RunInstallationSequence(UpdateCheckResult result)
        {
            using (_state.BeginUserAction(BootLane.Update))
            using (var scope = _statusBar.BeginScope("Installer"))
            {
                try
                {
                    await _updateService.ExecuteFullInstallAsync(result, scope, publisher =>
                    {
                        bool changed = result.ManualStage.SignerChanged;
                        string reason = changed
                            ? $"Version {result.NewVersion} uses a different signing certificate."
                            : "The current installation could not be verified for an in-place update. " +
                              $"Version {result.NewVersion} can be installed manually.";
                        return DialogHelper.ShowConfirm(
                            $"{reason}\n\nCertificate SHA-256\n{publisher}\n\n" +
                            "Verify this fingerprint with your publisher before continuing. " +
                            "Windows may ask for approval.\n\nContinue with manual installation?",
                            changed ? "Signing certificate changed" : "Manual update required",
                            MessageBoxButtons.YesNo) == DialogResult.Yes;
                    });
                    if (_state.Snapshot.UpdateState == UpdateStatus.RestartRequired)
                        ShowRestartInstructions();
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

        private static void ShowRestartInstructions()
            => DialogHelper.ShowMessage(RequiredUpdateCopy.RestartInstructions, UpdateLabels.RestartExcel,
                MessageBoxIcon.Information, MessageBoxButtons.OK);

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
                    return RequiredUpdateCopy.RestartInstructions;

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

        public void Dispose()
        {
            _state.Changed -= OnStateChanged;
            _gate.Dispose();
        }
    }
}