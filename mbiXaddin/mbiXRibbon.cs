using mbiXaddin.Core;
using mbiXaddin.Core.Bootstrap;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Telemetry;
using mbiXaddin.UI.Commands;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Office.Tools.Ribbon;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace mbiXaddin
{
    public partial class mbiXRibbon
    {
        private const string SourceName = "Ribbon";
        private ISubscriptionCommand _subCommand;
        private IAddinState _state;
        private ILoggerService _logger;
        private ITelemetryService _telemetry;
        private SynchronizationContext _uiContext;

        private void mbiXRibbon_Load(object sender, RibbonUIEventArgs e)
        {
            try
            {
                // التقاط سياق واجهة المستخدم
                _uiContext = SynchronizationContext.Current;

                if (!AddinServices.IsInitialized) return;

                // استخراج الخدمات
                _state = AddinServices.Get<IAddinState>();
                _logger = AddinServices.Get<ILoggerService>();
                _telemetry = AddinServices.Get<ITelemetryService>();

                // الاشتراك في تغييرات الحالة
                if (_state != null)
                {
                    _state.Changed += OnGlobalStateChanged;
                }

                // إنشاء الكوماند باستخدام DI
                _subCommand = ActivatorUtilities.CreateInstance<SubscriptionCommand>(
                    AddinServices.Provider,
                    this.btnSubscription
                );

                _subCommand.Initialize();

                // التحديث الأولي
                if (_state != null) ApplyStateToControls(_state.Snapshot);
            }
            catch (Exception ex)
            {
                _logger?.LogError("Ribbon initialization failed", ex, SourceName);
                _telemetry?.TrackException(ex, "Ribbon initialization failed");
            }
        }

        private void OnGlobalStateChanged(AddinSnapshot snap)
        {
            if (_uiContext != null)
                _uiContext.Post(s => ApplyStateToControls((AddinSnapshot)s), snap);
            else
                ApplyStateToControls(snap);
        }

        private void ApplyStateToControls(AddinSnapshot snap)
        {
            if (snap == null) return;

            // 1. تحديد جاهزية النظام
            bool isSystemReady = !snap.IsBusy;

            // 2. تصحيح المسار: التحقق من التير (Tier) مباشرة من الـ User
            if (isSystemReady && snap.IsLicenseActive && snap.User.Tier == LicenseTier.Free)
            {
                isSystemReady = false;
            }

            // 3. تحديث الأزرار
            this.btnSubscription.Enabled = isSystemReady;

            // مستقبلاً يمكن إضافة بقية الأزرار هنا
            // this.btnFeatureX.Enabled = isSystemReady && snap.IsLicenseActive;
        }

        private void btnSubscription_Click(object sender, RibbonControlEventArgs e)
        {
            _telemetry?.TrackEvent("Subscription_Click", "Ribbon", "User viewed subscription status");
            if (_subCommand == null) return;

            Task.Run(async () =>
            {
                try
                {
                    await _subCommand.ExecuteAsync().ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    _logger?.LogError("Ribbon Click execution error", ex, SourceName);
                    _telemetry?.TrackException(ex, "Ribbon_Subscription_Btn");
                }
            });
        }

        public void Shutdown()
        {
            try
            {
                if (_state != null)
                {
                    _state.Changed -= OnGlobalStateChanged;
                }

                _subCommand?.Dispose();
                _subCommand = null;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Ribbon Shutdown error: " + ex.Message);
                _telemetry?.TrackException(ex, "Ribbon Shutdown error");
            }
        }
    }
}