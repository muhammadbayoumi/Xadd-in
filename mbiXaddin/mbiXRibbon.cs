using mbiXaddin.Core;
using mbiXaddin.Bootstrap;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Models;
using mbiXaddin.Core.Notifications;
using mbiXaddin.Core.Security;
using mbiXaddin.Core.Setup;
using mbiXaddin.Core.UI;                   // RequiredUpdateCopy (pane captions/copy)
using mbiXaddin.Infrastructure.Icon;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Core.Logging;
using mbiXaddin.Infrastructure.Logging;   // LogMode / RuntimeMode (developer-mode gate)
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Pipeline;
using mbiXaddin.Infrastructure.Security;
using mbiXaddin.Infrastructure.Services;
using mbiXaddin.Infrastructure.Setup;
using mbiXaddin.Infrastructure.Engines;
using mbiXaddin.Infrastructure.Telemetry;
using mbiXaddin.Infrastructure.UI;
using mbiXaddin.Infrastructure.Update;
using mbiXaddin.UI.Commands;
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
        private IActionRouter _actionRouter;

        // ─── Commands ───
        private ISubscriptionCommand _subCommand;
        private IUpdateCommand _updateCommand;
        private IIconCommand _iconCommand;
        private IAssetCommand _assetCommand;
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

            // MOCK (#180; never merges): the Module tab study's controls, drawn from %TEMP%\mbix-mock-module.txt.
            StartMock180();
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
            // Each XML button whose Name matches a CONTROL_KEY in _SYS_RIBBON_CONTROLS is registered
            // here ONCE. Label/ScreenTip/SuperTip/Icon/Action all come from the data row (region-aware);
            // on region change they refresh automatically via RebindAllButtons (ddRegion_SelectionChanged
            // and RefreshDynamicRibbon). Add a BindButton line for any further data-driven single button.
            _ribbon.BindButton(this.btnDiesel);
            _ribbon.BindButton(this.btnLiquidBitumen);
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
                    foreach (var group in tab.Groups)
                    {
                        if (ReferenceEquals(group, this.grpFirstRunSetup)) continue;
                        if (!group.Visible) continue;
                        group.Visible = false;
                        _hiddenGroupsForSetup.Add(group);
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

            // 5-A: refresh dynamic ribbon content whenever the metadata registry is (re)built.
            // Fires after BOTH an online sync and offline cache priming — unlike the old
            // DataSync.Succeeded trigger, which never fired offline and left the ribbon empty
            // on cached-only ("frozen") data.
            if (_registry != null) _registry.OnRegistryRebuilt += HandleRegistryRebuilt;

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
                // window where a rebind had just handed the buttons back, leaving btnDiesel and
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
            || item == this.btnDiesel            // RibbonControlService.RebindAllButtons
            || item == this.btnLiquidBitumen     //   ""  (re-asserted by RefreshDynamicRibbon)
            || item == this.btnStationX          // MOCK (#180; never merges): Mock180Render
            || item == this.btnStationXRateX;    // MOCK (#180; never merges): Mock180Render
            // MOCK (#180): the Module toggle has no Enabled owner, as b4's won't, so the release restores it as it restores
            // Repository's toggle (review 4, P2).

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

                // NOTE: btnDiesel / btnLiquidBitumen are now data-driven single buttons. Their Enabled
                // state is owned by RibbonControlService.BindButton (enabled once their _SYS_RIBBON_CONTROLS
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
                    // re-asserts only the BindButton-registered controls (btnDiesel, btnLiquidBitumen).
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

                HandleIconStateTransition(snap);

                // A required update arriving, installing or clearing changes the setup group's button.
                if (_setupPresentationActive) RenderSetupGroup();

                // MOCK (#180; never merges): the module button is rendered here, after Observe, as the setup group is: the
                // first of the two ways review 3 (N1) gives b4, so it reads the latch the sweep has just used (review 4, P2).
                if (_m180Text != null) Mock180Render();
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

                // Leave a tab that is about to be hidden BEFORE hiding it.
                if ((this.tabEgypt.Visible && !showEgypt) || (this.tabGCC.Visible && !showGcc))
                    ActivateTabSafely(this.tabRateX);

                // Change-guarded: an unchanged region costs no COM writes and no ribbon invalidation.
                if (this.tabEgypt.Visible != showEgypt) this.tabEgypt.Visible = showEgypt;
                if (this.tabGCC.Visible != showGcc) this.tabGCC.Visible = showGcc;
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
                _notificationUi?.Detach();
                if (_iconCommand != null) _iconCommand.RefreshRequested -= OnIconRefreshRequested;

                _subCommand?.Dispose();
                _updateCommand?.Dispose();
                _iconCommand?.Dispose();
                _assetCommand?.Dispose();
                _dataCommand?.Dispose();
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

        private void btnUserGuide_Click(object sender, RibbonControlEventArgs e)
        {
            _taskPaneManager?.Toggle("guide", () =>
            {
                var view = new UserGuideView();
                view.AddPage("schema", "📋 Schema Reference (System Tables)", () => new SchemaGuidePanel());
                return view;
            });
        }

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

        // NOTE: btnDiesel / btnLiquidBitumen are no longer hard-coded. They bind to _SYS_RIBBON_CONTROLS
        // rows (CONTROL_KEY=btnDiesel|btnLiquidBitumen, ACTION_CLASS=ExportService, ACTION_TAG=T_DIESEL|
        // T_BITUMEN) via _ribbon.BindButton in InitializeCommands. Renaming the table = edit the row.

        private void btnDataExplorer_Click(object sender, RibbonControlEventArgs e)
        {
            _taskPaneManager?.Toggle("explorer", () =>
                new DataExplorerPanel(_db, _logger, Globals.ThisAddIn.Application));
        }

        private void tglShowTabRepository_Click(object sender, RibbonControlEventArgs e)
        {
            // 1. Get the button to determine its state (pressed or not)
            Microsoft.Office.Tools.Ribbon.RibbonToggleButton btn = (Microsoft.Office.Tools.Ribbon.RibbonToggleButton)sender;

            // 2. Leave the tab BEFORE hiding it — hiding the tab the user is standing on leaves Excel
            //    on a dead tab. Same rule the country tabs follow in ApplyRegionTabPolicy.
            if (!btn.Checked && this.tabRepository.Visible)
                ActivateTabSafely(this.tabRateX);

            this.tabRepository.Visible = btn.Checked;

            // 3. Move the user to the tab they just opened. Via the shared helper: it uses the tab's own
            //    Name instead of a duplicated literal, null-guards RibbonUI, and reports a failure at
            //    Warning — the old inline version logged at Debug, which is stripped from the shipped
            //    file log, so a permanently failing activation left no evidence at all.
            if (btn.Checked)
                ActivateTabSafely(this.tabRepository);
        }

        // ══ MOCK (#180, stages 3 and 4; never merges): the Module tab study ══
        // The Module toggle, the Module tab and the StationX group and button stay hidden unless
        // %TEMP%\mbix-mock-module.txt exists. A UI-thread timer reads it twice a second and redraws them when it
        // changes, so one Excel session draws every row of design 2.5.5 and every image option. Nothing here
        // loads a module: a press plays the outcome the file names, with the study's words. Since review 1 (R4) each
        // row is decided by main's ModuleButtonView from the inputs b4's command would give it (Mock180View).
        //
        // Keys, one per line (key=value; a missing key takes the default in brackets):
        //   row=1..9 | 5r           design 2.5.5's row [9]; 5r = Failed once, a retry pending (#274)
        //   console=0               hides the Console group: a public build's layout, for the widths (R2)
        //   press=placeholder | initfail | missing | mismatch | openfail
        //                           what the first press in row 9 plays [placeholder]
        //   retry=fail | ok         what a press in row 5r plays [fail]
        //   reason=<text>           row 4: the switch row's own reason (design 2.5.4); none = the default sentence
        //   label=<text>            the button's label and tip title [StationX, the owner's word on #180]
        //   group=, tab=, toggle=   the group's, tab's and toggle's labels [StationX, Module, Module]
        //   btnimage=, tglimage=    an imageMso name; svg:<path> (IconService.RenderSvg, as the icon set draws it);
        //                           svgc:<path>|#RRGGBB (the same SVG with currentColor in that colour); none [none]
        //   place=module | ratex    the group on the Module tab (design 2.5.1), or on RateX with no toggle or tab
        //                           (Microsoft's alternative to a tab with one command) [module]
        //   tabshown=1              the toggle pressed and the tab shown
        //   select=module | ratex   activates that tab, each time the file changes
        //   busy=1                  the toggle takes design 2.5.2's busy path as written (change dropped, logged)
        //   dialog=<id>#<n>         shows one dialog when <n> changes: placeholder, firstfail, failed-missing,
        //                           failed-mismatch, failed-start, open-failed
        //   opening=<ms>            how long a press shows row 6 before its outcome [1200]
        //   update=required | installing | uptodate
        //                           publishes that update state through main's AddinState, once per value, so main's own
        //                           owners, the latch and the sweep act on it (review 3, N2: row 59, the toggle locked).
        //                           Never press the update button while it's set: under "required" a press runs a real
        //                           check and installs any newer build without asking (UpdateCommand.cs:163-164). A
        //                           reconnect's real check also replaces the fake state (Bootstrapper.cs:916).
        // %TEMP%\mbix-mock-180-dump.txt, one imageMso name a line, is read once: Office's own picture of each is
        // saved as %TEMP%\mbix-mock-180-icons\<name>-32.png and -48.png (the setup mock's routine, #225).
        private System.Windows.Forms.Timer _m180Timer;
        private string _m180Text;
        private bool _m180Dumped, _m180InTick, _m180Busy, _m180Loaded;
        private string _m180Row = "9", _m180Press = "placeholder", _m180Retry = "fail";
        private string _m180Reason, _m180Dialog, _m180Place = "module", _m180Update;
        private string _m180Label = "StationX";
        private string _m180DrawnLabel, _m180DrawnTip;   // what Mock180Draw last wrote (review 5, V4)
        private int _m180OpeningMs = 1200;

        private void StartMock180()
        {
            _m180Timer = new System.Windows.Forms.Timer { Interval = 500 };
            _m180Timer.Tick += (s, e) => Mock180Tick();
            _m180Timer.Start();
        }

        private void Mock180Tick()
        {
            if (_m180InTick) return;   // a dialog's own message loop runs this timer too
            _m180InTick = true;
            try
            {
                if (!_m180Dumped) { _m180Dumped = true; Mock180DumpIcons(); }

                string file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mbix-mock-module.txt");
                string text = System.IO.File.Exists(file) ? System.IO.File.ReadAllText(file) : null;
                if (text != null && text != _m180Text)
                {
                    _m180Text = text;
                    Mock180Apply(text);
                }
            }
            catch (Exception ex)
            {
                _logger?.LogWarning("MOCK #180: " + ex.Message, "ModuleMock");
            }
            finally
            {
                _m180InTick = false;
            }
        }

        private void Mock180Apply(string text)
        {
            var keys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var raw in text.Split('\n'))
            {
                string line = raw.Trim();
                int eq = line.IndexOf('=');
                if (eq <= 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                string value = line.Substring(eq + 1).Trim();
                if (value.Length > 0) keys[line.Substring(0, eq).Trim()] = value;
            }

            string Get(string key, string fallback) => keys.TryGetValue(key, out var v) ? v : fallback;

            _m180Row = Get("row", "9");
            _m180Press = Get("press", "placeholder");
            _m180Retry = Get("retry", "fail");
            _m180Reason = Get("reason", null);
            _m180Label = Get("label", "StationX");
            _m180Place = Get("place", "module");
            _m180Busy = Get("busy", "0") == "1";
            _m180OpeningMs = int.TryParse(Get("opening", null), out var ms) ? ms : 1200;
            _m180Loaded = false;   // each change of the file starts a fresh session's first press

            // console=0: a public build's layout, for the widths (review 1, R2); without it, the Developer rule above.
            bool console = Get("console", "1") != "0" && LogMode.Current == RuntimeMode.Developer;
            if (this.grpConsole.Visible != console) this.grpConsole.Visible = console;

            this.grpStationX.Label = Get("group", "StationX");
            this.grpStationXRateX.Label = this.grpStationX.Label;
            this.tabModule.Label = Get("tab", "Module");
            this.tglShowTabModule.Label = Get("toggle", "Module");
            this.tglShowTabModule.ScreenTip = this.tglShowTabModule.Label;
            this.tglShowTabModule.SuperTip = "Shows the " + this.tabModule.Label + " tab and takes you to it.";

            Mock180SetImage(this.btnStationX, Get("btnimage", "none"));
            Mock180SetImage(this.btnStationXRateX, Get("btnimage", "none"));
            Mock180SetImage(this.tglShowTabModule, Get("tglimage", "none"));

            Mock180Render();

            if (Get("tabshown", "0") == "1" && this.grpStationX.Visible && !this.tabModule.Visible)
            {
                this.tglShowTabModule.Checked = true;
                this.tabModule.Visible = true;
            }

            string select = Get("select", null);
            if (string.Equals(select, "module", StringComparison.OrdinalIgnoreCase)) ActivateTabSafely(this.tabModule);
            else if (string.Equals(select, "ratex", StringComparison.OrdinalIgnoreCase)) ActivateTabSafely(this.tabRateX);

            // update=: an update state published through main's AddinState (review 3 on #180, N2), once per value. The
            // version is fake and nothing downloads it: only the update button installs, and the session never presses it.
            string update = Get("update", null);
            if (update != null && update != _m180Update && _state != null)
            {
                _m180Update = update;
                if (string.Equals(update, "required", StringComparison.OrdinalIgnoreCase))
                    _state.SetUpdateResult(new global::mbiXaddin.Core.Updates.UpdateAvailability(
                        "9.9.9.9", "https://example.invalid/mock-180", "MOCK #180", null, isRequired: true));
                else if (string.Equals(update, "installing", StringComparison.OrdinalIgnoreCase))
                    _state.SetUpdateStatus(global::mbiXaddin.Core.UpdateStatus.Installing);
                else if (string.Equals(update, "uptodate", StringComparison.OrdinalIgnoreCase))
                    _state.SetUpdateStatus(global::mbiXaddin.Core.UpdateStatus.UpToDate);
            }

            _logger?.LogWarning("MOCK #180: live keys " + string.Join(" ", keys.Select(p => p.Key + "=" + p.Value)), "ModuleMock");

            string dialog = Get("dialog", null);
            if (dialog != null && dialog != _m180Dialog)
            {
                _m180Dialog = dialog;
                Mock180Say(dialog.Split('#')[0]);
            }
        }

        /// <summary>
        /// The group, the toggle and the button as design 2.5.5's row draws them, decided by main's ModuleButtonView (b1,
        /// 15fb382) with the study's words: review 1 on #180 (R4) asked the mock to draw through the real part.
        /// </summary>
        private void Mock180Render()
        {
            Mock180Draw(Mock180View());
        }

        /// <summary>The inputs b4's command would give ModuleButtonView in the row the live file names.</summary>
        private mbiXaddin.Core.UI.ModuleRibbonView Mock180View()
        {
            var module = mbiXaddin.Core.Modules.ModuleCatalog.StationX;
            var status = mbiXaddin.Core.Modules.ModuleStatus.Initial;
            var access = new mbiXaddin.Core.Modules.ModuleAccessDecision(mbiXaddin.Core.Modules.ModuleAccess.Enabled, null);
            const mbiXaddin.Core.Modules.ModuleSwitchState unread = mbiXaddin.Core.Modules.ModuleSwitchState.Unknown;
            switch (_m180Row)
            {
                case "4":
                    status = new mbiXaddin.Core.Modules.ModuleStatus(mbiXaddin.Core.Modules.ModuleRuntimeStatus.NotLoaded, null,
                        false, mbiXaddin.Core.Modules.ModuleSwitchState.Off, _m180Reason);
                    access = new mbiXaddin.Core.Modules.ModuleAccessDecision(mbiXaddin.Core.Modules.ModuleAccess.Off, "switched-off");
                    break;
                case "5":
                case "5r":
                    status = new mbiXaddin.Core.Modules.ModuleStatus(mbiXaddin.Core.Modules.ModuleRuntimeStatus.Failed,
                        "initialize-threw", _m180Row == "5r", unread, null);
                    break;
                case "6":
                    status = new mbiXaddin.Core.Modules.ModuleStatus(mbiXaddin.Core.Modules.ModuleRuntimeStatus.Loading, null,
                        false, unread, null);
                    break;
                case "7":
                    access = new mbiXaddin.Core.Modules.ModuleAccessDecision(mbiXaddin.Core.Modules.ModuleAccess.Pending, "checking-plan");
                    break;
                case "8":
                    access = new mbiXaddin.Core.Modules.ModuleAccessDecision(mbiXaddin.Core.Modules.ModuleAccess.Locked, "plan");
                    break;
            }

            // Row 1 is a Dark module outside a Developer build; row 3 is a required update, named by the file or published
            // through update=required and read from main's latch (review 4, P2).
            return mbiXaddin.Core.UI.ModuleButtonView.From(module, developerBuild: _m180Row != "1",
                blocked: _m180Row == "3" || _requiredUpdateLock.IsLocked, status: status, entryAccess: access);
        }

        private void Mock180Draw(mbiXaddin.Core.UI.ModuleRibbonView view)
        {
            // Row 2 is D-M4's "hide" answer, not the default, so no row of ModuleButtonView draws it: the mock hides it.
            // The toggle follows the groups (D-M2), and Office shows no tab without one.
            bool shown = view.GroupVisible && _m180Row != "2";
            bool onRateX = string.Equals(_m180Place, "ratex", StringComparison.OrdinalIgnoreCase);
            bool groupVisible = shown && !onRateX;
            if (this.grpStationXRateX.Visible != (shown && onRateX)) this.grpStationXRateX.Visible = shown && onRateX;
            if (!groupVisible && this.tabModule.Visible)
            {
                // CollapseModuleTabIfEmpty (design 2.5.3): release the toggle, leave the tab first, then hide it.
                this.tglShowTabModule.Checked = false;
                ActivateTabSafely(this.tabRateX);
                this.tabModule.Visible = false;
            }
            if (this.grpStationX.Visible != groupVisible) this.grpStationX.Visible = groupVisible;
            if (this.tglShowTabModule.Visible != groupVisible) this.tglShowTabModule.Visible = groupVisible;

            // The tip's title is the label, and its body the row's sentence: the study's amendment for b4 (R4), since
            // ModuleButtonView gives one sentence as its ScreenTip. Every text is clamped, as RibbonButtonApplier does.
            bool enabled = view.Button.Enabled;
            string tip = RibbonText.Clamp(view.Button.ScreenTip);
            string label = RibbonText.Clamp(_m180Label);   // label= overrides the descriptor's name for the label pictures
            // Review 5 (V4): the texts are written only when they change, as RenderSetupGroup writes only a new view (its
            // _lastSetupView check). A state notification, one per table during a data sync, then can't rewrite a tip
            // under the pointer, and the log keeps one line per change drawn.
            bool textChanged = label != _m180DrawnLabel || tip != _m180DrawnTip;
            bool enabledChanged = this.btnStationX.Enabled != enabled || this.btnStationXRateX.Enabled != enabled;
            if (textChanged)
            {
                this.btnStationX.Label = label;
                this.btnStationX.ScreenTip = label;
                this.btnStationX.SuperTip = tip;
                this.btnStationXRateX.Label = label;
                this.btnStationXRateX.ScreenTip = label;
                this.btnStationXRateX.SuperTip = tip;
                _m180DrawnLabel = label;
                _m180DrawnTip = tip;
            }
            if (this.btnStationX.Enabled != enabled) this.btnStationX.Enabled = enabled;
            if (this.btnStationXRateX.Enabled != enabled) this.btnStationXRateX.Enabled = enabled;
            if (textChanged || enabledChanged)
                _logger?.LogWarning("MOCK #180: row " + _m180Row + " drawn as " + view, "ModuleMock");
        }

        private void tglShowTabModule_Click(object sender, RibbonControlEventArgs e)
        {
            // MOCK (#180): design 2.5.2's ApplyOptionalTabToggle for this tab; busy=1 plays its busy path as written.
            if (_m180Busy)
            {
                _logger?.LogWarning("'tabModule' toggle deferred: Excel busy. (MOCK #180)", SourceName);
                return;
            }

            var toggle = this.tglShowTabModule;
            if (!toggle.Checked && this.tabModule.Visible) ActivateTabSafely(this.tabRateX);
            if (this.tabModule.Visible != toggle.Checked) this.tabModule.Visible = toggle.Checked;
            if (toggle.Checked) ActivateTabSafely(this.tabModule);
        }

        private void btnStationX_Click(object sender, RibbonControlEventArgs e)
        {
            if (_m180Row == "9" || _m180Row == "5r") Mock180Press();
            else _logger?.LogWarning("MOCK #180: a press in row " + _m180Row + " plays nothing (no plan teaser in phase 1).", "ModuleMock");
        }

        private void Mock180Press()
        {
            bool retry = _m180Row == "5r";
            string outcome = retry ? (_m180Retry == "ok" ? "placeholder" : "initfail2") : _m180Press;

            if (_m180Loaded && !retry)
            {
                // A second press goes straight to RunEntryAsync (design 2.4.3): no load, no Opening state.
                Mock180Say(outcome == "openfail" ? "open-failed" : "placeholder");
                return;
            }

            _m180Row = "6";
            Mock180Render();   // "Opening StationX..."; whether the real load lets Office paint it is SP-M4's measure

            var wait = new System.Windows.Forms.Timer { Interval = Math.Max(1, _m180OpeningMs) };
            wait.Tick += (s, e) =>
            {
                wait.Stop();
                wait.Dispose();
                try   // a timer's Tick is an entry point: nothing may escape it (review profile, Rule 6; review 1, R25)
                {
                    string dialog;
                    switch (outcome)
                    {
                        case "initfail": _m180Row = "5r"; dialog = "firstfail"; break;      // the first Initialize failure (#274)
                        case "initfail2": _m180Row = "5"; dialog = "failed-start"; break;   // the second: Failed for the session
                        case "missing": _m180Row = "5"; dialog = "failed-missing"; break;
                        case "mismatch": _m180Row = "5"; dialog = "failed-mismatch"; break;
                        case "openfail": _m180Row = "9"; _m180Loaded = true; dialog = "open-failed"; break;   // stays Ready
                        default: _m180Row = "9"; _m180Loaded = true; dialog = "placeholder"; break;
                    }
                    Mock180Render();
                    Mock180Say(dialog);
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning("MOCK #180: the press's outcome failed: " + ex.GetType().Name + ": " + ex.Message, "ModuleMock");
                }
            };
            wait.Start();
        }

        /// <summary>The study's words for each dialog, through the shipped family (DialogHelper.Say).</summary>
        private void Mock180Say(string id)
        {
            string product = Identity.Product;
            DialogCopy copy;
            switch (id)
            {
                case "placeholder":
                    copy = new DialogCopy("StationX loaded", "Its window isn't built yet.", DialogTone.Info);
                    break;
                case "firstfail":
                    copy = new DialogCopy("StationX didn't start",
                        "Select " + _m180Label + " to try once more. If it fails again, restart Excel.", DialogTone.Warning);
                    break;
                case "failed-missing":
                    copy = new DialogCopy("Couldn't start StationX",
                        "Some of its files are missing or damaged. Restart Excel. If this keeps happening, reinstall "
                        + product + ".", DialogTone.Error);
                    break;
                case "failed-mismatch":
                    copy = new DialogCopy("Couldn't start StationX",
                        "Its files don't match this version of " + product + ". Restart Excel. If this keeps happening, reinstall "
                        + product + ".", DialogTone.Error);
                    break;
                case "failed-start":
                    copy = new DialogCopy("Couldn't start StationX",
                        "Restart Excel. If this keeps happening, reinstall " + product + ".", DialogTone.Error);
                    break;
                case "open-failed":
                    copy = new DialogCopy("Couldn't open StationX",
                        "Select " + _m180Label + " to try again. If this keeps happening, restart Excel.", DialogTone.Error);
                    break;
                default:
                    _logger?.LogWarning("MOCK #180: no dialog '" + id + "'.", "ModuleMock");
                    return;
            }
            DialogHelper.Say(copy);
        }

        private void Mock180SetImage(RibbonButton control, string spec)
        {
            Mock180Resolve(spec, out System.Drawing.Image image, out string mso);
            try
            {
                if (mso != null) { control.Image = null; control.OfficeImageId = mso; }
                else { control.OfficeImageId = null; control.Image = image; }
                control.ShowImage = image != null || mso != null;
            }
            catch (Exception ex) { _logger?.LogWarning("MOCK #180: image '" + spec + "' failed: " + ex.Message, "ModuleMock"); }
        }

        private void Mock180SetImage(RibbonToggleButton control, string spec)
        {
            Mock180Resolve(spec, out System.Drawing.Image image, out string mso);
            try
            {
                if (mso != null) { control.Image = null; control.OfficeImageId = mso; }
                else { control.OfficeImageId = null; control.Image = image; }
                control.ShowImage = image != null || mso != null;
            }
            catch (Exception ex) { _logger?.LogWarning("MOCK #180: image '" + spec + "' failed: " + ex.Message, "ModuleMock"); }
        }

        private void Mock180Resolve(string spec, out System.Drawing.Image image, out string mso)
        {
            image = null;
            mso = null;
            if (string.IsNullOrEmpty(spec) || string.Equals(spec, "none", StringComparison.OrdinalIgnoreCase)) return;
            if (!spec.StartsWith("svg", StringComparison.OrdinalIgnoreCase)) { mso = spec; return; }

            bool coloured = spec.StartsWith("svgc:", StringComparison.OrdinalIgnoreCase);
            string path = spec.Substring(coloured ? 5 : 4), colour = null;
            if (coloured)
            {
                int bar = path.LastIndexOf('|');
                if (bar > 0) { colour = path.Substring(bar + 1); path = path.Substring(0, bar); }
            }
            if (colour != null)
            {
                string drawn = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                    "mbix-mock-180-" + System.IO.Path.GetFileNameWithoutExtension(path) + "-" + colour.TrimStart('#') + ".svg");
                System.IO.File.WriteAllText(drawn, System.IO.File.ReadAllText(path).Replace("currentColor", colour));
                path = drawn;
            }

            // The icon set's own renderer, so the picture is the one a module's server icon would get.
            var render = _iconService?.GetType().GetMethod("RenderSvg",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (render == null) { _logger?.LogWarning("MOCK #180: IconService.RenderSvg not found.", "ModuleMock"); return; }
            image = render.Invoke(_iconService, new object[] { path, 32 }) as System.Drawing.Image;
        }

        private void Mock180DumpIcons()
        {
            string list = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mbix-mock-180-dump.txt");
            if (!System.IO.File.Exists(list)) return;

            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mbix-mock-180-icons");
            System.IO.Directory.CreateDirectory(dir);
            // Every COM object is released in a finally, the CommandBars collection too (review profile, Rule 5;
            // review 1, R25): before, a picture that failed mid-way and the collection itself were never released.
            object bars = Globals.ThisAddIn.Application.CommandBars;
            var missing = new List<string>();
            try
            {
                foreach (var raw in System.IO.File.ReadAllLines(list))
                {
                    string name = raw.Trim();
                    if (name.Length == 0) continue;
                    try
                    {
                        foreach (int size in new[] { 32, 48 })
                        {
                            object pic = null;
                            try
                            {
                                pic = bars.GetType().InvokeMember("GetImageMso", System.Reflection.BindingFlags.InvokeMethod,
                                    null, bars, new object[] { name, size, size });
                                int handle = (int)pic.GetType().InvokeMember("Handle", System.Reflection.BindingFlags.GetProperty,
                                    null, pic, null);
                                using (var bmp = Mock180AlphaBitmap(new IntPtr(handle)))
                                    bmp.Save(System.IO.Path.Combine(dir, name + "-" + size + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                            }
                            finally
                            {
                                if (pic != null && Marshal.IsComObject(pic)) Marshal.ReleaseComObject(pic);
                            }
                        }
                    }
                    catch (Exception ex) { missing.Add(name + " (" + ex.GetType().Name + ")"); }
                }
            }
            finally
            {
                if (bars != null && Marshal.IsComObject(bars)) Marshal.ReleaseComObject(bars);
            }
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "_missing.txt"), string.Join("\r\n", missing));
        }

        /// <summary>The picture's own alpha: FromHbitmap alone drops it and draws a black background.</summary>
        private static System.Drawing.Bitmap Mock180AlphaBitmap(IntPtr hbitmap)
        {
            using (var b = System.Drawing.Image.FromHbitmap(hbitmap))
            {
                var r = new System.Drawing.Rectangle(0, 0, b.Width, b.Height);
                var d = b.LockBits(r, System.Drawing.Imaging.ImageLockMode.ReadOnly, b.PixelFormat);
                try
                {
                    using (var a = new System.Drawing.Bitmap(d.Width, d.Height, d.Stride,
                        System.Drawing.Imaging.PixelFormat.Format32bppPArgb, d.Scan0))
                    {
                        var copy = new System.Drawing.Bitmap(d.Width, d.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                        using (var g = System.Drawing.Graphics.FromImage(copy)) g.DrawImage(a, 0, 0, d.Width, d.Height);
                        return copy;
                    }
                }
                finally { b.UnlockBits(d); }
            }
        }
        // ══ end of MOCK (#180) ══

        private void btnLog_Click(object sender, RibbonControlEventArgs e)
        {
            LogViewerPanel.ShowWindow();
        }
    }
}