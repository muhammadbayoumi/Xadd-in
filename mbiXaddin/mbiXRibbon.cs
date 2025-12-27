/* ========================================================================================================
 * FILE: mbiXRibbon.cs (UI Layer)
 * --------------------------------------------------------------------------------------------------------
 * RESPONSIBILITY:
 *   - Thin UI Wrapper.
 *   - Uses ActivatorUtilities to bridge DI Services with Ribbon UI Controls.
 *   - Dispatches events to managed Command classes.
 * ======================================================================================================== */

using mbiXaddin.Core;
using mbiXaddin.Core.Bootstrap;
using mbiXaddin.UI.Commands;
using Microsoft.Extensions.DependencyInjection; // ضروري لاستخدام ActivatorUtilities
using Microsoft.Office.Tools.Ribbon;
using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace mbiXaddin
{
    public partial class mbiXRibbon
    {
        private const string SourceName = "RibbonUI";

        // الكوماند المسؤول عن منطق زر الاشتراك
        private ISubscriptionCommand _subCommand;

        /// <summary>
        /// يُستدعى عند تحميل الريبون. هنا نربط الخدمات بالأزرار.
        /// </summary>
        private void mbiXRibbon_Load(object sender, RibbonUIEventArgs e)
        {
            try
            {
                // 1. التأكد من أن الخدمات الأساسية قد أفلعت
                if (!AddinServices.IsInitialized)
                {
                    Debug.WriteLine("[Ribbon] Services not initialized yet.");
                    return;
                }

                /* 
                 * 2. الربط السحري (The Magic Link):
                 * نستخدم ActivatorUtilities لإنشاء نسخة من SubscriptionCommand.
                 * سيقوم الـ DI تلقائياً بحقن (ILicenseService, ILoggerService, IAddinState, إلخ)
                 * وسنقوم نحن بتمرير الزر الفعلي (btnSubscription) يدوياً.
                 */
                _subCommand = ActivatorUtilities.CreateInstance<SubscriptionCommand>(
                    AddinServices.Provider,
                    this.btnSubscription
                );

                // 3. بدء التشغيل الأولي (سيقوم بتحديث النصوص والـ Tooltips فوراً بناءً على الحالة)
                _subCommand.Initialize();

                Debug.WriteLine("[Ribbon] Subscription button successfully wired via DI.");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[FATAL] Ribbon Initialization Failed: {ex.Message}");
                // في حالة الخطأ الفادح، نحاول إظهار رسالة بسيطة للمطور
#if DEBUG
                MessageBox.Show("Ribbon Error: " + ex.Message);
#endif
            }
        }

        /// <summary>
        /// عند الضغط على الزر، نمرر المهمة فوراً للكوماند.
        /// </summary>
        private void btnSubscription_Click(object sender, RibbonControlEventArgs e)
        {
            if (_subCommand == null) return;

            // تنفيذ المهمة بشكل غير متزامن (Fire and Forget safely)
            Task.Run(async () => {
                try { await _subCommand.ExecuteAsync(); }
                catch (Exception ex) { Debug.WriteLine("Click Execution Error: " + ex.Message); }
            });
        }

        /// <summary>
        /// تنظيف الموارد عند إغلاق الريبون (يمنع تسرب الذاكرة).
        /// </summary>
        public void Shutdown()
        {
            try
            {
                _subCommand?.Dispose();
                _subCommand = null;
            }
            catch (Exception ex) { Debug.WriteLine("Ribbon Shutdown Error: " + ex.Message); }
        }
    }
}