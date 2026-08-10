/* ========================================================================================================
 * FILE: AssetCommand.cs
 * NAMESPACE: mbiXaddin.UI.Commands
 * --------------------------------------------------------------------------------------------------------
 * The "Assets" toolbar button. It renders central state and starts a check. That is the whole job.
 *
 * WHY IT IS THIS SMALL. An earlier version owned the button's truth privately: it listened to an
 * IAssetService.Changed event, ran its own outcome-to-caption ladder, and painted from the result it got
 * back. That made the button blind to every check it did not personally start — and the startup lane
 * calls the SERVICE directly, so at boot the button reported nothing at all. Three log files across
 * 13 startups contained zero lines from this file.
 *
 * Now the SERVICE publishes its lifecycle into IAddinState (the same thing IconService does at its 17
 * call sites), and this class does what the Data, Icon and Subscription buttons do: subscribe once,
 * render the snapshot, apply. Who triggered the check stops mattering.
 * ======================================================================================================== */

using mbiXaddin.Core;                     // IAddinState / AddinSnapshot
using mbiXaddin.Core.Assets;
using mbiXaddin.Core.Logging;
using mbiXaddin.Core.UI;                  // AssetButtonView
using mbiXaddin.Infrastructure.Icon;
using mbiXaddin.Infrastructure.Network;   // INetworkMonitor — probe before declaring "offline"
using mbiXaddin.Infrastructure.UI;        // DialogHelper — this button used to answer nothing at all
using Microsoft.Office.Tools.Ribbon;
using System;
using System.Collections.Generic;   // FileListRow list for the per-file outcome dialog
using System.Threading;
using System.Threading.Tasks;

namespace mbiXaddin.UI.Commands
{
    public interface IAssetCommand : IDisposable
    {
        Task ExecuteAsync();
    }

    public sealed class AssetCommand : IAssetCommand
    {
        private const string SourceName = "AssetCmd";
        private const string ControlName = "btnSyncAssets";

        private readonly RibbonButton _btn;
        private readonly IAssetService _assets;
        private readonly IAddinState _state;
        private readonly INetworkMonitor _network;
        private readonly ILoggerService _log;
        private readonly RibbonButtonApplier _applier;

        private bool _disposed;

        // ── Click protection ─────────────────────────────────────────────────────────────────────
        // The button had NONE, and the service's single-flight did not stand in for it: a whole pass
        // takes about 400 ms, so consecutive clicks never OVERLAP — they queue. The log recorded 13
        // complete Checking→UpToDate cycles in 37 seconds, one dialog each, because every click found
        // an idle service and started a fresh pass. IconCommand has both of these guards; this had
        // neither.

        /// <summary>0 = idle, 1 = a click is being served. Atomic, so two clicks cannot both pass.</summary>
        private int _busy;

        /// <summary>When the last click actually started work — the debounce anchor.</summary>
        private DateTime _lastRunStarted = DateTime.MinValue;

        /// <summary>
        /// Matches IconCommand. Long enough to cover the whole ~400 ms pass plus the moment a hand takes
        /// to click again, short enough that a user who genuinely wants to re-check is not blocked.
        /// </summary>
        private const double DebounceSeconds = 3.0;

        /// <summary>
        /// Last caption painted, so the log records TRANSITIONS rather than every snapshot. It exists
        /// because the defect this class was rewritten for was invisible: three log files and thirteen
        /// startups contained no line from here at all, so there was no way to tell a button that was
        /// reporting correctly from one that was never asked to.
        ///
        /// STATUS AND VERSION, not status alone. Learning the version is a real repaint on its own —
        /// it is what turns "Get Assets" into "Assets Ready" on a provisioned machine — and keying the
        /// log on status only made exactly that transition invisible in the first run that used it.
        /// </summary>
        private string _painted;

        public AssetCommand(
            RibbonButton button,
            IAssetService assets,
            IAddinState state,
            IIconService icons,
            ILoggerService logger,
            INetworkMonitor network = null)
        {
            _btn = button ?? throw new ArgumentNullException(nameof(button));
            _assets = assets;
            _state = state;
            _network = network;
            _log = logger;
            _applier = new RibbonButtonApplier(_btn, ControlName, icons, logger);

            _btn.Click += OnClick;

            // Subscribed inside InitializeCommands, which runs BEFORE the ribbon subscribes to the same
            // event. That order is what keeps the required-update sweep correct: this handler disables
            // the button first, so the sweep sees an already-off control, skips it, and never records it
            // for the blind restore — the same reason the three sibling buttons are unaffected.
            if (_state != null) _state.Changed += OnStateChanged;

            RefreshUi(_state?.Snapshot);
        }

        private void OnClick(object sender, RibbonControlEventArgs e) => _ = ExecuteAsync();

        /// <summary>AddinState.Notify already guarantees the UI thread, so no Post.</summary>
        private void OnStateChanged(AddinSnapshot snap) => RefreshUi(snap);

        /// <summary>
        /// Starts a check. It does NOT paint the outcome — the service publishes Checking on entry and
        /// the result on exit, and those arrive here through OnStateChanged like any other state change.
        /// Single-flight lives in the service too, because the startup lane bypasses this class entirely.
        /// </summary>
        public async Task ExecuteAsync()
        {
            if (_assets == null || _disposed) return;

            var snap = _state?.Snapshot;

            // A click can still land while locked: the disable and the click race.
            if (snap?.IsBlockedByRequiredUpdate == true) return;

            // Same race, one lane over. The button is disabled until the asset lane has had its turn,
            // but a click already in flight would otherwise start a second check alongside the boot one.
            // The service single-flights, so this is a backstop — but a silent no-op is what the whole
            // audit was about, so it says why.
            if (snap != null && !snap.IsAssetReady)
            {
                _log?.LogWarning("Asset check ignored — the startup check has not run yet.", SourceName);
                return;
            }

            // ATOMIC GATE. Two clicks cannot both get past this, whatever the service is doing.
            if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
            {
                _log?.LogWarning("Asset check ignored — this button is already working.", SourceName);
                return;
            }

            try
            {
            // DEBOUNCE. The gate alone is not enough: a pass finishes in about 400 ms, so a second
            // click a second later finds the gate open and starts a whole new pass. That is what the
            // log caught — 13 complete cycles, one dialog each.
            var sinceLast = DateTime.Now - _lastRunStarted;
            if (sinceLast.TotalSeconds < DebounceSeconds)
            {
                int wait = (int)Math.Ceiling(DebounceSeconds - sinceLast.TotalSeconds);
                _log?.LogWarning($"Asset check debounced — {wait}s remaining.", SourceName);

                Say(new DialogCopy(
                    "Just a moment",
                    $"{CommandDialogCopy.Product} checked your reference files a few seconds ago.\n\n" +
                    $"Try again in {wait} second{(wait == 1 ? "" : "s")}.",
                    DialogTone.Info));
                return;
            }
            _lastRunStarted = DateTime.Now;

            // DISABLE NOW, not after the probe. Checking is the only status that greys this button, and
            // it used to be published by the service — i.e. AFTER a network round trip. The probe is
            // exactly the window the user was clicking through. Publishing it here closes that window;
            // the service publishes it again on entry, which is harmless.
            _state?.SetAssetSync(AssetSyncStatus.Checking);

            // Declare the user action for the whole operation, like every sibling command. Two things
            // depend on it: the status bar stays silent under a Background origin, and the boot-timeout
            // cleanup uses it to know this lane's status belongs to a running user operation and must
            // not be cleared out from under it.
            using (_state?.BeginUserAction(BootLane.Asset))
            {
                // PROBE FIRST, then decide — the same thing the three sibling commands do. This used to
                // publish a terminal Offline straight from the connectivity snapshot, which is a value
                // ANOTHER lane last wrote and may never have been resolved at all: ConnectivityStatus
                // starts Unknown, and !IsOnline is true for Unknown, so an early click reported the
                // machine offline without one network request having been made. Worse, it wrote that
                // verdict into this lane's own terminal state, so the button then claimed a checked fact.
                if (_network != null)
                    await _network.RequestProbeAsync(userInvoked: true).ConfigureAwait(true);
                else
                    // Never silent. Without the monitor this falls back to the inherited verdict, which
                    // is the defect this block exists to remove — say so rather than quietly regress.
                    _log?.LogWarning(
                        "No network monitor injected — the asset check is deciding 'offline' from the " +
                        "last value another lane wrote, without probing.", SourceName);

                snap = _state?.Snapshot;

                // Now the answer is this run's, not an inherited one. Still worth keeping: without it a
                // click offline sits on "Checking Assets..." for the full HTTP timeout.
                if (snap != null && !snap.IsOnline)
                {
                    _log?.LogInfo("Asset check skipped — the probe found no connection.", SourceName);
                    _state.SetAssetSync(AssetSyncStatus.Offline);

                    // This button used to be the only one of the five that said NOTHING here, so an
                    // offline click read as a dead button. Same title, same tone as its four siblings.
                    Say(CommandDialogCopy.Offline(
                        "check for new reference files",
                        _state.Snapshot.AssetSync?.Version != null
                            ? "The files already downloaded stay available and in use."
                            : null));
                    return;
                }

                try
                {
                    // 18-A: no ConfigureAwait(false). The continuation touches nothing on this thread
                    // today, but the rule is the file-level convention and a future line here would be
                    // a UI write.
                    var result = await Task.Run(() => _assets.CheckAndDownloadAsync(force: false));

                    // Every outcome now answers the click. Silence was the whole complaint: the button
                    // did not disable on a refused request and never spoke on any path, so a click that
                    // did nothing and a click that succeeded looked identical.
                    if (result == null)
                        return;
                    else if (result.AlreadyRunning)
                        // The one case where NOTHING ran — the service refused before publishing
                        // Checking, so the button never even flickered.
                        Say(CommandDialogCopy.AlreadyRunning("reference files"));
                    else if (!result.Success)
                        Say(CommandDialogCopy.Failed("check for new reference files", result.FailReason));
                    else if (result.Failed > 0)
                        Say(CommandDialogCopy.Partial(result.Failed, "file",
                            "They will be retried automatically on the next check."));
                    else if (result.Downloaded > 0)
                        // The files themselves, not just the counts. "8 files updated" answers how many
                        // and not which — and the user has just had files replaced underneath them.
                        ShowUpdatedFiles(result);
                    else if (result.Files != null && result.Files.Count > 0)
                        // The SAME window as the updated case, per the owner: the user sees their files
                        // and their dates every time they click, not only when something changed.
                        ShowUpdatedFiles(result);
                    else
                        Say(CommandDialogCopy.UpToDate(
                            "reference files", result.LocalVersion,
                            CommandDialogCopy.Count(result.UpToDate, "file") + " checked"));
                }
                catch (Exception ex)
                {
                    // The service publishes Error for anything it catches; this is the escape hatch for
                    // anything it did not, so the button cannot be left on "Checking Assets...".
                    _log?.LogError("Asset check failed.", ex, SourceName);
                    _state?.SetAssetSync(AssetSyncStatus.Error, error: ex.Message);
                }
            }
            }
            finally
            {
                // Released on EVERY exit — including the offline return and the debounce return above,
                // which is why the gate wraps the whole body rather than just the network part. A gate
                // that can be left closed is worse than no gate: the button would be dead for the
                // session with nothing to reopen it.
                Interlocked.Exchange(ref _busy, 0);
            }
        }

        /// <summary>
        /// The one outcome that lists files rather than counting them. Falls back to the plain template
        /// when the service reported no per-file detail, so an older or partial result still says
        /// something rather than opening an empty box.
        /// </summary>
        private static void ShowUpdatedFiles(AssetSyncResult result)
        {
            if (result.Files == null || result.Files.Count == 0)
            {
                Say(CommandDialogCopy.Updated(
                    "reference files",
                    new[]
                    {
                        CommandDialogCopy.Detail("Downloaded", result.Downloaded, "file"),
                        CommandDialogCopy.Detail("Already current", result.UpToDate, "file"),
                        CommandDialogCopy.Detail("Failed", result.Failed, "file"),
                    },
                    version: result.RemoteVersion,
                    footer: "The new files are in use immediately."));
                return;
            }

            var rows = new List<FileListRow>();

            // Downloaded first: the rows the user opened this dialog to see. Sorting by outcome rather
            // than by name means the answer is at the top even when the manifest is long.
            void Add(AssetFileState state, string caption, bool highlight)
            {
                foreach (var f in result.Files)
                    if (f.State == state)
                        rows.Add(new FileListRow(
                            f.FileName, caption,
                            AssetHistory.Format(f.FirstSeenUtc),
                            AssetHistory.Format(f.LastConfirmedUtc),
                            highlight));
            }

            Add(AssetFileState.Downloaded, "Downloaded", true);
            Add(AssetFileState.Failed, "Failed", true);
            Add(AssetFileState.AlreadyCurrent, "Already current", false);

            // The headline follows the outcome, because the same window now serves both: nothing
            // changed, and something did. Saying "updated" over a list of unchanged files would be the
            // status bar saying Success while the button says Failed, one layer up.
            bool changed = result.Downloaded > 0;
            string version = result.RemoteVersion ?? result.LocalVersion;

            string summary = changed
                ? "Your reference files have been updated"
                : "Your reference files are current";
            if (!string.IsNullOrWhiteSpace(version)) summary += $" (version {version})";
            summary += ".\n";

            summary += changed
                ? $"Downloaded: {CommandDialogCopy.Count(result.Downloaded, "file")}"
                : $"Checked: {CommandDialogCopy.Count(result.UpToDate, "file")}";

            if (changed && result.UpToDate > 0)
                summary += $"      Already current: {CommandDialogCopy.Count(result.UpToDate, "file")}";
            if (result.Failed > 0)
                summary += $"      Failed: {CommandDialogCopy.Count(result.Failed, "file")}";

            FileListDialog.Show(changed ? "Update complete" : "You're up to date", summary, rows);
        }

        /// <summary>
        /// Shows one piece of shared copy. The tone decides the icon, so a warning can never be raised
        /// through an Info box — which is how the icon command's partial-failure message ended up
        /// carrying a warning triangle inside an Information dialog.
        /// </summary>
        private static void Say(DialogCopy copy)
        {
            switch (copy.Tone)
            {
                case DialogTone.Error: DialogHelper.ShowError(copy.Body, copy.Title); break;
                case DialogTone.Warning: DialogHelper.ShowWarning(copy.Body, copy.Title); break;
                default: DialogHelper.ShowInfo(copy.Body, copy.Title); break;
            }
        }

        /// <summary>The one place the control is written.</summary>
        private void RefreshUi(AddinSnapshot snap)
        {
            if (_disposed || _btn == null) return;

            try
            {
                var a = snap?.AssetSync;
                var status = a?.Status ?? AssetSyncStatus.Idle;

                // The readiness latch is part of the key: without it the Initializing -> Idle transition
                // (the button coming to life at the end of the lane's first pass) left no log line at
                // all, which is the same blind spot the version was added here to close.
                //
                // It is also part of the MESSAGE, and has to be. Keying on a field the text does not
                // print makes the latch flip emit a line byte-identical to the one before it — the log
                // for 2026-08-08 19:42:19.904 carries two "-> UpToDate (v2026-08-06)" entries at the
                // same millisecond, which reads as a double-render rather than the state change it is.
                string phase = snap?.IsAssetReady == true ? "ready" : "booting";
                string painted = status + "|" + (a?.Version ?? "none") + "|" + phase;
                if (!string.Equals(_painted, painted, StringComparison.Ordinal))
                {
                    _painted = painted;
                    _log?.LogDebug($"Assets button -> {status} (v{a?.Version ?? "none"}, {phase}).", SourceName);
                }

                var view = AssetButtonView.From(
                    status: status,
                    blocked: snap?.IsBlockedByRequiredUpdate == true,
                    version: a?.Version,
                    downloaded: a?.Downloaded ?? 0,
                    failed: a?.Failed ?? 0,
                    error: a?.Error,
                    // The asset lane's OWN latch — not the global boot flag. This button still does not
                    // wait for data, icons or the licence; it waits only for its own turn.
                    ready: snap?.IsAssetReady == true);

                _applier.Apply(view.View, view.SuperTip, view.IconState);
            }
            catch (Exception ex)
            {
                _log?.LogDebug($"Asset button refresh failed (non-fatal): {ex.Message}", SourceName);
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _btn.Click -= OnClick;
            if (_state != null) _state.Changed -= OnStateChanged;
        }
    }
}
