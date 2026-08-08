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
        private const string ControlName = "btnSyncAssets";

        private readonly RibbonButton _btn;
        private readonly IAssetService _assets;
        private readonly IAddinState _state;
        private readonly ILoggerService _log;
        private readonly RibbonButtonApplier _applier;

        private bool _disposed;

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
            ILoggerService logger)
        {
            _btn = button ?? throw new ArgumentNullException(nameof(button));
            _assets = assets;
            _state = state;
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

            // Offline is read from the SNAPSHOT, not from INetworkMonitor — the same source and the same
            // guard IconCommand uses. Without it a click offline would sit on "Checking Assets..." for
            // the full HTTP timeout before the service could classify it.
            if (snap != null && !snap.IsOnline)
            {
                _log?.LogInfo("Asset check skipped — offline.", SourceName);
                _state.SetAssetSync(AssetSyncStatus.Offline);
                return;
            }

            try
            {
                // 18-A: no ConfigureAwait(false). The continuation touches nothing on this thread today,
                // but the rule is the file-level convention and a future line here would be a UI write.
                await Task.Run(() => _assets.CheckAndDownloadAsync(force: false));
            }
            catch (Exception ex)
            {
                // The service publishes Error for anything it catches; this is the escape hatch for
                // anything it did not, so the button cannot be left on "Checking Assets...".
                _log?.LogError("Asset check failed.", ex, SourceName);
                _state?.SetAssetSync(AssetSyncStatus.Error, error: ex.Message);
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

                string painted = status + "|" + (a?.Version ?? "none");
                if (!string.Equals(_painted, painted, StringComparison.Ordinal))
                {
                    _painted = painted;
                    _log?.LogDebug($"Assets button -> {status} (v{a?.Version ?? "none"}).", SourceName);
                }

                var view = AssetButtonView.From(
                    status: status,
                    blocked: snap?.IsBlockedByRequiredUpdate == true,
                    version: a?.Version,
                    downloaded: a?.Downloaded ?? 0,
                    failed: a?.Failed ?? 0,
                    error: a?.Error);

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
