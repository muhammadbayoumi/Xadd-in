using mbiXaddin.Core;
using mbiXaddin.Bootstrap;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Models;
using mbiXaddin.Core.Modules;              // ModuleCatalog (the module controls and their owners)
using mbiXaddin.Core.Notifications;
using mbiXaddin.Core.Security;
using mbiXaddin.Core.Setup;
using mbiXaddin.Core.UI;                   // RequiredUpdateCopy (pane captions/copy)
using mbiXaddin.Infrastructure.Icon;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Core.Logging;
using mbiXaddin.Infrastructure.Logging;   // LogMode / RuntimeMode (developer-mode gate)
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Security;
using mbiXaddin.Infrastructure.Services;
using mbiXaddin.Infrastructure.Setup;
using mbiXaddin.Infrastructure.Engines;
using mbiXaddin.Infrastructure.Telemetry;
using mbiXaddin.Infrastructure.UI;
using mbiXaddin.Infrastructure.Update;
using mbiXaddin.UI.Commands;
using mbiXaddin.UI.Modules;
using mbiXaddin.UI.Notifications;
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

        // ─── Services (resolved once in InitializeServices — single resolution point) ───
        private IAddinState _state;
        private ILoggerService _logger;
        private ITelemetryService _telemetry;
        private ITaskPaneManager _taskPaneManager;
        private IIconService _iconService;
        private IMetadataRegistry _registry;
        private INotificationCenter _notifications;

        // The first-run setup session's owner (issue #30). The ribbon only renders its snapshot.
        private IFirstRunSetup _setup;

        // The notification feature lives in UI/Notifications: the presenter owns the ribbon control,
        // the notifier turns finished syncs into notices. The ribbon only constructs and forwards.
        private NotificationPresenter _notificationUi;
        private StaleDataNotifier _staleNotifier;

        // Controls switched off by the required-update sweep, so clearing the block can switch exactly
        // those back on. Holding the references is safe: the ribbon owns these controls anyway, the set
        // is bounded by the control count, and it is emptied on restore.
        //
        // A SET, not a list: the sweep now runs more than once inside a single block (RefreshDynamicRibbon
        // re-asserts it after a rebind), so the same control can be recorded repeatedly.
        private readonly HashSet<RibbonControl> _blockedControls = new HashSet<RibbonControl>();

        // Latching gate for the lock. A field, not a local, because the decision spans state changes:
        // IsBlockedByRequiredUpdate disappears while the update is still required.
        private readonly RequiredUpdateLock _requiredUpdateLock = new RequiredUpdateLock();
        private ISecurityContext _security;
        private LocalDbManager _db;
        private ExportEngine _export;
        private RibbonControlService _ribbon;
        private mbiXaddin.Core.Assets.CountryCatalogSource _countries;   // the Region list's names (#854)
        private IActionRouter _actionRouter;

        // ─── Commands ───
        private ISubscriptionCommand _subCommand;
        private IUpdateCommand _updateCommand;
        private IIconCommand _iconCommand;
        private IAssetCommand _assetCommand;

        // One per catalogue module, in ribbon order (design 2.5.5). Host types only: a module command names no mbi.*
        // type, so holding them here loads nothing of a module at start-up (rule L3).
        private readonly List<ModuleCommand> _moduleCommands = new List<ModuleCommand>();
        private IDataCommand _dataCommand;

        // ─── State guards ───
        private volatile bool _isUIReady = false;
        private IconSyncStatus _lastIconStatus = IconSyncStatus.Idle;
        private string _lastAppliedIconVersion;          // ← Phase 3 / Decision 1-A (idempotency guard)
        private int _isApplyingIcons = 0;

        // ─── First-icon-apply instrumentation ───
        // Between mbiXRibbon_Load and the first successful apply the ribbon is already on screen with
        // unstyled buttons — the "buttons briefly have no icons" the user sees. Nothing measured that
        // window, so its real length was unknown. Started at Load, stopped by the first apply from
        // EITHER site (ApplyInitialIcons when the prewarm already finished, ApplyIconsGuarded when the
        // post-prewarm state event drives it). Reported once per session.
        private readonly Stopwatch _sinceRibbonLoad = new Stopwatch();
        private int _iconApplyReported = 0;

        // Above this, the unstyled window is long enough for a user to notice and report it.
        private const long SlowIconApplyMs = 1000;

        // 5-A: captured UI SynchronizationContext, used to marshal
        // IMetadataRegistry.OnRegistryRebuilt (raised on a background thread) back onto the
        // UI thread before touching any Ribbon/COM object.
        private SynchronizationContext _uiContext;

        private void mbiXRibbon_Load(object sender, RibbonUIEventArgs e)
        {
            // Office has the ribbon on screen from here on — start the clock that measures how long it
            // stays unstyled. Before any early return below, so a deferred init is timed too.
            _sinceRibbonLoad.Restart();

            try
            {
                this.group1.Label = $"{Environment.UserName}";

                // The Console group is the add-in's diagnostic surface — the log viewer, the ETL
                // inspector, and the unfinished buttons that used to sit in "Coming soon". One gate on
                // the GROUP replaces the per-control checks: a diagnostic button added tomorrow is
                // hidden in the shipped build by where it lives, not by remembering a line here.
                //
                // It also removes what "Coming soon" was doing — a visible group, hidden, whose seven
                // items were then disabled one by one. Two mechanisms for one intent, and the disabling
                // was permanent: a disabled dynamic menu never raises ItemsLoading, so nothing in that
                // group could ever come back within the session.
                this.grpConsole.Visible = LogMode.Current == RuntimeMode.Developer;
#if !DEBUG
                // What opens its window is in no release build. RebarX's group, where it stands beside today's button, is (#2029).
                this.btnWebWindow.Visible = false;
#endif

                // ── System readiness check ──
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
                // Single funnel: LogError auto-forwards to telemetry via the TelemetryLogSink.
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

            // Whether this PAINTED, not whether the icons happened to be ready — the two were treated as
            // the same fact, and the gap between them is where a whole session's icons went missing.
            bool iconsPainted = ApplyInitialIcons();

            // BEFORE subscribing, so the first state event already finds the setup group to render. Whether
            // this is a first run is the setup record's answer (issue #30), read from disk — not whether the
            // icons happen to be loaded yet, which raced the icon prewarm.
            EnterSetupPresentationIfNeeded();

            SubscribeToStateChanges(iconsPainted);

            // Give the country tabs their initial state. The starting region is "ALL", which owns
            // neither tab, so in the normal case this simply confirms the hidden state the designer
            // already ships — it matters when a region was restored or seeded to a country.
            ApplyRegionTabPolicy(_ribbon?.CurrentRegion);

            // The UI is now ready to receive events.
            _isUIReady = true;

            // Initial state push.
            if (_state != null) ApplyStateToControls(_state.Snapshot);

            // Last chance: the prewarm may have finished mid-initialization, and if it published before
            // the subscription above, that event was never delivered to us at all.
            ApplyIconsIfStillUnpainted();

            // 5-A: if the registry was primed before the UI was ready, reflect it now
            // (we may have missed the OnRegistryRebuilt event raised during priming).
            if (_registry != null && _registry.Count > 0) RefreshDynamicRibbon();
        }

        // ═══════════════════════════════════════════════════════════
        // Internal initialization — the single resolution point for all services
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
            _notifications = AddinServices.Get<INotificationCenter>();
            _security = AddinServices.Get<ISecurityContext>();
            _export = AddinServices.Get<ExportEngine>();
            _actionRouter = AddinServices.Get<IActionRouter>();
            _setup = AddinServices.Get<IFirstRunSetup>();

            // ── Infrastructure services (may not be ready — safe resolution) ──
            try { _db = AddinServices.Get<LocalDbManager>(); }
            catch (Exception ex)
            {
                // Q3: a real DI/DB resolution failure must not vanish in Release (Debug.WriteLine is
                // compiled out). LogError auto-forwards to telemetry via the TelemetryLogSink; the
                // ribbon then runs degraded (empty data dropdowns) but the cause is now observable.
                _logger?.LogError("LocalDbManager unavailable — ribbon runs with empty data dropdowns.", ex, SourceName);
            }
        }

        private void InitializeCommands()
        {
            _subCommand = ActivatorUtilities.CreateInstance<SubscriptionCommand>(AddinServices.Provider, this.btnSubscription);

            // NOT optional, and its absence is silent — which is how it survived five months.
            // Initialize() starts the background licence refresh, so without it the licence is only ever
            // re-checked when the user happens to click the button. Commit 4a7a321 (2026-03-16) deleted
            // this one line and kept the line above it, so the command was still built and still handled
            // clicks; only its startup work disappeared, and nothing anywhere said so.
            _subCommand.Initialize();

            _updateCommand = ActivatorUtilities.CreateInstance<UpdateCommand>(AddinServices.Provider, this.btnCheckUpdates);
            _iconCommand = ActivatorUtilities.CreateInstance<IconCommand>(AddinServices.Provider, this.btnSyncIcons);
            _assetCommand = ActivatorUtilities.CreateInstance<AssetCommand>(AddinServices.Provider, this.btnSyncAssets);
            _dataCommand = ActivatorUtilities.CreateInstance<DataCommand>(AddinServices.Provider, this.splitbtnData);
            CreateModuleCommands();

            // Force a ribbon icon re-apply after every MANUAL icon check (feature), even when the
            // check found nothing new and the policy would otherwise skip it.
            if (_iconCommand != null) _iconCommand.RefreshRequested += OnIconRefreshRequested;

            // Dynamic Ribbon control service (menus + buttons)
            // The Region list's names and keys come from the countries asset (#854), not a database table.
            // The asset is read in the background; its Changed is subscribed in SubscribeToStateChanges,
            // once the UI context it marshals to has been captured.
            _countries = new mbiXaddin.Core.Assets.CountryCatalogSource(
                AddinServices.Get<mbiXaddin.Core.Assets.IAssetService>(), _logger);
            _ribbon = new RibbonControlService(GetDb, GetRegistry, _iconService, _actionRouter, _logger,
                AddinServices.Get<ExportRegion>(), _countries.Get);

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
            // Each XML button whose Name matches a CONTROL_KEY in _SYS_RIBBON_CONTROLS is registered
            // here ONCE. Label/ScreenTip/SuperTip/Icon/Action all come from the data row (region-aware);
            // on region change they refresh automatically via RebindAllButtons (ddRegion_SelectionChanged
            // and RefreshDynamicRibbon). Add a BindButton line for any further data-driven single button.
            _ribbon.BindSplitButton(this.splitDiesel, new[] { this.splitDieselView1, this.splitDieselView2,
                this.splitDieselView3, this.splitDieselView4, this.splitDieselView5 });
            _ribbon.BindButton(this.btnLiquidBitumen);

            // ── Bind the library menus' own tooltips the same way (#705) ──
            // A menu reads its rows only when it opens, too late for the tooltip on its button. Each
            // menu listed here shows the SCREEN_TIP/SUPER_TIP of the row that stands for it.
            _ribbon.BindMenu(this.mnuEurocode);
            _ribbon.BindMenu(this.mnuAashto);
            _ribbon.BindMenu(this.mnuSbc);
            _ribbon.BindMenu(this.mnuShc);
            _ribbon.BindMenu(this.mnuScd);
            _ribbon.BindMenu(this.mnuRics);
            _ribbon.BindMenu(this.mnuGuides);
        }

        // ═══════════════════════════════════════════════════════════
        // First-run setup group (issue #30)
        // ═══════════════════════════════════════════════════════════
        //
        // On a first run the RateX tab shows ONE group, "Setup" (grpFirstRunSetup), and every other group is
        // hidden until every required download has arrived. The group is the owner's request: a group of
        // its own, shown only during the first install, instead of surgery inside group2 — so btnSyncIcons
        // stays the icon lane's button throughout.
        //
        // Who decides what: the coordinator (Infrastructure/Setup) owns the session and its snapshot; the
        // pure FirstRunSetupView turns that snapshot into words and visibility; this region only writes the
        // result onto three native controls and hides or restores the other groups. Nothing here keeps a
        // clock: the old 30 s backstop revealed the ribbon mid-download on every weak first run, and the
        // coordinator's watchdog now ends a stalled setup with Retry instead (rulings 1 and 3).

        /// <summary>Groups hidden for setup, restored when setup lets go. Empty on every later start.</summary>
        private readonly List<RibbonGroup> _hiddenGroupsForSetup = new List<RibbonGroup>();

        /// <summary>The setup group is on screen and this ribbon listens to the coordinator.</summary>
        private bool _setupPresentationActive;

        /// <summary>The last view written, so an unchanged view costs no COM writes and the click knows its action.</summary>
        private SetupGroupView? _lastSetupView;

        /// <summary>
        /// On a first run only: hides every group except "Setup" and starts rendering it. "First run" is the
        /// coordinator's answer from the setup record (ruling 1A), not the icon folder, so a setup interrupted
        /// after the icons arrived resumes instead of opening a ribbon with no data.
        /// </summary>
        private void EnterSetupPresentationIfNeeded()
        {
            if (_setup == null || !_setup.IsSetupNeeded) return;

            try
            {
                foreach (var tab in this.Tabs)
                {
                    // The Module tab is the module system's alone: its groups have one owner each (design 2.5.5, G15),
                    // and restoring "every hidden group" would bring back a group its owner hid.
                    if (!FirstRunSetupView.ShouldReduceTab(tab.Name)) continue;

                    foreach (var group in tab.Groups)
                    {
                        if (ReferenceEquals(group, this.grpFirstRunSetup)) continue;
                        if (!group.Visible) continue;
                        group.Visible = false;
                        _hiddenGroupsForSetup.Add(group);
                    }
                }

                _logger?.LogInfo(
                    $"First run: {_hiddenGroupsForSetup.Count} ribbon group(s) hidden — only 'Setup' shows until " +
                    "every required download has arrived (icons, metadata, data).", SourceName);
            }
            catch (Exception ex)
            {
                // A ribbon left half-hidden is worse than one never hidden. Give the hidden groups back and
                // keep the setup group beside them, so its progress and Retry are still on screen.
                _logger?.LogWarning($"Setup presentation could not hide the ribbon: {ex.Message}. " +
                                    "Showing the setup group beside the full ribbon instead.", SourceName);
                RestoreTheHiddenRibbon(leaveSetup: false, reason: "hide failed part-way");
            }

            _setupPresentationActive = true;
            _setup.Changed += OnSetupChanged;
            RenderSetupGroup();
        }

        /// <summary>The coordinator's event (ruling 10B). Posted to the UI thread by the coordinator.</summary>
        private void OnSetupChanged(SetupSnapshot snapshot)
        {
            if (!_setupPresentationActive) return;

            try { RenderSetupGroup(); }
            catch (Exception ex)
            {
                _logger?.LogWarning($"Setup group render failed: {ex.Message}", SourceName);
            }
        }

        /// <summary>
        /// Writes the current view onto the group, and gives the ribbon back once the view stops holding it.
        /// Called on every setup snapshot and on every state change (a required update changes the button).
        /// </summary>
        private void RenderSetupGroup()
        {
            if (!_setupPresentationActive || _setup == null) return;

            try
            {
                var view = FirstRunSetupView.From(_setup.Snapshot, _requiredUpdateLock.IsLocked, CurrentUpdateButton());

                // "Unchanged" is SetupGroupView's own equality over all eight fields, which UI.Tests holds; the first
                // render compares against null and always writes (merge gate on #80, should fix: a hand-written
                // six-field copy here could drift from it with every test green).
                if (_lastSetupView != view)
                {
                    var btn = this.btnFirstRunSetup;
                    btn.Label = RibbonText.Clamp(view.Button.Label);
                    btn.ScreenTip = RibbonText.Clamp(view.Button.ScreenTip);
                    btn.SuperTip = RibbonText.Clamp(view.SuperTip);
                    btn.Enabled = view.Button.Enabled;
                    if (btn.OfficeImageId != view.ImageMso) btn.OfficeImageId = view.ImageMso;

                    this.lblFirstRunSetupStatus.Label = RibbonText.Clamp(view.StatusLine);
                    this.lblFirstRunSetupDetail.Label = RibbonText.Clamp(view.DetailLine);
                }

                if (this.grpFirstRunSetup.Visible != view.GroupVisible) this.grpFirstRunSetup.Visible = view.GroupVisible;
                _lastSetupView = view;

                // The ONLY way back for the rest of the ribbon: the view releases it on success alone. A
                // failure never does (ruling 1), and neither does a required update (ruling 4B).
                if (!view.KeepRibbonHidden) RestoreTheHiddenRibbon(leaveSetup: true, reason: "setup finished");
            }
            catch (COMException comEx) when (InteropConstants.IsExcelBusy(comEx))
            {
                // The next snapshot or state change renders again.
                _logger?.LogDebug("Setup group render deferred — Excel busy.", SourceName);
            }
        }

        /// <summary>What btnCheckUpdates itself shows now: the setup group borrows it whole for a required update.</summary>
        private RibbonButtonView CurrentUpdateButton()
        {
            var snap = _state?.Snapshot;
            if (snap == null) return UpdateButtonView.From(UpdateButtonPhase.CriticalUpdate, string.Empty, false);

            var phase = UpdatePhaseResolver.Resolve(snap.UpdateState, snap.IsUpdateReady, snap.IsOnline, snap.IsUpdateRequired);
            return UpdateButtonView.From(phase, snap.NewVersion, snap.CanUseUpdates);
        }

        /// <summary>
        /// Shows every hidden group again, once. Each group in its own try: one that refuses must not strand
        /// the rest.
        /// </summary>
        /// <param name="leaveSetup">
        /// Setup has finished: stop rendering the group and stop listening to the coordinator. False when the
        /// hiding itself failed — the group then stays on screen beside the full ribbon.
        /// </param>
        private void RestoreTheHiddenRibbon(bool leaveSetup, string reason)
        {
            if (_hiddenGroupsForSetup.Count > 0)
            {
                int restored = 0;
                foreach (var group in _hiddenGroupsForSetup)
                {
                    try { group.Visible = true; restored++; }
                    catch (Exception ex)
                    {
                        _logger?.LogWarning($"Could not restore a hidden ribbon group: {ex.Message}", SourceName);
                    }
                }

                // Cleared either way: a group that would not come back will not on a retry either.
                _hiddenGroupsForSetup.Clear();
                _logger?.LogInfo($"Ribbon restored ({restored} group(s)) — {reason}.", SourceName);
            }

            if (leaveSetup) LeaveSetupPresentation();
        }

        private void LeaveSetupPresentation()
        {
            if (!_setupPresentationActive) return;
            _setupPresentationActive = false;
            if (_setup != null) _setup.Changed -= OnSetupChanged;
        }

        private void btnFirstRunSetup_Click(object sender, RibbonControlEventArgs e)
        {
            if (_setup == null || _lastSetupView == null) return;

            switch (_lastSetupView.Value.Action)
            {
                case SetupButtonAction.Retry:
                    SafeExecuteAsync(
                        () => _setup.RetryAsync(),
                        "FirstRunSetup_Retry_Click", "User retried first-run setup",
                        "Setup retry");
                    break;

                case SetupButtonAction.InstallUpdate:
                    // The same command btnCheckUpdates runs (ruling 4B): one install path, two buttons.
                    if (_updateCommand == null) return;
                    SafeExecuteAsync(
                        () => _updateCommand.ExecuteAsync(),
                        "FirstRunSetup_Update_Click", "User started the required update from the setup group",
                        "Update Check",
                        UpdateErrorMessage);
                    break;
            }
        }

        /// <summary>
        /// Paints the icons if the prewarm has already finished. Returns whether it actually did —
        /// which is the fact SubscribeToStateChanges must seed from, and used to assume.
        /// </summary>
        private bool ApplyInitialIcons()
        {
            // Gate on AreIconsReady (NOT just IsManifestLoaded): only apply once the background prewarm
            // has rendered every bindable icon into the cache, so this UI-thread apply is a pure cache
            // hit (assignment only) and never renders — icons can't stall Excel. If not ready yet, the
            // post-prewarm IconSyncStatus event drives the (warm) apply via HandleIconStateTransition.
            if (_iconService?.AreIconsReady == true)
            {
                _iconService.ApplyAndAuditIcons(this);
                ReportFirstIconApply("prewarm already complete at load");
                return true;
            }

            _logger?.LogDebug("Icons not pre-rendered yet — will apply after prewarm (state event).", SourceName);
            return false;
        }

        /// <summary>
        /// The last line of defence for the startup apply: paints the icons if the prewarm finished
        /// DURING ribbon initialization and no apply has happened yet.
        ///
        /// <para>
        /// The seed fix alone is not enough, because one interleaving loses the event outright.
        /// <c>AddinStateService.Notify</c> captures the subscriber list BEFORE posting to the UI
        /// thread, so a state published even a microsecond before <c>_state.Changed += ...</c> is never
        /// delivered to this ribbon at all — there is no replay and no "read the latest snapshot"
        /// path. Re-checking here, after the subscription and after the initial state push, closes
        /// that hole with a dictionary-cheap test instead of a redesign of the notifier.
        /// </para>
        /// <para>
        /// Runs AFTER ApplyStateToControls on purpose: state icons are selected by a control's current
        /// LABEL, so the labels have to be settled before the audit reads them.
        /// </para>
        /// </summary>
        private void ApplyIconsIfStillUnpainted()
        {
            // _iconApplyReported is set by ReportFirstIconApply, which BOTH apply sites call — so it is
            // already the session's one answer to "has anything been painted?". A second flag here would
            // be a second thing to keep in sync.
            if (Volatile.Read(ref _iconApplyReported) != 0) return;

            // Still warming: the post-prewarm state event will drive the apply, and the seed now leaves
            // the door open for it.
            if (_iconService?.AreIconsReady != true) return;

            _iconService.ApplyAndAuditIcons(this);
            ReportFirstIconApply("prewarm finished during ribbon initialization");
        }

        /// <summary>
        /// Reports, ONCE per session, how long the ribbon was on screen before its icons appeared.
        ///
        /// Both apply sites call this — ApplyInitialIcons (icons were already warm when the ribbon
        /// loaded) and ApplyIconsGuarded (the usual path: the prewarm finished later and a state event
        /// drove the apply). Whichever runs first wins; the rest are no-ops, so a later re-apply after
        /// an icon sync does not overwrite the startup measurement.
        ///
        /// Warning past the threshold rather than Info, for the same reason as the menu-build timer:
        /// the file sink drops anything below Error in shipped builds, so only a Warning survives — via
        /// the breadcrumb ring attached to the next error report — in the builds users report from.
        /// </summary>
        private void ReportFirstIconApply(string reason)
        {
            if (Interlocked.Exchange(ref _iconApplyReported, 1) != 0) return;

            _sinceRibbonLoad.Stop();
            long ms = _sinceRibbonLoad.ElapsedMilliseconds;
            string msg = $"Icons applied {ms} ms after ribbon load ({reason}).";

            if (ms >= SlowIconApplyMs) _logger?.LogWarning(msg, SourceName);
            else _logger?.LogInfo(msg, SourceName);
        }

        /// <param name="iconsPainted">
        /// Whether <see cref="ApplyInitialIcons"/> actually painted. This used to be inferred from the
        /// state snapshot instead, which is a different fact read at a different instant — see
        /// IconApplicationPolicy.SeedAfterStartup for what that cost.
        /// </param>
        private void SubscribeToStateChanges(bool iconsPainted)
        {
            // 5-A: capture the UI context now (we are on the UI thread during Ribbon load)
            // so HandleRegistryRebuilt — raised on a background thread — can marshal back safely.
            _uiContext = SynchronizationContext.Current;

            // The same thread, handed to the dialog presenter. Every command dialog goes through
            // DialogHelper, and a modal WinForms box raised from a background continuation can appear
            // behind Excel or hang — so the presenter needs to know which thread is the right one, and
            // needs somewhere to report when it cannot show a box at all.
            DialogHelper.Initialize(_uiContext, _logger);

            // And the icon resolver, for the static menu builders that pass no logger: a bad icon name in the
            // config is then one Warn line in the log instead of Debug output only (#700).
            IconRef.Initialize(_logger);

            // 5-A: refresh dynamic ribbon content whenever the metadata registry is (re)built.
            // Fires after BOTH an online sync and offline cache priming — unlike the old
            // DataSync.Succeeded trigger, which never fired offline and left the ribbon empty
            // on cached-only ("frozen") data.
            if (_registry != null) _registry.OnRegistryRebuilt += HandleRegistryRebuilt;

            // #854: a finished read of the countries asset refreshes the same way, so the Region list gains
            // its names. Subscribed here, after _uiContext, so the handler always marshals. A read that ended
            // before this line is picked up by the refresh at the end of InitializeRibbonCore, or by the
            // next registry rebuild.
            if (_countries != null) _countries.Changed += HandleRegistryRebuilt;

            // Notifications: hand the control to its presenter and start it. Attach renders once, so a
            // notice posted during startup — before anything was listening — still shows.
            if (_notifications != null && _actionRouter != null)
            {
                // The SAME latch instance the sweep uses — the presenter co-owns this menu's Enabled, so
                // the two must read one source of truth or they will disagree about "locked".
                _notificationUi = new NotificationPresenter(
                    this.mnuNotifications, _notifications, this.Factory, _uiContext, _iconService, _logger,
                    _state, _requiredUpdateLock);
                _notificationUi.Attach();

                _staleNotifier = new StaleDataNotifier(_actionRouter, _notifications);
            }

            if (_state == null) return;

            _state.Changed += OnGlobalStateChanged;

            // ── Phase 3 / Decision 1-A, corrected ──
            // Seed the idempotency guard from what was PAINTED, not from what the state says. Reading
            // the snapshot here and assuming ApplyInitialIcons had acted on the same value is the race
            // that could blank every large button for a whole session — the rule, and the reasoning,
            // live in the pure IconApplicationPolicy.SeedAfterStartup.
            var snap = _state.Snapshot;
            var seed = IconApplicationPolicy.SeedAfterStartup(iconsPainted, snap.IconState, snap.IconVersion);
            _lastIconStatus = seed.Tracked;
            _lastAppliedIconVersion = seed.AppliedVersion;

            if (_state != null) _state.SetOrigin(AddinOrigin.Background);
        }
        // ═══════════════════════════════════════════════════════════
        // State Management (State Management)
        // ═══════════════════════════════════════════════════════════

        private void OnGlobalStateChanged(AddinSnapshot snap)
        {
            if (!_isUIReady) return;

            try
            {
                // No need for Post — AddinState.Notify guarantees execution on the UI Thread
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

                // #854: an asset download does not rebuild the registry, so the countries file it brings
                // (first install; the asset lane's first download) is read here, and the read's Changed
                // refreshes the Region list.
                _countries?.AssetsSynced(snap.AssetSync);

                _staleNotifier?.OnStateChanged(snap);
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

                // Facet filters are cleared with the rows they filtered. A hidden facet key names a
                // VALUE, and a sync can retire it — the filter would then go on applying to nothing,
                // invisibly, with no switch left in the menu to turn it off. A setting with no control
                // is worse than no setting; clearing is the only state that cannot strand the reader.
                _ribbon.ClearFacetFilters();

                _ribbon.PopulateRegionDropdown(ddRegion, this.Factory);
                _ribbon.RebindAllButtons();

                // A rebuild can MOVE the selected region: PopulateRegionDropdown falls back to index 0
                // when the previous code is gone from the reloaded list. Re-applying keeps the tabs
                // agreeing with the dropdown.
                ApplyRegionTabPolicy(_ribbon.CurrentRegion);

                // RebindAllButtons writes Enabled from the _SYS_RIBBON_CONTROLS row, with no idea a
                // required update is in force — so it hands back buttons the sweep had just locked.
                // That really is clickable: ActionRouter gates on the registry having rows, not on the
                // block, so this sweep is the only thing holding those controls shut. It happens without
                // any user input, because Lane B (update check) can finish before Lane A (data sync), and
                // Lane A's registry rebuild is what triggers this refresh.
                // Gated on the LATCH, not on IsBlockedByRequiredUpdate. The sweep below engages on the
                // latch, and the raw flag drops for the whole Checking / Installing / Error / Idle
                // window while the lock is still engaged — so this re-assert was skipped in exactly the
                // window where a rebind had just handed the buttons back, leaving splitDiesel and
                // btnLiquidBitumen clickable inside an engaged lock.
                var snap = _state?.Snapshot;
                if (snap != null && _requiredUpdateLock.IsLocked) ApplyStateToControls(snap);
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

        /// <summary>
        /// Does another object decide this control's Enabled? If so the lock's release must NOT write it
        /// — the owner already has, or will on the next notification it listens to.
        ///
        /// Kept as an explicit list rather than a heuristic because being wrong in either direction is
        /// silent: claim an owner that does not exist and the control stays dead for the session; miss
        /// a real owner and the release overwrites a state the owner deliberately chose. Every entry
        /// here is a control whose Enabled is written somewhere else in this codebase.
        /// </summary>
        private bool HasOwner(RibbonComponent item)
            => item == this.btnSubscription      // SubscriptionCommand  (CanUseLicense)
            || item == this.splitbtnData         // DataCommand          (DataButtonView)
            || item == this.btnSyncIcons         // IconCommand          (IconButtonPolicy)
            || item == this.btnSyncAssets        // AssetCommand         (AssetButtonView)
            || item == this.mnuNotifications     // NotificationPresenter
            || item == this.splitDiesel          // RibbonControlService.RebindAllButtons
            || item == this.btnLiquidBitumen     //   ""  (re-asserted by RefreshDynamicRibbon)
            || ModuleCatalog.OwnsControl(item.Name);   // ModuleCommand, by its descriptor (design 2.5.5, G4)

        private void ApplyStateToControls(AddinSnapshot snap)
        {
            if (snap == null) return;

            try
            {
                bool blocked = snap.IsBlockedByRequiredUpdate;

                // Per-2A / Decision 7-A (extended to all four command buttons): the Enabled state of
                // btnCheckUpdates, btnSubscription, splitbtnData and btnSyncIcons is owned SOLELY by
                // their commands, each gated on ITS OWN boot lane — NOT the global boot flag:
                //   UpdateCommand → CanUseUpdates,  SubscriptionCommand → CanUseLicense,
                //   DataCommand   → IsDataReady,    IconCommand → IconButtonPolicy.
                // Writing them here too with `&& !snap.IsBusy` re-coupled all three to the WHOLE pipeline
                // and defeated the per-lane unlock (each stayed disabled until SystemBootState==Ready) —
                // exactly the split-ownership hazard 7-A already removed for btnSyncIcons. The commands
                // honour `blocked` themselves; the blocked-loop below still hard-locks every OTHER control
                // on a required update.

                // NOTE: splitDiesel / btnLiquidBitumen are now data-driven controls. Their Enabled
                // state is owned by RibbonControlService.BindSplitButton / BindButton (enabled once their _SYS_RIBBON_CONTROLS
                // row loads after the registry rebuild; disabled when no row matches the region). Clicks are
                // additionally gated by ActionRouter (no-op until SystemBootState==Ready), and the
                // blocked-loop below still hard-locks them (and every other control) on a required update.

                // A required update hard-locks every control except the one that installs it, and the
                // lock is REVERSIBLE — a bare `if (blocked)` with no else left ddRegion and all 21 menus
                // dead for the rest of the session, because a disabled dynamic menu never raises
                // ItemsLoading and so cannot re-enable itself.
                //
                // But `blocked` is NOT the release signal. It is
                // `UpdateState == UpdateAvailable && IsUpdateRequired`, so it drops the moment the state
                // machine leaves UpdateAvailable — for Checking, Installing, Error and Idle, none of
                // which means the required update went away. Releasing on it produced three ways to end
                // up with a live ribbon on a build the server called mandatory: clicking install (which
                // sets Checking BEFORE awaiting the network), a failed install landing on Error, and a
                // reconnect check against an unreachable server landing on Idle with no user action at
                // all. RequiredUpdateLock latches instead, and releases only on UpToDate — the one
                // status that means a check reached the server and found nothing newer.
                bool lockRibbon = _requiredUpdateLock.Observe(blocked, snap.UpdateState);

                if (lockRibbon)
                {
                    foreach (var tab in this.Tabs)
                        foreach (var group in tab.Groups)
                        {
                            // The setup group carries its own update button during a first run (ruling 4B) and
                            // decides its own Enabled; locking it would lock the user out of the one control that
                            // installs the update. Skipped whole, by reference, as the first-run hide skips it: the
                            // Designer is the one list of what the group holds (merge gate on #80, the owner's call
                            // of 2026-12-05 - a name list here let a control added to the group be locked).
                            if (ReferenceEquals(group, this.grpFirstRunSetup)) continue;

                            foreach (var item in group.Items)
                            {
                                if (item == this.btnCheckUpdates) continue;
                                if (!item.Enabled) continue;          // already off — not ours to restore
                                item.Enabled = false;
                                _blockedControls.Add(item);
                            }
                        }
                }
                else if (_blockedControls.Count > 0)
                {
                    // Restoring is a HANDOVER, not a decision — and it has to actually BE one.
                    //
                    // It used to write Enabled = true for everything the sweep had recorded, then call
                    // RefreshDynamicRibbon and call that the mitigation. It is not: RefreshDynamicRibbon
                    // re-asserts only the bound controls (splitDiesel, btnLiquidBitumen).
                    // The five owner-managed controls were simply force-enabled on a state their owner
                    // never chose — and because the commands subscribe to _state.Changed BEFORE the
                    // ribbon does, the owner had already rendered the CORRECT value earlier in this very
                    // notification, which this loop then overwrote. Releasing the lock mid-sync
                    // re-enabled splitbtnData while it was labelled "Syncing Data...".
                    //
                    // So: skip the controls that have an owner and let the value they just wrote stand;
                    // blind-restore only the ones nobody owns (menus, ddRegion, static buttons), which
                    // genuinely have no other way back on. A disabled dynamic menu never raises
                    // ItemsLoading, so it cannot re-enable itself — that is why the blind branch exists
                    // at all, and why a bare `if (blocked)` with no else once left 21 menus dead.
                    int restored = 0, handed = 0;
                    foreach (var item in _blockedControls)
                    {
                        if (HasOwner(item)) { handed++; continue; }
                        item.Enabled = true;
                        restored++;
                    }
                    _blockedControls.Clear();

                    _logger?.LogInfo(
                        $"Required-update lock released — {restored} unowned control(s) re-enabled, " +
                        $"{handed} left to their owners.", SourceName);
                    RefreshDynamicRibbon();
                }

                // After the latch has seen this notification, so a module button reads "blocked" from it (design 2.4.3).
                RenderModules(snap, lockRibbon);

                HandleIconStateTransition(snap);

                // A required update arriving, installing or clearing changes the setup group's button.
                if (_setupPresentationActive) RenderSetupGroup();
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
            // The decision logic is extracted into IconApplicationPolicy (a pure, testable class).
            // The method here is responsible only for:
            //   1. Asking the Policy: should we apply the icons?
            //   2. Updating the local guards (_lastIconStatus, _lastAppliedIconVersion).
            //   3. Executing the apply on the UI thread with protection against re-entrant calls.
            // NOTE: the icon lane no longer ends the first-run presentation. Setup waits for every required
            // download, not icons alone, and an icon Error must not reveal a ribbon that cannot work (#30).

            var decision = IconApplicationPolicy.Decide(
                previousTrackedStatus: _lastIconStatus,
                lastAppliedVersion: _lastAppliedIconVersion,
                currentStatus: snap.IconState,
                currentVersion: snap.IconVersion);

            // HOTFIX: Update the guards only when the Policy wants it.
            // NoChange decisions carry default(status)/null and must not be written
            // over the actual values — otherwise the Succeeded state + the applied version will be lost.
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

            // ── Protection against re-entrant calls while an apply is in progress ──
            if (Interlocked.Exchange(ref _isApplyingIcons, 1) != 0)
            {
                _logger?.LogDebug($"Apply icons skipped ({reason}) — apply already in progress.", SourceName);
                return;
            }

            try
            {
                _logger?.LogDebug($"Applying icons to Ribbon ({reason}).", SourceName);
                _iconService.ApplyAndAuditIcons(this);
                ReportFirstIconApply(reason);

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

        private static readonly HashSet<string> GccCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "SA", "AE", "KW", "QA", "BH", "OM" };

        /// <summary>
        /// The country tab a region code belongs to, or null when the code names no single country.
        /// The ONE place that knows EG means tabEgypt and the GCC set means tabGCC — visibility and
        /// activation both read it, so the two can never disagree about which tab a region owns.
        /// </summary>
        private RibbonTab TabForRegion(string regionCode)
        {
            if (string.IsNullOrWhiteSpace(regionCode)) return null;
            if (string.Equals(regionCode, "EG", StringComparison.OrdinalIgnoreCase)) return this.tabEgypt;
            if (GccCodes.Contains(regionCode)) return this.tabGCC;
            return null;
        }

        /// <summary>
        /// Shows the country tab the selected region owns, and hides the rest.
        ///
        /// A country tab appears ONLY for its own country. "Global" (ALL) shows neither: it is not a
        /// country, so no country tab belongs to it.
        ///
        /// The tab is never ACTIVATED. Appearing is the signal; taking the user somewhere they did not
        /// ask to go is not. Hiding is the one case that must move focus — leaving the user on a tab
        /// that is about to disappear would strand them on a dead tab — so a tab about to be hidden
        /// hands focus back to tabRateX first.
        /// </summary>
        private void ApplyRegionTabPolicy(string regionCode)
        {
            try
            {
                var owned = TabForRegion(regionCode);
                bool showEgypt = owned == this.tabEgypt;
                bool showGcc = owned == this.tabGCC;

                // Through the one helper (design 2.5.2, G5): it leaves a tab before hiding it and writes only a
                // change; a country tab is never activated, since appearing is the signal.
                SetTabShown(this.tabEgypt, showEgypt, activateOnShow: false);
                SetTabShown(this.tabGCC, showGcc, activateOnShow: false);
            }
            catch (COMException comEx) when (InteropConstants.IsExcelBusy(comEx))
            {
                _logger?.LogWarning("Region tab update deferred — Excel busy.", SourceName);
            }
            catch (Exception ex)
            {
                _logger?.LogWarning($"ApplyRegionTabPolicy failed: {ex.Message}", SourceName);
            }
        }

        /// <summary>
        /// Activates a tab by its own Name rather than a duplicated string literal, so renaming the
        /// control in the designer cannot silently break activation.
        ///
        /// Warning, not Debug, on failure: Debug is stripped from the shipped file log, which is why a
        /// permanently failing ActivateTab produced no evidence at all in the field.
        /// </summary>
        private void ActivateTabSafely(RibbonTab tab)
        {
            if (tab == null) return;

            var ui = this.RibbonUI;   // null on the deferred-init path, up to ~30 s after load
            if (ui == null)
            {
                _logger?.LogWarning($"Cannot activate '{tab.Name}' — RibbonUI is not available yet.", SourceName);
                return;
            }

            try { ui.ActivateTab(tab.Name); }
            catch (Exception ex)
            {
                _logger?.LogWarning($"ActivateTab('{tab.Name}') failed: {ex.Message}", SourceName);
            }
        }

        private void ddRegion_SelectionChanged(object sender, RibbonControlEventArgs e)
        {
            // Gated on the ribbon being initialised, NOT on the boot pipeline finishing. The old gate
            // was BootStatus.Ready, which the bootstrapper sets only at the very end — measured at 14 s
            // and 36 s on two starts — so for that whole window changing the region did nothing at all:
            // no tab appeared, no button rebound, and no message said why. Everything this handler
            // touches (_ribbon, the tabs) exists as soon as InitializeRibbonCore has run.
            if (!_isUIReady || _ribbon == null) return;

            var selected = ddRegion.SelectedItem;
            if (selected == null) return;

            _ribbon.CurrentRegion = selected.Tag?.ToString() ?? "ALL";
            _ribbon.RebindAllButtons();  // refresh the single buttons with the new region

            ApplyRegionTabPolicy(_ribbon.CurrentRegion);
        }

        /// <summary>
        /// Shared handler for ALL data-driven RibbonMenu controls — the ONE authored-menu engine.
        /// Covers item-tree menus (mnuDynamic, mnuBOQ, mnuMaterial, mnuLabor, mnuEquipment, mnuVendor,
        /// mnuSupplier, mnuSubContractor) AND document-library menus (mnuEurocode, mnuRepository).
        /// FillMenu reads _SYS_RIBBON_CONTROLS by sender.Name and dispatches each row by ACTION_CLASS:
        /// Menu → sub-menu container, Library → data-tree browse action, else → a click button. So every
        /// such control is wired to THIS one handler in the designer (6-A) — no per-menu duplicate methods.
        ///
        /// A menu with ItemSize=Large (mnuRepository) renders the SAME content as Data-Types-style
        /// tiles (32px icon on top, label below) with each library group as a titled separator header.
        /// </summary>
        private void mnuDynamic_ItemsLoading(object sender, RibbonControlEventArgs e)
        {
            var menu = sender as RibbonMenu;
            if (menu == null || _ribbon == null) return;
            _ribbon.FillMenu(menu, menu.Name);
        }

        // ═══════════════════════════════════════════════════════════
        // Button Events (Button Handlers)
        // ═══════════════════════════════════════════════════════════

        // ── A unified pattern for safely executing button commands ──
        // Guarantees: telemetry + logging + protection against unexpected exceptions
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

        /// <summary>Shown when the update command throws — from btnCheckUpdates or the setup group's update button.</summary>
        private const string UpdateErrorMessage =
            "An unexpected error occurred while checking for updates.\n\nPlease try again later.";

        private void btnCheckUpdates_Click(object sender, RibbonControlEventArgs e)
        {
            if (_updateCommand == null) return;
            SafeExecuteAsync(
                () => _updateCommand.ExecuteAsync(),
                "UpdateCheck_Manual_Click", "User started manual update check",
                "Update Check",
                UpdateErrorMessage);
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
        // Shutdown
        // ═══════════════════════════════════════════════════════════

        public void Shutdown()
        {
            _isUIReady = false;

            try
            {
                StopDeferTimer();

                // The setup group's event, if Excel closes while setup is on screen.
                if (_setup != null) _setup.Changed -= OnSetupChanged;
                _setupPresentationActive = false;

                if (_state != null) _state.Changed -= OnGlobalStateChanged;
                if (_registry != null) _registry.OnRegistryRebuilt -= HandleRegistryRebuilt;   // 5-A
                if (_countries != null) _countries.Changed -= HandleRegistryRebuilt;   // #854
                _notificationUi?.Detach();
                if (_iconCommand != null) _iconCommand.RefreshRequested -= OnIconRefreshRequested;

                _subCommand?.Dispose();
                _updateCommand?.Dispose();
                _iconCommand?.Dispose();
                _assetCommand?.Dispose();
                _dataCommand?.Dispose();
                foreach (ModuleCommand command in _moduleCommands) command.Dispose();
                _moduleCommands.Clear();
            }
            catch (Exception ex)
            {
                // Single funnel: LogError auto-forwards to telemetry via the TelemetryLogSink.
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
                _export = null;
                _actionRouter = null;
                _setup = null;
                _ribbon = null;
            }
        }

        // ═══════════════════════════════════════════════════════════
        // TaskPane Views
        // ═══════════════════════════════════════════════════════════

        // Developer-only (button is hidden outside a Developer build). Live config review — no pipeline DB.
        private void btnETLinspector_Click(object sender, RibbonControlEventArgs e)
        {
            _taskPaneManager?.Toggle("etl", () =>
                new EtlInspectorView(_registry, _db, _security));
        }

        /// <summary>
        /// Runs the update — the same command the ribbon's own button runs, so the pane's install
        /// button and the ribbon cannot diverge in behaviour. Exposed because the ribbon owns
        /// IUpdateCommand (it is constructed bound to btnCheckUpdates) and nothing else can resolve it.
        /// </summary>
        internal Task RunUpdateAsync()
            => _updateCommand?.ExecuteAsync() ?? Task.CompletedTask;


        // ═══════════════════════════════════════════════════════════
        // Update-Table Menu (per-table sync — lives under the Data split-button)
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// Builds the "Update Table" menu: every registered table as a button that, on click, syncs
        /// ONLY that table (ActionRouter → "UpdateTable" → SyncManager.SyncEntityAsync). Replaces the
        /// old export-all-tables menu; single-table export still lives on the data-driven buttons.
        /// </summary>
        private void mnuExport_ItemsLoading(object sender, RibbonControlEventArgs e)
        {
            var menu = sender as RibbonMenu;
            if (menu == null) return;

            RibbonContentBuilder.Fill(
                menu, _registry, _db,
                key => _actionRouter?.Execute("UpdateTable", key),
                _security?.GetCurrentTier() ?? LicenseTier.Free,   // A1: tier from the injected kernel (fail-closed to Free)
                iconService: _iconService);
        }

        // ── Shared helpers (delegate to stored fields — no service locator) ──
        private IMetadataRegistry GetRegistry() => _registry;
        private LocalDbManager GetDb() => _db;

        // NOTE: splitDiesel / btnLiquidBitumen are no longer hard-coded. They bind to _SYS_RIBBON_CONTROLS
        // rows (CONTROL_KEY=splitDiesel, ACTION_CLASS=ViewList, ACTION_TAG=T_DIESEL, via
        // _ribbon.BindSplitButton; CONTROL_KEY=btnLiquidBitumen, ACTION_CLASS=ExportService,
        // ACTION_TAG=T_BITUMEN, via _ribbon.BindButton) in InitializeCommands. Renaming the table = edit the row.

        private void btnDataExplorer_Click(object sender, RibbonControlEventArgs e)
        {
            _taskPaneManager?.Toggle("explorer", () =>
                new DataExplorerPanel(_db, _logger, Globals.ThisAddIn.Application));
        }

        private void tglShowTabRepository_Click(object sender, RibbonControlEventArgs e)
            => ApplyOptionalTabToggle(this.tglShowTabRepository, this.tabRepository);

        private void tglShowTabModule_Click(object sender, RibbonControlEventArgs e)
            => ApplyOptionalTabToggle(this.tglShowTabModule, this.tabModule);

        // ═══════════════════════════════════════════════════════════
        // Optional tabs (design 2.5.2, guard G5)
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// The only code that writes an optional tab's Visible. The rule is OptionalTabRule's: leave a tab before hiding
        /// it, since hiding the tab the user stands on leaves Excel on a dead tab; write only a change; and move the user
        /// to a tab just shown only when asked (a toggle does, the region policy does not).
        /// </summary>
        private void SetTabShown(RibbonTab tab, bool show, bool activateOnShow)
        {
            var steps = OptionalTabRule.Decide(show, tab.Visible, activateOnShow);
            if (steps.LeaveFirst) ActivateTabSafely(this.tabRateX);
            if (tab.Visible != steps.NewVisible) tab.Visible = steps.NewVisible;
            if (steps.ActivateAfter) ActivateTabSafely(tab);
        }

        /// <summary>A toggle shows or hides its tab and follows its own Checked. Guarded: a busy Excel defers it (rule E8).</summary>
        private void ApplyOptionalTabToggle(RibbonToggleButton toggle, RibbonTab tab)
        {
            try
            {
                SetTabShown(tab, toggle.Checked, activateOnShow: true);
            }
            catch (COMException ex) when (InteropConstants.IsExcelBusy(ex))
            {
                _logger?.LogWarning($"'{tab.Name}' toggle deferred: Excel busy.", SourceName);
            }
            catch (Exception ex)
            {
                _logger?.LogWarning($"'{tab.Name}' toggle failed: {ex.Message}", SourceName);
            }
        }

        // ═══════════════════════════════════════════════════════════
        // Modules (design 2.5.3 and 2.5.5; part (b4) of M1, #127)
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// One ModuleCommand per catalogue module, given the group and button the catalogue names, found by name in the
        /// Module tab: the ribbon itself never names a module's controls (G4), so a module is a descriptor and its
        /// designer items. A name the designer lacks leaves that module without a button and says so.
        /// </summary>
        private void CreateModuleCommands()
        {
            foreach (ModuleDescriptor module in ModuleCatalog.All)
            {
                RibbonGroup group = this.tabModule.Groups.FirstOrDefault(g => g.Name == module.GroupControl);
                string buttonName = module.Commands[0].ButtonControl;
                RibbonButton button = group?.Items.OfType<RibbonButton>().FirstOrDefault(b => b.Name == buttonName);
                if (button == null)
                {
                    _logger?.LogError(
                        $"Module '{module.Id}' has no ribbon controls '{module.GroupControl}'/'{buttonName}' in the Module tab.",
                        null, SourceName);
                    continue;
                }

                _moduleCommands.Add(ActivatorUtilities.CreateInstance<ModuleCommand>(AddinServices.Provider, module, group, button));
            }
        }

        /// <summary>Draws every module's group and button, then lets the Module toggle follow the groups.</summary>
        private void RenderModules(AddinSnapshot snap, bool blocked)
        {
            foreach (ModuleCommand command in _moduleCommands) command.Render(snap, blocked);
            ApplyModuleTabPolicy();
        }

        /// <summary>
        /// The toggle shows only while a module group shows (default D-M2); with none left, a shown tab collapses
        /// (CollapseModuleTabIfEmpty), since Office displays no tab without a visible group (design 2.5.3).
        /// </summary>
        private void ApplyModuleTabPolicy()
        {
            try
            {
                bool anyGroupVisible = _moduleCommands.Any(c => c.GroupVisible);
                var steps = ModuleTabRule.Decide(anyGroupVisible, this.tglShowTabModule.Checked, this.tabModule.Visible);
                if (steps.Collapse) CollapseModuleTabIfEmpty();
                if (this.tglShowTabModule.Visible != steps.ToggleVisible) this.tglShowTabModule.Visible = steps.ToggleVisible;
            }
            catch (COMException ex) when (InteropConstants.IsExcelBusy(ex))
            {
                _logger?.LogDebug("Module tab policy deferred: Excel busy.", SourceName);
            }
            catch (Exception ex)
            {
                _logger?.LogWarning($"Module tab policy failed: {ex.Message}", SourceName);
            }
        }

        /// <summary>The one place the toggle is released for the user: the last module group went while the tab showed.</summary>
        private void CollapseModuleTabIfEmpty()
        {
            if (this.tglShowTabModule.Checked) this.tglShowTabModule.Checked = false;
            SetTabShown(this.tabModule, false, activateOnShow: false);
        }

        private void btnLog_Click(object sender, RibbonControlEventArgs e)
        {
            LogViewerPanel.ShowWindow();
        }

        // The web window on the workbook in front (#2029), beside today's window's own button. A release hides it, above.
        private void btnWebWindow_Click(object sender, RibbonControlEventArgs e)
        {
            const string title = "RebarX in its new window";
            Microsoft.Office.Interop.Excel.Window window = null;
            try
            {
                IntPtr excel = IntPtr.Zero;
                try
                {
                    window = Globals.ThisAddIn.Application.ActiveWindow;
                    excel = new IntPtr(window?.Hwnd ?? Globals.ThisAddIn.Application.Hwnd);
                }
                catch (COMException ex)
                {
                    // Excel is busy. No window tells the press so, and it answers in words for the user.
                    _logger?.LogWarning($"The press's Excel window could not be read ({ex.GetType().Name}).", SourceName);
                }

                string problem = ModuleSession.OpenWebWindow(excel);
                if (problem != null) DialogHelper.ShowWarning(problem, title);
            }
            catch (Exception ex)
            {
                _logger?.LogError("The web window did not open.", ex, SourceName);
                DialogHelper.ShowError("The web window did not open: " + ex.Message, title);
            }
            finally
            {
                ComInterop.Release(window);
            }
        }
    }
}