/* ========================================================================================================
 * FILE: AssetCommand.cs
 * NAMESPACE: mbiXaddin.UI.Commands
 * --------------------------------------------------------------------------------------------------------
 * The "Assets" toolbar button: check the manifest, download whatever changed, and say what happened.
 *
 * The sibling of IconCommand, and deliberately much smaller. IconCommand carries the icon engine's own
 * readiness policy, its manifest state and its re-apply signal; this button has one job and no state of
 * its own — every answer comes from the AssetSyncResult the service already returns.
 *
 * The caption is the whole UI. It reports the outcome and then settles back to the version on disk, so a
 * glance says both "did that work" and "what do I have".
 * ======================================================================================================== */

using mbiXaddin.Core;
using mbiXaddin.Core.Assets;
using mbiXaddin.Core.Logging;
using mbiXaddin.Infrastructure.Icon;      // IIconService — the manifest decides each state's icon
using mbiXaddin.Infrastructure.Network;
using Microsoft.Office.Tools.Ribbon;
using System;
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

        /// <summary>How long the outcome stays on the button before it settles back to the version.</summary>
        private const int OutcomeDwellMs = 4000;

        /// <summary>The control this command owns, as named in icons_map.json.</summary>
        private const string ControlName = "btnSyncAssets";

        // State keys, NOT labels. The captions carry counts ("3 Assets Updated"), so there is no fixed
        // string StateIcons could match on — icons_map.json keys these names instead.
        private const string StateUnprovisioned = "unprovisioned";
        private const string StateReady = "ready";
        private const string StateChecking = "checking";
        private const string StateUpdated = "updated";
        private const string StateUpToDate = "uptodate";
        private const string StateOffline = "offline";
        private const string StateFailed = "failed";

        private readonly RibbonButton _btn;
        private readonly IAssetService _assets;
        private readonly INetworkMonitor _network;
        private readonly IAddinState _state;
        private readonly IIconService _icons;
        private readonly ILoggerService _log;

        private readonly SynchronizationContext _ui;
        private string _appliedState;   // last icon state applied, so an unchanged render costs no COM write
        private int _isRunning;
        private bool _disposed;

        public AssetCommand(
            RibbonButton button,
            IAssetService assets,
            INetworkMonitor network,
            IAddinState state,
            IIconService icons,
            ILoggerService logger)
        {
            _btn = button ?? throw new ArgumentNullException(nameof(button));
            _assets = assets;
            _network = network;
            _state = state;
            _icons = icons;
            _log = logger;

            // Captured at construction, which happens on the UI thread during ribbon init — the check
            // itself finishes on a background thread and must come back here to touch the button.
            _ui = SynchronizationContext.Current;

            _btn.Click += OnClick;
            if (_assets != null) _assets.Changed += OnAssetsChanged;

            ShowIdle();
        }

        private void OnClick(object sender, RibbonControlEventArgs e) => _ = ExecuteAsync();

        /// <summary>A background check that downloaded something should update the caption too.</summary>
        private void OnAssetsChanged() => OnUi(ShowIdle);

        public async Task ExecuteAsync()
        {
            if (_assets == null) return;

            // One check at a time. The button is disabled below as well; this also covers the
            // background lane and a double-click racing each other.
            if (Interlocked.Exchange(ref _isRunning, 1) == 1) return;

            try
            {
                OnUi(() =>
                {
                    SetEnabled(false);
                    _btn.Label = "Checking Assets...";
                    _btn.ScreenTip = "Checking for newer asset files";
                    _btn.SuperTip = "Comparing the published manifest against what is installed.";
                    ApplyIconState(StateChecking);
                });

                if (_network != null && !_network.Current.IsOnline)
                {
                    // Not a failure: the downloaded copies are still the answer. The button stays
                    // ENABLED so the user can retry the moment they are back — same rule as Sync Icons.
                    OnUi(() => Settle("Assets Offline", "No connection — the installed files are still in use.", StateOffline));
                    _log?.LogInfo("Asset check skipped — offline.", SourceName);
                    return;
                }

                // force:true — this is a user asking "check now", so the version shortcut is exactly
                // what they are trying to bypass. The background lane uses force:false.
                var result = await _assets.CheckAndDownloadAsync(force: true).ConfigureAwait(false);

                string caption, detail, iconState;
                if (!result.Success)
                {
                    caption = "Assets Check Failed";
                    detail = result.FailReason ?? "The check could not be completed.";
                    iconState = StateFailed;
                }
                else if (result.Offline)
                {
                    caption = "Assets Offline";
                    detail = "No connection — the installed files are still in use.";
                    iconState = StateOffline;
                }
                else if (result.Failed > 0)
                {
                    caption = $"{Count(result.Failed, "Asset")} Failed";
                    detail = $"{Count(result.Failed, "file")} could not be downloaded. The previous " +
                             "copies are untouched — try again when the connection is steady.";
                    iconState = StateFailed;
                }
                else if (result.Downloaded > 0)
                {
                    caption = $"{Count(result.Downloaded, "Asset")} Updated";
                    detail = $"{Count(result.Downloaded, "file")} refreshed to version {result.RemoteVersion}.";
                    iconState = StateUpdated;
                }
                else
                {
                    caption = "Assets Up to Date";
                    detail = $"Nothing to fetch — already on version {result.LocalVersion}.";
                    iconState = StateUpToDate;
                }

                OnUi(() => Settle(caption, detail, iconState));
            }
            catch (Exception ex)
            {
                _log?.LogError("Asset check failed.", ex, SourceName);
                OnUi(() => Settle("Assets Check Failed", ex.Message, StateFailed));
            }
            finally
            {
                Interlocked.Exchange(ref _isRunning, 0);
            }
        }

        // ── Caption ─────────────────────────────────────────────────────────────────────────────────
        //
        // Every caption says "Asset(s)" and none says "data". The Data split-button next to this one
        // already owns that word for the SYNC pipeline ("Syncing Data...", "Data Updated"), and two
        // neighbouring buttons both reporting on "data" would be read as one feature misbehaving.
        //
        // Counts are written out with the noun agreeing — "1 Asset Updated", "3 Assets Updated" —
        // because "1 Assets" reads like a bug in the very control whose job is to inspire confidence.

        /// <summary>"1 Asset" / "3 Assets" — the count with its noun agreeing.</summary>
        private static string Count(int n, string noun) => n == 1 ? $"1 {noun}" : $"{n} {noun}s";

        /// <summary>
        /// Switches the button to the icon its manifest entry gives for this state.
        ///
        /// A STATE key, not the label: the captions carry counts ("3 Assets Updated"), so there is no
        /// fixed string for StateIcons to match on. icons_map.json still decides which file each state
        /// uses — changing an icon stays a manifest edit. Same mechanism the notification menu uses.
        /// </summary>
        private void ApplyIconState(string state)
        {
            if (_icons == null || state == _appliedState) return;

            _icons.RefreshIconForControl(_btn, ControlName, state);
            _appliedState = state;
        }

        /// <summary>Shows the outcome briefly, then returns to the resting caption.</summary>
        private void Settle(string outcome, string detail, string iconState)
        {
            SetEnabled(true);
            _btn.Label = outcome;
            _btn.ScreenTip = outcome;
            _btn.SuperTip = detail;
            ApplyIconState(iconState);

            // Fire-and-forget: the outcome is transient information, and if the add-in is torn down
            // before it elapses the disposed guard in OnUi drops the callback.
            _ = Task.Delay(OutcomeDwellMs).ContinueWith(_ => OnUi(ShowIdle), TaskScheduler.Default);
        }

        /// <summary>Resting caption — provisioned or not, and the version behind it.</summary>
        private void ShowIdle()
        {
            string version = _assets?.LocalVersion;
            bool provisioned = !string.IsNullOrEmpty(version);

            SetEnabled(true);
            _btn.Label = provisioned ? "Assets Ready" : "Get Assets";
            _btn.ScreenTip = provisioned ? "Check for newer asset files" : "Download the asset files";
            _btn.SuperTip = provisioned
                ? $"Reference files, version {version}. These are fetched rather than installed, so " +
                  "they can be corrected without shipping a new add-in. Click to check for a newer set."
                : "The reference files have not been downloaded yet. They are fetched rather than " +
                  "installed, which keeps the add-in small. Click to get them.";
            ApplyIconState(provisioned ? StateReady : StateUnprovisioned);
        }

        /// <summary>
        /// The one place Enabled is written. A required update hard-locks the whole ribbon, and the
        /// sweep in ApplyStateToControls records what it switched off so it can restore exactly that —
        /// so the settle timer firing four seconds later must not quietly re-enable this button behind
        /// the block's back.
        /// </summary>
        private void SetEnabled(bool enabled)
        {
            if (enabled && _state?.Snapshot?.IsBlockedByRequiredUpdate == true) return;
            _btn.Enabled = enabled;
        }

        /// <summary>
        /// Runs an action on the UI thread. Every caption write goes through here because the check
        /// completes on a background thread, and a ribbon control may only be touched from the UI one.
        /// </summary>
        private void OnUi(Action action)
        {
            if (_disposed) return;

            try
            {
                if (_ui != null && SynchronizationContext.Current != _ui) _ui.Post(_ => Guarded(action), null);
                else Guarded(action);
            }
            catch (Exception ex)
            {
                _log?.LogWarning($"Asset button update skipped: {ex.Message}", SourceName);
            }
        }

        private void Guarded(Action action)
        {
            if (_disposed) return;
            try { action(); }
            catch (Exception ex) { _log?.LogWarning($"Asset button update failed: {ex.Message}", SourceName); }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _btn.Click -= OnClick;
            if (_assets != null) _assets.Changed -= OnAssetsChanged;
        }
    }
}
