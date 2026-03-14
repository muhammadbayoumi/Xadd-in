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
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace mbiXaddin
{
    public partial class mbiXRibbon
    {
        private const string SourceName = "Ribbon";

        // ─── الخدمات ───
        private IAddinState _state;
        private ILoggerService _logger;
        private ITelemetryService _telemetry;
        private SyncManager _syncManager;

        // ─── الكوماندات ───
        private ISubscriptionCommand _subCommand;
        private IUpdateCommand _updateCommand;
        private IIconCommand _iconCommand;

        // ─── سياق واجهة المستخدم ───
        private SynchronizationContext _uiContext;

        // ─── حراس الحالة ───
        private volatile bool _isUIReady = false;
        private IconSyncStatus _lastIconStatus = IconSyncStatus.Idle;
        private int _isApplyingIcons = 0;
        private int _isSyncRunning = 0;

        private void mbiXRibbon_Load(object sender, RibbonUIEventArgs e)
        {
            try
            {
                _uiContext = SynchronizationContext.Current;

                // ── التحقق من جاهزية النظام ──
                if (!AddinServices.IsInitialized)
                {
                    Debug.WriteLine("[WARN] Ribbon loaded BEFORE Bootstrapper. Deferring initialization...");
                    DeferInitializationUntilReady();
                    return;
                }

                InitializeServices();
                InitializeCommands();
                ApplyInitialIcons();
                SubscribeToStateChanges();

                // ── الآن الـ UI جاهز لاستقبال الأحداث ──
                _isUIReady = true;

                // ── التحديث الأولي ──
                if (_state != null) ApplyStateToControls(_state.Snapshot);
            }
            catch (Exception ex)
            {
                _logger?.LogError("Ribbon initialization failed.", ex, SourceName);
                _telemetry?.TrackException(ex, "Ribbon initialization failed");
            }
        }

        // ═══════════════════════════════════════════════════════════
        // تهيئة داخلية
        // ═══════════════════════════════════════════════════════════

        private void InitializeServices()
        {
            _state = AddinServices.Get<IAddinState>();
            _logger = AddinServices.Get<ILoggerService>();
            _telemetry = AddinServices.Get<ITelemetryService>();
            _syncManager = AddinServices.Get<SyncManager>();
        }

        private void InitializeCommands()
        {
            _subCommand = ActivatorUtilities.CreateInstance<SubscriptionCommand>(AddinServices.Provider, this.btnSubscription);
            _updateCommand = ActivatorUtilities.CreateInstance<UpdateCommand>(AddinServices.Provider, this.btnCheckUpdates);
            _iconCommand = ActivatorUtilities.CreateInstance<IconCommand>(AddinServices.Provider, this.btnSyncIcons);

            _subCommand.Initialize();
        }

        private void ApplyInitialIcons()
        {
            var iconService = AddinServices.Get<IIconService>();
            if (iconService?.IsManifestLoaded == true)
            {
                iconService.ApplyAndAuditIcons(this);
            }
            else
            {
                _logger?.LogDebug("Manifest not ready yet. Icons will apply after Pipeline.", SourceName);
            }
        }

        private void SubscribeToStateChanges()
        {
            if (_state == null) return;

            _state.Changed += OnGlobalStateChanged;
            _lastIconStatus = _state.Snapshot.IconState;

            if (_state != null) _state.SetOrigin(AddinOrigin.Background);
        }

        // ═══════════════════════════════════════════════════════════
        // إدارة الحالة (State Management)
        // ═══════════════════════════════════════════════════════════

        // ── الدالة 1: OnGlobalStateChanged ──

        private void OnGlobalStateChanged(AddinSnapshot snap)
        {
            // تجاهل الأحداث إذا الـ UI لم يكتمل تحميله بعد
            if (!_isUIReady) return;

            try
            {
                if (_uiContext != null)
                    _uiContext.Post(s => ApplyStateToControls((AddinSnapshot)s), snap);
                else
                    ApplyStateToControls(snap);
            }
            catch (Exception ex)
            {
                // التقاط أي خطأ لمنعه من الوصول لـ Excel
                _logger?.LogWarning($"Background Notify Failure: {ex.Message}", SourceName);
            }
        }


        // ── الدالة 2: ApplyStateToControls ──

        private void ApplyStateToControls(AddinSnapshot snap)
        {
            if (snap == null) return;

            try
            {
                // ── 1. تحديث حالة الأزرار ──
                this.btnCheckUpdates.Enabled = !snap.IsUpdateBusy && !snap.IsBusy;
                this.btnSubscription.Enabled = !snap.IsLicenseBusy && !snap.IsBusy;
                this.btnSyncIcons.Enabled = !snap.IsIconBusy && !snap.IsBusy;
                this.btnSyncData.Enabled = snap.DataSync.Status != DataSyncStatus.Running && !snap.IsBusy;

                // ── 2. رسم الأيقونات فور جاهزيتها ──
                HandleIconStateTransition(snap);
            }
            catch (COMException comEx) when (comEx.HResult == unchecked((int)0x8001010A))
            {
                // MessageFilter حاول ولم ينجح — نتجاهل بهدوء
                // الحالة ستتحدث في المرة القادمة عند أي state change
                _logger?.LogWarning("Ribbon state update deferred — Excel busy.", SourceName);
            }
            catch (Exception ex)
            {
                _logger?.LogError("Failed to apply state to Ribbon controls.", ex, SourceName);
            }
        }


        // ── الدالة 3: HandleIconStateTransition ──

        private void HandleIconStateTransition(AddinSnapshot snap)
        {
            bool iconsAreReady = snap.IconState == IconSyncStatus.Succeeded
                              || snap.IconState == IconSyncStatus.UpToDate;

            bool wasNotReady = _lastIconStatus != IconSyncStatus.Succeeded
                            && _lastIconStatus != IconSyncStatus.UpToDate;

            if (iconsAreReady && wasNotReady)
            {
                _lastIconStatus = snap.IconState;

                // حارس ذري: منع إعادة الدخول
                if (Interlocked.Exchange(ref _isApplyingIcons, 1) == 0)
                {
                    try
                    {
                        _logger?.LogDebug("Icons ready. Applying to Ribbon...", SourceName);
                        var iconService = AddinServices.Get<IIconService>();

                        // ApplyAndAuditIcons محمية داخلياً بـ try-catch لكل زر
                        iconService?.ApplyAndAuditIcons(this);

                        // Invalidate إضافي — محمي بـ try-catch
                        try
                        {
                            this.RibbonUI?.Invalidate();
                        }
                        catch (COMException comEx) when (comEx.HResult == unchecked((int)0x8001010A))
                        {
                            _logger?.LogDebug("Ribbon Invalidate deferred — Excel busy.", SourceName);
                        }
                    }
                    finally
                    {
                        _isApplyingIcons = 0;
                    }
                }
            }
            else if (!iconsAreReady)
            {
                bool wasAlreadyReady = _lastIconStatus == IconSyncStatus.Succeeded
                                    || _lastIconStatus == IconSyncStatus.UpToDate;
                if (!wasAlreadyReady)
                    _lastIconStatus = snap.IconState;
            }
        }

        private System.Windows.Forms.Timer _deferTimer;

        private void DeferInitializationUntilReady()
        {
            _deferTimer = new System.Windows.Forms.Timer { Interval = 300 };
            _deferTimer.Tick += (s, args) =>
            {
                if (!AddinServices.IsInitialized) return; // لسّه ما جهز — انتظر

                _deferTimer.Stop();
                _deferTimer.Dispose();
                _deferTimer = null;

                try
                {
                    InitializeServices();
                    InitializeCommands();
                    ApplyInitialIcons();
                    SubscribeToStateChanges();
                    _isUIReady = true;
                    if (_state != null) ApplyStateToControls(_state.Snapshot);
                    _logger?.LogInfo("Ribbon deferred initialization completed.", SourceName);
                }
                catch (Exception ex)
                {
                    _logger?.LogError("Ribbon deferred initialization failed.", ex, SourceName);
                }
            };
            _deferTimer.Start();
        }

        // ═══════════════════════════════════════════════════════════
        // أحداث الأزرار (Button Handlers)
        // ═══════════════════════════════════════════════════════════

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
                _logger?.LogError("Subscription execution error.", ex, SourceName);
            }
        }

        private async void btnCheckUpdates_Click(object sender, RibbonControlEventArgs e)
        {
            if (_updateCommand == null) return;
            _telemetry?.TrackEvent("UpdateCheck_Manual_Click", "Ribbon", "User started manual update check");

            try
            {
                await _updateCommand.ExecuteAsync();
            }
            catch (Exception ex)
            {
                _logger?.LogError("Critical error in Update Click.", ex, SourceName);
                MessageBox.Show(
                    "An unexpected error occurred while checking for updates. Please try again later.",
                    "Update Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private async void btnSyncIcons_Click(object sender, RibbonControlEventArgs e)
        {
            if (_iconCommand == null) return;
            _telemetry?.TrackEvent("IconSync_Manual_Click", "Ribbon", "User triggered manual icon sync");

            try
            {
                await _iconCommand.ExecuteAsync();
            }
            catch (Exception ex)
            {
                _logger?.LogError("Icon sync click failed.", ex, SourceName);
                MessageBox.Show(
                    "Icon synchronization failed. Please check your connection and try again.",
                    "Icon Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
        }

        private async void btnSyncData_Click(object sender, RibbonControlEventArgs e)
        {
            // ── حارس منع التكرار ──
            if (_syncManager == null)
            {
                MessageBox.Show(
                    "SyncManager is not available.\nPlease restart Excel.",
                    "Sync Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            if (Interlocked.Exchange(ref _isSyncRunning, 1) == 1) return;

            _telemetry?.TrackEvent("SyncData_Click", SourceName, "User triggered full data sync");
            _logger?.LogInfo("btnSyncData clicked — starting RunAsync()", SourceName);

            try
            {
                var report = await _syncManager.RunAsync(forceMetaRefresh: true).ConfigureAwait(false);

                // العودة لـ UI thread لعرض النتيجة
                if (_uiContext != null)
                    _uiContext.Post(_ => ShowSyncResult(report), null);
                else
                    ShowSyncResult(report);
            }
            catch (Exception ex)
            {
                _logger?.LogError("btnSyncData_Click unhandled exception.", ex, SourceName);
                MessageBox.Show(
                    $"Sync failed unexpectedly:\n{ex.Message}",
                    "Sync Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            finally
            {
                Interlocked.Exchange(ref _isSyncRunning, 0);
            }
        }

        private void ShowSyncResult(SyncReport report)
        {
            if (report == null) return;

            var icon = report.AllDone && !report.IsAborted
                ? MessageBoxIcon.Information
                : MessageBoxIcon.Warning;

            string title = report.AllDone && !report.IsAborted
                ? "Sync Complete"
                : "Sync Finished";

            string msg = string.Format(
                "Synced:   {0}\n" +
                "Failed:   {1}\n" +
                "Skipped:  {2}\n" +
                "Teasers:  {3}\n" +
                "Duration: {4:F1}s\n" +
                "{5}",
                report.Passed,
                report.Failed,
                report.Skipped,
                report.Teasers,
                report.Duration.TotalSeconds,
                report.IsAborted
                    ? "\nAborted: " + report.FailReason
                    : string.Empty);

            _logger?.LogInfo($"Sync result: {report}", SourceName);
            MessageBox.Show(msg, title, MessageBoxButtons.OK, icon);
        }

        // ═══════════════════════════════════════════════════════════
        // الإغلاق
        // ═══════════════════════════════════════════════════════════

        public void Shutdown()
        {
            _isUIReady = false;

            try
            {
                // تنظيف Timer التأجيل إذا كان لا يزال يعمل
                if (_deferTimer != null)
                {
                    _deferTimer.Stop();
                    _deferTimer.Dispose();
                    _deferTimer = null;
                }

                if (_state != null) _state.Changed -= OnGlobalStateChanged;

                _subCommand?.Dispose();
                _updateCommand?.Dispose();
                _iconCommand?.Dispose();
            }
            catch (Exception ex)
            {
                _telemetry?.TrackException(ex, "Ribbon Shutdown error");
            }
            finally
            {
                _subCommand = null;
                _updateCommand = null;
                _iconCommand = null;
                _syncManager = null;
                _state = null;
                _logger = null;
                _telemetry = null;
            }
        }
    }
}