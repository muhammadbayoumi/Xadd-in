/* ========================================================================================================
 * FILE: AssetCommand.cs
 * NAMESPACE: mbiXaddin.UI.Commands
 * --------------------------------------------------------------------------------------------------------
 * The "Data Assets" toolbar button: check the manifest, download whatever changed, and say what happened.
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

        private readonly RibbonButton _btn;
        private readonly IAssetService _assets;
        private readonly INetworkMonitor _network;
        private readonly ILoggerService _log;

        private readonly SynchronizationContext _ui;
        private int _isRunning;
        private bool _disposed;

        public AssetCommand(
            RibbonButton button,
            IAssetService assets,
            INetworkMonitor network,
            ILoggerService logger)
        {
            _btn = button ?? throw new ArgumentNullException(nameof(button));
            _assets = assets;
            _network = network;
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
                OnUi(() => { _btn.Enabled = false; _btn.Label = "Checking data..."; });

                if (_network != null && !_network.Current.IsOnline)
                {
                    // Not a failure: the downloaded copies are still the answer.
                    OnUi(() => Settle("Offline"));
                    _log?.LogInfo("Asset check skipped — offline.", SourceName);
                    return;
                }

                // force:true — this is a user asking "check now", so the version shortcut is exactly
                // what they are trying to bypass. The background lane uses force:false.
                var result = await _assets.CheckAndDownloadAsync(force: true).ConfigureAwait(false);

                string caption =
                    !result.Success ? "Check failed" :
                    result.Offline ? "Offline" :
                    result.Failed > 0 ? $"{result.Failed} failed" :
                    result.Downloaded > 0 ? $"Updated ({result.Downloaded})" :
                                             "Up to date";

                OnUi(() => Settle(caption));
            }
            catch (Exception ex)
            {
                _log?.LogError("Asset check failed.", ex, SourceName);
                OnUi(() => Settle("Check failed"));
            }
            finally
            {
                Interlocked.Exchange(ref _isRunning, 0);
            }
        }

        // ── Caption ─────────────────────────────────────────────────────────────────────────────────

        /// <summary>Shows the outcome briefly, then returns to the resting caption.</summary>
        private void Settle(string outcome)
        {
            _btn.Enabled = true;
            _btn.Label = outcome;

            // Fire-and-forget: the outcome is transient information, and if the add-in is torn down
            // before it elapses the disposed guard in OnUi drops the callback.
            _ = Task.Delay(OutcomeDwellMs).ContinueWith(_ => OnUi(ShowIdle), TaskScheduler.Default);
        }

        /// <summary>Resting caption — the version on disk, or an invitation when nothing is provisioned.</summary>
        private void ShowIdle()
        {
            string version = _assets?.LocalVersion;
            _btn.Enabled = true;
            _btn.Label = string.IsNullOrEmpty(version) ? "Get data" : $"Data {version}";
            _btn.ScreenTip = "Check for updated data files";
            _btn.SuperTip = string.IsNullOrEmpty(version)
                ? "The reference data has not been downloaded yet. Click to fetch it."
                : $"Reference data version {version}. Click to check for a newer one.";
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
