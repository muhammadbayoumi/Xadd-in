// AddinState.cs — shared add-in lifecycle state: connectivity/sync/update status enums plus the
// observable state service (notify pattern) that UI and services subscribe to.

using mbiXaddin.Core.Licensing;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;

namespace mbiXaddin.Core
{
    // ==============================================================================
    // 1. الموديلات الأساسية (Enums & Models)
    // ==============================================================================

    public enum AddinOrigin { Background, UserAction }
    public enum ConnectivityStatus { Unknown, Checking, Online, Offline }
    public enum DataSyncStatus { Idle, Running, Succeeded, Failed }
    // CachedGrace: license could not be re-verified online, but a signed offline proof restored the
    // last-known tier within the grace window (Signed Entitlement Kernel). UI-facing only — the
    // deletion gate reads SecurityContext.IsTierVerified, never this enum. Success stays false.
    public enum LicenseSyncStatus { Idle, Running, Succeeded, Failed, CachedGrace }
    public enum BootStatus { Initializing, Ready }
    public enum BootLane { License, Data, Update, Icon }
    // UpToDate: a live check genuinely SUCCEEDED and found no newer version. Kept distinct from Idle,
    // which now means "not verified this session" (never checked, server unreachable, version
    // unresolved, or a reset) — so the button never claims "Up to Date" without a real verification.
    public enum UpdateStatus { Idle, Checking, UpdateAvailable, Installing, Error, RestartRequired, UpToDate }
    // NOTE: IconSyncStatus lives in Infrastructure/Icon/IconDomain.cs (still namespace mbiXaddin.Core)
    // with the rest of the pure icon logic, so it can be linked into the net8 test projects. This
    // file (AddinState.cs) pulls in Infrastructure/Licensing usings that make it un-linkable, which
    // previously blocked unit-testing the icon policy.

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
        public SyncReport LastReport { get; }

        public DataSyncState(DataSyncStatus status, string error = null, SyncReport report = null)
        {
            Status = status;
            Error = error;
            LastReport = report;
        }
    }
    // ==============================================================================
    // 2. الحالة الداخلية القابلة للتعديل (Mutable State — internal only)
    // ==============================================================================

    internal sealed class MutableState
    {
        // ── Core ──
        public AddinOrigin Origin { get; set; } = AddinOrigin.Background;
        public ConnectivityStatus Connectivity { get; set; } = ConnectivityStatus.Unknown;
        public BootStatus SystemBootState { get; set; } = BootStatus.Initializing;
        public bool IsSilentPatchReady { get; set; } = false;
        public bool IsRecoveringNetwork { get; set; } = false;

        // ── Per-lane boot readiness ──
        // Set true when each background lane finishes its FIRST pass (success, failure, skip, or
        // timeout). Lets each ribbon button enable as soon as ITS lane is done, instead of all buttons
        // waiting for the whole pipeline to reach SystemBootState = Ready.
        public bool IsLicenseReady { get; set; } = false;
        public bool IsDataReady { get; set; } = false;
        public bool IsUpdateReady { get; set; } = false;
        public bool IsIconReady { get; set; } = false;

        // ── License ──
        public LicenseSyncState LicenseCheck { get; set; } = LicenseSyncState.NotChecked;
        public UserProfile User { get; set; } = new UserProfile();

        // ── Data Sync ──
        public DataSyncState DataSync { get; set; } = new DataSyncState(DataSyncStatus.Idle);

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

        // ── Extra ──
        public Dictionary<string, string> Extra { get; set; }
            = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// نسخة عميقة من الحالة لضمان Thread-Safety.
        /// </summary>
        public MutableState Clone()
        {
            return new MutableState
            {
                Origin = Origin,
                Connectivity = Connectivity,
                SystemBootState = SystemBootState,
                IsSilentPatchReady = IsSilentPatchReady,
                IsRecoveringNetwork = IsRecoveringNetwork,
                IsLicenseReady = IsLicenseReady,
                IsDataReady = IsDataReady,
                IsUpdateReady = IsUpdateReady,
                IsIconReady = IsIconReady,
                LicenseCheck = LicenseCheck,
                User = User,
                DataSync = DataSync,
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
                Extra = new Dictionary<string, string>(Extra, StringComparer.OrdinalIgnoreCase)
            };
        }

        /// <summary>
        /// بناء لقطة غير قابلة للتعديل من الحالة الحالية.
        /// </summary>
        public AddinSnapshot ToSnapshot()
        {
            return new AddinSnapshot(this);
        }
    }

    // ==============================================================================
    // 3. لقطة الحالة الشاملة — غير قابلة للتعديل (Immutable Snapshot)
    // ==============================================================================

    public sealed class AddinSnapshot
    {
        // ── Core ──
        public AddinOrigin Origin { get; }
        public ConnectivityStatus Connectivity { get; }
        public BootStatus SystemBootState { get; }
        public bool IsSilentPatchReady { get; }
        public bool IsRecoveringNetwork { get; }

        // ── Per-lane boot readiness (see MutableState) ──
        public bool IsLicenseReady { get; }
        public bool IsDataReady { get; }
        public bool IsUpdateReady { get; }
        public bool IsIconReady { get; }

        // ── License ──
        public LicenseSyncState LicenseCheck { get; }
        public UserProfile User { get; }

        // ── Data Sync ──
        public DataSyncState DataSync { get; }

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

        // ── Extra ──
        public IReadOnlyDictionary<string, string> Extra { get; }

        // ── Computed Properties ──
        public bool IsBusy => SystemBootState == BootStatus.Initializing || Connectivity == ConnectivityStatus.Checking || IsRecoveringNetwork;
        public bool IsUpdateBusy => IsBusy || UpdateState == UpdateStatus.Checking || UpdateState == UpdateStatus.Installing;
        public bool IsLicenseBusy => IsBusy || LicenseCheck.Status == LicenseSyncStatus.Running;
        public bool IsOnline => Connectivity == ConnectivityStatus.Online;
        public bool IsLicenseActive => User != null && User.IsActiveNow;
        public bool IsIconBusy => IsBusy || IconState == IconSyncStatus.Checking || IconState == IconSyncStatus.Syncing;

        /// <summary>هل يجب تعطيل كل الواجهة بسبب تحديث إجباري؟</summary>
        public bool IsBlockedByRequiredUpdate => UpdateState == UpdateStatus.UpdateAvailable && IsUpdateRequired;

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
            && UpdateState != UpdateStatus.Installing;

        /// <summary>
        /// يُبنى فقط من MutableState — لا يوجد constructor عام بـ 22 معامل.
        /// </summary>
        internal AddinSnapshot(MutableState s)
        {
            Origin = s.Origin;
            Connectivity = s.Connectivity;
            SystemBootState = s.SystemBootState;
            IsSilentPatchReady = s.IsSilentPatchReady;
            IsRecoveringNetwork = s.IsRecoveringNetwork;
            IsLicenseReady = s.IsLicenseReady;
            IsDataReady = s.IsDataReady;
            IsUpdateReady = s.IsUpdateReady;
            IsIconReady = s.IsIconReady;

            LicenseCheck = s.LicenseCheck;
            User = s.User;
            DataSync = s.DataSync;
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
    // 4. واجهة التحكم بالحالة (IAddinState Interface)
    // ==============================================================================

    public interface IAddinState
    {
        AddinSnapshot Snapshot { get; }
        event Action<AddinSnapshot> Changed;

        void SetOrigin(AddinOrigin origin);
        void SetSilentPatchReady(bool ready);
        void SetConnectivity(ConnectivityStatus status, string error = null);

        void SetNetworkRecovery(bool active);
        void SetLaneReady(BootLane lane);
        void SetLicense(LicenseSyncStatus status, UserProfile user = null, string error = null);
        void SetDataSync(DataSyncStatus status, string error = null, SyncReport report = null);
        void SetExtra(string key, string value);
        IDisposable BeginUserAction();
        void SetBootStatus(BootStatus status);
        void SetUpdateStatus(UpdateStatus status);
        void SetUpdateResult(string version, string url, string notes, bool isRequired, string sha256);
        void SetUpdateError(string error);
        void SetIconSyncStatus(IconSyncStatus status);
        void SetIconSyncProgress(int total, int downloaded);
        void SetIconVersion(string version);
        void SetIconStats(int found, int missing, int orphan);
    }

    // ==============================================================================
    // 5. محرك إدارة الحالة (AddinStateService Implementation)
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

            // التقاط سياق UI عند الإنشاء — AddinStateService يُنشأ على UI Thread
            // عبر DI Container في AddinServices.Initialize (الذي يُستدعى من ThisAddIn_Startup).
            _uiContext = SynchronizationContext.Current;
        }

        // ─── نمط التحديث المركزي: عدّل خاصية واحدة فقط ───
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
        public void SetSilentPatchReady(bool ready)
            => Update(s => s.IsSilentPatchReady = ready);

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

        public void SetDataSync(DataSyncStatus status, string error = null, SyncReport report = null)
            => Update(s => s.DataSync = new DataSyncState(status, error, report));

        // ── Update ────────────────────────────────────────────────

        public void SetUpdateStatus(UpdateStatus status)
            => Update(s =>
            {
                s.UpdateState = status;
                // Stamp "last checked" ONLY on outcomes that reflect a real verification (U-2): a
                // successful up-to-date result, a found update, or a ready-to-restart install. Idle
                // (unreachable / unresolved / reset) and Error must NOT claim a fresh check time.
                if (status == UpdateStatus.UpToDate || status == UpdateStatus.RestartRequired || status == UpdateStatus.UpdateAvailable)
                    s.LastUpdateCheck = DateTime.Now;
                s.UpdateError = null;
            });

        public void SetUpdateResult(string version, string url, string notes, bool isRequired, string sha256)
            => Update(s =>
            {
                s.UpdateState = UpdateStatus.UpdateAvailable;
                s.NewVersion = version;
                s.DownloadUrl = url;
                s.UpdateNotes = notes;
                s.IsUpdateRequired = isRequired;
                s.UpdateSha256 = sha256;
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

        // ── Extra ─────────────────────────────────────────────────

        public void SetExtra(string key, string value)
            => Update(s => s.Extra[key] = value ?? string.Empty);

        // ── User Action Scope ─────────────────────────────────────

        public IDisposable BeginUserAction()
        {
            SetOrigin(AddinOrigin.UserAction);
            return new ActionScope(() => SetOrigin(AddinOrigin.Background));
        }

        // ── Notification ──────────────────────────────────────────

        /// <summary>
        /// إرسال إشعار التغيير للمشتركين.
        /// يستخدم SynchronizationContext.Post لضمان تنفيذ المشتركين على UI Thread
        /// بغض النظر عن أي thread استدعى Update().
        /// Post (async) بدل Send (sync) لمنع deadlock مع الـ lock.
        /// </summary>
        private void Notify(AddinSnapshot snap)
        {
            var handler = Changed;
            if (handler == null) return;

            if (_uiContext != null)
            {
                // إرسال للـ UI Thread — آمن لتحديث Controls و Ribbon و StatusBar
                _uiContext.Post(_ =>
                {
                    try { handler.Invoke(snap); }
                    catch (Exception ex) { _logger?.LogError("UI Notify Failure", ex, "State"); }
                }, null);
            }
            else
            {
                // Fallback — لا يوجد UI context (unit tests أو إنشاء مبكر جداً)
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