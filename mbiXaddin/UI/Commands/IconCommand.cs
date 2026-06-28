using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Icon;
using mbiXaddin.Infrastructure.Logging;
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
        Task CheckSilentAsync(CancellationToken ct = default);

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
    ///   • #3 CheckSilentAsync now honors CancellationToken, try/catches, and
    ///     skips safely when a manual sync is already running.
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

        private readonly RibbonButton _btn;
        private readonly IIconService _iconService;
        private readonly INetworkMonitor _network;
        private readonly IAddinState _state;
        private readonly IStatusBarService _statusBar;
        private readonly ILoggerService _logger;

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

            // الاشتراك في تغييرات الحالة المركزية
            _state.Changed += OnStateChanged;

            // التحديث الأولي للواجهة
            RefreshUi(_state.Snapshot);
        }

        // ════════════════════════════════════════════════════════════════════
        // ExecuteAsync — user-initiated sync
        // ════════════════════════════════════════════════════════════════════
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
                _logger?.LogDebug($"Manual sync debounced — user must wait {waitSeconds}s.", TraceSource);
                DialogHelper.ShowInfo(
                    $"Please wait {waitSeconds} second{(waitSeconds == 1 ? "" : "s")} before checking again.\n\n" +
                    "Rapid repeated syncs are throttled to reduce network load.",
                    "Too Soon");
                Interlocked.Exchange(ref _syncState, 0);
                return;
            }
            _lastSyncAttempt = DateTime.Now;

            // #A: Snapshot cancellation token for this sync — will be cancelled
            // if Dispose() runs mid-sync.
            var ct = _cts.Token;

            bool reachedTerminalState = false;

            try
            {
                var snap = _state.Snapshot;
                if (snap.IsIconBusy)
                {
                    _logger?.LogDebug("Icon sync skipped — background sync already in progress.", TraceSource);
                    return;
                }

                _state.SetIconSyncStatus(IconSyncStatus.Checking);
                _logger?.LogInfo("Manual icon sync triggered by user.", TraceSource);

                // 1. فحص الشبكة أولاً
                using (var scope = _statusBar.BeginScope("Connectivity"))
                {
                    scope.Update("Network", "Validating access to icon repository...");
                    await _network.RequestProbeAsync(userInvoked: true).ConfigureAwait(false);
                }

                ct.ThrowIfCancellationRequested();

                if (!_state.Snapshot.IsOnline)
                {
                    DialogHelper.ShowWarning(
                        "Internet connection is required to sync icons.\n\n" +
                        "The ribbon will use cached icons if available.",
                        "Connection Offline");
                    _state.SetIconSyncStatus(IconSyncStatus.Idle);
                    reachedTerminalState = true;
                    return;
                }

                // 2. تشغيل الـ Sync في ThreadPool — SynchronizationContext.Current يبقى null داخل Task.Run
                //    فلا تعلّق على UI thread حتى لو رفع IconService أحداث state.
                await Task.Run(
                    async () => await _iconService.SyncIconsInBackgroundAsync(ct),
                    ct).ConfigureAwait(false);

                // ── Phase 3 / Decision 2-A ──
                // IconCommand يُبلّغ المستخدم فقط. لا يُطبّق الأيقونات ولا يُبطل الـ RibbonUI.
                // مصدر الحقيقة الوحيد لتحديث كل الـ Ribbon هو mbiXRibbon.HandleIconStateTransition
                // (عبر IconApplicationPolicy بعد القرار 1-A).
                var postSnap = _state.Snapshot;
                reachedTerminalState = IsTerminalState(postSnap.IconState);

                if (postSnap.IconState == IconSyncStatus.Succeeded)
                {
                    DialogHelper.ShowInfo(
                        $"Icons have been updated to v.{DisplayVersion(postSnap.IconVersion)}.\n\n" +
                        "The ribbon will refresh automatically.",
                        "Icons Updated");
                }
                else if (postSnap.IconState == IconSyncStatus.UpToDate)
                {
                    DialogHelper.ShowInfo(
                        $"You are already using the latest icon set (v.{DisplayVersion(postSnap.IconVersion)}).",
                        "Icons Up to Date");
                }
                // else: Error/Idle — حالة الفشل تُعرَض عبر SyncIconsInBackgroundAsync نفسها.

                // Feature: a MANUAL check always ends with a force re-apply of icons to the ribbon —
                // whether new icons were downloaded (Succeeded) or the set was already current
                // (UpToDate). This lets the user click the button to redraw icons on demand (e.g. if
                // one glitched), even when the IconApplicationPolicy would otherwise skip a no-change
                // event. Raised here (after the network check ran); the ribbon marshals to the UI thread.
                RefreshRequested?.Invoke();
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
        // CheckSilentAsync — for boot pipeline / recovery paths [#3]
        // ════════════════════════════════════════════════════════════════════
        public async Task CheckSilentAsync(CancellationToken ct = default)
        {
            // Don't contend with an in-progress manual sync — skip silently.
            if (Interlocked.CompareExchange(ref _syncState, 1, 0) != 0)
            {
                _logger?.LogDebug("Silent sync skipped — manual sync in progress.", TraceSource);
                return;
            }

            bool reachedTerminalState = false;

            try
            {
                // Link caller's CT with our shutdown CT so either can cancel.
                using (var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _cts.Token))
                {
                    await _iconService.SyncIconsInBackgroundAsync(linked.Token).ConfigureAwait(false);
                }

                reachedTerminalState = IsTerminalState(_state.Snapshot.IconState);
            }
            catch (OperationCanceledException)
            {
                _logger?.LogDebug("Silent icon sync cancelled.", TraceSource);
                reachedTerminalState = true;
            }
            catch (Exception ex)
            {
                // Silent path — log only, don't surface dialogs.
                _logger?.LogWarning($"Silent icon sync failed: {ex.Message}", TraceSource);
                reachedTerminalState = true;
            }
            finally
            {
                if (reachedTerminalState)
                    Interlocked.Exchange(ref _syncState, 0);
            }
        }

        // ════════════════════════════════════════════════════════════════════
        // State change plumbing
        // ════════════════════════════════════════════════════════════════════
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
                // #5: Track transitions only — not every snapshot event.
                TrackTerminalTransition(snap.IconState);

                // #1: If sync is running and state just reached terminal,
                // release the lifecycle guard so the next click is accepted.
                if (_syncState == 1 && IsTerminalState(snap.IconState))
                {
                    Interlocked.Exchange(ref _syncState, 0);
                }

                // #6: Compute enabled once — single source of truth.
                _btn.Enabled = ComputeEnabled(snap);

                string oldLabel = _btn.Label ?? "";
                var (newLabel, newScreenTip, newSuperTip) = BuildTooltips(snap);

                _btn.Label = newLabel;
                _btn.ScreenTip = newScreenTip;
                _btn.SuperTip = newSuperTip;

                // Label-only refresh for this single button (2-A).
                if (oldLabel != newLabel && _iconService != null && _iconService.IsManifestLoaded)
                {
                    _iconService.RefreshIconForControl(_btn, _btn.Name);
                }
            }
            catch (Exception ex)
            {
                _logger?.LogDebug($"RefreshUi failure (non-fatal, button falls back to default label): {ex.Message}", TraceSource);
                _btn.Label = "Icons";
            }
        }

        // ════════════════════════════════════════════════════════════════════
        // Helpers — tooltip dispatch & state logic
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// #6: Single source of truth for button Enabled state.
        /// Pure function — depends only on snapshot, no side effects.
        /// </summary>
        private static bool ComputeEnabled(AddinSnapshot snap)
        {
            // Offline is the one state where we keep the button active so the
            // user can retry connectivity. Everything else follows the busy flag.
            if (!snap.IsOnline && !snap.IsBusy)
                return true;

            bool iconPhaseBusy =
                snap.IsIconBusy ||
                snap.IconState == IconSyncStatus.Checking ||
                snap.IconState == IconSyncStatus.Syncing;

            return !snap.IsBusy && !iconPhaseBusy;
        }

        private (string Label, string ScreenTip, string SuperTip) BuildTooltips(AddinSnapshot snap)
        {
            // Priority: busy states → offline → error → ready → idle.
            if (snap.IconState == IconSyncStatus.Checking) return BuildChecking(snap);
            if (snap.IconState == IconSyncStatus.Syncing) return BuildSyncing(snap);
            if (!snap.IsOnline) return BuildOffline(snap);
            if (snap.IconState == IconSyncStatus.Error) return BuildError(snap);
            if (snap.IconState == IconSyncStatus.Succeeded) return BuildSucceeded(snap);
            if (snap.IconState == IconSyncStatus.UpToDate) return BuildUpToDate(snap);
            return BuildIdle(snap);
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
        /// A terminal state is one the state machine can rest in — sync
        /// is no longer in-flight. Used by guard-release logic.
        /// </summary>
        private static bool IsTerminalState(IconSyncStatus state)
        {
            return state == IconSyncStatus.Succeeded
                || state == IconSyncStatus.UpToDate
                || state == IconSyncStatus.Error
                || state == IconSyncStatus.Idle;
        }

        // ════════════════════════════════════════════════════════════════════
        // Builders — one per state. Pure: no side effects.
        // ════════════════════════════════════════════════════════════════════

        private (string, string, string) BuildChecking(AddinSnapshot snap)
        {
            return (
                "Checking",
                "Checking for Icon Updates",
                "Contacting the icon repository to compare versions...\n\n" +
                $"Current local version: v.{DisplayVersion(snap.IconVersion)}\n" +
                "This usually takes 1–3 seconds."
            );
        }

        private (string, string, string) BuildSyncing(AddinSnapshot snap)
        {
            int total = snap.IconsTotal;
            int done = snap.IconsDownloaded;
            int percent = total > 0 ? (done * 100) / total : 0;

            return (
                "Syncing",
                $"Downloading Icons — {percent}%",
                $"Progress: {done} of {total} files\n" +
                $"[{BuildProgressBar(percent)}] {percent}%\n\n" +
                $"Target version: v.{DisplayVersion(snap.IconVersion)}\n" +
                "Streaming directly to local storage — please wait."
            );
        }

        private (string, string, string) BuildOffline(AddinSnapshot snap)
        {
            string cachedNote = _hasEverSucceeded
                ? $"✓ Cached icons from v.{DisplayVersion(snap.IconVersion)} remain visible on the ribbon.\n\n"
                : "⚠ No icons have been synchronized yet this session.\n\n";

            return (
                "Cached Icons",
                "Network Connection Required",
                "The icon repository is currently unreachable.\n\n" +
                cachedNote +
                "• Check your Wi-Fi / Ethernet connection.\n" +
                "• Click this button to re-scan for connectivity.\n\n" +
                FormatLastCheck()
            );
        }

        private (string, string, string) BuildError(AddinSnapshot snap)
        {
            string cachedNote = _hasEverSucceeded
                ? $"✓ Cached icons from v.{DisplayVersion(snap.IconVersion)} remain active.\n\n"
                : "";

            return (
                "Icons Error",
                "Last Sync Interrupted",
                "An error occurred during the last icon synchronization.\n\n" +
                "Common causes:\n" +
                "• Firewall blocking raw.githubusercontent.com\n" +
                "• Storage access denied (%AppData%\\mbiXaddin\\Icons)\n" +
                "• Partial download from poor connectivity\n\n" +
                cachedNote +
                FormatLastCheck() +
                "\nClick to retry manual synchronization."
            );
        }

        private (string, string, string) BuildSucceeded(AddinSnapshot snap)
        {
            return (
                "Icons Updated",
                $"New Icons Applied — v.{DisplayVersion(snap.IconVersion)}",
                $"Latest sync downloaded a new icon set.\n\n" +
                $"Version: v.{DisplayVersion(snap.IconVersion)}\n" +
                BuildIntegritySection(snap) +
                $"\n{FormatLastCheck()}"
            );
        }

        private (string, string, string) BuildUpToDate(AddinSnapshot snap)
        {
            return (
                "Icon Library",
                $"Icons Synchronized — v.{DisplayVersion(snap.IconVersion)}",
                $"All icons are cached locally and applied to the ribbon.\n\n" +
                $"Version: v.{DisplayVersion(snap.IconVersion)}\n" +
                BuildIntegritySection(snap) +
                $"\n{FormatLastCheck()}\n\n" +
                "Click to check the repository for a newer icon set."
            );
        }

        private (string, string, string) BuildIdle(AddinSnapshot snap)
        {
            return (
                "Sync Icons",
                "Icons Not Verified Yet",
                "No icon synchronization has run in this session.\n\n" +
                $"Current local version: v.{DisplayVersion(snap.IconVersion)}\n\n" +
                "Click to check for updated icons now."
            );
        }

        // ════════════════════════════════════════════════════════════════════
        // Formatting helpers
        // ════════════════════════════════════════════════════════════════════

        private string BuildIntegritySection(AddinSnapshot snap)
        {
            return
                "System integrity:\n" +
                $"   •   Buttons linked: {snap.IconsFound}\n" +
                $"   •   Buttons missing: {snap.IconsMissing}\n" +
                $"   •   Extra icons: {snap.IconsOrphan}\n";
        }

        private string FormatLastCheck()
        {
            if (_lastSuccessfulSync.HasValue)
            {
                string outcome = _lastSyncOutcome ?? "verified";
                return $"Last {outcome.ToLower()}: {_lastSuccessfulSync.Value:dd MMM, hh:mm tt}";
            }
            return "Last verified: not yet this session";
        }

        private static string DisplayVersion(string version)
        {
            if (string.IsNullOrWhiteSpace(version) || version == "0.0")
                return "unknown";
            return version;
        }

        private static string BuildProgressBar(int percent)
        {
            int bars = percent / 10;
            if (bars < 0) bars = 0;
            if (bars > 10) bars = 10;
            return new string('■', bars) + new string('□', 10 - bars);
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