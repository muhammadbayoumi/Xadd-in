using mbiXaddin.Core;
using mbiXaddin.Core.Bootstrap;
using mbiXaddin.UI.Commands;
using mbiXaddin.Infrastructure.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Office.Tools.Ribbon;
using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace mbiXaddin
{
    public partial class mbiXRibbon
    {
        private const string SourceName = "Ribbon";
        private ISubscriptionCommand _subCommand;
        private IAddinState _state;

        /// <summary>
        /// Ribbon load handler: Wires UI controls and subscribes to global state.
        /// </summary>
        private void mbiXRibbon_Load(object sender, RibbonUIEventArgs e)
        {
            try
            {
                if (!AddinServices.IsInitialized) return;

                // 1. Get State Service and subscribe to changes
                _state = AddinServices.Get<IAddinState>();
                _state.Changed += OnGlobalStateChanged;

                // 2. Initialize Commands
                _subCommand = ActivatorUtilities.CreateInstance<SubscriptionCommand>(
                    AddinServices.Provider,
                    this.btnSubscription
                );

                _subCommand.Initialize();

                // 3. Initial UI Sync
                ApplyStateToControls(_state.Snapshot);
            }
            catch (Exception ex)
            {
                var logger = AddinServices.Provider?.GetService<ILoggerService>();
                logger?.LogError("Ribbon initialization failed", ex, SourceName);
            }
        }

        /// <summary>
        /// Global handler for state changes.
        /// </summary>
        private void OnGlobalStateChanged(AddinSnapshot snap)
        {
            // Marshalling to UI thread is essential for Ribbon controls
            // In VSTO, Ribbon controls sometimes handle this, but explicit check is safer
            ApplyStateToControls(snap);
        }

        /// <summary>
        /// THE GENERAL FUNCTION: Disables/Enables all buttons based on system busy state.
        /// </summary>
        private void ApplyStateToControls(AddinSnapshot snap)
        {
            // Determine if the UI should be interactive
            bool canInteract = !snap.IsBusy;

            // Apply to all primary buttons
            this.btnSubscription.Enabled = canInteract;

            // If you add more buttons in the future, add them here:
            // this.btnSyncData.Enabled = canInteract;
            // this.btnExport.Enabled = canInteract;

            // Logging state change for debugging
            if (snap.IsBusy)
                Debug.WriteLine("[Ribbon] UI locked - System is busy.");
        }

        private void btnSubscription_Click(object sender, RibbonControlEventArgs e)
        {
            if (_subCommand == null) return;

            Task.Run(async () =>
            {
                try { await _subCommand.ExecuteAsync().ConfigureAwait(false); }
                catch (Exception ex) { Debug.WriteLine($"[Ribbon] Click error: {ex.Message}"); }
            });
        }

        public void Shutdown()
        {
            try
            {
                if (_state != null) _state.Changed -= OnGlobalStateChanged;
                _subCommand?.Dispose();
                _subCommand = null;
            }
            catch { }
        }
    }
}