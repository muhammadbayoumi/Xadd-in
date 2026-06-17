using mbiXaddin.Core;
using mbiXaddin.Core.Bootstrap;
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
        /// نقطة الدخول عند تحميل إكسل للإضافة.
        /// القاعدة الذهبية: هذا الميثود يجب ألا يرمي أي استثناء أبداً.
        /// </summary>
        private void ThisAddIn_Startup(object sender, EventArgs e)
        {
            Debug.WriteLine("[TRACE] ThisAddIn_Startup fired by Excel.");

            // ── Global Safety Nets — MUST be first before any other code ──
            // يمنع Excel من تعطيل الـ Add-in تلقائياً (hard-disable) عند أي استثناء غير ملتقط.
            // بدون هذا: أي Task.Run بدون try/catch = الـ Add-in يختفي من الـ Ribbon.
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
                // التقاط كل شيء — إذا وصلنا هنا فالنظام في حالة سيئة
                // لكن الأهم: لا نسمح للاستثناء بالوصول لإكسل أبداً
                Debug.WriteLine($"[CRITICAL] {Identity.TechnicalName} failed to start: {ex}");
#if DEBUG
                try
                {
                    System.Windows.Forms.MessageBox.Show(
                        Identity.ToolName + " Initialization Error:\n" + ex.Message,
                        "Startup Error",
                        System.Windows.Forms.MessageBoxButtons.OK,
                        System.Windows.Forms.MessageBoxIcon.Error);
                }
                catch { /* حتى MessageBox قد يفشل — تجاهل */ }
#endif
            }
        }

        /// <summary>
        /// نقطة الخروج عند إغلاق إكسل أو تعطيل الإضافة.
        /// </summary>
        private void ThisAddIn_Shutdown(object sender, EventArgs e)
        {
            // ضمان تشغيل منطق الإغلاق مرة واحدة فقط
            if (Interlocked.Exchange(ref _isShutdownProcessed, 1) == 1) return;

            try
            {
                // 1. إغلاق الـ Ribbon أولاً (فك الأحداث + تنظيف الكوماندات)
                ShutdownRibbon();

                // 2. إغلاق كافة الخدمات والمهام الخلفية
                Bootstrapper.Shutdown();

                // 3. إزالة فلتر COM (آخر شيء)
                MessageFilter.Revoke();

                // 4. فك ربط الـ global handlers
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
                    AddinServices.Get<Infrastructure.Logging.ILoggerService>()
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
                    AddinServices.Get<Infrastructure.Logging.ILoggerService>()
                        ?.LogError("Unobserved task exception caught by global handler.", ex, "GlobalHandler");

                    // Persist synchronously to the telemetry outbox (see OnUnhandledException).
                    AddinServices.Get<Infrastructure.Telemetry.ITelemetryService>()
                        ?.TrackException(ex, "GlobalHandler (unobserved task)", "ERROR");
                }
            }
            catch { /* Logger/telemetry may be dead */ }
        }

        /// <summary>
        /// تنظيف الـ Ribbon بأمان.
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