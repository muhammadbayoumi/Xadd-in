using System;
using System.Threading;
using System.Windows.Forms;
using mbiXaddin.Core;
using mbiXaddin.Core.Bootstrap;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin
{
    public partial class ThisAddIn
    {
        private const string LogSource = "AddInEntry";
        private int _isShutdownProcessed = 0;

        /// <summary>
        /// Entry point called when Excel loads the Add-in.
        /// </summary>
        private void ThisAddIn_Startup(object sender, EventArgs e)
        {
            System.Diagnostics.Debug.WriteLine("[TRACE] ThisAddIn_Startup fired by Excel.");

            try
            {
                // تهيئة النظام بالكامل عبر الـ Bootstrapper
                Bootstrapper.Initialize(this.Application);
            }
            catch (Exception ex)
            {
                // تسجيل الخطأ في بيئة التطوير
                System.Diagnostics.Debug.WriteLine("[CRITICAL] " + Identity.TechnicalName + " failed to start: " + ex.Message);

#if DEBUG
                MessageBox.Show(Identity.ToolName + " Initialization Error:\n" + ex.Message,
                    "Startup Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
#endif
            }
        }

        /// <summary>
        /// Exit point called when Excel closes or the Add-in is disabled.
        /// </summary>
        private void ThisAddIn_Shutdown(object sender, EventArgs e)
        {
            // ضمان تشغيل منطق الإغلاق مرة واحدة فقط (Thread-safe)
            if (Interlocked.Exchange(ref _isShutdownProcessed, 1) == 1) return;

            try
            {
                // فك ارتباط الأحداث لضمان عدم وجود تسريب في الذاكرة
                this.Startup -= new EventHandler(ThisAddIn_Startup);
                this.Shutdown -= new EventHandler(ThisAddIn_Shutdown);

                // إغلاق كافة الخدمات والمهام الخلفية بشكل آمن
                Bootstrapper.Shutdown();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Shutdown Error: " + ex.Message);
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