using mbiXaddin.Core;
using mbiXaddin.Bootstrap;
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Excel = Microsoft.Office.Interop.Excel;
using mbiXaddin.Infrastructure.UI;
using mbiXaddin.UI.TaskPane;


namespace mbiXaddin
{
    public partial class ThisAddIn
    {
        private int _isShutdownProcessed = 0;

        /// <summary>
        /// Entry point when Excel loads the add-in.
        /// The golden rule: this method must never throw any exception.
        /// </summary>
        private void ThisAddIn_Startup(object sender, EventArgs e)
        {
            Debug.WriteLine("[TRACE] ThisAddIn_Startup fired by Excel.");

            // ── Global Safety Nets — MUST be first before any other code ──
            // Prevents Excel from automatically disabling the Add-in (hard-disable) on any uncaught exception.
            // Without this: any Task.Run without try/catch = the Add-in disappears from the Ribbon.
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
            TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

            try
            {
                MessageFilter.Register();
                Bootstrapper.Initialize(this.Application);

                var taskPaneManager = AddinServices.Get<ITaskPaneManager>();
                taskPaneManager.Attach(this.CustomTaskPanes);
            }
            catch (Exception ex)
            {
                // Catch everything — if we reach here the system is in a bad state
                // but most importantly: we never allow the exception to reach Excel
                Debug.WriteLine($"[CRITICAL] {Identity.StorageKey} failed to start: {ex}");
#if DEBUG
                try
                {
                    System.Windows.Forms.MessageBox.Show(
                        Identity.Product + " Initialization Error:\n" + ex.Message,
                        "Startup Error",
                        System.Windows.Forms.MessageBoxButtons.OK,
                        System.Windows.Forms.MessageBoxIcon.Error);
                }
                catch { /* even MessageBox may fail — ignore */ }
#endif
            }
        }

        /// <summary>
        /// Exit point when Excel closes or the add-in is disabled.
        /// </summary>
        private void ThisAddIn_Shutdown(object sender, EventArgs e)
        {
            // Ensure the shutdown logic runs only once
            if (Interlocked.Exchange(ref _isShutdownProcessed, 1) == 1) return;

            try
            {
                // 1. Shut down the Ribbon first (unhook events + clean up commands)
                ShutdownRibbon();

                // 2. Shut down all services and background tasks
                Bootstrapper.Shutdown();

                // 3. Remove the COM filter (last thing)
                MessageFilter.Revoke();

                // 4. Unbind the global handlers
                AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
                TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Shutdown Error: " + ex.Message);
            }
        }

        // ═══════════════════════════════════════════════════════════
        // Global Exception Safety Nets
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// Catches any unhandled exception on any thread.
        /// Without this, the exception reaches Excel and the add-in is hard-disabled.
        /// </summary>
        private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs args)
        {
            var ex = args.ExceptionObject as Exception;
            Debug.WriteLine($"[FATAL] Unhandled exception: {ex?.Message}");
            try
            {
                if (AddinServices.IsInitialized)
                {
                    AddinServices.Get<Core.Logging.ILoggerService>()
                        ?.LogCritical("Unhandled domain exception caught by global handler.", ex, "GlobalHandler");

                    // Persist SYNCHRONOUSLY to the telemetry outbox: the funnel bridge is async and
                    // would not survive the imminent process termination, so report it directly here
                    // (the outbox INSERT is synchronous; the row is sent on the next launch).
                    AddinServices.Get<Infrastructure.Telemetry.ITelemetryService>()
                        ?.TrackException(ex, "GlobalHandler (unhandled)", "FATAL");
                }
            }
            catch { /* Logger/telemetry may be dead — swallow to protect Excel */ }
        }

        /// <summary>
        /// Catches any Task that faulted without an await/ContinueWith.
        /// SetObserved() prevents a process crash on .NET 4.x (ThrowUnobservedTaskExceptions).
        /// </summary>
        private static void OnUnobservedTaskException(object sender, UnobservedTaskExceptionEventArgs args)
        {
            args.SetObserved(); // critical: prevents a full process crash
            Debug.WriteLine($"[WARN] Unobserved task exception: {args.Exception?.InnerException?.Message}");
            var ex = args.Exception?.InnerException ?? args.Exception;
            try
            {
                if (AddinServices.IsInitialized)
                {
                    AddinServices.Get<Core.Logging.ILoggerService>()
                        ?.LogError("Unobserved task exception caught by global handler.", ex, "GlobalHandler");

                    // Persist synchronously to the telemetry outbox (see OnUnhandledException).
                    AddinServices.Get<Infrastructure.Telemetry.ITelemetryService>()
                        ?.TrackException(ex, "GlobalHandler (unobserved task)", "ERROR");
                }
            }
            catch { /* Logger/telemetry may be dead */ }
        }

        /// <summary>
        /// Clean up the Ribbon safely.
        /// </summary>
        private void ShutdownRibbon()
        {
            try
            {
                var ribbons = Globals.Ribbons;
                if (ribbons?.mbiXRibbon != null)
                {
                    ribbons.mbiXRibbon.Shutdown();
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Ribbon Shutdown Error: " + ex.Message);
            }
        }

        #region VSTO generated code
        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InternalStartup()
        {
            this.Startup += new EventHandler(ThisAddIn_Startup);
            this.Shutdown += new EventHandler(ThisAddIn_Shutdown);
        }
        #endregion
    }
}