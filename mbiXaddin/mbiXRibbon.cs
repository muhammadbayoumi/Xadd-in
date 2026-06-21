using mbiXaddin.Core;
using mbiXaddin.Core.Bootstrap;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Models;
using mbiXaddin.Core.Security;
using mbiXaddin.Features.Icons;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Pipeline;
using mbiXaddin.Infrastructure.Security;
using mbiXaddin.Infrastructure.Services;
using mbiXaddin.Infrastructure.Telemetry;
using mbiXaddin.Infrastructure.UI;
using mbiXaddin.Infrastructure.Update;
using mbiXaddin.UI.Commands;
using mbiXaddin.UI.TaskPane;
using mbiXaddin.UI.TaskPane.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Office.Core;
using Microsoft.Office.Tools.Ribbon;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbiXaddin.Infrastructure.Interop;

namespace mbiXaddin
{
    public partial class mbiXRibbon
    {
        private const string SourceName = "Ribbon";

        // ─── الخدمات (resolved once in InitializeServices — single resolution point) ───
        private IAddinState _state;
        private ILoggerService _logger;
        private ITelemetryService _telemetry;
        private ITaskPaneManager _taskPaneManager;
        private IIconService _iconService;
        private IMetadataRegistry _registry;
        private ISecurityContext _security;
        private LocalDbManager _db;
        private PipelineLogger _pipeLog;
        private ExportService _export;
        private RibbonControlService _ribbon;
        private IActionRouter _actionRouter;

        // ─── الكوماندات ───
        private ISubscriptionCommand _subCommand;
        private IUpdateCommand _updateCommand;
        private IIconCommand _iconCommand;
        private IDataCommand _dataCommand;

        // ─── حراس الحالة ───
        private volatile bool _isUIReady = false;
        private IconSyncStatus _lastIconStatus = IconSyncStatus.Idle;
        private string _lastAppliedIconVersion;          // ← Phase 3 / Decision 1-A (idempotency guard)
        private int _isApplyingIcons = 0;

        // 5-A: captured UI SynchronizationContext, used to marshal
        // IMetadataRegistry.OnRegistryRebuilt (raised on a background thread) back onto the
        // UI thread before touching any Ribbon/COM object.
        private SynchronizationContext _uiContext;

        private void mbiXRibbon_Load(object sender, RibbonUIEventArgs e)
        {
            try
            {
                this.group1.Label = $"{Environment.UserName}";

                this.group3.Visible = false;
                foreach (var item in this.group3.Items)
                {
                    item.Enabled = false;
                }

                // ── التحقق من جاهزية النظام ──
                if (!AddinServices.IsInitialized)
                {
                    Debug.WriteLine("[WARN] Ribbon loaded BEFORE Bootstrapper. Deferring initialization...");
                    DeferInitializationUntilReady();
                    return;
                }

                InitializeRibbonCore();
            }
            catch (Exception ex)
            {
                // Single funnel: LogError auto-forwards to telemetry via the OnSignificantLog bridge.
                _logger?.LogError("Ribbon initialization failed.", ex, SourceName);
            }
        }

        /// <summary>
        /// Canonical Ribbon initialization sequence, shared by the normal load path and the
        /// deferred (services-not-ready-yet) path so the two never drift (CQ3-A). Runs on the
        /// UI thread. PopulateRegionDropdown is intentionally NOT repeated here — InitializeCommands
        /// already performs it.
        /// </summary>
        private void InitializeRibbonCore()
        {
            InitializeServices();
            InitializeCommands();
            ApplyInitialIcons();
            SubscribeToStateChanges();

            // The UI is now ready to receive events.
            _isUIReady = true;

            // Initial state push.
            if (_state != null) ApplyStateToControls(_state.Snapshot);

            // 5-A: if the registry was primed before the UI was ready, reflect it now
            // (we may have missed the OnRegistryRebuilt event raised during priming).
            if (_registry != null && _registry.Count > 0) RefreshDynamicRibbon();
        }

        // ═══════════════════════════════════════════════════════════
        // تهيئة داخلية — نقطة الحل الوحيدة لكل الخدمات
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// Resolves ALL services the Ribbon needs in a single method.
        /// This is the ONLY place AddinServices.Get is called.
        /// VSTO Ribbons don't support constructor injection, so this is the
        /// closest equivalent: one-time resolution at initialization.
        /// </summary>
        private void InitializeServices()
        {
            // ── Core services ──
            _state = AddinServices.Get<IAddinState>();
            _logger = AddinServices.Get<ILoggerService>();
            _telemetry = AddinServices.Get<ITelemetryService>();
            _taskPaneManager = AddinServices.Get<ITaskPaneManager>();
            _iconService = AddinServices.Get<IIconService>();
            _registry = AddinServices.Get<IMetadataRegistry>();
            _security = AddinServices.Get<ISecurityContext>();
            _export = AddinServices.Get<ExportService>();
            _actionRouter = AddinServices.Get<IActionRouter>();

            // ── Infrastructure services (may not be ready — safe resolution) ──
            try { _db = AddinServices.Get<LocalDbManager>(); }
            catch (Exception ex) { Debug.WriteLine($"[WARN] LocalDbManager unavailable: {ex.Message}"); }

            try { _pipeLog = AddinServices.Get<PipelineLogger>(); }
            catch (Exception ex) { Debug.WriteLine($"[WARN] PipelineLogger unavailable: {ex.Message}"); }
        }

        private void InitializeCommands()
        {
            _subCommand = ActivatorUtilities.CreateInstance<SubscriptionCommand>(AddinServices.Provider, this.btnSubscription);
            _updateCommand = ActivatorUtilities.CreateInstance<UpdateCommand>(AddinServices.Provider, this.btnCheckUpdates);
            _iconCommand = ActivatorUtilities.CreateInstance<IconCommand>(AddinServices.Provider, this.btnSyncIcons);
            _dataCommand = ActivatorUtilities.CreateInstance<DataCommand>(AddinServices.Provider, this.splitbtnData);

            // Force a ribbon icon re-apply after every MANUAL icon check (feature), even when the
            // check found nothing new and the policy would otherwise skip it.
            if (_iconCommand != null) _iconCommand.RefreshRequested += OnIconRefreshRequested;

            // Dynamic Ribbon control service (menus + buttons)
            _ribbon = new RibbonControlService(GetDb, GetRegistry, _iconService, _actionRouter, _logger);
            _ribbon.UseRegionTable("mbiXaddin_Country_Reference", "CountryCode", "CountryName");

            // ── Populate region dropdown immediately ──
            try
            {
                _ribbon.PopulateRegionDropdown(ddRegion, this.Factory);
            }
            catch (Exception ex)
            {
                // Decision 6-A: no silent swallow. DB may not be ready yet
                // (first-run before data sync) — dropdown stays empty, that's fine.
                _logger?.LogDebug($"PopulateRegionDropdown skipped: {ex.Message}", SourceName);
            }


            // ── Bind single-button controls from SYS_RIBBON_CONTROLS ──
            // كل زر مُعرَّف في الـ XML ومربوط بصفوف في SYS_RIBBON_CONTROLS
            // يُسجَّل هنا مرة واحدة. عند تغيير region، يُحدَّث تلقائياً عبر RebindAllButtons.
            //
            // أضف BindButton لكل زر تريد التحكم فيه عبر الجدول:
            //   _ribbon.BindButton(this.btnDiesel);
            //   _ribbon.BindButton(this.btnBitumen);
            //   _ribbon.BindButton(this.btnLiquidBitumen);
            // ────────────────────────────────────────────────────────────
        }

        private void ApplyInitialIcons()
        {
            // Gate on AreIconsReady (NOT just IsManifestLoaded): only apply once the background prewarm
            // has rendered every bindable icon into the cache, so this UI-thread apply is a pure cache
            // hit (assignment only) and never renders — icons can't stall Excel. If not ready yet, the
            // post-prewarm IconSyncStatus event drives the (warm) apply via HandleIconStateTransition.
            if (_iconService?.AreIconsReady == true)
            {
                _iconService.ApplyAndAuditIcons(this);
            }
            else
            {
                _logger?.LogDebug("Icons not pre-rendered yet — will apply after prewarm (state event).", SourceName);
            }
        }

        private void SubscribeToStateChanges()
        {
            // 5-A: capture the UI context now (we are on the UI thread during Ribbon load)
            // so HandleRegistryRebuilt — raised on a background thread — can marshal back safely.
            _uiContext = SynchronizationContext.Current;

            // 5-A: refresh dynamic ribbon content whenever the metadata registry is (re)built.
            // Fires after BOTH an online sync and offline cache priming — unlike the old
            // DataSync.Succeeded trigger, which never fired offline and left the ribbon empty
            // on cached-only ("frozen") data.
            if (_registry != null) _registry.OnRegistryRebuilt += HandleRegistryRebuilt;

            if (_state == null) return;

            _state.Changed += OnGlobalStateChanged;
            // ── Phase 3 / Decision 1-A ──
            // Snapshot الحالة الأوّلية وتسجيل النسخة المُطبّقة إن كانت الحالة جاهزة بالفعل.
            // هذا يمنع إعادة تطبيق الأيقونات فور الاشتراك إذا كانت قد طُبّقت مسبقاً
            // عبر ApplyInitialIcons أثناء الإقلاع.
            var snap = _state.Snapshot;
            _lastIconStatus = snap.IconState;
            if (IconApplicationPolicy.IsReady(snap.IconState))
                _lastAppliedIconVersion = snap.IconVersion;

            if (_state != null) _state.SetOrigin(AddinOrigin.Background);
        }
        // ═══════════════════════════════════════════════════════════
        // إدارة الحالة (State Management)
        // ═══════════════════════════════════════════════════════════

        private void OnGlobalStateChanged(AddinSnapshot snap)
        {
            if (!_isUIReady) return;

            try
            {
                // لا حاجة لـ Post — AddinState.Notify يضمن التنفيذ على UI Thread
                HandleStateChange(snap);
            }
            catch (Exception ex)
            {
                _logger?.LogWarning($"State change handling failed: {ex.Message}", SourceName);
            }
        }

        private void HandleStateChange(AddinSnapshot snap)
        {
            try
            {
                ApplyStateToControls(snap);

                // NOTE (5-A): dynamic ribbon content (menus, region dropdown, bound buttons)
                // is refreshed via IMetadataRegistry.OnRegistryRebuilt → RefreshDynamicRibbon,
                // which fires after BOTH an online sync and an offline cache load. It is no
                // longer driven from DataSync.Succeeded here, because that transition never
                // occurs offline and left the ribbon empty on cached-only ("frozen") data.
            }
            catch (COMException comEx) when (InteropConstants.IsExcelBusy(comEx))
            {
                _logger?.LogWarning("State update deferred — Excel busy.", SourceName);
            }
            catch (Exception ex)
            {
                _logger?.LogWarning($"HandleStateChange failed: {ex.Message}", SourceName);
            }
        }

        // ═══════════════════════════════════════════════════════════
        // Dynamic Ribbon refresh (5-A) — driven by registry rebuild
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// Raised by IMetadataRegistry when the registry is (re)built — after an online sync
        /// OR an offline load from the local cache. The event fires on a background thread,
        /// so we marshal to the UI thread before touching any Ribbon/COM object.
        /// </summary>
        private void HandleRegistryRebuilt()
        {
            var ctx = _uiContext;
            if (ctx != null)
                ctx.Post(_ => RefreshDynamicRibbon(), null);
            else
                RefreshDynamicRibbon(); // no captured context (very early init) — best effort
        }

        /// <summary>
        /// Re-reads the (now populated) registry/cache into the dynamic Ribbon controls.
        /// Safe to call repeatedly — every underlying call clears before it fills.
        /// </summary>
        private void RefreshDynamicRibbon()
        {
            if (!_isUIReady || _ribbon == null) return;

            try
            {
                _ribbon.Refresh();                                  // invalidate cached rows
                _ribbon.PopulateRegionDropdown(ddRegion, this.Factory);
                _ribbon.RebindAllButtons();
            }
            catch (COMException comEx) when (InteropConstants.IsExcelBusy(comEx))
            {
                _logger?.LogWarning("Dynamic ribbon refresh deferred — Excel busy.", SourceName);
            }
            catch (Exception ex)
            {
                _logger?.LogWarning($"Dynamic ribbon refresh failed: {ex.Message}", SourceName);
            }
        }

        private void ApplyStateToControls(AddinSnapshot snap)
        {
            if (snap == null) return;

            try
            {
                bool blocked = snap.IsBlockedByRequiredUpdate;
                bool dataReady = snap.SystemBootState == BootStatus.Ready;   // ← أضف

                // System actions — متاحة دائماً (لا تتأثر بـ dataReady)

                this.btnCheckUpdates.Enabled = !snap.IsUpdateBusy && !snap.IsBusy;
                this.btnSubscription.Enabled = !snap.IsLicenseBusy && !snap.IsBusy && !blocked;
                this.btnSyncIcons.Enabled = !snap.IsIconBusy && !snap.IsBusy && !blocked;

                // Data actions — تتطلب اكتمال الإقلاع (visual feedback)

                this.splitbtnData.Enabled = snap.DataSync.Status != DataSyncStatus.Running && !snap.IsBusy && !blocked;

                this.btnDiesel.Enabled = dataReady && !snap.IsBusy && !blocked;          // ← أضف
                this.btnLiquidBitumen.Enabled = dataReady && !snap.IsBusy && !blocked;   // ← أضف

                if (blocked)
                {
                    foreach (var tab in this.Tabs)
                    {
                        foreach (var group in tab.Groups)
                        {
                            foreach (var item in group.Items)
                            {
                                if (item == this.btnCheckUpdates) continue;
                                item.Enabled = false;
                            }
                        }
                    }
                }

                HandleIconStateTransition(snap);
            }
            catch (COMException comEx) when (InteropConstants.IsExcelBusy(comEx))
            {
                _logger?.LogWarning("Ribbon state update deferred — Excel busy.", SourceName);
            }
            catch (Exception ex)
            {
                _logger?.LogError("Failed to apply state to Ribbon controls.", ex, SourceName);
            }
        }



        private void HandleIconStateTransition(AddinSnapshot snap)
        {
            // ── Phase 3 / Decision 1-A ──
            // منطق القرار مُستخرَج إلى IconApplicationPolicy (كلاس نقي قابل للاختبار).
            // الدالة هنا مسؤولة فقط عن:
            //   1. سؤال Policy: هل نُطبّق الأيقونات؟
            //   2. تحديث الحرّاس المحليّة (_lastIconStatus, _lastAppliedIconVersion).
            //   3. تنفيذ الـ apply على UI thread مع حماية من الاستدعاء المتداخل.
            var decision = IconApplicationPolicy.Decide(
                previousTrackedStatus: _lastIconStatus,
                lastAppliedVersion: _lastAppliedIconVersion,
                currentStatus: snap.IconState,
                currentVersion: snap.IconVersion);

            // HOTFIX: حدّث الحرّاس فقط عندما Policy تريد ذلك.
            // NoChange decisions تحمل default(status)/null ولا يجب كتابتها
            // فوق القيم الفعلية — وإلا ستضيع حالة Succeeded + النسخة المُطبَّقة.
            if (decision.UpdateTrackedState)
            {
                _lastIconStatus = decision.NewTrackedStatus;
                _lastAppliedIconVersion = decision.NewTrackedVersion;
            }

            if (!decision.ShouldApply)
            {
                _logger?.LogDebug($"HandleIconStateTransition: no apply ({decision.Reason}).", SourceName);
                return;
            }

            // Apply via the shared, re-entrancy-guarded helper (also used by the manual force refresh).
            ApplyIconsGuarded(decision.Reason);
        }

        /// <summary>
        /// Re-applies icons to the ribbon and invalidates it, guarded against re-entrancy. Shared by
        /// the automatic state-driven path (HandleIconStateTransition) and the user-initiated manual
        /// force refresh (OnIconRefreshRequested). The apply itself is a pure cache hit (IconService
        /// renders nothing on the UI thread), so this never blocks Excel.
        /// </summary>
        private void ApplyIconsGuarded(string reason)
        {
            if (!_isUIReady || _iconService == null) return;

            // ── حماية من الاستدعاء المتداخل أثناء apply جارٍ ──
            if (Interlocked.Exchange(ref _isApplyingIcons, 1) != 0)
            {
                _logger?.LogDebug($"Apply icons skipped ({reason}) — apply already in progress.", SourceName);
                return;
            }

            try
            {
                _logger?.LogDebug($"Applying icons to Ribbon ({reason}).", SourceName);
                _iconService.ApplyAndAuditIcons(this);

                try
                {
                    this.RibbonUI?.Invalidate();
                }
                catch (COMException comEx) when (InteropConstants.IsExcelBusy(comEx))
                {
                    _logger?.LogDebug("Ribbon Invalidate deferred — Excel busy.", SourceName);
                }
            }
            finally
            {
                _isApplyingIcons = 0;
            }
        }

        /// <summary>
        /// Handles IIconCommand.RefreshRequested — raised after a MANUAL icon check. Marshals to the
        /// UI thread (the event may fire on a background thread) and force-re-applies icons regardless
        /// of the IconApplicationPolicy, because the user explicitly asked for a refresh.
        /// </summary>
        private void OnIconRefreshRequested()
        {
            var ctx = _uiContext;
            if (ctx != null)
                ctx.Post(_ => ApplyIconsGuarded("User-requested manual refresh"), null);
            else
                ApplyIconsGuarded("User-requested manual refresh");
        }
        private System.Windows.Forms.Timer _deferTimer;
        private int _deferAttempts;

        // 3-B: cap the readiness poll so a container that never initializes (e.g. a crash in
        // Bootstrapper.Initialize) does not leave a 300ms timer ticking forever. 300ms x 100 =
        // ~30s of grace, far beyond a normal cold start.
        private const int MaxDeferAttempts = 100;

        private void DeferInitializationUntilReady()
        {
            _deferAttempts = 0;
            _deferTimer = new System.Windows.Forms.Timer { Interval = 300 };
            _deferTimer.Tick += (s, args) =>
            {
                if (!AddinServices.IsInitialized)
                {
                    if (++_deferAttempts < MaxDeferAttempts) return;

                    // Give up — services never came up. Stop polling and surface it loudly.
                    StopDeferTimer();
                    Debug.WriteLine(
                        $"[ERROR] Ribbon deferred init aborted after {MaxDeferAttempts} attempts (~30s): " +
                        "AddinServices never initialized. Ribbon stays in its safe disabled state.");
                    return;
                }

                StopDeferTimer();

                try
                {
                    InitializeRibbonCore();
                    _logger?.LogInfo("Ribbon deferred initialization completed.", SourceName);
                }
                catch (Exception ex)
                {
                    _logger?.LogError("Ribbon deferred initialization failed.", ex, SourceName);
                }
            };
            _deferTimer.Start();
        }

        /// <summary>Stops and disposes the deferred-initialization poll timer (idempotent).</summary>
        private void StopDeferTimer()
        {
            if (_deferTimer == null) return;
            _deferTimer.Stop();
            _deferTimer.Dispose();
            _deferTimer = null;
        }

        // ═══════════════════════════════════════════════════════════
        //  (RibbonControlService)
        // ═══════════════════════════════════════════════════════════

        private void ddRegion_SelectionChanged(object sender, RibbonControlEventArgs e)
        {
            if (_state?.Snapshot.SystemBootState != BootStatus.Ready) return;   // ← أضف

            var selected = ddRegion.SelectedItem;
            if (selected == null || _ribbon == null) return;
            _ribbon.CurrentRegion = selected.Tag?.ToString() ?? "ALL";
            _ribbon.RebindAllButtons();  // تحديث الأزرار المنفردة بالـ region الجديد
        }

        /// <summary>
        /// Shared handler for ALL data-driven RibbonMenu controls (mnuDynamic, mnuBOQ,
        /// mnuMaterial, mnuLabor, mnuEquipment, mnuVendor, mnuSupplier, mnuSubContractor).
        /// Uses sender.Name to resolve which controlKey to load from SYS_RIBBON_CONTROLS, so
        /// every such menu is wired to THIS one handler in the designer (6-A) — no per-menu
        /// duplicate methods. Menus with different fill logic (mnuExport, mnuGARBBOQ,
        /// MyDynamicMenu) keep their own handlers.
        /// </summary>
        private void mnuDynamic_ItemsLoading(object sender, RibbonControlEventArgs e)
        {
            var menu = sender as RibbonMenu;
            if (menu == null || _ribbon == null) return;
            _ribbon.FillMenu(menu, menu.Name);
        }
        private void mnuGARBBOQ_ItemsLoading(object sender, RibbonControlEventArgs e)
        {
            var menu = sender as RibbonMenu;
            if (menu == null) return;

            // استخدام RibbonContentBuilder مع تفعيل الفلتر للتمدد التلقائي
            RibbonContentBuilder.Fill(
                menu,
                _registry,
                _db,
                ExportEntity,
                new EntityFilter { EntityKey = "T_EG_GARB_BOQ", ExpandViews = true },
                _iconService
            );
        }

        // ═══════════════════════════════════════════════════════════
        // أحداث الأزرار (Button Handlers)
        // ═══════════════════════════════════════════════════════════

        // ── نمط موحد لتنفيذ أوامر الأزرار بأمان ──
        // يضمن: telemetry + logging + حماية من الاستثناءات غير المتوقعة
        private async void SafeExecuteAsync(
            Func<Task> command,
            string telemetryName,
            string telemetryDetail,
            string errorContext,
            string userErrorMessage = null)
        {
            _telemetry?.TrackEvent(telemetryName, SourceName, telemetryDetail);
            try
            {
                await command().ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                _logger?.LogError($"{errorContext} failed.", ex, SourceName);
                if (userErrorMessage != null)
                {
                    DialogHelper.ShowError(userErrorMessage, errorContext);
                }
            }
        }

        private void btnSubscription_Click(object sender, RibbonControlEventArgs e)
        {
            if (_subCommand == null) return;
            SafeExecuteAsync(
                () => _subCommand.ExecuteAsync(),
                "Subscription_Click", "User viewed subscription status",
                "Subscription");
        }

        private void btnCheckUpdates_Click(object sender, RibbonControlEventArgs e)
        {
            if (_updateCommand == null) return;
            SafeExecuteAsync(
                () => _updateCommand.ExecuteAsync(),
                "UpdateCheck_Manual_Click", "User started manual update check",
                "Update Check",
                "An unexpected error occurred while checking for updates.\n\nPlease try again later.");
        }

        private void btnSyncIcons_Click(object sender, RibbonControlEventArgs e)
        {
            if (_iconCommand == null) return;
            SafeExecuteAsync(
                () => _iconCommand.ExecuteAsync(),
                "SyncIcons_Click", "User triggered icon sync",
                "Icon Sync");
        }

        private void splitbtnData_Click(object sender, RibbonControlEventArgs e)
        {
            if (_dataCommand == null) return;
            SafeExecuteAsync(
                () => _dataCommand.ExecuteAsync(),
                "SyncData_Click", "User triggered data sync",
                "Data Sync");
        }

        // ═══════════════════════════════════════════════════════════
        // الإغلاق
        // ═══════════════════════════════════════════════════════════

        public void Shutdown()
        {
            _isUIReady = false;

            try
            {
                StopDeferTimer();

                if (_state != null) _state.Changed -= OnGlobalStateChanged;
                if (_registry != null) _registry.OnRegistryRebuilt -= HandleRegistryRebuilt;   // 5-A
                if (_iconCommand != null) _iconCommand.RefreshRequested -= OnIconRefreshRequested;

                _subCommand?.Dispose();
                _updateCommand?.Dispose();
                _iconCommand?.Dispose();
                _dataCommand?.Dispose();
            }
            catch (Exception ex)
            {
                // Single funnel: LogError auto-forwards to telemetry via the OnSignificantLog bridge.
                _logger?.LogError("Ribbon shutdown error.", ex, SourceName);
            }
            finally
            {
                _subCommand = null;
                _updateCommand = null;
                _iconCommand = null;
                _dataCommand = null;

                _state = null;
                _logger = null;
                _telemetry = null;
                _taskPaneManager = null;
                _iconService = null;
                _registry = null;
                _security = null;
                _db = null;
                _pipeLog = null;
                _export = null;
                _actionRouter = null;
                _ribbon = null;
            }
        }

        // ═══════════════════════════════════════════════════════════
        // TaskPane Views
        // ═══════════════════════════════════════════════════════════

        private void btnControlPanel_Click(object sender, RibbonControlEventArgs e)
        {
            _taskPaneManager?.Toggle("admin", () =>
            {
                var view = new ControlPanelView();
                view.AddTab("license", "License", () => new LicensePanel(_state));
                view.AddTab("data", "Data", () => new DataPanel(_state, _db));
                view.AddTab("explorer", "Explorer",
                    () => new DataExplorerPanel(_db, _logger,
                        Globals.ThisAddIn.Application));
                view.AddTab("diagnostics", "Diagnostics",
                    () => new DiagnosticsPanel(_registry, _db, _state));
                return view;
            });
        }

        private static UserControl CreatePlaceholder(string title, string desc)
        {
            var uc = new UserControl { Dock = DockStyle.Fill, BackColor = Color.FromArgb(246, 246, 246) };
            uc.Controls.Add(new Label
            {
                Text = $"{title}\n\n{desc}",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 12f),
                ForeColor = Color.Gray
            });
            return uc;
        }

        private void btnUserGuide_Click(object sender, RibbonControlEventArgs e)
        {
            _taskPaneManager?.Toggle("guide", () =>
            {
                var view = new UserGuideView();
                view.AddPage("schema", "📋 Schema Reference (System Tables)", () => new SchemaGuidePanel());
                return view;
            });
        }

        private void btnETLinspector_Click(object sender, RibbonControlEventArgs e)
        {
            _taskPaneManager?.Toggle("etl", () =>
                new EtlInspectorView(_registry, _pipeLog, _db, _security));
        }

        // ═══════════════════════════════════════════════════════════
        // Export Menu
        // ═══════════════════════════════════════════════════════════

        private void mnuExport_ItemsLoading(object sender, RibbonControlEventArgs e)
        {
            var menu = sender as RibbonMenu;
            if (menu == null) return;
            menu.Items.Clear();

            RibbonContentBuilder.Fill(menu, _registry, _db, ExportEntity, iconService: _iconService);

        }

        private void ExportEntity(string key)
        {
            try
            {
                _actionRouter?.Execute("ExportService", key);
                //_export?.RenderToSheet(key);
            }
            catch (Exception ex)
            {
                DialogHelper.ShowError(
                    $"Failed to export to Excel.\n\nDetails: {ex.Message}",
                    "Export Failed");
            }
        }

        // ── Shared helpers (delegate to stored fields — no service locator) ──
        private IMetadataRegistry GetRegistry() => _registry;
        private LocalDbManager GetDb() => _db;
        private IIconService GetIconService() => _iconService;

        private void MyDynamicMenu_ItemsLoading(object sender, RibbonControlEventArgs e)
        {
            RibbonMenu menu = (RibbonMenu)sender;

            menu.Items.Clear();
            if (_actionRouter == null) return;

            RibbonContentBuilder.FillFromTable(
                menu,
                _db,
                "mbiXaddin_Sheet_Library",
                QueryMenuConfig.SheetLibrary,
                _actionRouter.Execute, _iconService);
        }

        private void btnDiesel_Click(object sender, RibbonControlEventArgs e)
            => _actionRouter?.Execute("ExportService", "T_DIESEL");

        private void btnLiquidBitumen_Click(object sender, RibbonControlEventArgs e)
            => _actionRouter?.Execute("ExportService", "T_BITUMEN");


        private void btnDataExplorer_Click(object sender, RibbonControlEventArgs e)
        {
            _taskPaneManager?.Toggle("explorer", () =>
                new DataExplorerPanel(_db, _logger, Globals.ThisAddIn.Application));
        }

        private void tglShowTabRepository_Click(object sender, RibbonControlEventArgs e)
        {
            // 1. الحصول على الزر لمعرفة حالته (مضغوط أم لا)
            Microsoft.Office.Tools.Ribbon.RibbonToggleButton btn = (Microsoft.Office.Tools.Ribbon.RibbonToggleButton)sender;

            // 2. إظهار أو إخفاء التبويب بناءً على حالة الزر
            this.tabRepository.Visible = btn.Checked;

            // 3. (خطوة اختيارية ممتازة) نقل المستخدم فوراً إلى التبويب الجديد عند فتحه
            if (btn.Checked)
            {
                // NOTE: ActivateTab(...) call is intentionally commented out above.
                // If re-enabled in the future, wrap it like this:
                //
                try { this.RibbonUI.ActivateTab("tabRepository"); }
                catch (Exception ex)
                {
                    _logger?.LogDebug($"ActivateTab skipped: {ex.Message}", SourceName);
                }
            }

        }

        private void btnLog_Click(object sender, RibbonControlEventArgs e)
        {
            RunTelemetryErrorDrill();   // ⚠️ TEMP — remove after verifying telemetry
            LogViewerPanel.ShowWindow();
        }

        // ════════════════ TEMP TELEMETRY DRILL — delete after verifying ════════════════
        // Fires a variety of errors through _logger (which now funnels to the telemetry server).
        // Expected on the server: ~6 telemetry_error rows exercising every new field.
        private void RunTelemetryErrorDrill()
        {
            const string SRC = "TelemetryDrill";

            // 1) Simple ERROR with a real exception (no inner).
            try { throw new InvalidOperationException("Drill #1: simple invalid operation."); }
            catch (Exception ex) { _logger?.LogError("Drill #1 — simple error.", ex, SRC); }

            // 2) ERROR with an INNER exception → verifies inner_type / inner_message.
            try
            {
                try { throw new FormatException("Drill #2 inner: bad number format."); }
                catch (Exception inner) { throw new ApplicationException("Drill #2: wrapper over inner.", inner); }
            }
            catch (Exception ex) { _logger?.LogError("Drill #2 — wrapped error.", ex, SRC); }

            // 3) FATAL via LogCritical → verifies the highest-severity path (severity = FATAL).
            try { throw new AccessViolationException("Drill #3: simulated fatal."); }
            catch (Exception ex) { _logger?.LogCritical("Drill #3 — critical error.", ex, SRC); }

            // 4) DATA/file error carrying a real path → re-verifies PII scrub (→ %USERPROFILE%).
            try
            {
                System.IO.File.ReadAllText(System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    "mbi_telemetry_drill_missing.txt"));
            }
            catch (Exception ex) { _logger?.LogError("Drill #4 — data/file error.", ex, SRC); }

            // 5) DUPLICATE error ×3 → verifies dedup + 'occurrences' (expect ONE row, occurrences ≥ 3).
            for (int i = 0; i < 3; i++)
            {
                try { throw new TimeoutException("Drill #5: repeated identical error."); }
                catch (Exception ex) { _logger?.LogError("Drill #5 — repeated error.", ex, SRC); }
            }

            // 6) Message-only ERROR (no exception object) → error_type = GenericError.
            _logger?.LogError("Drill #6 — message-only error (no exception).", null, SRC);
        }
        // ════════════════ END TEMP DRILL ════════════════
    }
}