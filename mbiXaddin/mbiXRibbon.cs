using mbiXaddin.Core;
using mbiXaddin.Core.Bootstrap;
using mbiXaddin.UI.Commands;
using mbiXaddin.Infrastructure.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Office.Tools.Ribbon;
using System;
using System.Diagnostics;
using System.Threading; // ضروري لـ SynchronizationContext
using System.Threading.Tasks;

namespace mbiXaddin
{
    public partial class mbiXRibbon
    {
        private const string SourceName = "Ribbon";
        private ISubscriptionCommand _subCommand;
        private IAddinState _state;

        // تعريف متغير السياق لحل خطأ CS0103
        private SynchronizationContext _uiContext;

        private void mbiXRibbon_Load(object sender, RibbonUIEventArgs e)
        {
            try
            {
                // التقاط سياق الواجهة (خيط إكسل الرئيسي)
                _uiContext = SynchronizationContext.Current;

                if (!AddinServices.IsInitialized) return;

                _state = AddinServices.Get<IAddinState>();

                // الاشتراك في حدث تغيير الحالة
                _state.Changed += OnGlobalStateChanged;

                _subCommand = ActivatorUtilities.CreateInstance<SubscriptionCommand>(
                    AddinServices.Provider,
                    this.btnSubscription
                );

                _subCommand.Initialize();

                // التحديث الأولي للواجهة
                ApplyStateToControls(_state.Snapshot);
            }
            catch (Exception ex)
            {
                var logger = AddinServices.Provider?.GetService<ILoggerService>();
                logger?.LogError("Ribbon initialization failed", ex, SourceName);
            }
        }

        private void OnGlobalStateChanged(AddinSnapshot snap)
        {
            // التأكد من أن التحديث يتم على خيط الواجهة لتجنب الـ Crashes
            if (_uiContext != null)
                _uiContext.Post(_ => ApplyStateToControls(snap), null);
            else
                ApplyStateToControls(snap);
        }

        /// <summary>
        /// الدالة العامة لتعطيل/تفعيل الأزرار بناءً على حالة النظام.
        /// تم تحسين المنطق لمنع "القفز البصري".
        /// </summary>
        private void ApplyStateToControls(AddinSnapshot snap)
        {
            // 1. تحديد متى يكون الزر قابلاً للتفاعل
            // القفز البصري يحدث لأننا نفعل الزر بمجرد نجاح الاتصال وقبل وصول اسم الباقة
            // لذا: لا نفعل الزر إلا إذا كان النظام غير مشغول (Ready)
            bool isSystemReady = !snap.IsBusy;

            // 2. تأمين إضافي: إذا كانت الرخصة نشطة ولكن الباقة لا تزال Free (حالة مؤقتة)، نعتبره مشغولاً
            if (isSystemReady && snap.IsLicenseActive && snap.License.User.Tier == mbiXaddin.Core.Licensing.LicenseTier.Free)
            {
                isSystemReady = false;
            }

            // 3. تطبيق الحالة على الأزرار
            this.btnSubscription.Enabled = isReadyForUse(snap, isSystemReady);

            // أي أزرار أخرى تضاف مستقبلاً
            // this.btnFeatureX.Enabled = isSystemReady;
        }

        private bool isReadyForUse(AddinSnapshot snap, bool isSystemReady)
        {
            // الزر يكون مفعلاً فقط إذا كان النظام جاهزاً تماماً
            return isSystemReady;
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