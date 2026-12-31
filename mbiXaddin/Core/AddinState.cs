// AddinState.cs — shared add-in lifecycle state: connectivity/sync/update status enums plus the
// observable state service (notify pattern) that UI and services subscribe to.

using mbiXaddin.Core.Assets;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Updates;
using mbiXaddin.Core.Logging;
using mbiXaddin.Core.Modules; // ModuleStatus - each module's status (design 2.5.6)
using mbiXaddin.Core.UI;      // UserActionTracker - the pure ref-counting this service publishes
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;

namespace mbiXaddin.Core
{
    // ==============================================================================
    // 1. Core Models (Enums & Models)
    // ==============================================================================

    public enum AddinOrigin { Background, UserAction }
    public enum DataSyncStatus { Idle, Running, Succeeded, Failed }
    // CachedGrace: license could not be re-verified online, but a signed offline proof restored the
    // last-known tier within the grace window (Signed Entitlement Kernel). UI-facing only — the
    // deletion gate reads SecurityContext.IsTierVerified, never this enum. Success stays false.
    public enum LicenseSyncStatus { Idle, Running, Succeeded, Failed, CachedGrace }
    public enum BootStatus { Initializing, Ready }
    // NOTE: BootLane was moved to Core/BootLane.cs (same namespace) so it references nothing and can be
    // file-linked into the net8 test projects — the same reason UpdateStatus and IconSyncStatus moved out.
    // Without that, nothing keyed on a lane could be unit-tested, including the user-action tracker.
    // NOTE: UpdateStatus was moved to Core/Updates/UpdateStatus.cs (same namespace) so it is net8-linkable
    // for the phase-resolver tests (13A).
    // NOTE: IconSyncStatus lives in Infrastructure/Icon/IconDomain.cs (still namespace mbiXaddin.Core)
    // with the rest of the pure icon logic, so it can be linked into the net8 test projects. It moved
    // when this file could not be linked. This file now links into UI.Tests with
    // Core/Entities/DataSyncReport.cs, where AddinStateModulesTests holds the module map (M1 part (b1)).

    public sealed class LicenseSyncState
    {
        public DateTime UtcTime { get; }
        public bool Success { get; }
        public string Error { get; }
        public int? HttpStatusCode { get; }
        public LicenseSyncStatus Status { get; }

        public LicenseSyncState(DateTime time, bool success, string error, int? code, LicenseSyncStatus status = LicenseSyncStatus.Idle)
        {
            UtcTime = time;
            Success = success;
            Error = error;
            HttpStatusCode = code;
            Status = status;
        }

        public static LicenseSyncState NotChecked => new LicenseSyncState(DateTime.MinValue, false, "Pending", null, LicenseSyncStatus.Idle);
        public static LicenseSyncState Checking => new LicenseSyncState(DateTime.MinValue, false, null, null, LicenseSyncStatus.Running);
        public static LicenseSyncState Ok(int? code = 200) => new LicenseSyncState(DateTime.UtcNow, true, null, code, LicenseSyncStatus.Succeeded);
        public static LicenseSyncState Fail(string error, int? code = null) => new LicenseSyncState(DateTime.UtcNow, false, error, code, LicenseSyncStatus.Failed);
    }

    public sealed class DataSyncState
    {
        public DataSyncStatus Status { get; }
        public string Error { get; }
        public DataSyncReport LastReport { get; }

        public DataSyncState(DataSyncStatus status, string error = null, DataSyncReport report = null)
        {
            Status = status;
            Error = error;
            LastReport = report;
        }
    }

    /// <summary>
    /// The managed-asset delivery slice. A COMPOSITE, like <see cref="DataSyncState"/>, rather than the
    /// seven loose fields the icon block uses: one mutator and one atomic write. The icon block's split
    /// writes can render an intermediate frame where the version has already moved but the status has
    /// not; a composite cannot.
    /// </summary>
    public sealed class AssetSyncState
    {
        public AssetSyncStatus Status { get; }

        /// <summary>Local manifest version. Null or empty means nothing has been fetched yet.</summary>
        public string Version { get; }

        public int Downloaded { get; }
        public int Failed { get; }
        public string Error { get; }

        public AssetSyncState(
            AssetSyncStatus status, string version = null, int downloaded = 0, int failed = 0, string error = null)
        {
            Status = status;
            Version = version;
            Downloaded = downloaded;
            Failed = failed;
            Error = error;
        }
    }
    // ==============================================================================
    // 2. Internal Mutable State (Mutable State — internal only)
    // ==============================================================================

    internal sealed class MutableState
    {
        // ── Core ──
        public AddinOrigin Origin { get; set; } = AddinOrigin.Background;

        /// <summary>Bit per <see cref="BootLane"/> whose work the user is currently driving.</summary>
        public int UserActionLanes { get; set; } = 0;
        public ConnectivityStatus Connectivity { get; set; } = ConnectivityStatus.Unknown;
        public BootStatus SystemBootState { get; set; } = BootStatus.Initializing;
        public bool IsRecoveringNetwork { get; set; } = false;

        // ── Per-lane boot readiness ──
        // Set true when each background lane finishes its FIRST pass (success, failure, skip, or
        // timeout). Lets each ribbon button enable as soon as ITS lane is done, instead of all buttons
        // waiting for the whole pipeline to reach SystemBootState = Ready.
        public bool IsLicenseReady { get; set; } = false;
        public bool IsDataReady { get; set; } = false;
        public bool IsUpdateReady { get; set; } = false;
        public bool IsIconReady { get; set; } = false;
        public bool IsAssetReady { get; set; } = false;

        // NOTE: the first-run flag that lived here moved to its one owner, the
        // FirstRunSetupCoordinator, which publishes its own snapshot to the ribbon (issue #30, rulings 5A
        // and 10B). Two copies of one fact is the defect this file's history already records.

        // ── License ──
        public LicenseSyncState LicenseCheck { get; set; } = LicenseSyncState.NotChecked;
        public UserProfile User { get; set; } = new UserProfile();

        // ── Data Sync ──
        public DataSyncState DataSync { get; set; } = new DataSyncState(DataSyncStatus.Idle);

        /// <summary>Entities in the running ingest, and how many have finished. 0/0 before the first run.</summary>
        public int DataEntitiesTotal { get; set; }
        public int DataEntitiesDone { get; set; }

        // ── Update ──
        public UpdateStatus UpdateState { get; set; } = UpdateStatus.Idle;
        public string NewVersion { get; set; } = string.Empty;
        public string DownloadUrl { get; set; } = string.Empty;
        public string UpdateNotes { get; set; } = string.Empty;
        public string UpdateError { get; set; } = string.Empty;
        public DateTime LastUpdateCheck { get; set; } = DateTime.MinValue;
        public bool IsUpdateRequired { get; set; }
        public string UpdateSha256 { get; set; } = string.Empty;

        // ── Icons ──
        public IconSyncStatus IconState { get; set; } = IconSyncStatus.Idle;
        public int IconsTotal { get; set; }
        public int IconsDownloaded { get; set; }
        public string IconVersion { get; set; } = "0.0";
        public int IconsFound { get; set; }
        public int IconsMissing { get; set; }
        public int IconsOrphan { get; set; }

        // ── Managed assets (delivery-only: fetch and verify, gates nothing) ──
        public AssetSyncState AssetSync { get; set; } = new AssetSyncState(AssetSyncStatus.Idle);

        // ── Modules (design 2.5.6) ──
        // Keyed by module id. The map is replaced on each write and never changed, so a clone and a snapshot share it.
        public IReadOnlyDictionary<string, ModuleStatus> Modules { get; set; } = ModuleStatuses.None;

        // ── Extra ──
        public Dictionary<string, string> Extra { get; set; }
            = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Deep copy of the state to ensure Thread-Safety.
        /// </summary>
        public MutableState Clone()
        {
            return new MutableState
            {
                Origin = Origin,
                UserActionLanes = UserActionLanes,
                Connectivity = Connectivity,
                SystemBootState = SystemBootState,
                IsRecoveringNetwork = IsRecoveringNetwork,
                IsLicenseReady = IsLicenseReady,
                IsDataReady = IsDataReady,
                IsUpdateReady = IsUpdateReady,
                IsIconReady = IsIconReady,
                IsAssetReady = IsAssetReady,
                LicenseCheck = LicenseCheck,
                User = User,
                DataSync = DataSync,
                DataEntitiesTotal = DataEntitiesTotal,
                DataEntitiesDone = DataEntitiesDone,
                UpdateState = UpdateState,
                NewVersion = NewVersion,
                DownloadUrl = DownloadUrl,
                UpdateNotes = UpdateNotes,
                UpdateError = UpdateError,
                LastUpdateCheck = LastUpdateCheck,
                IsUpdateRequired = IsUpdateRequired,
                UpdateSha256 = UpdateSha256,
                IconState = IconState,
                IconsTotal = IconsTotal,
                IconsDownloaded = IconsDownloaded,
                IconVersion = IconVersion,
                IconsFound = IconsFound,
                IconsMissing = IconsMissing,
                IconsOrphan = IconsOrphan,
                AssetSync = AssetSync,
                Modules = Modules,
                Extra = new Dictionary<string, string>(Extra, StringComparer.OrdinalIgnoreCase)
            };
        }

        /// <summary>
        /// Build an immutable snapshot from the current state.
        /// </summary>
        public AddinSnapshot ToSnapshot()
        {
            return new AddinSnapshot(this);
        }
    }

    // ==============================================================================
    // 3. Comprehensive state snapshot — immutable (Immutable Snapshot)
    // ==============================================================================

    public sealed class AddinSnapshot
    {
        // ── Core ──
        public AddinOrigin Origin { get; }

        /// <summary>Bit per <see cref="BootLane"/> whose work the user is currently driving.</summary>
        public int UserActionLanes { get; }

        /// <summary>
        /// Is the user driving THIS lane right now? Ask this before showing a dialog from a service.
        ///
        /// <see cref="Origin"/> alone answers "is SOME user action in flight", which is a different
        /// question and the wrong one for a modal. Boot and reconnect run four services at once; if the
        /// user clicked any button during that window, the global flag was true and a background icon or
        /// licence failure interrupted them with a box about a lane they never touched. It also meant a
        /// Data click, which re-verifies the licence, could pop a red "License Security" dialog on the
        /// Data button.
        /// </summary>
        public bool IsUserActionFor(BootLane lane) => UserActionTracker.MaskHas(UserActionLanes, lane);
        public ConnectivityStatus Connectivity { get; }
        public BootStatus SystemBootState { get; }
        public bool IsRecoveringNetwork { get; }

        // ── Per-lane boot readiness (see MutableState) ──
        public bool IsLicenseReady { get; }
        public bool IsDataReady { get; }
        public bool IsUpdateReady { get; }
        public bool IsIconReady { get; }

        /// <summary>
        /// The asset lane has finished its first boot pass. Until then the Assets button is disabled:
        /// before this existed the button rendered from AssetSyncStatus.Idle — which is genuinely
        /// "no check has run yet" — and Idle reads as Ready/Get, so it sat there enabled and inviting a
        /// click in the seconds before its lane's turn came round.
        /// </summary>
        public bool IsAssetReady { get; }

        // ── License ──
        public LicenseSyncState LicenseCheck { get; }
        public UserProfile User { get; }

        // ── Data Sync ──
        public DataSyncState DataSync { get; }

        /// <summary>
        /// Progress of the running ingest, one tick per finished table (SyncManager). The status-bar scope
        /// is silent during boot, so this is how the first-run setup bar sees the data lane move.
        /// </summary>
        public int DataEntitiesTotal { get; }
        public int DataEntitiesDone { get; }

        // ── Update ──
        public UpdateStatus UpdateState { get; }
        public string NewVersion { get; }
        public string DownloadUrl { get; }
        public string UpdateNotes { get; }
        public string UpdateError { get; }
        public DateTime LastUpdateCheck { get; }
        public bool IsUpdateRequired { get; }
        public string UpdateSha256 { get; }

        // ── Icons ──
        public IconSyncStatus IconState { get; }
        public int IconsTotal { get; }
        public int IconsDownloaded { get; }
        public string IconVersion { get; }
        public int IconsFound { get; }
        public int IconsMissing { get; }
        public int IconsOrphan { get; }

        // ── Managed assets ──
        public AssetSyncState AssetSync { get; }

        // ── Modules ──

        /// <summary>
        /// Each module's status, keyed by module id (design 2.5.6). A module with no entry has not been pressed: read it
        /// through <see cref="ModuleStatuses.Of"/>, which gives <see cref="ModuleStatus.Initial"/> for it.
        /// </summary>
        public IReadOnlyDictionary<string, ModuleStatus> Modules { get; }

        // ── Extra ──
        public IReadOnlyDictionary<string, string> Extra { get; }

        // ── Computed Properties ──

        /// <summary>
        /// The boot pipeline is still running, connectivity is being resolved, or a reconnect resync is
        /// in flight. A GLOBAL fact — for a global indicator (status bar, a whole-window spinner).
        ///
        /// NEVER gate a per-lane control on this. SystemBootState stays Initializing until EVERY lane
        /// finishes, so a button gated on it waits for work it does not depend on: decision 7-A removed
        /// exactly that from three buttons' enable path after each stayed disabled for the whole boot,
        /// and the same mistake later reappeared in their CLICK paths, where it was worse — the button
        /// looked alive and silently discarded the click.
        ///
        /// There used to be three conveniences here — IsUpdateBusy / IsLicenseBusy / IsIconBusy — each
        /// folding this global flag into one lane's own status. They are deliberately GONE: their only
        /// effect was to make the re-coupling look like the obvious thing to reach for. A lane gates on
        /// its own status (UpdateState, LicenseCheck.Status, IconState) and nothing else.
        /// </summary>
        public bool IsBusy => SystemBootState == BootStatus.Initializing || Connectivity == ConnectivityStatus.Checking || IsRecoveringNetwork;

        public bool IsOnline => Connectivity == ConnectivityStatus.Online;
        public bool IsLicenseActive => User != null && User.IsActiveNow;

        /// <summary>Should the entire UI be disabled due to a mandatory update?</summary>
        public bool IsBlockedByRequiredUpdate => IsUpdateRequired &&
            (UpdateState == UpdateStatus.UpdateAvailable || UpdateState == UpdateStatus.RestartRequired ||
             UpdateState == UpdateStatus.Error);

        // ── Per-lane enable gates ──
        // Each feature button enables as soon as ITS lane finished its first pass (IsXxxReady), without
        // waiting for the whole boot pipeline. A lane that is actively (re)working keeps its button
        // disabled via its own status (Running / Checking / Installing). The Icon button keeps its own
        // policy (IconButtonPolicy) because it also depends on connectivity.

        // Decision 2-A: the LICENSE button is deliberately locked for the WHOLE boot until BOTH the
        // license AND the data lanes finish their first pass. The label still updates the moment the
        // license verdict lands (see IsLicensePending), but the button stays disabled until data is
        // ready — so a click can never race the boot data sync. IsDataReady is a one-way latch, so
        // later manual data syncs do NOT re-lock this button; it is then governed by license status.
        public bool CanUseLicense =>
            IsLicenseReady
            && IsDataReady
            && LicenseCheck.Status != LicenseSyncStatus.Running
            && !IsBlockedByRequiredUpdate;
        public bool CanUseData => IsDataReady && DataSync.Status != DataSyncStatus.Running && !IsBlockedByRequiredUpdate;

        // License-lane-scoped "still determining" flag, used ONLY for the button LABEL (Decision 1-A).
        // Unlike IsBusy, it NEVER looks at SystemBootState (which stays Initializing for the whole
        // boot, even after the license verdict is in) — so the label can reflect the license result
        // the instant it lands while the data lane is still syncing. This mirrors how the Data button
        // gates its label on IsDataReady. Covers: check running; connectivity not yet resolved; and
        // online-but-no-first-result-yet.
        public bool IsLicensePending =>
            LicenseCheck.Status == LicenseSyncStatus.Running
            || Connectivity == ConnectivityStatus.Unknown
            || Connectivity == ConnectivityStatus.Checking
            || (IsOnline && !IsLicenseReady && LicenseCheck.UtcTime == DateTime.MinValue);
        public bool CanUseUpdates => IsUpdateReady
            && UpdateState != UpdateStatus.Checking
            && UpdateState != UpdateStatus.Installing
            && UpdateState != UpdateStatus.BackgroundReady;

        /// <summary>
        /// Built only from MutableState — no public constructor with 22 parameters.
        /// </summary>
        internal AddinSnapshot(MutableState s)
        {
            Origin = s.Origin;
            UserActionLanes = s.UserActionLanes;
            Connectivity = s.Connectivity;
            SystemBootState = s.SystemBootState;
            IsRecoveringNetwork = s.IsRecoveringNetwork;
            IsLicenseReady = s.IsLicenseReady;
            IsDataReady = s.IsDataReady;
            IsUpdateReady = s.IsUpdateReady;
            IsIconReady = s.IsIconReady;
            IsAssetReady = s.IsAssetReady;

            LicenseCheck = s.LicenseCheck;
            User = s.User;
            DataSync = s.DataSync;
            DataEntitiesTotal = s.DataEntitiesTotal;
            DataEntitiesDone = s.DataEntitiesDone;
            UpdateState = s.UpdateState;
            NewVersion = s.NewVersion;
            DownloadUrl = s.DownloadUrl;
            UpdateNotes = s.UpdateNotes;
            UpdateError = s.UpdateError;
            LastUpdateCheck = s.LastUpdateCheck;
            IsUpdateRequired = s.IsUpdateRequired;
            UpdateSha256 = s.UpdateSha256;
            IconState = s.IconState;
            IconsTotal = s.IconsTotal;
            IconsDownloaded = s.IconsDownloaded;
            IconVersion = s.IconVersion;
            IconsFound = s.IconsFound;
            IconsMissing = s.IconsMissing;
            IconsOrphan = s.IconsOrphan;
            AssetSync = s.AssetSync;
            Modules = s.Modules;
            Extra = new ReadOnlyDictionary<string, string>(
                new Dictionary<string, string>(s.Extra, StringComparer.OrdinalIgnoreCase));
        }

        public string GetStatusDescription()
        {
            if (SystemBootState == BootStatus.Initializing) return "System: Starting services...";
            if (IsRecoveringNetwork) return "Sync: Updating after reconnect...";
            if (UpdateState == UpdateStatus.Installing) return "Wait: Installing Update...";
            if (UpdateState == UpdateStatus.Checking) return "Wait: Checking for Updates...";
            if (IconState == IconSyncStatus.Syncing) return $"Icons: Syncing ({IconsDownloaded}/{IconsTotal})";
            if (LicenseCheck.Status == LicenseSyncStatus.Running) return "Wait: Checking License...";
            if (DataSync.Status == DataSyncStatus.Running) return "Wait: Synchronizing...";
            if (Connectivity == ConnectivityStatus.Offline) return "Offline: Check Internet.";
            return "Ready";
        }
    }

    // ==============================================================================
    // 4. State control interface (IAddinState Interface)
    // ==============================================================================

    public interface IAddinState : IUpdateState
    {
        AddinSnapshot Snapshot { get; }
        event Action<AddinSnapshot> Changed;

        void SetOrigin(AddinOrigin origin);
        void SetConnectivity(ConnectivityStatus status, string error = null);

        void SetNetworkRecovery(bool active);
        void SetLaneReady(BootLane lane);
        void SetLicense(LicenseSyncStatus status, UserProfile user = null, string error = null);
        void SetDataSync(DataSyncStatus status, string error = null, DataSyncReport report = null);

        /// <summary>Publishes the running ingest's progress: <paramref name="done"/> of <paramref name="total"/> tables.</summary>
        void SetDataSyncProgress(int total, int done);
        void SetExtra(string key, string value);
        IDisposable BeginUserAction();
        /// <summary>Ref-counted, lane-tagged user action — a service asks IsUserActionFor(lane) before interrupting.</summary>
        IDisposable BeginUserAction(BootLane lane);
        void SetBootStatus(BootStatus status);
        void SetIconSyncStatus(IconSyncStatus status);
        void SetIconSyncProgress(int total, int downloaded);
        void SetIconVersion(string version);
        void SetIconStats(int found, int missing, int orphan);

        /// <summary>
        /// Publishes the asset channel's state in one atomic write. Passing a null
        /// <paramref name="version"/> KEEPS the version already on record — "Checking" and "Offline"
        /// know the status but not a new version, and must not blank the one the user has.
        /// </summary>
        void SetAssetSync(
            AssetSyncStatus status, string version = null, int downloaded = 0, int failed = 0, string error = null);

        /// <summary>
        /// Publishes one module's status (design 2.5.6). The bridge writes it, through the module session, at each change
        /// of the module's runtime state.
        /// </summary>
        void SetModuleStatus(string moduleId, ModuleStatus status);
    }

    // ==============================================================================
    // 5. State management engine (AddinStateService Implementation)
    // ==============================================================================

    public sealed class AddinStateService : IAddinState, IDisposable
    {
        private readonly ILoggerService _logger;
        private readonly object _stateLock = new object();
        private readonly SynchronizationContext _uiContext;
        private MutableState _state;
        private AddinSnapshot _currentSnapshot;

        public event Action<AddinSnapshot> Changed;

        public AddinSnapshot Snapshot => Volatile.Read(ref _currentSnapshot);

        public AddinStateService(ILoggerService logger)
        {
            _logger = logger;
            _state = new MutableState();
            _currentSnapshot = _state.ToSnapshot();

            // Capture the UI context at creation — AddinStateService is created on the UI Thread
            // via the DI Container in AddinServices.Initialize (which is called from ThisAddIn_Startup).
            _uiContext = SynchronizationContext.Current;
        }

        // ─── Central update pattern: modify only one property ───
        private void Update(Action<MutableState> mutator)
        {
            AddinSnapshot newSnap;
            lock (_stateLock)
            {
                mutator(_state);
                newSnap = _state.ToSnapshot();
                _currentSnapshot = newSnap;
            }
            Notify(newSnap);
        }

        // ── Core ──────────────────────────────────────────────────

        public void SetBootStatus(BootStatus status)
            => Update(s => s.SystemBootState = status);

        public void SetOrigin(AddinOrigin origin)
            => Update(s => s.Origin = origin);

        public void SetConnectivity(ConnectivityStatus status, string error = null)
            => Update(s => s.Connectivity = status);

        public void SetNetworkRecovery(bool active) => Update(s => s.IsRecoveringNetwork = active);

        /// <summary>Marks a background boot lane as having finished its first pass, so its button can enable.</summary>
        public void SetLaneReady(BootLane lane) => Update(s =>
        {
            switch (lane)
            {
                case BootLane.License: s.IsLicenseReady = true; break;
                case BootLane.Data: s.IsDataReady = true; break;
                case BootLane.Update: s.IsUpdateReady = true; break;
                case BootLane.Icon: s.IsIconReady = true; break;
                case BootLane.Asset: s.IsAssetReady = true; break;
            }
        });


        // ── License ───────────────────────────────────────────────

        public void SetLicense(LicenseSyncStatus status, UserProfile user = null, string error = null)
            => Update(s =>
            {
                s.LicenseCheck = new LicenseSyncState(
                    status == LicenseSyncStatus.Running ? s.LicenseCheck.UtcTime : DateTime.UtcNow,
                    status == LicenseSyncStatus.Succeeded,
                    error ?? (status == LicenseSyncStatus.Running ? null : s.LicenseCheck.Error),
                    s.LicenseCheck.HttpStatusCode,
                    status
                );
                if (user != null) s.User = user.Clone();
            });

        // ── Data Sync ─────────────────────────────────────────────

        public void SetDataSync(DataSyncStatus status, string error = null, DataSyncReport report = null)
            => Update(s => s.DataSync = new DataSyncState(status, error, report));

        public void SetDataSyncProgress(int total, int done)
            => Update(s => { s.DataEntitiesTotal = total; s.DataEntitiesDone = done; });

        // ── Update ────────────────────────────────────────────────

        public void SetUpdateStatus(UpdateStatus status)
            => Update(s =>
            {
                s.UpdateState = status;
                if (status == UpdateStatus.UpToDate || status == UpdateStatus.RequirementWithdrawn)
                {
                    s.IsUpdateRequired = false;
                    s.NewVersion = s.DownloadUrl = s.UpdateNotes = s.UpdateSha256 = null;
                }
                // Stamp "last checked" ONLY on outcomes that reflect a real verification (U-2): a
                // successful up-to-date result, a found update, or a prepared release. Idle
                // (unreachable / unresolved / reset) and Error must NOT claim a fresh check time.
                if (status == UpdateStatus.UpToDate || status == UpdateStatus.RestartRequired ||
                    status == UpdateStatus.BackgroundReady || status == UpdateStatus.UpdateAvailable)
                    s.LastUpdateCheck = DateTime.Now;
                s.UpdateError = null;
            });

        public void SetUpdateResult(UpdateAvailability info, UpdateStatus status = UpdateStatus.UpdateAvailable)
            => Update(s =>
            {
                s.UpdateState = status;
                s.NewVersion = info.Version;
                s.DownloadUrl = info.DownloadUrl;
                s.UpdateNotes = info.Notes;
                s.IsUpdateRequired = info.IsRequired;
                s.UpdateSha256 = info.Sha256;
                s.UpdateError = null;
                s.LastUpdateCheck = DateTime.Now;
            });

        public void SetUpdateError(string error)
            => Update(s =>
            {
                s.UpdateState = UpdateStatus.Error;
                s.UpdateError = error;
                s.LastUpdateCheck = DateTime.Now;
            });

        // ── Icons ─────────────────────────────────────────────────

        public void SetIconSyncStatus(IconSyncStatus status)
            => Update(s => s.IconState = status);

        public void SetIconSyncProgress(int total, int downloaded)
            => Update(s => { s.IconsTotal = total; s.IconsDownloaded = downloaded; });

        public void SetIconVersion(string version)
            => Update(s => s.IconVersion = version);

        public void SetIconStats(int found, int missing, int orphan)
            => Update(s => { s.IconsFound = found; s.IconsMissing = missing; s.IconsOrphan = orphan; });

        // ── Managed assets ────────────────────────────────────────

        public void SetAssetSync(
            AssetSyncStatus status, string version = null, int downloaded = 0, int failed = 0, string error = null)
            => Update(s => s.AssetSync = new AssetSyncState(
                status,
                // Sticky: only a caller that actually learned a version overwrites it.
                version ?? s.AssetSync?.Version,
                downloaded, failed, error));

        // ── Modules ───────────────────────────────────────────────

        public void SetModuleStatus(string moduleId, ModuleStatus status)
            => Update(s => s.Modules = ModuleStatuses.With(s.Modules, moduleId, status));

        // ── Extra ─────────────────────────────────────────────────

        public void SetExtra(string key, string value)
            => Update(s => s.Extra[key] = value ?? string.Empty);

        // ── User Action Scope ─────────────────────────────────────

        /// <summary>
        /// Declares a user-driven operation that belongs to no single lane (an export, a download).
        /// Ref-counted — see <see cref="BeginUserAction(BootLane)"/> for why that matters.
        /// </summary>
        public IDisposable BeginUserAction() => Enter(null);

        /// <summary>
        /// Declares a user-driven operation on ONE lane. Two things were wrong with the old
        /// single-flag version, and both reached the user as an interruption:
        ///
        /// NOT REF-COUNTED. The returned scope set the origin straight back to Background on dispose,
        /// whoever else was still inside one. UpdateCommand opens a scope for its check and another,
        /// nested, for the install; closing the inner one silenced the outer, so text written after it
        /// was discarded by the status bar with nothing to show that it had been.
        ///
        /// NOT PER-LANE. Services ask "is a user action in flight?" before showing a dialog. During boot
        /// or a reconnect four services run at once, so one click on any button answered yes for all of
        /// them, and a background icon-sync or licence failure interrupted the user about a lane they
        /// never touched. The same flaw made a Data click — which re-verifies the licence — able to pop a
        /// red "License Security" box on the Data button.
        /// </summary>
        public IDisposable BeginUserAction(BootLane lane) => Enter(lane);

        // The counting itself lives in the PURE tracker so it can be unit-tested; this class owns only the
        // lock and the publish. _originGate is separate from Update's own lock and is never held across
        // the Update call, so the two cannot deadlock.
        private readonly object _originGate = new object();
        private readonly UserActionTracker _actions = new UserActionTracker();

        private IDisposable Enter(BootLane? lane)
        {
            lock (_originGate)
            {
                if (lane.HasValue) _actions.Enter(lane.Value);
                else _actions.Enter();
            }

            PublishOrigin();
            return new ActionScope(() =>
            {
                lock (_originGate)
                {
                    if (lane.HasValue) _actions.Exit(lane.Value);
                    else _actions.Exit();
                }
                PublishOrigin();
            });
        }

        private void PublishOrigin()
        {
            AddinOrigin origin;
            int lanes;

            lock (_originGate)
            {
                origin = _actions.IsActive ? AddinOrigin.UserAction : AddinOrigin.Background;
                lanes = _actions.LaneMask;
            }

            Update(s => { s.Origin = origin; s.UserActionLanes = lanes; });
        }

        // ── Notification ──────────────────────────────────────────

        /// <summary>
        /// Send the change notification to subscribers.
        /// Uses SynchronizationContext.Post to ensure subscribers run on the UI Thread
        /// regardless of which thread called Update().
        /// Post (async) instead of Send (sync) to prevent deadlock with the lock.
        /// </summary>
        private void Notify(AddinSnapshot snap)
        {
            if (_uiContext != null)
            {
                // Post to the UI Thread — safe to update Controls, Ribbon, and StatusBar.
                //
                // The subscriber list is read INSIDE the callback, at delivery time. It used to be
                // captured out here, before the Post, which quietly dropped every subscriber that
                // arrived in between — and during startup that gap is real work: the ribbon subscribes
                // partway through its own initialization while the boot lanes are already publishing.
                // A state raised microseconds earlier was then never delivered to it at all, with no
                // replay and no second chance. The icon lane hit exactly this and needed its own
                // backstop; the hole itself was general.
                //
                // Deliberately NOT short-circuited on a null handler out here either: "nobody has
                // subscribed yet" is the very case this exists to survive.
                _uiContext.Post(_ =>
                {
                    var handlerNow = Changed;
                    if (handlerNow == null) return;

                    try { handlerNow.Invoke(snap); }
                    catch (Exception ex) { _logger?.LogError("UI Notify Failure", ex, "State"); }
                }, null);
            }
            else
            {
                // Fallback — no UI context (unit tests or very early creation). Delivery is synchronous
                // here, so there is no window to lose a subscriber in.
                var handler = Changed;
                if (handler == null) return;

                try { handler.Invoke(snap); }
                catch (Exception ex) { _logger?.LogError("Notify Failure (no UI context)", ex, "State"); }
            }
        }

        // ── Cleanup ───────────────────────────────────────────────

        public void Dispose() => Changed = null;

        private sealed class ActionScope : IDisposable
        {
            private readonly Action _onDispose;
            private int _disposed;
            public ActionScope(Action onDispose) => _onDispose = onDispose;
            public void Dispose()
            {
                if (Interlocked.Exchange(ref _disposed, 1) == 0)
                    _onDispose?.Invoke();
            }
        }
    }
}
