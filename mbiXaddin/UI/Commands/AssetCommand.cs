/* ========================================================================================================
 * FILE: AssetCommand.cs
 * NAMESPACE: mbiXaddin.UI.Commands
 * --------------------------------------------------------------------------------------------------------
 * The "Assets" toolbar button: check the manifest, download whatever changed, and say what happened.
 *
 * WHAT THIS FILE DOES NOT DO, ON PURPOSE:
 *   - It does not write ribbon properties. RibbonButtonApplier is the single COM adapter for that
 *     (Decision 7-A) and it clamps every text to the ribbon's 1024-char limit — a first version of this
 *     command hand-wrote Label/ScreenTip/SuperTip/Enabled and skipped the clamp, so a long exception
 *     message in a SuperTip would have thrown mid-write and left Enabled stale.
 *   - It does not decide wording. AssetButtonView (Core/UI) is a pure function from outcome to caption,
 *     unit-testable without Excel, exactly as IconButtonView is for the Sync Icons button.
 *   - It does not marshal to the UI thread. Per the rule IconCommand writes down as 18-A, the await
 *     deliberately does NOT use ConfigureAwait(false), so the continuation resumes on the UI thread and
 *     the heavy work sits inside Task.Run. An earlier version did the opposite and then grew a private
 *     OnUi/Guarded marshaller to solve the problem it had just created.
 * ======================================================================================================== */

using mbiXaddin.Core.Assets;
using mbiXaddin.Core.Logging;
using mbiXaddin.Core.UI;                  // AssetButtonView / AssetStates
using mbiXaddin.Infrastructure.Icon;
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
        private const string ControlName = "btnSyncAssets";

        private readonly RibbonButton _btn;
        private readonly IAssetService _assets;
        private readonly INetworkMonitor _network;
        private readonly ILoggerService _log;
        private readonly RibbonButtonApplier _applier;

        private int _isRunning;
        private bool _disposed;

        public AssetCommand(
            RibbonButton button,
            IAssetService assets,
            INetworkMonitor network,
            IIconService icons,
            ILoggerService logger)
        {
            _btn = button ?? throw new ArgumentNullException(nameof(button));
            _assets = assets;
            _network = network;
            _log = logger;
            _applier = new RibbonButtonApplier(_btn, ControlName, icons, logger);

            _btn.Click += OnClick;
            if (_assets != null) _assets.Changed += OnAssetsChanged;

            Show(AssetButtonView.Idle(_assets?.LocalVersion));
        }

        private void OnClick(object sender, RibbonControlEventArgs e) => _ = ExecuteAsync();

        /// <summary>
        /// A background check (Lane D) downloaded something, so the resting caption is now stale.
        /// Ignored while a click-driven check is in flight — that run will report the truth itself, and
        /// repainting mid-check would wipe "Checking Assets..." and re-enable the button under the user.
        /// </summary>
        private void OnAssetsChanged()
        {
            if (Volatile.Read(ref _isRunning) == 1) return;
            Show(AssetButtonView.Idle(_assets?.LocalVersion));
        }

        public async Task ExecuteAsync()
        {
            if (_assets == null || _disposed) return;

            // Single-flight. The button is also disabled below, but this covers the startup lane and a
            // double-click racing each other.
            if (Interlocked.Exchange(ref _isRunning, 1) == 1) return;

            try
            {
                Show(AssetButtonView.Checking());

                if (_network != null && !_network.Current.IsOnline)
                {
                    // Not a failure — the downloaded copies are still the answer. The button stays
                    // ENABLED so the user can retry the moment they are back, the same rule
                    // IconButtonPolicy applies to Sync Icons.
                    _log?.LogInfo("Asset check skipped — offline.", SourceName);
                    Show(AssetButtonView.Offline());
                    return;
                }

                // 18-A: no ConfigureAwait(false). Everything after this await writes ribbon properties,
                // so the continuation must resume on the UI thread; the work itself is inside Task.Run,
                // where SynchronizationContext.Current is null, so nothing deadlocks.
                //
                // force:false — "check now" means bypass the schedule, and there is no schedule here:
                // the version compare IS the check. Forcing re-downloaded bytes that were already
                // identical and made the button report "n Assets Updated" every single click.
                var result = await Task.Run(() => _assets.CheckAndDownloadAsync(force: false));

                Show(Describe(result));
            }
            catch (Exception ex)
            {
                _log?.LogError("Asset check failed.", ex, SourceName);
                Show(AssetButtonView.CheckFailed(ex.Message));
            }
            finally
            {
                Interlocked.Exchange(ref _isRunning, 0);
            }
        }

        /// <summary>Outcome to caption. Kept next to the call so the branch order is readable.</summary>
        private static AssetButtonState Describe(AssetSyncResult r)
        {
            if (r == null) return AssetButtonView.CheckFailed(null);
            if (!r.Success) return AssetButtonView.CheckFailed(r.FailReason);
            if (r.Offline) return AssetButtonView.Offline();
            if (r.Failed > 0) return AssetButtonView.Failed(r.Failed);
            if (r.Downloaded > 0) return AssetButtonView.Updated(r.Downloaded, r.RemoteVersion);
            return AssetButtonView.UpToDate(r.LocalVersion);
        }

        /// <summary>
        /// The one place the control is written. The outcome caption STAYS until the next check or the
        /// next background change — an earlier version reverted it on a 4-second timer, which had no
        /// cancellation, so a stale callback could land between a newer check's start and its result
        /// and repaint the button with the previous outcome.
        /// </summary>
        private void Show(AssetButtonState state)
        {
            if (_disposed) return;
            _applier.Apply(state.View, state.SuperTip, state.IconState);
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
