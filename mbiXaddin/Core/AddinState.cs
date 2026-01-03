using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Infrastructure.Logging;

namespace mbiXaddin.Core
{
    // ==============================================================================
    // 1. الموديلات (Models) - ثابتة كما هي
    // ==============================================================================
    public enum AddinOrigin { Background, UserAction }
    public enum ConnectivityStatus { Unknown, Checking, Online, Offline }
    public enum SyncStatus { Idle, Running, Succeeded, Failed }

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


        public bool UpdateAvailable { get; }
        public string NewVersion { get; }
        public string DownloadUrl { get; }
        public string UpdateStatusText { get; } // نص لعرضه على الزر (مثل: "Install Now")

        public bool IsBusy =>
            Connectivity == ConnectivityStatus.Checking ||
            LicenseCheck.UtcTime == DateTime.MinValue ||
            DataSync.Status == SyncStatus.Running;

        public bool IsOnline => Connectivity == ConnectivityStatus.Online;
        public bool IsLicenseActive => User != null && User.IsActiveNow;


        public AddinSnapshot(AddinOrigin origin, ConnectivityStatus conn, LicenseCheckState lic, UserProfile user, DataSyncState sync, IReadOnlyDictionary<string, string> extra)
        {
            Origin = origin; Connectivity = conn; LicenseCheck = lic; User = user; DataSync = sync; Extra = extra;
        }

        public string GetStatusDescription()
        {
            if (DataSync.Status == SyncStatus.Running) return "Wait: Synchronizing Data...";
            if (Connectivity == ConnectivityStatus.Offline) return "Offline: Please check internet.";
            if (LicenseCheck.UtcTime != DateTime.MinValue)
            {
                if (User?.Status == LicenseStatus.Expired) return "License: Subscription expired.";
                if (!IsLicenseActive) return "License: Activation required.";
            }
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
    }

    // ==============================================================================
    // 4. محرك الحالة المطور (State Engine)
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
                AddinOrigin.Background,
                ConnectivityStatus.Unknown,
                LicenseCheckState.NotChecked,
                new UserProfile(),
                new DataSyncState(SyncStatus.Idle),
                new ReadOnlyDictionary<string, string>(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase))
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

        public void SetOrigin(AddinOrigin o) => InternalUpdate(s => new AddinSnapshot(o, s.Connectivity, s.LicenseCheck, s.User, s.DataSync, s.Extra));
        public void SetConnectivity(ConnectivityStatus st, string err = null) => InternalUpdate(s => new AddinSnapshot(s.Origin, st, s.LicenseCheck, s.User, s.DataSync, s.Extra));
        public void SetLicense(UserProfile u, LicenseCheckState c) => InternalUpdate(s => new AddinSnapshot(s.Origin, s.Connectivity, c, u?.Clone(), s.DataSync, s.Extra));
        public void SetSync(SyncStatus st, string err = null) => InternalUpdate(s => new AddinSnapshot(s.Origin, s.Connectivity, s.LicenseCheck, s.User, new DataSyncState(st, err), s.Extra));

        public void SetExtra(string k, string v) => InternalUpdate(s => {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in s.Extra) d[kv.Key] = kv.Value;
            d[k] = v ?? "";
            return new AddinSnapshot(s.Origin, s.Connectivity, s.LicenseCheck, s.User, s.DataSync, new ReadOnlyDictionary<string, string>(d));
        });

        public IDisposable BeginUserAction()
        {
            SetOrigin(AddinOrigin.UserAction);
            return new ActionScope(() => SetOrigin(AddinOrigin.Background));
        }

        /// <summary>
        /// التعديل الجوهري: إخطار المشتركين بذكاء.
        /// إذا كان التحديث قادماً من خيط الـ UI، يتم تنفيذه فوراً لضمان تزامن شريط الحالة والـ Ribbon.
        /// </summary>
        private void Notify(AddinSnapshot snap)
        {
            var handler = Changed;
            if (handler == null) return;

            // التحقق: هل نحن الآن على خيط إكسل الرئيسي؟
            if (SynchronizationContext.Current is System.Windows.Forms.WindowsFormsSynchronizationContext)
            {
                // إرسال الإشعار فوراً وبشكل متزامن (Synchronous)
                try { handler.Invoke(snap); }
                catch (Exception ex) { _logger?.LogError("UI Thread State Update Error", ex); }
            }
            else
            {
                // إذا كنا في خيط خلفي (مثل فحص الشبكة التلقائي)، نستخدم الـ ThreadPool
                ThreadPool.QueueUserWorkItem(_ => {
                    try { handler.Invoke(snap); }
                    catch (Exception ex) { _logger?.LogError("Background State Update Error", ex); }
                });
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