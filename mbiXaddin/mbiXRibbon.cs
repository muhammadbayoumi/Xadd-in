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
        private DynamicRibbonService _dynMenu;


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
                //this.group1.Label = $"{Environment.UserName} ({Environment.MachineName})";
                this.group1.Label = $"{Environment.UserName}";

                this.group3.Visible = false;
                foreach (var item in this.group3.Items)
                {
                    item.Enabled = false;
                }               
                //this.group1.Label = $"Welcome, {Environment.UserName}";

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

            // Dynamic menu
            _dynMenu = new DynamicRibbonService(GetDb, GetRegistry, _logger);
            _dynMenu.UseRegionTable("MBI_Country_Reference", "CountryCode", "CountryName");

            // ── Populate region dropdown immediately ──
            try
            {
                _dynMenu.PopulateRegionDropdown(ddRegion, this.Factory);
            }
            catch { }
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

                if (snap.DataSync.Status == DataSyncStatus.Succeeded)
                {
                    _dynMenu?.Refresh();
                    try
                    {
                        ddRegion?.Items.Clear();
                        _dynMenu?.PopulateRegionDropdown(ddRegion, this.Factory);
                    }
                    catch { }
                }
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
                // ── تعطيل ديناميكي عند التحديث الإجباري ──
                bool blocked = snap.IsBlockedByRequiredUpdate;

                // زر التحديث يبقى فعّالاً دائماً (ليضغط Install)
                this.btnCheckUpdates.Enabled = !snap.IsUpdateBusy && !snap.IsBusy;

                // كل الأزرار الأخرى تتعطل عند التحديث الإجباري
                this.btnSubscription.Enabled = !snap.IsLicenseBusy && !snap.IsBusy && !blocked;
                this.btnSyncIcons.Enabled = !snap.IsIconBusy && !snap.IsBusy && !blocked;
                this.splitbtnData.Enabled = snap.DataSync.Status != DataSyncStatus.Running && !snap.IsBusy && !blocked;

                // تعطيل كل المجموعات ديناميكياً ما عدا المجموعة التي فيها زر التحديث
                if (blocked)
                {
                    foreach (var tab in this.Tabs)
                    {
                        foreach (var group in tab.Groups)
                        {
                            foreach (var item in group.Items)
                            {
                                // أبقِ زر التحديث فعّالاً
                                if (item == this.btnCheckUpdates) continue;
                                item.Enabled = false;
                            }
                        }
                    }
                }

                // ── رسم الأيقونات ──
                HandleIconStateTransition(snap);
            }
            catch (COMException comEx) when (comEx.HResult == unchecked((int)0x8001010A))
            {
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
                    // Populate region dropdown after deferred init
                    try { _dynMenu?.PopulateRegionDropdown(ddRegion, this.Factory); } catch { }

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
        //  (DynamicRibbonService)
        // ═══════════════════════════════════════════════════════════

        private void ddRegion_SelectionChanged(object sender, RibbonControlEventArgs e)
        {
            var selected = ddRegion.SelectedItem;
            if (selected == null || _dynMenu == null) return;
            _dynMenu.CurrentRegion = selected.Tag?.ToString() ?? "ALL";
        }

        private void mnuDynamic_ItemsLoading(object sender, RibbonControlEventArgs e)
        {
            var menu = sender as RibbonMenu;
            if (menu == null || _dynMenu == null) return;

            // Ensure region dropdown is populated
            _dynMenu.PopulateRegionDropdown(ddRegion, this.Factory);

            // Build dynamic menu
            _dynMenu.Fill(menu);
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
                DialogHelper.ShowError(
                    "An unexpected error occurred while checking for updates.\n\n" +
                    "Please try again later.",
                    "Update Failed");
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
                _dynMenu = null;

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
                        AddinServices.Get<IMetadataRegistry>(),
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
                var registry = (IMetadataRegistry)AddinServices.Get<IMetadataRegistry>();
                PipelineLogger pipeLog = null;
                LocalDbManager db = null;
                try { pipeLog = AddinServices.Get<PipelineLogger>(); } catch { }
                try { db = AddinServices.Get<LocalDbManager>(); } catch { }
                return new EtlInspectorView(registry, pipeLog, db);
            });
        }



        // ═══════════════════════════════════════════════════════════
        // Export Menu (RibbonMenuBuilder)
        // ═══════════════════════════════════════════════════════════

        private void mnuExport_ItemsLoading(object sender, RibbonControlEventArgs e)
        {
            var menu = sender as RibbonMenu;
            if (menu == null) return;
            RibbonMenuBuilder.Fill(menu, GetRegistry(), GetDb(), ExportEntity);
        }

        private void ExportEntity(string tag)
        {
            try
            {
                var export = AddinServices.Get<ExportService>();

                // Support "entityKey|viewKey" format from RibbonMenuBuilder
                int sep = tag.IndexOf('|');
                if (sep > 0)
                    export.RenderToSheet(tag.Substring(0, sep), viewKey: tag.Substring(sep + 1), includeLinked: true);
                else
                    export.RenderToSheet(tag);
            }
            catch (Exception ex)
            {
                DialogHelper.ShowError(
                    $"Failed to export to Excel.\n\nDetails: {ex.Message}",
                    "Export Failed");
            }
        }
        // ── Shared helpers (reusable by all menus) ──
        private IMetadataRegistry GetRegistry()
            => AddinServices.Get<IMetadataRegistry>();
        
        private LocalDbManager GetDb()
        {
            try { return AddinServices.Get<LocalDbManager>(); } catch { return null; }
        }



        private void MyDynamicMenu_ItemsLoading(object sender, RibbonControlEventArgs e)
        {
            RibbonMenu menu = (RibbonMenu)sender;

            // تأكد من تهيئة قاعدة البيانات الخاصة بك

            // مسح العناصر القديمة إن وجدت لتجنب التكرار
            menu.Items.Clear();

            // استدعاء الدالة باستخدام الإعداد الجاهز الذي كتبته (QueryMenuConfig.SheetLibrary)
            RibbonMenuBuilder.FillFromTable(
                menu,
                GetDb(),
                "MBI_Sheet_Library",
                QueryMenuConfig.SheetLibrary, // هذا الإعداد يحتوي على GroupCol و OrderCol و ActionCol
                ActionRouter.Execute);
        }
        /// <summary>
        /// الدالة التي يتم استدعاؤها عند الضغط على أي زر في القائمة
        /// </summary>
        /// <param name="actionClassName">اسم الكلاس القادم من عمود onAction</param>
        /// <param name="sheetKey">المعرف القادم من عمود SheetKey</param>
        private void ExecuteMenuAction(string actionClassName, string sheetKey)
        {
            if (string.IsNullOrWhiteSpace(actionClassName))
            {
                DialogHelper.ShowWarning(
                    "No action is linked to this button.",
                    "No Action");
                return;
            }

            try
            {
                // 1. تحديد مسار الكلاس بالكامل (Namespace + Class Name)
                // يجب تعديل الـ Namespace ليتطابق مع مكان وجود الكلاسات الخاصة بك
                string fullClassName = $"mbiXaddin.UI.Commands.{actionClassName}";
                Type type = Type.GetType(fullClassName);

                if (type != null)
                {
                    // 2. إنشاء نسخة من الكلاس
                    object instance = Activator.CreateInstance(type);

                    // 3. استدعاء الدالة المسؤولة عن التنفيذ داخل الكلاس (مثلاً دالة اسمها Execute)
                    // نفترض أن الكلاسات التي تستدعيها تحتوي على دالة Execute(string sheetKey)
                    var method = type.GetMethod("Execute");
                    if (method != null)
                    {
                        method.Invoke(instance, new object[] { sheetKey });
                    }
                    else
                    {
                        DialogHelper.ShowError(
                            $"The command '{actionClassName}' does not have an Execute method.\n\n" +
                            "Please verify the action configuration.",
                            "Configuration Error");

                    }
                }
                else
                {
                    DialogHelper.ShowError(
                        $"Command class '{actionClassName}' was not found.\n\n" +
                        "Ensure it exists in the mbiXaddin.UI.Commands namespace.",
                        "Configuration Error");
                }
            }
            catch (Exception ex)
            {
                DialogHelper.ShowError(
                    $"An error occurred while executing '{actionClassName}'.\n\n" +
                    $"Details: {ex.Message}",
                    "Action Failed");
            }
        }

        private void button3_Click(object sender, RibbonControlEventArgs e)
        {
            // اختبار الشكل الحديث
            DialogHelper.RunVisualTest();

            // للتبديل للكلاسيكي واختباره:
            // DialogHelper.Mode = DialogMode.Classic;
            // DialogHelper.RunVisualTest();
        }

        private void btnDiesel_Click(object sender, RibbonControlEventArgs e)
                    => SafeExport("T_DIESEL");

        private void btnLiquidBitumen_Click(object sender, RibbonControlEventArgs e)
            => SafeExport("T_BITUMEN");

        private void SafeExport(string entityKey)
        {
            try
            {
                var export = AddinServices.Get<ExportService>();
                export.SafeRenderToSheet(entityKey);
            }
            catch (Exception ex)
            {
                DialogHelper.ShowWarning(ex.Message, "Export");
            }
        }

        private void btnDataExplorer_Click(object sender, RibbonControlEventArgs e)
        {
            _taskPaneManager?.Toggle("explorer", () =>
            {
                // استدعاء الخدمات المطلوبة
                var db = AddinServices.Get<LocalDbManager>();
                var logger = AddinServices.Get<ILoggerService>();

                // تمرير الـ 3 مُعاملات بشكل صحيح بدون أقواس مزدوجة
                var view = new DataExplorerPanel(
                    db,
                    logger,
                    Globals.ThisAddIn.Application
                );

                return view;
            });
        }
        private void RunDialogTests()
        {
            // 1. Information Message (Green or Accent Default)
            using (var dlg1 = new mbiXaddin.Infrastructure.UI.ModernDialog(
                "Data has been successfully saved to the database. No errors found.",
                "Operation Successful",
                MessageBoxIcon.Information,
                MessageBoxButtons.OK,
                MessageBoxDefaultButton.Button1,
                isRtl: false))
            {
                dlg1.ShowDialog();
            }

            // 2. Warning Message (Orange)
            using (var dlg2 = new mbiXaddin.Infrastructure.UI.ModernDialog(
                "This sheet will be permanently deleted from the Excel file. Are you sure you want to continue?",
                "Important Warning",
                MessageBoxIcon.Warning,
                MessageBoxButtons.YesNo,
                MessageBoxDefaultButton.Button2, // Default button is "No" for safety
                isRtl: false))
            {
                dlg2.ShowDialog();
            }

            // 3. Error Message (Red)
            using (var dlg3 = new mbiXaddin.Infrastructure.UI.ModernDialog(
                "Connection to the server failed. Please check your internet connection and try again later.",
                "System Error",
                MessageBoxIcon.Error,
                MessageBoxButtons.RetryCancel,
                MessageBoxDefaultButton.Button1,
                isRtl: false))
            {
                dlg3.ShowDialog();
            }

            // 4. Question Message (Blue)
            using (var dlg4 = new mbiXaddin.Infrastructure.UI.ModernDialog(
                "Do you want to save changes to the document before closing the application?",
                "Confirm Save",
                MessageBoxIcon.Question,
                MessageBoxButtons.YesNoCancel,
                MessageBoxDefaultButton.Button1,
                isRtl: false))
            {
                var result = dlg4.ShowDialog();

                // Example of how to read the result
                if (result == DialogResult.Yes)
                {
                    MessageBox.Show("You selected: Yes (Saving changes...)");
                }
            }
        }
        private void button4_Click(object sender, RibbonControlEventArgs e)
        {
            RunDialogTests();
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