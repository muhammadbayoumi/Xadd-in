using mbiXaddin.Core;
using mbiXaddin.Core.Bootstrap;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Features.Icons;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Services;
using mbiXaddin.Infrastructure.Telemetry;
using mbiXaddin.Infrastructure.UI;
using mbiXaddin.Infrastructure.Update;
using mbiXaddin.UI.Commands;
using Microsoft.Extensions.DependencyInjection;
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
        private IIconCommand _iconCommand; // إضافة كوماند الأيقونات
        private SynchronizationContext _uiContext;





        private IconSyncStatus _lastIconStatus = IconSyncStatus.Idle;
        private int _isApplyingIcons = 0; // حارس لمنع الحلقة

        private SyncManager _syncManager;

        private void mbiXRibbon_Load(object sender, RibbonUIEventArgs e)
        {
            try
            {
                // التقاط سياق واجهة المستخدم
                _uiContext = SynchronizationContext.Current;

                // =======================================================
                // التعديل الجديد: التأكد من تشغيل النظام إذا تم تحميل الشريط أولاً
                // =======================================================
                if (!AddinServices.IsInitialized)
                {
                    // استخدم Debug.WriteLine هنا لأن الـ Logger قد لا يكون جاهزاً بعد
                    System.Diagnostics.Debug.WriteLine("[WARN] Ribbon loaded BEFORE Bootstrapper. Forcing early initialization.");
                    Bootstrapper.Initialize(Globals.ThisAddIn.Application);
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine("[INFO] Ribbon loaded normally AFTER Bootstrapper.");
                }
                // استخراج الخدمات
                _state = AddinServices.Get<IAddinState>();
                _logger = AddinServices.Get<ILoggerService>();
                _telemetry = AddinServices.Get<ITelemetryService>();
                


                // --- إضافة هامة لكي لا يفشل التحقق (null check) في زر التحديث ---

                _subCommand = ActivatorUtilities.CreateInstance<SubscriptionCommand>(AddinServices.Provider, this.btnSubscription);
                _updateCommand = ActivatorUtilities.CreateInstance<UpdateCommand>(AddinServices.Provider, this.btnCheckUpdates);
                _iconCommand = ActivatorUtilities.CreateInstance<IconCommand>(AddinServices.Provider, this.btnSyncIcons);
                _syncManager = AddinServices.Get<SyncManager>();
                // ===========================================================
                // الخطوة المضافة: رسم الأيقونات وفحصها فور التشغيل
                // ===========================================================
                var iconService = AddinServices.Get<IIconService>();
                if (iconService?.IsManifestLoaded == true)
                {
                    iconService.ApplyAndAuditIcons(this);
                }
                else
                {
                    _logger?.LogDebug("Ribbon Load: Manifest not ready yet. Icons will apply after Pipeline completes.", SourceName);
                }
                // ===========================================================



                // الاشتراك في تغييرات الحالة
                if (_state != null)
                {
                    _state.Changed += OnGlobalStateChanged;
                    ApplyStateToControls(_state.Snapshot);
                    _lastIconStatus = _state.Snapshot.IconState; 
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
            // سجل تفاصيل الحالة القادمة بسرعة
            _logger?.LogTrace($"Applying State -> IsBusy:{snap.IsBusy}, UpdateBusy:{snap.IsUpdateBusy}, IconState:{snap.IconState}", SourceName);

            // 1. إدارة حالة الأزرار (Enabled/Disabled)


            // 1. زر التحديث: يتعطل فقط إذا كان التحديث مشغولاً أو الشبكة قيد الفحص
            this.btnCheckUpdates.Enabled = !snap.IsUpdateBusy && !snap.IsBusy;

            // 2. زر الاشتراك: يتعطل فقط إذا كانت الرخصة مشغولة أو الشبكة قيد الفحص
            this.btnSubscription.Enabled = !snap.IsLicenseBusy && !snap.IsBusy;
            // 3. زر مزامنة الأيقونات (يعتمد على خاصية IsIconBusy التي أضفناها في AddinSnapshot)
            this.btnSyncIcons.Enabled = !snap.IsIconBusy && !snap.IsBusy;
            // 4. زر مزامنة البيانات: يتعطل فقط حين تعمل مزامنة
            this.btnSyncData.Enabled =
                snap.DataSync.Status != DataSyncStatus.Running && !snap.IsBusy;


            // 2. منطق الذكاء لإظهار الأيقونات فور جاهزيتها
            // إذا تغيرت الحالة من "جاري التحميل" إلى "تم التحميل بنجاح"
            bool iconsAreReady = snap.IconState == IconSyncStatus.Succeeded
                              || snap.IconState == IconSyncStatus.UpToDate;

            bool wasNotReady = _lastIconStatus != IconSyncStatus.Succeeded
                            && _lastIconStatus != IconSyncStatus.UpToDate;

            if (iconsAreReady && wasNotReady)
            {
                // تحديث الحالة أولاً قبل أي استدعاء لمنع إعادة الدخول
                _lastIconStatus = snap.IconState;

                // حارس ذري: إذا كانت العملية تعمل بالفعل، تجاهل الاستدعاء
                if (Interlocked.Exchange(ref _isApplyingIcons, 1) == 0)
                {
                    try
                    {
                        _logger?.LogDebug("Icons are now ready. Applying to Ribbon controls...", SourceName);
                        var iconService = AddinServices.Get<mbiXaddin.Features.Icons.IIconService>();
                        iconService?.ApplyAndAuditIcons(this);

                        this.RibbonUI?.Invalidate();
                    }
                    finally
                    {
                        _isApplyingIcons = 0;
                    }
                }
            }
            else if (!iconsAreReady)
            {
                // لا تُعِد تعيين الحالة إذا كانت الأيقونات جاهزة بالفعل
                // يمنع حالة Checking من إعادة تشغيل الـ Audit عند انتهاء الـ Sync
                bool wasAlreadyReady = _lastIconStatus == IconSyncStatus.Succeeded
                                    || _lastIconStatus == IconSyncStatus.UpToDate;
                if (!wasAlreadyReady)
                    _lastIconStatus = snap.IconState;
            }
        }

        private async void btnSubscription_Click(object sender, RibbonControlEventArgs e)
        {
            if (_subCommand == null) return;
            _telemetry?.TrackEvent("Subscription_Click", "Ribbon", "User viewed subscription status");

            try
            {
                await _subCommand.ExecuteAsync();
            }
            catch (Exception ex)
            {
                _logger?.LogError("Subscription execution error", ex, SourceName);
            }
        }
        public void Shutdown()
        {
            try
            {
                if (_state != null) _state.Changed -= OnGlobalStateChanged;

                _subCommand?.Dispose();
                _updateCommand?.Dispose();
                _iconCommand?.Dispose(); // تنظيف كوماند الأيقونات

                _subCommand = null;
                _updateCommand = null;
                _iconCommand = null;
                _syncManager = null;

            }
            catch (Exception ex)
            {
                _telemetry?.TrackException(ex, "Ribbon Shutdown error");
            }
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

        private async void btnSyncData_Click(object sender, RibbonControlEventArgs e)
        {
            if (_syncManager == null)
            {
                MessageBox.Show(
                    "SyncManager is not available.\nPlease restart Excel.",
                    "Sync Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            _telemetry?.TrackEvent("SyncData_Click", SourceName, "User triggered full data sync");
            _logger?.LogInfo("[Ribbon] btnSyncData clicked — starting RunAsync()", SourceName);

            try
            {
                var report = await _syncManager.RunAsync().ConfigureAwait(false);

                // نعود لـ UI thread للـ MessageBox
                if (_uiContext != null)
                    _uiContext.Post(_ => ShowSyncResult(report), null);
                else
                    ShowSyncResult(report);
            }
            catch (Exception ex)
            {
                _logger?.LogError("btnSyncData_Click unhandled exception", ex, SourceName);

                MessageBox.Show(
                    $"Sync failed unexpectedly:\n{ex.Message}",
                    "Sync Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void ShowSyncResult(SyncReport report)
        {
            if (report == null) return;

            var icon = report.AllDone && !report.IsAborted
                ? MessageBoxIcon.Information
                : MessageBoxIcon.Warning;

            string title = report.AllDone && !report.IsAborted ? "Sync Complete" : "Sync Finished";

            string msg = string.Format(
                "✅ Synced:  {0}\n" +
                "❌ Failed:  {1}\n" +
                "⏭ Skipped: {2}\n" +
                "🔒 Teasers: {3}\n" +
                "⏱ Duration: {4:F1}s\n" +
                "{5}",
                report.Passed,
                report.Failed,
                report.Skipped,
                report.Teasers,
                report.Duration.TotalSeconds,
                report.IsAborted
                    ? "\n⚠ Aborted: " + report.FailReason
                    : string.Empty);

            _logger?.LogInfo($"[Ribbon] Sync result shown: {report}", SourceName);

            MessageBox.Show(msg, title, MessageBoxButtons.OK, icon);
        }
    }
}