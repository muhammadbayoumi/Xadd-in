using System;
using System.Threading;
using System.Windows.Forms;
using mbiXaddin.Core;
using mbiXaddin.Core.Bootstrap; // هذا السطر ضروري جداً لحل خطأ CS0246
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin
{
    public partial class ThisAddIn
    {
        private int _isShutdownProcessed = 0;
        private IBootstrapper _bootstrapper; // استخدام الواجهة هنا

        private void ThisAddIn_Startup(object sender, EventArgs e)
        {
            try
            {
                // 1. الوصول للحاوية (AddinServices)
                var services = AddinServices.Instance;

                // 2. إنشاء المحرك وحقن الخدمات
                _bootstrapper = new Bootstrapper(services);

                // 3. التشغيل (لن يسبب تهنيج الآن)
                _bootstrapper.Initialize(this.Application);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Startup Error: {ex.Message}");
#if DEBUG
                MessageBox.Show("MBI Add-in Initialization Error:\n" + ex.Message,
                    "Startup Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
#endif
            }
        }

        private void ThisAddIn_Shutdown(object sender, EventArgs e)
        {
            if (Interlocked.Exchange(ref _isShutdownProcessed, 1) == 1) return;

            try
            {
                _bootstrapper?.Shutdown();
            }
            catch { }
            finally { _bootstrapper = null; }
        }

        #region VSTO generated code
        private void InternalStartup()
        {
            this.Startup += new EventHandler(ThisAddIn_Startup);
            this.Shutdown += new EventHandler(ThisAddIn_Shutdown);
        }
        #endregion
    }
}