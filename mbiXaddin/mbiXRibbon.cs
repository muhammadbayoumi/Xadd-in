using mbiXaddin.Core;
using mbiXaddin.Core.Bootstrap;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Models;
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

namespace mbiXaddin
{
    public partial class mbiXRibbon
    {
        private const string SourceName = "Ribbon";

        // ─── الخدمات ───
        private IAddinState _state;
        private ILoggerService _logger;
        private ITelemetryService _telemetry;

        // ─── الكوماندات ───
        private ISubscriptionCommand _subCommand;
        private IUpdateCommand _updateCommand;
        private IIconCommand _iconCommand;
        private IDataCommand _dataCommand;
        private ITaskPaneManager _taskPaneManager;



        // ─── سياق واجهة المستخدم ───
        private SynchronizationContext _uiContext;

        // ─── حراس الحالة ───
        private volatile bool _isUIReady = false;
        private IconSyncStatus _lastIconStatus = IconSyncStatus.Idle;
        private int _isApplyingIcons = 0;

        private void mbiXRibbon_Load(object sender, RibbonUIEventArgs e)
        {
            try
            {
                _uiContext = SynchronizationContext.Current;
                this.group1.Label = $"{Environment.UserName} ({Environment.MachineName})";
                this.group3.Visible = true;
                foreach (var item in this.group3.Items)
                {
                    item.Enabled = true;
                }                //this.group1.Label = $"Welcome, {Environment.UserName}";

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
            _taskPaneManager = AddinServices.Get<ITaskPaneManager>();

        }

        private void InitializeCommands()
        {
            _subCommand = ActivatorUtilities.CreateInstance<SubscriptionCommand>(AddinServices.Provider, this.btnSubscription);
            _updateCommand = ActivatorUtilities.CreateInstance<UpdateCommand>(AddinServices.Provider, this.btnCheckUpdates);
            _iconCommand = ActivatorUtilities.CreateInstance<IconCommand>(AddinServices.Provider, this.btnSyncIcons);
            _dataCommand = ActivatorUtilities.CreateInstance<DataCommand>(AddinServices.Provider, this.splitbtnData);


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
                this.splitbtnData.Enabled = snap.DataSync.Status != DataSyncStatus.Running && !snap.IsBusy;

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
                _dataCommand?.Dispose();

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
                _dataCommand = null;

                _state = null;
                _logger = null;
                _telemetry = null;
                _taskPaneManager = null;

            }
        }

        private async void splitbtnData_Click(object sender, RibbonControlEventArgs e)
        {
            if (_dataCommand == null) return;
            _telemetry?.TrackEvent("SyncData_Click", SourceName, "User triggered data sync");

            try
            {
                await _dataCommand.ExecuteAsync();
            }
            catch (ThreadAbortException)
            {
                Thread.ResetAbort();
            }
            catch (Exception ex)
            {
                _logger?.LogError("Data sync click failed.", ex, SourceName);
            }
        }



        private async void btnSyncIcons_Click(object sender, RibbonControlEventArgs e)
        {
            if (_iconCommand == null) return;
            _telemetry?.TrackEvent("SyncIcons_Click", SourceName, "User triggered icon sync");

            try
            {
                await _iconCommand.ExecuteAsync();
            }
            catch (Exception ex)
            {
                _logger?.LogError("Icon sync click failed.", ex, SourceName);
            }
        }


        private void btnControlPanel_Click(object sender, RibbonControlEventArgs e)
        {
            _taskPaneManager?.Toggle("admin", () =>
            {
                var state = AddinServices.Get<IAddinState>();
                var db = AddinServices.Get<LocalDbManager>();

                var view = new ControlPanelView();
                view.AddTab("license", "License", () => new LicensePanel(state));
                view.AddTab("data", "Data", () => new DataPanel(state, db));
                view.AddTab("explorer", "Explorer",
                    () => new DataExplorerPanel(db, AddinServices.Get<ILoggerService>(),
                        Globals.ThisAddIn.Application));
                view.AddTab("diagnostics", "Diagnostics",
                    () => new DiagnosticsPanel(
                        (MetadataRegistry)AddinServices.Get<IMetadataRegistry>(),
                        AddinServices.Get<LocalDbManager>(),
                        AddinServices.Get<IAddinState>()));
                return view;
            });
        }
        // ── Helper مؤقت للـ placeholder ──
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
                // Future pages:
                // view.AddPage("workflow", "🔄 Adding a New Table", () => new WorkflowPanel());
                // view.AddPage("etl", "⚙ ETL Inspector", () => new EtlInspectorPanel());
                return view;
            });
        }

        private void btnETLinspector_Click(object sender, RibbonControlEventArgs e)
        {
            _taskPaneManager?.Toggle("etl", () =>
            {
                var registry = (MetadataRegistry)AddinServices.Get<IMetadataRegistry>();
                PipelineLogger pipeLog = null;
                LocalDbManager db = null;
                try { pipeLog = AddinServices.Get<PipelineLogger>(); } catch { }
                try { db = AddinServices.Get<LocalDbManager>(); } catch { }
                return new EtlInspectorView(registry, pipeLog, db);
            });
        }

        // ═══════════════════════════════════════════════════════════
        // Export (EntityMenuBuilder)
        // ═══════════════════════════════════════════════════════════

        private void mnuExport_ItemsLoading(object sender, RibbonControlEventArgs e)
        {
            var menu = sender as RibbonMenu;
            if (menu == null) return;

            menu.Items.Clear();

            try
            {
                var registry = (MetadataRegistry)AddinServices.Get<IMetadataRegistry>();
                LocalDbManager db = null;
                try { db = AddinServices.Get<LocalDbManager>(); } catch { }

                var entities = registry.GetAll()
                    .Where(c => c.IsActive)
                    .OrderBy(c => c.DisplayName ?? c.EntityKey)
                    .ToList();

                if (entities.Count == 0)
                {
                    var empty = Factory.CreateRibbonButton();
                    empty.Label = "No tables available. Sync first.";
                    empty.Enabled = false;
                    menu.Items.Add(empty);
                    return;
                }

                foreach (var ctx in entities)
                {
                    var btn = Factory.CreateRibbonButton();
                    btn.Label = ctx.DisplayName ?? ctx.EntityKey;
                    btn.Tag = ctx.EntityKey;

                    // ── Rich ScreenTip ──
                    btn.ScreenTip = ctx.EntityKey;

                    int cols = ctx.HasColumns ? ctx.Columns.Count : 0;
                    int srcs = ctx.Sources?.Count ?? 0;
                    string strategy = ctx.Definition?.STORAGE_STRATEGY.ToString() ?? "?";
                    string tier = ctx.Definition?.LICENSE_TIER.ToString() ?? "?";
                    string pk = ctx.PrimaryKeyColumn != null
                        ? $"{ctx.PrimaryKeyColumn.ATTRIBUTE_KEY} ({ctx.PrimaryKeyColumn.DATA_TYPE})"
                        : "NONE";

                    // Sync state
                    string status = "Never synced";
                    int rows = 0;
                    string lastSync = "";
                    if (db != null)
                    {
                        try
                        {
                            var states = db.GetEntitySyncStates(ctx.EntityKey);
                            var synced = states?.Where(s => s.SourceKey != "*").ToList();
                            if (synced != null && synced.Count > 0)
                            {
                                rows = synced.Sum(s => s.RowCount);
                                status = synced.All(s => s.SyncStatus == "SYNCED") ? "SYNCED" : "PARTIAL";
                                var last = synced.Max(s => s.SyncedAt);
                                if (last.HasValue) lastSync = last.Value.ToString("yyyy-MM-dd HH:mm");
                            }
                        }
                        catch { }
                    }

                    btn.SuperTip =
                        $"Strategy: {strategy}\n" +
                        $"License: {tier}\n" +
                        $"Columns: {cols}\n" +
                        $"Sources: {srcs}\n" +
                        $"PK: {pk}\n" +
                        $"──────────────\n" +
                        $"Status: {status}\n" +
                        $"Rows: {rows}\n" +
                        (string.IsNullOrEmpty(lastSync) ? "" : $"Last Sync: {lastSync}\n");

                    btn.Click += (s, ev) =>
                    {
                        string key = ((RibbonButton)s).Tag?.ToString();
                        if (!string.IsNullOrEmpty(key)) ExportEntity(key);
                    };

                    menu.Items.Add(btn);
                }
            }
            catch (Exception ex)
            {
                _logger?.LogWarning($"Export menu failed: {ex.Message}", SourceName);
                var errBtn = Factory.CreateRibbonButton();
                errBtn.Label = "Error loading tables";
                errBtn.Enabled = false;
                menu.Items.Add(errBtn);
            }
        }

        private void ExportEntity(string entityKey)
        {
            try
            {
                var export = AddinServices.Get<ExportService>();
                export.RenderToSheet(entityKey);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Export failed for '{entityKey}':\n{ex.Message}",
                    "Export Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

    }

    }

// ==============================================================================
// 👤 خيارات تسمية الجروب (Group Label) بناءً على بيئة المستخدم والجهاز
// ==============================================================================

// الخيار 1: اسم المستخدم فقط (UserName)
// النتيجة المتوقعة: "مرحباً، Muhammad"
// الاستخدام الأمثل: لإعطاء طابع شخصي وودي للمهندس الذي يستخدم الإضافة.
// this.groupName.Label = $"مرحباً، {Environment.UserName}";

// الخيار 2: اسم الجهاز فقط (MachineName)
// النتيجة المتوقعة: "جهاز: DESKTOP-X9Y2Z"
// الاستخدام الأمثل: لأغراض الدعم الفني، أو إذا كانت الإضافة مرتبطة بترخيص للجهاز نفسه وليس للشخص.
// this.groupName.Label = $"جهاز: {Environment.MachineName}";

// الخيار 3: دمج اسم المستخدم مع اسم الجهاز معاً (موصى به)
// النتيجة المتوقعة: "Muhammad (DESKTOP-X9Y2Z)"
// الاستخدام الأمثل: احترافي جداً، يجمع بين الودية والتقنية (ممتاز لبيئة المكتب الفني).
//this.groupName.Label = $"{Environment.UserName} ({Environment.MachineName})";

// الخيار 4: دمج اسم المستخدم مع شبكة الشركة (DomainName)
// النتيجة المتوقعة: "Muhammad @ MYCOMPANY-DOMAIN"
// الاستخدام الأمثل: إذا كانت الإضافة مخصصة لشركة كبرى تعمل بنظام شبكات (Active Directory).
// this.groupName.Label = $"{Environment.UserName} @ {Environment.UserDomainName}";

// ==============================================================================
// 🛠️ متغيرات أخرى ممتازة للـ (Logging) أو شاشة الـ Admin (للعلم فقط):
// ==============================================================================
// string osVersion = Environment.OSVersion.ToString(); // مثال: Microsoft Windows NT 10.0.19045
// bool is64Bit = Environment.Is64BitOperatingSystem;   // لمعرفة هل الويندوز 64 بت أم 32 بت
// string sysPath = Environment.SystemDirectory;        // مثال: C:\Windows\system32