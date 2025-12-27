/* ========================================================================================================
 * CLASS: ThisAddIn (Entry Point)
 * --------------------------------------------------------------------------------------------------------
 * الفلسفة التصميمية:
 * 1. Entry Point: نقطة الانطلاق والانتهاء الوحيدة للأداة.
 * 2. Robust Lifecycle: إدارة صارمة لدورة حياة الأداة (Startup/Shutdown).
 * 3. Memory Integrity: ضمان تحرير كافة الموارد لضمان خروج نظيف لعملية Excel.exe.
 * 4. Silent Error Handling: التعامل مع أخطاء البداية دون إزعاج المستخدم أو تعطيل إكسل.
 * ======================================================================================================== */

using System;
using System.Threading;
using System.Windows.Forms;
using mbiXaddin.Core.Bootstrap;
using mbiXaddin.Infrastructure.Logging;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin
{
    public partial class ThisAddIn
    {
        private const string SourceName = "MainAddIn";
        private int _isShutdownStarted = 0;

        /// <summary>
        /// يُستدعى عند فتح إكسل وتحميل الأداة في الذاكرة.
        /// </summary>
        private void ThisAddIn_Startup(object sender, EventArgs e)
        {
            try
            {
                // 1. تهيئة محرك التشغيل (Bootstrapper)
                // هذا المحرك سيبني حاوية الخدمات (DI) ويبدأ العمليات الخلفية صامتاً.
                Bootstrapper.Initialize(this.Application);

                // 2. (اختياري) تهيئة واجهة المستخدم المتقدمة (TaskPanes) إذا وجدت.
                // ExcelUiBootstrapper.Initialize(this.Application, this.CustomTaskPanes);
            }
            catch (Exception ex)
            {
                // تسجيل الخطأ في اللوجر (إذا كان متاحاً)
                try { System.Diagnostics.Debug.WriteLine($"[FATAL] Startup Failed: {ex.Message}"); } catch { }

#if DEBUG
                // إظهار رسالة خطأ فقط في بيئة التطوير لتسهيل المعالجة.
                MessageBox.Show(
                    "MBI Add-in failed to initialize. Please check logs.\n\nError: " + ex.Message,
                    "Startup Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
#endif
            }
        }

        /// <summary>
        /// يُستدعى عند إغلاق إكسل أو إلغاء تفعيل الأداة.
        /// </summary>
        private void ThisAddIn_Shutdown(object sender, EventArgs e)
        {
            // ضمان التنفيذ مرة واحدة فقط (Thread-safe Guard)
            if (Interlocked.Exchange(ref _isShutdownStarted, 1) == 1) return;

            try
            {
                // 1. إغلاق محرك التشغيل وتحرير كافة الخدمات والـ Timers والشبكة.
                // هذه أهم خطوة لضمان اختفاء ملف Excel.exe من الـ Task Manager.
                Bootstrapper.Shutdown();

                // 2. تحرير كائنات الـ UI المتقدمة.
                // ExcelUiBootstrapper.Shutdown();
            }
            catch (Exception ex)
            {
                // أخطاء الإغلاق يجب أن تكون صامتة تماماً.
                System.Diagnostics.Debug.WriteLine($"Shutdown Error: {ex.Message}");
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