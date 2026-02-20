using mbiXaddin.Core;
using mbiXaddin.Core.Bootstrap;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Telemetry;
using mbiXaddin.Infrastructure.UI;
using mbiXaddin.UI.Commands;
using Microsoft.Office.Tools.Ribbon;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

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
        private IIconCommand _iconCommand;
        private SynchronizationContext _uiContext;

        private void mbiXRibbon_Load(object sender, RibbonUIEventArgs e)
        {
            try
            {
                // التقاط سياق واجهة المستخدم بأمان
                _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();

                // استخراج الخدمات باستخدام النمط الجديد
                _state = AddinServices.Get<IAddinState>();
                _logger = AddinServices.Get<ILoggerService>();
                _telemetry = AddinServices.Get<ITelemetryService>();

                // حل مشكلة CS0117: استخدام الدالة الوسيطة بدلاً من الوصول المباشر لـ Provider
                _subCommand = AddinServices.CreateInstance<SubscriptionCommand>(this.btnSubscription);
                _updateCommand = AddinServices.CreateInstance<UpdateCommand>(this.btnCheckUpdates);
                _iconCommand = AddinServices.CreateInstance<IconCommand>(this.btnSyncIcons);

                // تنفيذ فحص الأيقونات بشكل غير متزامن لمنع تهنيج الإقلاع
                Task.Run(() =>
                {
                    var iconService = AddinServices.Get<mbiXaddin.Features.Icons.IIconService>();
                    iconService?.ApplyAndAuditIcons(this);
                });

                if (_state != null)
                {
                    _state.Changed += OnGlobalStateChanged;
                    // التحديث الأولي
                    ApplyStateToControls(_state.Snapshot);
                }

                _subCommand?.Initialize();
            }
            catch (Exception ex)
            {
                _logger?.LogError("Ribbon initialization failed", ex, SourceName);
                _telemetry?.TrackException(ex, "Ribbon initialization failed");
            }
        }
        // داخل mbiXRibbon.cs
        private void OnGlobalStateChanged(AddinSnapshot snap)
        {
            // نتحقق من أننا نملك سياق واجهة المستخدم
            if (_uiContext != null)
            {
                _uiContext.Post(_ =>
                {
                    try
                    {
                        // 1. تحديث بيانات الأزرار داخل الكوماندات (بدون نداء Invalidate داخلي)
                        _subCommand?.UpdateUi(snap);
                        _updateCommand?.UpdateUi(snap);
                        _iconCommand?.UpdateUi(snap);

                        // 2. أمر إكسيل بإعادة رسم الواجهة مرة واحدة فقط للكل
                        if (this.RibbonUI != null)
                        {
                            this.RibbonUI.Invalidate();
                        }
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine("Ribbon UI Refresh Failed: " + ex.Message);
                    }
                }, null);
            }
        }

        private void ApplyStateToControls(AddinSnapshot snap)
        {
            if (snap == null || this.RibbonUI == null) return;

            try
            {
                // تحديث حالة الأزرار
                this.btnCheckUpdates.Enabled = !snap.IsUpdateBusy && !snap.IsBusy;
                this.btnSubscription.Enabled = !snap.IsLicenseBusy && !snap.IsBusy;
                this.btnSyncIcons.Enabled = !snap.IsIconBusy && !snap.IsBusy;

                // تحديث الواجهة في إكسيل
                this.RibbonUI.Invalidate();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Ribbon Invalidate Error: " + ex.Message);
            }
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


        private async void btnCheckUpdates_Click(object sender, RibbonControlEventArgs e)
        {
            // 1. التحقق الأولي ومنع العمليات المتداخلة
            if (_updateCommand == null) return;

            // 2. تسجيل الحدث في التليمتري فوراً
            _telemetry?.TrackEvent("UpdateCheck_Manual_Click", "Ribbon", "User started manual update check");

            try
            {
                // 3. التنفيذ المباشر باستخدام await
                // ملاحظة: ExecuteAsync داخلها SemaphoreSlim، لذا حتى لو ضغط المستخدم مرتين، 
                // النسخة الثانية ستخرج فوراً بسلام.
                await _updateCommand.ExecuteAsync();
            }
            catch (Exception ex)
            {
                // 4. الحماية القصوى: في أحداث async void، أي خطأ غير معالج قد يؤدي لانهيار إكسيل تماماً.
                // نحن هنا نضمن تسجيل الخطأ، والـ ExecuteAsync داخلياً سيعيد الزر لحالته الطبيعية.
                _logger?.LogError("Critical error in Ribbon Update Click", ex, SourceName);

                // إظهار رسالة بسيطة للمستخدم فقط في حال تعطل الـ Command تماماً
                System.Windows.Forms.MessageBox.Show(
                    "An unexpected error occurred while checking for updates. Please try again later.",
                    "Update Error",
                    System.Windows.Forms.MessageBoxButtons.OK,
                    System.Windows.Forms.MessageBoxIcon.Error);
            }
        }

        private async void btnSyncIcons_Click(object sender, RibbonControlEventArgs e)
        {
            // نفس نمط زر التحديثات (Async/Await مع Telemetry)
            if (_iconCommand == null) return;

            _telemetry?.TrackEvent("IconSync_Manual_Click", "Ribbon", "User triggered manual icon sync");

            try
            {
                //  تشغيل عملية التحميل والمزامنة
                await _iconCommand.ExecuteAsync();

            }
            catch (Exception ex)
            {
                _logger?.LogError("Icon synchronization click failed", ex, SourceName);

                System.Windows.Forms.MessageBox.Show(
                    "Icon synchronization failed. Please check your connection and try again.",
                    "Icon Error",
                    System.Windows.Forms.MessageBoxButtons.OK,
                    System.Windows.Forms.MessageBoxIcon.Warning);
            }
        }


        public void Shutdown()
        {
            try
            {
                if (_state != null) _state.Changed -= OnGlobalStateChanged;

                _subCommand?.Dispose();
                _updateCommand?.Dispose();
                _iconCommand?.Dispose();

                _subCommand = null;
                _updateCommand = null;
                _iconCommand = null;
            }
            catch (Exception ex)
            {
                _telemetry?.TrackException(ex, "Ribbon Shutdown error");
            }
        }
    }
}