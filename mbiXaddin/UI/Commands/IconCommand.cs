using mbiXaddin.Core;
using mbiXaddin.Core.UI;
using mbiXaddin.Infrastructure.Icon;
using mbiXaddin.Core.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.UI;
using Microsoft.Office.Tools.Ribbon;
using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace mbiXaddin.UI.Commands
{
    public interface IIconCommand : IDisposable
    {
        Task ExecuteAsync();

        /// <summary>
        /// Raised after a MANUAL check completes (whether new icons were found or the set was already
        /// up to date), so the Ribbon can force a re-apply of icons on user demand. May be raised on a
        /// background thread — subscribers must marshal to the UI thread before touching the Ribbon.
        /// </summary>
        event Action RefreshRequested;
    }

    /// <summary>
    /// Icon sync command with UI state management.
    ///
    /// Logic overhaul (post-hotfix3):
    ///   • #1 Sync-lifecycle guard replaces SemaphoreSlim — stays held until
    ///     the terminal state event (Succeeded/UpToDate/Error/Idle) reaches UI.
    ///   • #2 finally-block calls RefreshUi explicitly so button state never
    ///     gets stuck after an exception, even if the event pump fails.
    ///   • #5 Session trackers (_lastSuccessfulSync, _lastSyncOutcome) update
    ///     ONLY on state transitions, not on every snapshot event.
    ///   • #6 Enabled state computed in one place (ComputeEnabled).
    ///   • #A _cts CancellationTokenSource — cancelled on Dispose so in-flight
    ///     syncs stop cleanly instead of leaking through Excel shutdown.
    ///   • #B Debounce (3s) prevents spam-clicking — shows a dialog explaining
    ///     how long until next attempt is allowed.
    /// </summary>
    public sealed class IconCommand : IIconCommand
    {
        private const string TraceSource = "IconCommand";
        private const int DebounceSeconds = 3;          // #B

        // ── Button labels (19-A) ──
        // The label strings (which are ALSO the StateIcons keys for btnSyncIcons in icons_map.json)
        // now live in the pure, testable IconLabels (Core/UI/RibbonButtonView.cs). The button label is
        // produced by IconButtonView.From; keep IconLabels and the manifest in sync.

        private readonly RibbonButton _btn;
        private readonly IIconService _iconService;
        private readonly INetworkMonitor _network;
        private readonly IAddinState _state;
        private readonly IStatusBarService _statusBar;
        private readonly ILoggerService _logger;

        // Single COM adapter for this button — shared icon-assignment path (7-A).
        private RibbonButtonApplier _applier;

        // ─── Sync lifecycle guard (replaces SemaphoreSlim + _isSyncing) ──────
        // State machine: 0 = Idle, 1 = Running
        // Enters Running in ExecuteAsync; exits only after terminal state event
        // reaches RefreshUi. This closes the race window between _gate.Release
        // and the delayed state event. [#1]
        private int _syncState = 0;

        // ─── CancellationTokenSource for aborting sync on Dispose ────────── [#A]
        private CancellationTokenSource _cts = new CancellationTokenSource();

        // ─── Debounce tracking ───────────────────────────────────────────── [#B]
        // Tracks the timestamp of the last accepted sync attempt (whether
        // the sync itself finished or not). Guards against rapid clicks.
        private DateTime _lastSyncAttempt = DateTime.MinValue;

        // ─── Session trackers for richer tooltips ──────────────────────── [#5]
        // Updated only on state TRANSITIONS via TrackTerminalTransition,
        // not on every snapshot event (would clobber the real timestamp
        // with the time of the latest license/data event).
        private DateTime? _lastSuccessfulSync;
        private string _lastSyncOutcome;
        private bool _hasEverSucceeded;
        private IconSyncStatus _lastObservedState = IconSyncStatus.Idle;   // [#5]

        /// <inheritdoc/>
        public event Action RefreshRequested;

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

            // Build the COM applier before the first render.
            _applier = new RibbonButtonApplier(_btn, _btn.Name, _iconService, _logger);

            // Subscribe to central state changes
            _state.Changed += OnStateChanged;

            // Initial UI refresh
            RefreshUi(_state.Snapshot);
        }

        // ════════════════════════════════════════════════════════════════════
        // ExecuteAsync — user-initiated sync
        // ════════════════════════════════════════════════════════════════════
        /// <summary>
        /// Shows one piece of shared copy. The tone decides the icon, so a warning can never be raised
        /// through an Info box — which is exactly what the old partial-failure note did.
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

        public async Task ExecuteAsync()
        {
            // #1: Atomic gate enter — only one concurrent sync per instance.
            if (Interlocked.CompareExchange(ref _syncState, 1, 0) != 0)
            {
                _logger?.LogDebug("Manual sync ignored — another sync already in progress.", TraceSource);
                return;
            }

            // #B: Debounce — block rapid repeated clicks.
            var elapsed = DateTime.Now - _lastSyncAttempt;
            if (elapsed.TotalSeconds < DebounceSeconds)
            {
                int waitSeconds = (int)Math.Ceiling(DebounceSeconds - elapsed.TotalSeconds);
                _logger?.LogWarning($"Manual sync debounced — user must wait {waitSeconds}s.", TraceSource);

                // Sentence case and no scolding, like the rest of the vocabulary. "Too Soon" read as a
                // reprimand for a click the button had invited by staying enabled.
                Say(new DialogCopy(
                    "Just a moment",
                    $"{CommandDialogCopy.Product} checked for icons a few seconds ago.\n\n" +
                    $"Try again in {waitSeconds} second{(waitSeconds == 1 ? "" : "s")}.",
                    DialogTone.Info));
                Interlocked.Exchange(ref _syncState, 0);
                return;
            }

            // #A: Snapshot cancellation token for this sync — will be cancelled
            // if Dispose() runs mid-sync.
            var ct = _cts.Token;

            bool reachedTerminalState = false;

            try
            {
                // Lane-scoped, deliberately: IsIconBusy folds in the GLOBAL IsBusy, which stays true for
                // the whole boot. The ENABLE path (IconButtonPolicy) is lane-scoped and unlocks this
                // button the moment the icon lane finishes — decision 7-A — so reading the global flag
                // here made the button look alive and silently swallow every click until the slowest
                // unrelated lane finished. The lane's own two statuses are the ones that matter, and the
                // atomic gate above already covers a second click on this instance.
                var snap = _state.Snapshot;
                if (snap.IconState == IconSyncStatus.Checking || snap.IconState == IconSyncStatus.Syncing)
                {
                    // LogWarning, not LogDebug: Debug is stripped from the shipped log, so a dropped
                    // click left no trace anywhere — the house rule ActionRouter already follows.
                    _logger?.LogWarning("Icon sync skipped — a sync is already in progress.", TraceSource);
                    return;
                }

                // #B (20-a): stamp only when a sync attempt actually PROCEEDS — stamping before the
                // busy-skip used to debounce-lock the next click even though nothing had run.
                _lastSyncAttempt = DateTime.Now;

                // Declares the user action for the ICON lane, for the whole operation. This command was
                // the only one of the five that never did, with two consequences: every status scope it
                // and IconService opened was a SilentScope, so the bar stayed blank through a download
                // that can take many seconds; and IconService's own failure dialog — which asks whether
                // the user is driving THIS lane — could never fire on a manual click.
                using (_state.BeginUserAction(BootLane.Icon))
                {

                _state.SetIconSyncStatus(IconSyncStatus.Checking);
                _logger?.LogInfo("Manual icon sync triggered by user.", TraceSource);

                // 1. Check the network first
                // 18-A: NO ConfigureAwait(false) here — everything after this await touches UI
                // (dialogs, and RefreshUi in finally writes RibbonButton properties), so the
                // continuation must resume on the UI thread. The heavy work is inside Task.Run
                // below, and nothing blocks the UI thread on this method — no deadlock risk.
                using (var scope = _statusBar.BeginScope("Connectivity"))
                {
                    scope.Update("Network", "Validating access to icon repository...");
                    await _network.RequestProbeAsync(userInvoked: true);
                }

                ct.ThrowIfCancellationRequested();

                if (!_state.Snapshot.IsOnline)
                {
                    // Shared copy: same title, same tone, same closing sentence as its four siblings.
                    // This used to be a third hand-written wording of one event.
                    Say(CommandDialogCopy.Offline(
                        "check for new icons",
                        "The ribbon keeps using the icons already downloaded."));

                    _state.SetIconSyncStatus(IconSyncStatus.Idle);
                    reachedTerminalState = true;
                    return;
                }

                // 2. Run the Sync on the ThreadPool — SynchronizationContext.Current stays null inside Task.Run
                //    so it does not hang on the UI thread even if IconService raises state events.
                // 18-A: the await itself resumes on the UI thread (no ConfigureAwait(false)) because
                // the success dialogs below and the finally-RefreshUi write UI state.
                await Task.Run(
                    async () => await _iconService.SyncIconsInBackgroundAsync(ct),
                    ct);

                // ── Phase 3 / Decision 2-A ──
                // IconCommand only notifies the user. It does not apply the icons nor invalidate the RibbonUI.
                // The single source of truth for refreshing the entire Ribbon is mbiXRibbon.HandleIconStateTransition
                // (via IconApplicationPolicy after decision 1-A).
                var postSnap = _state.Snapshot;
                reachedTerminalState = IsTerminalState(postSnap.IconState);

                // 17-A: a partial sync also ends Succeeded (the downloaded icons ARE applied), and a
                // failed RETRY of the missing-assets ledger ends UpToDate — in both cases the user must
                // still learn that some icons are missing. That note used to be appended INSIDE an
                // Information box with a warning triangle typed into the body: a dialog contradicting
                // its own icon. A shortfall is now its own Warning, raised after the outcome.
                int pending = _iconService?.PendingRetryCount ?? 0;

                if (postSnap.IconState == IconSyncStatus.Succeeded)
                {
                    Say(CommandDialogCopy.Updated(
                        "icons",
                        new[]
                        {
                            CommandDialogCopy.Detail("Downloaded", postSnap.IconsDownloaded, "icon"),
                            CommandDialogCopy.Detail("In the set", postSnap.IconsTotal, "icon"),
                        },
                        version: DisplayVersion(postSnap.IconVersion),
                        footer: "The ribbon refreshes automatically."));
                }
                else if (postSnap.IconState == IconSyncStatus.UpToDate)
                {
                    Say(CommandDialogCopy.UpToDate(
                        "icons",
                        DisplayVersion(postSnap.IconVersion),
                        postSnap.IconsTotal > 0
                            ? CommandDialogCopy.Count(postSnap.IconsTotal, "icon")
                            : null));
                }
                // else: Error/Idle — the failure state is shown by SyncIconsInBackgroundAsync itself.

                if (pending > 0)
                    Say(CommandDialogCopy.Partial(pending, "icon",
                        "They will be retried automatically on the next check."));

                // Feature: a MANUAL check always ends with a force re-apply of icons to the ribbon —
                // whether new icons were downloaded (Succeeded) or the set was already current
                // (UpToDate). This lets the user click the button to redraw icons on demand (e.g. if
                // one glitched), even when the IconApplicationPolicy would otherwise skip a no-change
                // event. Raised here (after the network check ran); the ribbon marshals to the UI thread.
                RefreshRequested?.Invoke();

                }   // end of the BootLane.Icon user-action scope
            }
            catch (OperationCanceledException)
            {
                _logger?.LogInfo("Manual icon sync cancelled (Excel shutdown or Dispose).", TraceSource);
                reachedTerminalState = true;
            }
            catch (Exception ex)
            {
                _logger?.LogError("Manual icon sync failed", ex, TraceSource);
                _state.SetIconSyncStatus(IconSyncStatus.Idle);
                reachedTerminalState = true;
            }
            finally
            {
                // #2: Force UI refresh based on the latest snapshot so the button
                // never gets stuck disabled, even if state events failed to pump.
                try { RefreshUi(_state.Snapshot); }
                catch (Exception refreshEx)
                {
                    _logger?.LogDebug($"Finally RefreshUi failed: {refreshEx.Message}", TraceSource);
                }

                // #1: Release the lifecycle guard ONLY if we reached a terminal
                // state. If we didn't (Checking/Syncing still pending), the
                // guard will be released by OnStateChanged when it sees a
                // terminal state event arrive. This closes the race window.
                if (reachedTerminalState)
                    Interlocked.Exchange(ref _syncState, 0);
            }
        }

        // ════════════════════════════════════════════════════════════════════
        // State change plumbing
        // ════════════════════════════════════════════════════════════════════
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
                // #5: Track transitions only — not every snapshot event.
                TrackTerminalTransition(snap.IconState);

                // #1: If sync is running and state just reached terminal,
                // release the lifecycle guard so the next click is accepted.
                if (_syncState == 1 && IsTerminalState(snap.IconState))
                {
                    Interlocked.Exchange(ref _syncState, 0);
                }

                // #6: Compute enabled once (single source of truth). Label/screen-tip come from the pure
                // IconButtonView; the verbose SuperTip stays command-side. Applied through the shared
                // applier (same icon-assignment path as the other buttons, 7-A).
                int percent = snap.IconsTotal > 0 ? (snap.IconsDownloaded * 100) / snap.IconsTotal : 0;
                var view = IconButtonView.From(
                    state: snap.IconState,
                    blocked: snap.IsBlockedByRequiredUpdate,
                    // Published by the ribbon when it reduces itself, cleared when it restores — so the
                    // caption can never describe a first run the user is no longer looking at.
                    firstRun: snap.IsFirstRunSetup,
                    // The full fact, not snap.IsOnline — that collapses Unknown into "not online" and
                    // made this button say "Offline Icons" before the first probe had even returned.
                    connectivity: snap.Connectivity,
                    enabled: ComputeEnabled(snap),
                    percent: percent,
                    displayVersion: DisplayVersion(snap.IconVersion));
                // The first-run caption carries a live percentage, so no fixed StateIcons key can ever
                // equal it. Name the state explicitly for that one branch and let every other state stay
                // label-keyed, the way this button has always worked.
                _applier.Apply(view, BuildIconSuperTip(snap),
                    snap.IsFirstRunSetup ? IconStates.FirstRun : null);
            }
            catch (Exception ex)
            {
                // Keep the LAST GOOD state instead of relabelling. Writing only the Label leaves
                // ScreenTip and SuperTip describing whatever was rendered before the failure, so the
                // button contradicts its own tooltip — worse than a slightly stale but internally
                // consistent one. Data, Assets and Licence already behave this way. LogWarning, not
                // LogDebug: Debug is stripped from the shipped log, so this failure left no trace at all.
                _logger?.LogWarning(
                    $"IconCommand.RefreshUi failed — keeping the last rendered state: {ex.Message}", TraceSource);
            }
        }

        // ════════════════════════════════════════════════════════════════════
        // Helpers — tooltip dispatch & state logic
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// #6 / Decision 7-A: single source of truth for button Enabled state. Delegates to the pure,
        /// unit-tested IconButtonPolicy (which now also honours the required-update block, so this
        /// command is the ONLY writer of btnSyncIcons.Enabled — mbiXRibbon no longer writes it).
        /// </summary>
        private static bool ComputeEnabled(AddinSnapshot snap)
            // Gate on the Icon LANE only (2-A): feed the policy a lane-scoped "busy" (icon lane not yet
            // finished its first pass) and a boot-independent "icon working" flag, instead of the global
            // boot IsBusy/IsIconBusy — so this button no longer waits for the whole pipeline. A check/sync
            // in flight disables the button regardless of connectivity (prevents repeat clicks offline).
            => IconButtonPolicy.ComputeEnabled(
                isBusy: !snap.IsIconReady,
                isIconBusy: snap.IconState == IconSyncStatus.Checking || snap.IconState == IconSyncStatus.Syncing,
                isBlockedByRequiredUpdate: snap.IsBlockedByRequiredUpdate);

        // Verbose SuperTip — command-side (dynamic: version, progress, integrity, last-check). Mirrors
        // the SAME state order as IconButtonView.From so the tooltip always matches the rendered label.
        private string BuildIconSuperTip(AddinSnapshot snap)
        {
            if (snap.IsBlockedByRequiredUpdate)
                return "A required add-in update must be installed before icon actions are available.";
            if (snap.IsFirstRunSetup) return BuildFirstRunTip(snap);
            if (snap.IconState == IconSyncStatus.Checking) return BuildCheckingTip(snap);
            if (snap.IconState == IconSyncStatus.Syncing) return BuildSyncingTip(snap);
            if (!snap.IsOnline) return BuildOfflineTip(snap);
            if (snap.IconState == IconSyncStatus.Cached) return BuildCachedTip(snap);
            if (snap.IconState == IconSyncStatus.Error) return BuildErrorTip(snap);
            if (snap.IconState == IconSyncStatus.Succeeded) return BuildSucceededTip(snap);
            if (snap.IconState == IconSyncStatus.UpToDate) return BuildUpToDateTip(snap);
            return BuildIdleTip(snap);
        }

        /// <summary>
        /// #5: Only updates trackers on actual state transitions into a
        /// terminal state — not on every duplicate event.
        /// </summary>
        private void TrackTerminalTransition(IconSyncStatus currentState)
        {
            // Only act when the state CHANGES into a terminal value.
            if (currentState == _lastObservedState) return;

            if (currentState == IconSyncStatus.Succeeded)
            {
                _lastSuccessfulSync = DateTime.Now;
                _lastSyncOutcome = "Updated";
                _hasEverSucceeded = true;
            }
            else if (currentState == IconSyncStatus.UpToDate)
            {
                _lastSuccessfulSync = DateTime.Now;
                _lastSyncOutcome = "Up-to-date";
                _hasEverSucceeded = true;
            }
            else if (currentState == IconSyncStatus.Error)
            {
                // Don't touch _lastSuccessfulSync — we want to report the
                // *last successful* one, not the failed attempt.
                _lastSyncOutcome = "Failed";
            }

            _lastObservedState = currentState;
        }

        /// <summary>
        /// A terminal state is one the state machine can rest in — sync is no longer in-flight.
        /// Used by guard-release logic. Delegates to the pure, unit-tested IconButtonPolicy.
        /// </summary>
        private static bool IsTerminalState(IconSyncStatus state)
            => IconButtonPolicy.IsTerminalState(state);

        // ════════════════════════════════════════════════════════════════════
        // SuperTip builders — one per state. Pure: no side effects. Return the verbose tooltip only
        // (label/screen-tip now come from the pure IconButtonView).
        // ════════════════════════════════════════════════════════════════════

        private string BuildCheckingTip(AddinSnapshot snap)
        {
            return "Contacting the icon repository to compare versions...\n\n" +
                   $"Current local version: v.{DisplayVersion(snap.IconVersion)}\n" +
                   "This usually takes 1–3 seconds.";
        }

        /// <summary>
        /// The first-run tip. Deliberately NOT BuildSyncingTip: that one is written for someone who chose
        /// to sync icons and wants the file count and the target version. This reader has never seen the
        /// add-in, did not ask for anything, and is looking at one button on an otherwise empty ribbon —
        /// so it answers their three questions instead. How far along? How long? Is this every time?
        ///
        /// <para>
        /// NO progress bar here. There is exactly one, and it is on the label — see IconButtonView. This
        /// text carries only what the bar cannot say: the file count, which keeps moving during the four
        /// or five seconds a ten-percent segment takes to fill, and the promise that this is a one-time
        /// wait rather than how the add-in always starts.
        /// </para>
        /// </summary>
        private string BuildFirstRunTip(AddinSnapshot snap)
        {
            int total = snap.IconsTotal;
            int done = snap.IconsDownloaded;

            // Before the manifest lands there is no total, so a "0 of 0 files" line would be worse than
            // silence — it reads as nothing to do rather than not counted yet.
            string counted = total > 0 ? $"{done} of {total} files\n\n" : string.Empty;

            return counted +
                   "Setting up for first use — the icons are being downloaded once and kept on this " +
                   "computer.\n" +
                   "The rest of the ribbon appears as soon as this finishes. It will not happen again.";
        }

        private string BuildSyncingTip(AddinSnapshot snap)
        {
            int total = snap.IconsTotal;
            int done = snap.IconsDownloaded;
            int percent = total > 0 ? (done * 100) / total : 0;

            // The bar is concatenated rather than interpolated on purpose: a source-text guard proves this
            // file still renders through the shared ProgressBarText, and an interpolated call is inside a
            // string literal, which that guard scrubs away before it looks.
            return $"Progress: {done} of {total} files\n" +
                   ProgressBarText.Bracketed(percent) + "\n\n" +
                   $"Target version: v.{DisplayVersion(snap.IconVersion)}\n" +
                   "Streaming directly to local storage — please wait.";
        }

        private string BuildOfflineTip(AddinSnapshot snap)
        {
            string cachedNote = _hasEverSucceeded
                ? $"✓ Cached icons from v.{DisplayVersion(snap.IconVersion)} remain visible on the ribbon.\n\n"
                : "⚠ No icons have been synchronized yet this session.\n\n";

            return "The icon repository is currently unreachable.\n\n" +
                   cachedNote +
                   "• Check your Wi-Fi / Ethernet connection.\n" +
                   "• Click this button to re-scan for connectivity.\n\n" +
                   FormatLastCheck();
        }

        private string BuildCachedTip(AddinSnapshot snap)
        {
            // Online but the repository was not verified this attempt — the ribbon shows cached icons.
            return "Using cached icons — the repository was not verified this attempt.\n\n" +
                   $"Cached version: v.{DisplayVersion(snap.IconVersion)}\n\n" +
                   "The icons on the ribbon are from the local cache.\n" +
                   "Click to check the repository for a newer icon set.\n\n" +
                   FormatLastCheck();
        }

        private string BuildErrorTip(AddinSnapshot snap)
        {
            string cachedNote = _hasEverSucceeded
                ? $"✓ Cached icons from v.{DisplayVersion(snap.IconVersion)} remain active.\n\n"
                : "";

            return "An error occurred during the last icon synchronization.\n\n" +
                   "Common causes:\n" +
                   "• Firewall blocking raw.githubusercontent.com\n" +
                   "• Storage access denied (%AppData%\\mbiXaddin\\Icons)\n" +
                   "• Partial download from poor connectivity\n\n" +
                   cachedNote +
                   FormatLastCheck() +
                   "\nClick to retry manual synchronization.";
        }

        private string BuildSucceededTip(AddinSnapshot snap)
        {
            return $"Latest sync downloaded a new icon set.\n\n" +
                   $"Version: v.{DisplayVersion(snap.IconVersion)}\n" +
                   BuildIntegritySection(snap) +
                   $"\n{FormatLastCheck()}";
        }

        private string BuildUpToDateTip(AddinSnapshot snap)
        {
            return $"You have the latest icon set (v.{DisplayVersion(snap.IconVersion)}), verified with the repository.\n\n" +
                   BuildIntegritySection(snap) +
                   $"\n{FormatLastCheck()}\n\n" +
                   "Click to check the repository for a newer icon set.";
        }

        private string BuildIdleTip(AddinSnapshot snap)
        {
            return "No icon synchronization has run in this session.\n\n" +
                   $"Current local version: v.{DisplayVersion(snap.IconVersion)}\n\n" +
                   "Click to check for updated icons now.";
        }

        // ════════════════════════════════════════════════════════════════════
        // Formatting helpers
        // ════════════════════════════════════════════════════════════════════

        private string BuildIntegritySection(AddinSnapshot snap)
        {
            // 17-A: surface the retry ledger — IconsMissing only counts BUTTON-bound icons, so
            // undownloadable PreloadAssets/state-variants would otherwise be invisible here.
            int pending = _iconService?.PendingRetryCount ?? 0;
            string pendingLine = pending > 0
                ? $"   •   ⚠ Assets pending retry: {pending} (manifest defect — see log)\n"
                : "";

            return
                "System integrity:\n" +
                $"   •   Buttons linked: {snap.IconsFound}\n" +
                $"   •   Buttons missing: {snap.IconsMissing}\n" +
                $"   •   Extra icons: {snap.IconsOrphan}\n" +
                pendingLine;
        }

        private string FormatLastCheck()
        {
            if (_lastSuccessfulSync.HasValue)
            {
                // 20-b: invariant lowering — culture-sensitive ToLower() can corrupt the fixed
                // English outcome words under e.g. the Turkish-I casing rules.
                string outcome = _lastSyncOutcome ?? "verified";
                return $"Last {outcome.ToLowerInvariant()}: {_lastSuccessfulSync.Value:dd MMM, hh:mm tt}";
            }
            return "Last verified: not yet this session";
        }

        private static string DisplayVersion(string version)
        {
            if (string.IsNullOrWhiteSpace(version) || version == "0.0")
                return "unknown";
            return version;
        }


        // ════════════════════════════════════════════════════════════════════
        // Disposal — cancel in-flight sync and release resources [#A]
        // ════════════════════════════════════════════════════════════════════
        public void Dispose()
        {
            try
            {
                // #A: Cancel any in-flight sync so Excel shutdown doesn't
                // wait for a stuck HTTP download.
                if (_cts != null)
                {
                    try { _cts.Cancel(); } catch { /* already disposed */ }
                    _cts.Dispose();
                    _cts = null;
                }
            }
            catch (Exception ex)
            {
                _logger?.LogDebug($"Dispose CTS error: {ex.Message}", TraceSource);
            }

            try
            {
                if (_state != null) _state.Changed -= OnStateChanged;
                RefreshRequested = null;
            }
            catch (Exception ex)
            {
                _logger?.LogDebug($"Dispose unsubscribe error: {ex.Message}", TraceSource);
            }
        }
    }
}