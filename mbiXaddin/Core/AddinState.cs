/* ========================================================================================================
 * FILE: AddinState.cs (Core.State)
 * --------------------------------------------------------------------------------------------------------
 * RESPONSIBILITY: 
 *   - The Single Source of Truth for the entire Add-in.
 *   - Fully harmonious interface supporting both 'Current' and 'Snapshot' naming.
 *   - Thread-Safe with Aliases for 'Set' and 'Update' conventions.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Infrastructure.Logging;

namespace mbiXaddin.Core
{
    // ==============================================================================
    // SECTION 1: MODELS
    // ==============================================================================
    public enum AddinOrigin { Background, UserAction }
    public enum ConnectivityStatus { Unknown, Checking, Online, Offline }
    public enum SyncStatus { Idle, Running, Succeeded, Failed }

    public sealed class ConnectivityState
    {
        public ConnectivityStatus Status { get; }
        public string Error { get; }
        public ConnectivityState(ConnectivityStatus status, string error = null) { Status = status; Error = error; }
        public static ConnectivityState Default => new ConnectivityState(ConnectivityStatus.Unknown);
    }

    public sealed class LicenseCheckState
    {
        public DateTime UtcTime { get; }
        public bool Success { get; }
        public string Error { get; }
        public int? HttpStatusCode { get; }
        public LicenseCheckState(DateTime time, bool success, string error, int? code) { UtcTime = time; Success = success; Error = error; HttpStatusCode = code; }
        public static LicenseCheckState NotChecked => new LicenseCheckState(DateTime.MinValue, false, "Not checked yet", null);
        public static LicenseCheckState Ok(int? code = 200) => new LicenseCheckState(DateTime.UtcNow, true, null, code);
        public static LicenseCheckState Fail(string error, int? code = null) => new LicenseCheckState(DateTime.UtcNow, false, error, code);
    }

    public sealed class LicenseState
    {
        public UserProfile User { get; }
        public LicenseCheckState LastCheck { get; }
        public LicenseState(UserProfile user, LicenseCheckState check) { User = user ?? new UserProfile(); LastCheck = check ?? LicenseCheckState.NotChecked; }
        public static LicenseState Default => new LicenseState(new UserProfile(), LicenseCheckState.NotChecked);
        public LicenseState WithCheck(LicenseCheckState check) => new LicenseState(this.User, check);
    }

    public sealed class SyncState
    {
        public SyncStatus Status { get; }
        public string Error { get; }
        public SyncState(SyncStatus status, string error = null) { Status = status; Error = error; }
        public static SyncState Default => new SyncState(SyncStatus.Idle);
    }

    public sealed class AddinSnapshot
    {
        public AddinOrigin Origin { get; }
        public ConnectivityState Connectivity { get; }
        public LicenseState License { get; }
        public SyncState Sync { get; }
        public IReadOnlyDictionary<string, string> Extra { get; }

        public bool IsBusy => Sync.Status == SyncStatus.Running || Connectivity.Status == ConnectivityStatus.Checking;
        public bool ShouldShowUI => Origin == AddinOrigin.UserAction;

        public AddinSnapshot(AddinOrigin origin, ConnectivityState conn, LicenseState lic, SyncState sync, IReadOnlyDictionary<string, string> extra)
        {
            Origin = origin; Connectivity = conn; License = lic; Sync = sync; Extra = extra;
        }

        public string GetStatusDescription()
        {
            if (Sync.Status == SyncStatus.Running) return "Wait: Synchronization in progress...";
            if (Connectivity.Status == ConnectivityStatus.Offline) return "Offline: Check your connection.";
            if (License.User.Status != LicenseStatus.Active) return "Subscription: Activation Required.";
            return "Ready";
        }
    }

    // ==============================================================================
    // SECTION 2: INTERFACE (Harmonized)
    // ==============================================================================
    public interface IAddinState
    {
        AddinSnapshot Snapshot { get; }
        AddinSnapshot Current { get; } // أضفنا هذا المسمى لحل خطأ StatusBarService

        event Action<AddinSnapshot> Changed;

        void SetOrigin(AddinOrigin origin);
        void SetConnectivity(ConnectivityStatus status, string error = null);
        void SetLicense(UserProfile user, LicenseCheckState check);
        void SetSync(SyncStatus status, string error = null);
        void SetExtra(string key, string value);

        void UpdateConnectivity(ConnectivityStatus status, string error = null);
        void UpdateLicense(UserProfile user, LicenseCheckState check);
        void UpdateSync(SyncStatus status, string error = null);

        IDisposable BeginUserAction();
    }

    // ==============================================================================
    // SECTION 3: STATIC ENGINE
    // ==============================================================================
    public static class AddinState
    {
        private static ILoggerService _logger;
        private static AddinSnapshot _current = new AddinSnapshot(AddinOrigin.Background, ConnectivityState.Default, LicenseState.Default, SyncState.Default,
            new ReadOnlyDictionary<string, string>(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)));

        public static event Action<AddinSnapshot> Changed;
        public static AddinSnapshot Current => Volatile.Read(ref _current);
        public static AddinSnapshot Snapshot => Current;
        public static AddinOrigin Origin => Current.Origin;
        public static ConnectivityState Connectivity => Current.Connectivity;
        public static LicenseState License => Current.License;
        public static SyncState Sync => Current.Sync;
        public static bool ShouldShowStatusBar => Current.ShouldShowUI;
        public static bool IsUserAction => Current.Origin == AddinOrigin.UserAction;

        public static void Initialize(ILoggerService logger) => _logger = logger;

        private static void Update(Func<AddinSnapshot, AddinSnapshot> mutator)
        {
            AddinSnapshot oldSnap, newSnap;
            do { oldSnap = _current; newSnap = mutator(oldSnap); if (ReferenceEquals(oldSnap, newSnap)) return; }
            while (Interlocked.CompareExchange(ref _current, newSnap, oldSnap) != oldSnap);
            try { Changed?.Invoke(newSnap); } catch { }
        }

        public static void SetOrigin(AddinOrigin o) => Update(s => new AddinSnapshot(o, s.Connectivity, s.License, s.Sync, s.Extra));
        public static void SetConnectivity(ConnectivityStatus status, string error = null) => Update(s => new AddinSnapshot(s.Origin, new ConnectivityState(status, error), s.License, s.Sync, s.Extra));
        public static void SetLicense(UserProfile u, LicenseCheckState c) => Update(s => new AddinSnapshot(s.Origin, s.Connectivity, new LicenseState(u, c), s.Sync, s.Extra));
        public static void SetSync(SyncStatus status, string error = null) => Update(s => new AddinSnapshot(s.Origin, s.Connectivity, s.License, new SyncState(status, error), s.Extra));
        public static void SetExtra(string k, string v) => Update(s => {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in s.Extra) d[kv.Key] = kv.Value;
            d[k] = v ?? "";
            return new AddinSnapshot(s.Origin, s.Connectivity, s.License, s.Sync, new ReadOnlyDictionary<string, string>(d));
        });

        public static void UpdateConnectivity(ConnectivityStatus s, string e = null) => SetConnectivity(s, e);
        public static void UpdateLicense(UserProfile u, LicenseCheckState c) => SetLicense(u, c);
        public static void UpdateSync(SyncStatus s, string e = null) => SetSync(s, e);

        public static IDisposable BeginUserAction() { SetOrigin(AddinOrigin.UserAction); return new ActionScope(() => SetOrigin(AddinOrigin.Background)); }

        private class ActionScope : IDisposable
        {
            private readonly Action _onDispose;
            public ActionScope(Action onDispose) => _onDispose = onDispose;
            public void Dispose() => _onDispose?.Invoke();
        }
    }

    // ==============================================================================
    // SECTION 4: DI WRAPPER
    // ==============================================================================
    public sealed class AddinStateService : IAddinState
    {
        public AddinSnapshot Snapshot => AddinState.Current;
        public AddinSnapshot Current => AddinState.Current; // حل خطأ StatusBarService

        public event Action<AddinSnapshot> Changed { add => AddinState.Changed += value; remove => AddinState.Changed -= value; }
        public void SetOrigin(AddinOrigin o) => AddinState.SetOrigin(o);
        public void SetConnectivity(ConnectivityStatus s, string e = null) => AddinState.SetConnectivity(s, e);
        public void SetLicense(UserProfile u, LicenseCheckState c) => AddinState.SetLicense(u, c);
        public void SetSync(SyncStatus s, string e = null) => AddinState.SetSync(s, e);
        public void SetExtra(string k, string v) => AddinState.SetExtra(k, v);

        public void UpdateConnectivity(ConnectivityStatus s, string e = null) => AddinState.UpdateConnectivity(s, e);
        public void UpdateLicense(UserProfile u, LicenseCheckState c) => AddinState.UpdateLicense(u, c);
        public void UpdateSync(SyncStatus s, string e = null) => AddinState.UpdateSync(s, e);

        public IDisposable BeginUserAction() => AddinState.BeginUserAction();
    }
}