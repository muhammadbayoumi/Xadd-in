using mbiXaddin.Core.Licensing;
using mbiXaddin.Infrastructure.Logging;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;

namespace mbiXaddin.Core
{
    // ==============================================================================
    // 1. الموديلات الأساسية (Models)
    // ==============================================================================

    public enum AddinOrigin { Background, UserAction }
    public enum ConnectivityStatus { Unknown, Checking, Online, Offline }
    public enum DataSyncStatus { Idle, Running, Succeeded, Failed }
    public enum LicenseSyncStatus { Idle, Running, Succeeded, Failed }
    public enum BootStatus { Initializing, Ready }
    public enum UpdateStatus { Idle, Checking, UpdateAvailable, Installing, Error, RestartRequired }
    public enum IconSyncStatus { Idle, Checking, Syncing, Succeeded, Error, UpToDate }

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
        public DataSyncState(DataSyncStatus status, string error = null)
        {
            Status = status;
            Error = error;
        }
    }

    // ==============================================================================
    // 2. لقطة الحالة الشاملة (AddinSnapshot)
    // ==============================================================================

    public sealed class AddinSnapshot
    {
        public AddinOrigin Origin { get; }
        public ConnectivityStatus Connectivity { get; }
        public LicenseSyncState LicenseCheck { get; }
        public UserProfile User { get; }
        public DataSyncState DataSync { get; }
        public IReadOnlyDictionary<string, string> Extra { get; }
        public BootStatus SystemBootState { get; }
        public UpdateStatus UpdateState { get; }
        public string NewVersion { get; }
        public string DownloadUrl { get; }
        public string UpdateNotes { get; }
        public string UpdateError { get; }
        public DateTime LastUpdateCheck { get; }
        public bool IsUpdateRequired { get; }
        public string UpdateSha256 { get; }
        public IconSyncStatus IconState { get; }
        public int IconsTotal { get; }
        public int IconsDownloaded { get; }
        public string IconVersion { get; }
        public int IconsFound { get; }
        public int IconsMissing { get; }
        public int IconsOrphan { get; }

        public bool IsBusy => SystemBootState == BootStatus.Initializing || Connectivity == ConnectivityStatus.Checking;
        public bool IsUpdateBusy => IsBusy || UpdateState == UpdateStatus.Checking || UpdateState == UpdateStatus.Installing;
        public bool IsLicenseBusy => IsBusy || LicenseCheck.Status == LicenseSyncStatus.Running;
        public bool IsOnline => Connectivity == ConnectivityStatus.Online;
        public bool IsLicenseActive => User != null && User.IsActiveNow;
        public bool IsIconBusy => IconState == IconSyncStatus.Checking || IconState == IconSyncStatus.Syncing;

        public AddinSnapshot(
            AddinOrigin origin, ConnectivityStatus conn, LicenseSyncState lic, UserProfile user,
            DataSyncState sync, IReadOnlyDictionary<string, string> extra, UpdateStatus updateState,
            string newVersion, string downloadUrl, string updateNotes, string updateError,
            DateTime lastUpdateCheck, BootStatus bootState, bool isUpdateRequired, string updateSha256,
            IconSyncStatus iconState, int iconsTotal, int iconsDownloaded, string iconVersion,
            int iconsFound, int iconsMissing, int iconsOrphan)
        {
            Origin = origin; Connectivity = conn; LicenseCheck = lic; User = user;
            DataSync = sync; Extra = extra; UpdateState = updateState;
            NewVersion = newVersion; DownloadUrl = downloadUrl; UpdateNotes = updateNotes;
            UpdateError = updateError; LastUpdateCheck = lastUpdateCheck;
            SystemBootState = bootState; IsUpdateRequired = isUpdateRequired;
            UpdateSha256 = updateSha256; IconState = iconState;
            IconsTotal = iconsTotal; IconsDownloaded = iconsDownloaded;
            IconVersion = iconVersion; IconsFound = iconsFound;
            IconsMissing = iconsMissing; IconsOrphan = iconsOrphan;
        }

        public string GetStatusDescription()
        {
            if (SystemBootState == BootStatus.Initializing) return "System: Starting services...";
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
    // 3. واجهة التحكم بالحالة (IAddinState Interface)
    // ==============================================================================

    public interface IAddinState
    {
        AddinSnapshot Snapshot { get; }
        event Action<AddinSnapshot> Changed;

        void SetOrigin(AddinOrigin origin);
        void SetConnectivity(ConnectivityStatus status, string error = null);
        void SetLicense(LicenseSyncStatus status, UserProfile user = null, string error = null);
        void SetDataSync(DataSyncStatus status, string error = null);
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
    // 4. محرك إدارة الحالة (AddinStateService Implementation)
    // ==============================================================================

    public sealed class AddinStateService : IAddinState, IDisposable
    {
        private readonly ILoggerService _logger;
        private AddinSnapshot _current;
        public event Action<AddinSnapshot> Changed;

        public AddinSnapshot Snapshot => Volatile.Read(ref _current);

        public AddinStateService(ILoggerService logger)
        {
            _logger = logger;
            _current = new AddinSnapshot(
                AddinOrigin.Background, ConnectivityStatus.Unknown, LicenseSyncState.NotChecked,
                new UserProfile(), new DataSyncState(DataSyncStatus.Idle),
                new ReadOnlyDictionary<string, string>(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)),
                UpdateStatus.Idle, string.Empty, string.Empty, string.Empty, string.Empty,
                DateTime.MinValue, BootStatus.Initializing, false, string.Empty,
                IconSyncStatus.Idle, 0, 0, "0.0", 0, 0, 0
            );
        }

        private void InternalUpdate(Func<AddinSnapshot, AddinSnapshot> mutator)
        {
            AddinSnapshot oldSnap, newSnap;
            do
            {
                oldSnap = _current;
                newSnap = mutator(oldSnap);
                if (ReferenceEquals(oldSnap, newSnap)) return;
            } while (Interlocked.CompareExchange(ref _current, newSnap, oldSnap) != oldSnap);

            Notify(newSnap);
        }

        public void SetBootStatus(BootStatus status)
            => InternalUpdate(s => new AddinSnapshot(s.Origin, s.Connectivity, s.LicenseCheck, s.User, s.DataSync, s.Extra, s.UpdateState, s.NewVersion, s.DownloadUrl, s.UpdateNotes, s.UpdateError, s.LastUpdateCheck, status, s.IsUpdateRequired, s.UpdateSha256, s.IconState, s.IconsTotal, s.IconsDownloaded, s.IconVersion, s.IconsFound, s.IconsMissing, s.IconsOrphan));

        public void SetOrigin(AddinOrigin origin)
            => InternalUpdate(s => new AddinSnapshot(origin, s.Connectivity, s.LicenseCheck, s.User, s.DataSync, s.Extra, s.UpdateState, s.NewVersion, s.DownloadUrl, s.UpdateNotes, s.UpdateError, s.LastUpdateCheck, s.SystemBootState, s.IsUpdateRequired, s.UpdateSha256, s.IconState, s.IconsTotal, s.IconsDownloaded, s.IconVersion, s.IconsFound, s.IconsMissing, s.IconsOrphan));

        public void SetConnectivity(ConnectivityStatus status, string error = null)
            => InternalUpdate(s => new AddinSnapshot(s.Origin, status, s.LicenseCheck, s.User, s.DataSync, s.Extra, s.UpdateState, s.NewVersion, s.DownloadUrl, s.UpdateNotes, s.UpdateError, s.LastUpdateCheck, s.SystemBootState, s.IsUpdateRequired, s.UpdateSha256, s.IconState, s.IconsTotal, s.IconsDownloaded, s.IconVersion, s.IconsFound, s.IconsMissing, s.IconsOrphan));

        public void SetLicense(LicenseSyncStatus status, UserProfile user = null, string error = null)
            => InternalUpdate(s => {
                var newCheck = new LicenseSyncState(
                    (status == LicenseSyncStatus.Running) ? s.LicenseCheck.UtcTime : DateTime.UtcNow,
                    status == LicenseSyncStatus.Succeeded,
                    error ?? (status == LicenseSyncStatus.Running ? null : s.LicenseCheck.Error),
                    s.LicenseCheck.HttpStatusCode,
                    status
                );
                var targetUser = user?.Clone() ?? s.User;
                return new AddinSnapshot(s.Origin, s.Connectivity, newCheck, targetUser, s.DataSync, s.Extra, s.UpdateState, s.NewVersion, s.DownloadUrl, s.UpdateNotes, s.UpdateError, s.LastUpdateCheck, s.SystemBootState, s.IsUpdateRequired, s.UpdateSha256, s.IconState, s.IconsTotal, s.IconsDownloaded, s.IconVersion, s.IconsFound, s.IconsMissing, s.IconsOrphan);
            });

        public void SetDataSync(DataSyncStatus status, string error = null)
            => InternalUpdate(s => new AddinSnapshot(s.Origin, s.Connectivity, s.LicenseCheck, s.User, new DataSyncState(status, error), s.Extra, s.UpdateState, s.NewVersion, s.DownloadUrl, s.UpdateNotes, s.UpdateError, s.LastUpdateCheck, s.SystemBootState, s.IsUpdateRequired, s.UpdateSha256, s.IconState, s.IconsTotal, s.IconsDownloaded, s.IconVersion, s.IconsFound, s.IconsMissing, s.IconsOrphan));

        public void SetUpdateStatus(UpdateStatus status)
            => InternalUpdate(s => {
                DateTime checkTime = (status == UpdateStatus.Idle || status == UpdateStatus.RestartRequired || status == UpdateStatus.UpdateAvailable) ? DateTime.Now : s.LastUpdateCheck;
                return new AddinSnapshot(s.Origin, s.Connectivity, s.LicenseCheck, s.User, s.DataSync, s.Extra, status, s.NewVersion, s.DownloadUrl, s.UpdateNotes, null, checkTime, s.SystemBootState, s.IsUpdateRequired, s.UpdateSha256, s.IconState, s.IconsTotal, s.IconsDownloaded, s.IconVersion, s.IconsFound, s.IconsMissing, s.IconsOrphan);
            });

        public void SetUpdateResult(string version, string url, string notes, bool isRequired, string sha256)
            => InternalUpdate(s => new AddinSnapshot(s.Origin, s.Connectivity, s.LicenseCheck, s.User, s.DataSync, s.Extra, UpdateStatus.UpdateAvailable, version, url, notes, null, DateTime.Now, s.SystemBootState, isRequired, sha256, s.IconState, s.IconsTotal, s.IconsDownloaded, s.IconVersion, s.IconsFound, s.IconsMissing, s.IconsOrphan));

        public void SetUpdateError(string error)
            => InternalUpdate(s => new AddinSnapshot(s.Origin, s.Connectivity, s.LicenseCheck, s.User, s.DataSync, s.Extra, UpdateStatus.Error, s.NewVersion, s.DownloadUrl, s.UpdateNotes, error, DateTime.Now, s.SystemBootState, s.IsUpdateRequired, s.UpdateSha256, s.IconState, s.IconsTotal, s.IconsDownloaded, s.IconVersion, s.IconsFound, s.IconsMissing, s.IconsOrphan));

        public void SetExtra(string key, string value) => InternalUpdate(s => {
            // الطريقة الصحيحة لنسخ القاموس وتجنب تعارض الأنواع
            var dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in s.Extra)
            {
                dictionary[kv.Key] = kv.Value;
            }

            dictionary[key] = value ?? string.Empty;

            // تأكد من تمرير كافة المعاملات الـ 22 بالترتيب الصحيح
            return new AddinSnapshot(
                s.Origin,             // 1
                s.Connectivity,       // 2
                s.LicenseCheck,       // 3
                s.User,               // 4
                s.DataSync,           // 5
                new ReadOnlyDictionary<string, string>(dictionary), // 6 (القاموس الجديد)
                s.UpdateState,        // 7
                s.NewVersion,         // 8
                s.DownloadUrl,        // 9
                s.UpdateNotes,        // 10
                s.UpdateError,        // 11
                s.LastUpdateCheck,    // 12
                s.SystemBootState,    // 13
                s.IsUpdateRequired,   // 14
                s.UpdateSha256,       // 15
                s.IconState,          // 16
                s.IconsTotal,         // 17
                s.IconsDownloaded,    // 18
                s.IconVersion,        // 19
                s.IconsFound,         // 20
                s.IconsMissing,       // 21
                s.IconsOrphan         // 22
            );
        });

        public void SetIconSyncStatus(IconSyncStatus st)
            => InternalUpdate(s => new AddinSnapshot(s.Origin, s.Connectivity, s.LicenseCheck, s.User, s.DataSync, s.Extra, s.UpdateState, s.NewVersion, s.DownloadUrl, s.UpdateNotes, s.UpdateError, s.LastUpdateCheck, s.SystemBootState, s.IsUpdateRequired, s.UpdateSha256, st, s.IconsTotal, s.IconsDownloaded, s.IconVersion, s.IconsFound, s.IconsMissing, s.IconsOrphan));

        public void SetIconSyncProgress(int total, int downloaded)
            => InternalUpdate(s => new AddinSnapshot(s.Origin, s.Connectivity, s.LicenseCheck, s.User, s.DataSync, s.Extra, s.UpdateState, s.NewVersion, s.DownloadUrl, s.UpdateNotes, s.UpdateError, s.LastUpdateCheck, s.SystemBootState, s.IsUpdateRequired, s.UpdateSha256, s.IconState, total, downloaded, s.IconVersion, s.IconsFound, s.IconsMissing, s.IconsOrphan));

        public void SetIconVersion(string ver)
            => InternalUpdate(s => new AddinSnapshot(s.Origin, s.Connectivity, s.LicenseCheck, s.User, s.DataSync, s.Extra, s.UpdateState, s.NewVersion, s.DownloadUrl, s.UpdateNotes, s.UpdateError, s.LastUpdateCheck, s.SystemBootState, s.IsUpdateRequired, s.UpdateSha256, s.IconState, s.IconsTotal, s.IconsDownloaded, ver, s.IconsFound, s.IconsMissing, s.IconsOrphan));

        public void SetIconStats(int found, int missing, int orphan)
            => InternalUpdate(s => new AddinSnapshot(s.Origin, s.Connectivity, s.LicenseCheck, s.User, s.DataSync, s.Extra, s.UpdateState, s.NewVersion, s.DownloadUrl, s.UpdateNotes, s.UpdateError, s.LastUpdateCheck, s.SystemBootState, s.IsUpdateRequired, s.UpdateSha256, s.IconState, s.IconsTotal, s.IconsDownloaded, s.IconVersion, found, missing, orphan));

        public IDisposable BeginUserAction()
        {
            SetOrigin(AddinOrigin.UserAction);
            return new ActionScope(() => SetOrigin(AddinOrigin.Background));
        }

        private void Notify(AddinSnapshot snap)
        {
            var handler = Changed;
            if (handler == null) return;
            if (SynchronizationContext.Current is System.Windows.Forms.WindowsFormsSynchronizationContext)
            {
                try { handler.Invoke(snap); }
                catch (Exception ex) { _logger?.LogError("UI Notify Failure", ex); }
            }
            else
            {
                ThreadPool.QueueUserWorkItem(_ => {
                    try { handler.Invoke(snap); }
                    catch (Exception ex) { _logger?.LogError("Background Notify Failure", ex); }
                });
            }
        }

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