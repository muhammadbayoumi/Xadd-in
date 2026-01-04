using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Infrastructure.Logging;

namespace mbiXaddin.Core
{
    // ==============================================================================
    // 1. الموديلات (Models)
    // ==============================================================================
    public enum AddinOrigin { Background, UserAction }
    public enum ConnectivityStatus { Unknown, Checking, Online, Offline }
    public enum SyncStatus { Idle, Running, Succeeded, Failed }

    // حالة الإقلاع/النظام الأساسي
    public enum BootStatus { Initializing, Ready }

    public enum UpdateStatus
    {
        Idle,
        Checking,
        UpdateAvailable,
        Installing,
        Error,
        RestartRequired
    }

    public sealed class LicenseCheckState
    {
        public DateTime UtcTime { get; }
        public bool Success { get; }
        public string Error { get; }
        public int? HttpStatusCode { get; }
        public LicenseCheckState(DateTime time, bool success, string error, int? code)
        { UtcTime = time; Success = success; Error = error; HttpStatusCode = code; }

        public static LicenseCheckState NotChecked => new LicenseCheckState(DateTime.MinValue, false, "Pending", null);
        public static LicenseCheckState Ok(int? code = 200) => new LicenseCheckState(DateTime.UtcNow, true, null, code);
        public static LicenseCheckState Fail(string error, int? code = null) => new LicenseCheckState(DateTime.UtcNow, false, error, code);
    }

    public sealed class DataSyncState
    {
        public SyncStatus Status { get; }
        public string Error { get; }
        public DataSyncState(SyncStatus status, string error = null) { Status = status; Error = error; }
    }

    // ==============================================================================
    // 2. لقطة الحالة (AddinSnapshot)
    // ==============================================================================
    public sealed class AddinSnapshot
    {
        public AddinOrigin Origin { get; }
        public ConnectivityStatus Connectivity { get; }
        public LicenseCheckState LicenseCheck { get; }
        public UserProfile User { get; }
        public DataSyncState DataSync { get; }
        public IReadOnlyDictionary<string, string> Extra { get; }

        // التحديث والنظام
        public BootStatus SystemBootState { get; } // جديد
        public UpdateStatus UpdateState { get; }
        public string NewVersion { get; }
        public string DownloadUrl { get; }
        public string UpdateNotes { get; }
        public string UpdateError { get; }
        public DateTime LastUpdateCheck { get; }

        // --- منطق التعطيل الذكي (The Intelligence Layer) ---

        /// <summary> الحالة العامة: تعطل كل شيء (أثناء الإقلاع أو فحص الشبكة) </summary>
        public bool IsBusy => SystemBootState == BootStatus.Initializing || Connectivity == ConnectivityStatus.Checking;

        /// <summary> تعطيل زر التحديث: إذا كان النظام يقلع OR التحديث يفحص OR التحديث يثبت </summary>
        public bool IsUpdateBusy => IsBusy || UpdateState == UpdateStatus.Checking || UpdateState == UpdateStatus.Installing;

        /// <summary> تعطيل زر الرخصة: إذا كان النظام يقلع OR الرخصة لم تفحص بعد OR المزامنة تعمل </summary>
        public bool IsLicenseBusy => IsBusy || LicenseCheck.UtcTime == DateTime.MinValue || DataSync.Status == SyncStatus.Running;

        public bool IsOnline => Connectivity == ConnectivityStatus.Online;
        public bool IsLicenseActive => User != null && User.IsActiveNow;

        public AddinSnapshot(
            AddinOrigin origin,
            ConnectivityStatus conn,
            LicenseCheckState lic,
            UserProfile user,
            DataSyncState sync,
            IReadOnlyDictionary<string, string> extra,
            UpdateStatus updateState,
            string newVersion,
            string downloadUrl,
            string updateNotes,
            string updateError,
            DateTime lastUpdateCheck,
            BootStatus bootState // جديد
        )
        {
            Origin = origin; Connectivity = conn; LicenseCheck = lic; User = user; DataSync = sync; Extra = extra;
            UpdateState = updateState; NewVersion = newVersion; DownloadUrl = downloadUrl;
            UpdateNotes = updateNotes; UpdateError = updateError; LastUpdateCheck = lastUpdateCheck;
            SystemBootState = bootState;
        }

        public string GetStatusDescription()
        {
            if (SystemBootState == BootStatus.Initializing) return "System: Starting services...";
            if (UpdateState == UpdateStatus.Installing) return "Wait: Installing Update...";
            if (UpdateState == UpdateStatus.Checking) return "Wait: Checking for Updates...";
            if (DataSync.Status == SyncStatus.Running) return "Wait: Synchronizing...";
            if (Connectivity == ConnectivityStatus.Offline) return "Offline: Check Internet.";
            return "Ready";
        }
    }

    // ==============================================================================
    // 3. الواجهة (Interface)
    // ==============================================================================
    public interface IAddinState
    {
        AddinSnapshot Snapshot { get; }
        event Action<AddinSnapshot> Changed;

        void SetOrigin(AddinOrigin origin);
        void SetConnectivity(ConnectivityStatus status, string error = null);
        void SetLicense(UserProfile user, LicenseCheckState check);
        void SetSync(SyncStatus status, string error = null);
        void SetExtra(string key, string value);
        IDisposable BeginUserAction();

        // دوال التحكم الجديدة
        void SetBootStatus(BootStatus status); // للتحكم في قفل الأزرار عند الإقلاع
        void SetUpdateStatus(UpdateStatus status);
        void SetUpdateResult(string version, string url, string notes);
        void SetUpdateError(string error);
    }

    // ==============================================================================
    // 4. محرك الحالة (State Engine)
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
            // نبدأ دائماً بوضع Initializing لقفل كافة الأزرار
            _current = new AddinSnapshot(
                AddinOrigin.Background, ConnectivityStatus.Unknown, LicenseCheckState.NotChecked,
                new UserProfile(), new DataSyncState(SyncStatus.Idle),
                new ReadOnlyDictionary<string, string>(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)),
                UpdateStatus.Idle, "", "", "", "", DateTime.MinValue,
                BootStatus.Initializing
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

        public void SetBootStatus(BootStatus st) => InternalUpdate(s => new AddinSnapshot(s.Origin, s.Connectivity, s.LicenseCheck, s.User, s.DataSync, s.Extra, s.UpdateState, s.NewVersion, s.DownloadUrl, s.UpdateNotes, s.UpdateError, s.LastUpdateCheck, st));

        public void SetOrigin(AddinOrigin o) => InternalUpdate(s => new AddinSnapshot(o, s.Connectivity, s.LicenseCheck, s.User, s.DataSync, s.Extra, s.UpdateState, s.NewVersion, s.DownloadUrl, s.UpdateNotes, s.UpdateError, s.LastUpdateCheck, s.SystemBootState));
        public void SetConnectivity(ConnectivityStatus st, string err = null) => InternalUpdate(s => new AddinSnapshot(s.Origin, st, s.LicenseCheck, s.User, s.DataSync, s.Extra, s.UpdateState, s.NewVersion, s.DownloadUrl, s.UpdateNotes, s.UpdateError, s.LastUpdateCheck, s.SystemBootState));
        public void SetLicense(UserProfile u, LicenseCheckState c) => InternalUpdate(s => new AddinSnapshot(s.Origin, s.Connectivity, c, u?.Clone(), s.DataSync, s.Extra, s.UpdateState, s.NewVersion, s.DownloadUrl, s.UpdateNotes, s.UpdateError, s.LastUpdateCheck, s.SystemBootState));
        public void SetSync(SyncStatus st, string err = null) => InternalUpdate(s => new AddinSnapshot(s.Origin, s.Connectivity, s.LicenseCheck, s.User, new DataSyncState(st, err), s.Extra, s.UpdateState, s.NewVersion, s.DownloadUrl, s.UpdateNotes, s.UpdateError, s.LastUpdateCheck, s.SystemBootState));

        public void SetUpdateStatus(UpdateStatus st) => InternalUpdate(s => {
            DateTime checkTime = (st == UpdateStatus.Idle || st == UpdateStatus.RestartRequired || st == UpdateStatus.UpdateAvailable) ? DateTime.Now : s.LastUpdateCheck;
            return new AddinSnapshot(s.Origin, s.Connectivity, s.LicenseCheck, s.User, s.DataSync, s.Extra, st, s.NewVersion, s.DownloadUrl, s.UpdateNotes, null, checkTime, s.SystemBootState);
        });

        public void SetUpdateResult(string ver, string url, string notes) => InternalUpdate(s => new AddinSnapshot(s.Origin, s.Connectivity, s.LicenseCheck, s.User, s.DataSync, s.Extra, UpdateStatus.UpdateAvailable, ver, url, notes, null, DateTime.Now, s.SystemBootState));
        public void SetUpdateError(string err) => InternalUpdate(s => new AddinSnapshot(s.Origin, s.Connectivity, s.LicenseCheck, s.User, s.DataSync, s.Extra, UpdateStatus.Error, s.NewVersion, s.DownloadUrl, s.UpdateNotes, err, DateTime.Now, s.SystemBootState));

        public void SetExtra(string k, string v) => InternalUpdate(s => {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in s.Extra) d[kv.Key] = kv.Value;
            d[k] = v ?? "";
            return new AddinSnapshot(s.Origin, s.Connectivity, s.LicenseCheck, s.User, s.DataSync, new ReadOnlyDictionary<string, string>(d), s.UpdateState, s.NewVersion, s.DownloadUrl, s.UpdateNotes, s.UpdateError, s.LastUpdateCheck, s.SystemBootState);
        });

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
                try { handler.Invoke(snap); } catch (Exception ex) { _logger?.LogError("UI Notify Error", ex); }
            }
            else
            {
                ThreadPool.QueueUserWorkItem(_ => { try { handler.Invoke(snap); } catch (Exception ex) { _logger?.LogError("BG Notify Error", ex); } });
            }
        }

        public void Dispose() => Changed = null;

        private class ActionScope : IDisposable
        {
            private readonly Action _act; private int _d;
            public ActionScope(Action a) => _act = a;
            public void Dispose() { if (Interlocked.Exchange(ref _d, 1) == 0) _act?.Invoke(); }
        }
    }
}