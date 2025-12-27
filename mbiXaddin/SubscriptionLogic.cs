using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Office.Tools.Ribbon;
using mbiXaddin.Core;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Security;
using mbiXaddin.Infrastructure.UI;

namespace mbiXaddin.UI.Commands
{
    /// <summary>
    /// Contract for the Subscription Command.
    /// </summary>
    public interface ISubscriptionCommand : IDisposable
    {
        void Initialize();
        Task ExecuteAsync();
    }

    public sealed class SubscriptionCommand : ISubscriptionCommand
    {
        private const string SourceName = "SubCommand";
        private readonly RibbonButton _btn;
        private readonly ILicenseService _license;
        private readonly INetworkMonitor _network;
        private readonly IAddinState _state;
        private readonly IStatusBarService _statusBar;
        private readonly ILoggerService _logger;

        private readonly SynchronizationContext _uiContext;
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
        private readonly string _hwid;

        public SubscriptionCommand(
            RibbonButton button,
            ILicenseService license,
            INetworkMonitor network,
            IAddinState state,
            IStatusBarService statusBar,
            IDeviceFingerprintService device,
            ILoggerService logger)
        {
            _btn = button ?? throw new ArgumentNullException(nameof(button));
            _license = license ?? throw new ArgumentNullException(nameof(license));
            _network = network ?? throw new ArgumentNullException(nameof(network));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _statusBar = statusBar ?? throw new ArgumentNullException(nameof(statusBar));
            _logger = logger;

            _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
            _hwid = device.GetDeviceID() ?? "N/A";

            // Subscribe to global state changes
            _state.Changed += OnStateChanged;

            // Initial UI Sync
            RefreshUi(_state.Snapshot);
        }

        public void Initialize()
        {
            // Background silent check on startup
            _ = Task.Run(async () => {
                try { await _license.CheckLicenseAsync().ConfigureAwait(false); } catch { }
            });
        }

        public async Task ExecuteAsync()
        {
            using (_state.BeginUserAction()) // Notifies system that UI feedback is required
            {
                // Prevent double-clicks
                if (!await _gate.WaitAsync(0)) return;

                try
                {
                    _logger?.LogInfo("User requested manual subscription sync.");

                    // 1. Force connectivity probe (User might have fixed their internet)
                    _statusBar.SetMessage("Re-checking network status...");
                    await _network.RequestProbeAsync(userInvoked: true).ConfigureAwait(false);

                    if (!_state.Snapshot.IsOnline)
                    {
                        ShowManagedDialog("Connectivity Required",
                            "A stable internet connection is needed to verify your subscription tier.\n\n" +
                            "Please check your cables/WiFi and try again.", MessageBoxIcon.Warning);
                        return;
                    }

                    // 2. Force License Server Sync (Check for plan upgrades)
                    _statusBar.SetMessage("Synchronizing plan with secure server...");
                    await _license.CheckLicenseAsync(forceRefresh: true).ConfigureAwait(false);

                    var snap = _state.Snapshot;
                    if (snap.IsLicenseActive)
                    {
                        ShowManagedDialog("Subscription Verified",
                            $"🌟 Welcome, {snap.License.User.RegisteredName}!\n\n" +
                            $"Plan: {snap.License.User.Tier}\n" +
                            $"Expires: {snap.License.User.ExpiryDate?.ToShortDateString() ?? "Lifetime"}\n\n" +
                            "All premium features are fully unlocked.", MessageBoxIcon.Information);
                    }
                    else
                    {
                        ShowManagedDialog("Activation Required",
                            "No active license found for this device.\n\n" +
                            "Your Device ID has been copied to clipboard. Please send it to support for activation.", MessageBoxIcon.Exclamation);
                    }
                }
                catch (Exception ex)
                {
                    _logger?.LogError("Manual sync failed", ex);
                }
                finally { _gate.Release(); }
            }
        }

        private void OnStateChanged(AddinSnapshot snap)
        {
            // Marshal UI updates to the Excel Main Thread
            _uiContext.Post(_ => RefreshUi(snap), null);
        }

        private void RefreshUi(AddinSnapshot snap)
        {
            try
            {
                // Never disable the button during startup to avoid "Dead UI"
                // Only disable if a critical background sync is already in progress
                _btn.Enabled = !snap.IsBusy;

                var user = snap.License.User;

                if (snap.IsBusy)
                {
                    _btn.Label = "Syncing...";
                    _btn.ScreenTip = "Verifying Identity...";
                }
                else if (snap.IsLicenseActive)
                {
                    _btn.Label = $"🌟 {user.Tier}";
                    _btn.ScreenTip = $"Licensed to: {user.RegisteredName}";
                }
                else
                {
                    _btn.Label = "Activate";
                    _btn.ScreenTip = "Subscription Required";
                }

                _btn.SuperTip = BuildDetailedSuperTip(snap);
            }
            catch (Exception ex) { _logger?.LogDebug($"UI Refresh error: {ex.Message}"); }
        }

        private string BuildDetailedSuperTip(AddinSnapshot snap)
        {
            var user = snap.License.User;
            string netStatus = snap.IsOnline ? "Online ✅" : "Offline ❌";

            if (snap.IsBusy)
                return "Connecting to Server...\n\nUpdating your credentials and subscription tier. This only takes a few seconds.";

            if (snap.IsLicenseActive)
            {
                return $"Plan: {user.Tier}\n" +
                       $"User: {user.RegisteredName}\n" +
                       $"Expires: {user.ExpiryDate?.ToShortDateString() ?? "Lifetime"}\n" +
                       $"Region: {user.RegionCode}\n" +
                       $"Connectivity: {netStatus}\n\n" +
                       $"Device ID: {_hwid}\n\n" +
                       "Click to view details or re-sync your account.";
            }

            return $"Plan: Free / Unactivated\n" +
                   $"Connectivity: {netStatus}\n" +
                   $"Status: {snap.GetStatusDescription()}\n\n" +
                   "Access Restricted: Unlock automated tools and premium features by activating your license.\n\n" +
                   "Click here to attempt activation or copy your Device ID.";
        }

        private void ShowManagedDialog(string title, string content, MessageBoxIcon icon)
        {
            // 1. Indicate in StatusBar that a dialog is waiting
            _statusBar.SetMessage("Action Required: Please check the dialog box...");

            // 2. Safe Clipboard copy (STA Thread)
            var t = new Thread(() => { try { Clipboard.SetText(_hwid); } catch { } });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();

            // 3. Show Modal Dialog
            MessageBox.Show(content, title, MessageBoxButtons.OK, icon);

            // 4. Clear status
            _statusBar.Clear();
        }

        public void Dispose()
        {
            _state.Changed -= OnStateChanged;
            _gate.Dispose();
        }
    }
}