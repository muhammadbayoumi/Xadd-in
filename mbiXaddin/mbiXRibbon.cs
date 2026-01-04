using mbiXaddin.Core;
using mbiXaddin.Core.Bootstrap;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Update;
using mbiXaddin.Infrastructure.Telemetry;
using mbiXaddin.UI.Commands;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Office.Tools.Ribbon;
using System;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.Infrastructure.UI;


namespace mbiXaddin
{
    public partial class mbiXRibbon
    {
        private const string SourceName = "Ribbon";
        private ISubscriptionCommand _subCommand;
        private IAddinState _state;
        private ILoggerService _logger;
        private ITelemetryService _telemetry;
        private IUpdateCommand _updateCommand;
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

                // --- إضافة هامة لكي لا يفشل التحقق (null check) في زر التحديث ---

                _subCommand = ActivatorUtilities.CreateInstance<SubscriptionCommand>(AddinServices.Provider,this.btnSubscription);
                _updateCommand = ActivatorUtilities.CreateInstance<UpdateCommand>(AddinServices.Provider, this.btnCheckUpdates);

                // الاشتراك في تغييرات الحالة
                if (_state != null)
                {
                    _state.Changed += OnGlobalStateChanged;
                    ApplyStateToControls(_state.Snapshot);
                }

                // إنشاء الكوماند باستخدام DI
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

            // حالة الانشغال العامة (فحص شبكة، فحص رخصة، أو فحص تحديث)
            bool isBusy = snap.IsBusy;

            // 1. منطق زر التحديث: يعمل دائماً طالما النظام غير مشغول
            // لا يهمه نوع الرخصة (Free أو Pro) ولا يهمه إذا كانت الرخصة منتهية
            this.btnCheckUpdates.Enabled = !isBusy;

            // 2. منطق زر الاشتراك: مرتبط بحالة الرخصة والجهاز
            bool canTouchSubscription = !isBusy;

            // إذا أردت قيوداً خاصة بززر الاشتراك فقط ضعها هنا
            // مثلاً: إذا كان Tier == Free، ربما تريد تعطيله أو تركه مفعل ليقوموا بالترقية
            this.btnSubscription.Enabled = canTouchSubscription;

            // ملاحظة: الـ Label والـ SuperTip لزر التحديث سيتم تحديثهما تلقائياً 
            // من داخل الـ UpdateCommand لأننا اشتركنا في حدث _state.Changed هناك أيضاً.
        }

        private void btnSubscription_Click(object sender, RibbonControlEventArgs e)
        {
            if (_subCommand == null) return;
            _telemetry?.TrackEvent("Subscription_Click", "Ribbon", "User viewed subscription status");

            // تشغيل في خيط خلفي للحفاظ على سلاسة الواجهة
            Task.Run(async () =>
            {
                try
                {
                    await _subCommand.ExecuteAsync().ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    _logger?.LogError("Subscription execution error", ex, SourceName);
                }
            });
        }

        public void Shutdown()
        {
            try
            {
                if (_state != null) _state.Changed -= OnGlobalStateChanged;

                _subCommand?.Dispose();
                _subCommand = null;

                _updateCommand?.Dispose();
                _updateCommand = null;
            }
            catch (Exception ex)
            {
                _telemetry?.TrackException(ex, "Ribbon Shutdown error");
            }
        }

        private async void btnCheckUpdates_Click(object sender, RibbonControlEventArgs e)
        {
            if (_updateCommand == null) return;
            _telemetry?.TrackEvent("UpdateCheck_Manual_Click", "Ribbon", "User started manual update check");

            try
            {
                // لا نحتاج Task.Run هنا لأن ExecuteAsync مصمم ليكون غير حاصر (Non-blocking)
                await _updateCommand.ExecuteAsync();
            }
            catch (Exception ex)
            {
                _logger?.LogError("Manual update check failed", ex, SourceName);
            }
        }

    }
}