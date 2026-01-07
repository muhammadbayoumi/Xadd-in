using mbiXaddin.Core.Licensing;
using mbiXaddin.Infrastructure.Logging;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Security.Cryptography;
using System.Threading;

namespace mbiXaddin.Core
{
    // ==============================================================================
    // 1. الموديلات الأساسية (Models)
    // ==============================================================================

    /// <summary> مصدر الحدث: هل هو إجراء من الخلفية أم تفاعل مباشر من المستخدم </summary>
    public enum AddinOrigin { Background, UserAction }

    /// <summary> حالة الاتصال بالشبكة </summary>
    public enum ConnectivityStatus { Unknown, Checking, Online, Offline }

    /// <summary> حالة مزامنة البيانات العامة </summary>
    public enum SyncStatus { Idle, Running, Succeeded, Failed }

    /// <summary> حالة إقلاع النظام الأساسي (يستخدم لقفل الأزرار عند التشغيل) </summary>
    public enum BootStatus { Initializing, Ready }

    /// <summary> الحالات المختلفة لعملية التحديث </summary>
    public enum UpdateStatus { Idle, Checking, UpdateAvailable, Installing, Error, RestartRequired }

    public enum IconSyncStatus { Idle, Checking, Syncing, Succeeded, Error, UpToDate }
    /// <summary> يمثل حالة فحص رخصة البرنامج </summary>
    public sealed class LicenseCheckState
    {
        public DateTime UtcTime { get; }
        public bool Success { get; }
        public string Error { get; }
        public int? HttpStatusCode { get; }

        public LicenseCheckState(DateTime time, bool success, string error, int? code)
        {
            UtcTime = time;
            Success = success;
            Error = error;
            HttpStatusCode = code;
        }

        public static LicenseCheckState NotChecked => new LicenseCheckState(DateTime.MinValue, false, "Pending", null);
        public static LicenseCheckState Ok(int? code = 200) => new LicenseCheckState(DateTime.UtcNow, true, null, code);
        public static LicenseCheckState Fail(string error, int? code = null) => new LicenseCheckState(DateTime.UtcNow, false, error, code);
    }

    /// <summary> يمثل حالة مزامنة البيانات </summary>
    public sealed class DataSyncState
    {
        public SyncStatus Status { get; }
        public string Error { get; }
        public DataSyncState(SyncStatus status, string error = null)
        {
            Status = status;
            Error = error;
        }
    }

    // ==============================================================================
    // 2. لقطة الحالة الشاملة (AddinSnapshot)
    // ==============================================================================

    /// <summary>
    /// كائن غير قابل للتغيير يمثل حالة الإضافة في لحظة زمنية محددة.
    /// يتم استخدامه لتحديث واجهة المستخدم (Ribbon) بشكل آمن من خيوط مختلفة.
    /// </summary>
    public sealed class AddinSnapshot
    {
        public AddinOrigin Origin { get; }
        public ConnectivityStatus Connectivity { get; }
        public LicenseCheckState LicenseCheck { get; }
        public UserProfile User { get; }
        public DataSyncState DataSync { get; }
        public IReadOnlyDictionary<string, string> Extra { get; }

        // حالة النظام والتحديث
        public BootStatus SystemBootState { get; }
        public UpdateStatus UpdateState { get; }
        public string NewVersion { get; }
        public string DownloadUrl { get; }
        public string UpdateNotes { get; }
        public string UpdateError { get; }
        public DateTime LastUpdateCheck { get; }

        // خصائص التحديث الجديدة (SHA256 & Force Update)
        public bool IsUpdateRequired { get; }
        public string UpdateSha256 { get; }



        public IconSyncStatus IconState { get; }
        public int IconsTotal { get; }
        public int IconsDownloaded { get; }
        public string IconVersion { get; }
        // أضف هذه الخصائص داخل كلاس AddinSnapshot
        public int IconsFound { get; }
        public int IconsMissing { get; }
        public int IconsOrphan { get; }
        // --- منطق الذكاء الاصطناعي للواجهة (The Intelligence Layer) ---

        /// <summary> الحالة العامة: النظام منشغل (أثناء الإقلاع أو فحص الشبكة) </summary>
        public bool IsBusy => SystemBootState == BootStatus.Initializing || Connectivity == ConnectivityStatus.Checking;

        /// <summary> تعطيل زر التحديث: إذا كان النظام يقلع أو التحديث قيد الفحص أو التثبيت </summary>
        public bool IsUpdateBusy => IsBusy || UpdateState == UpdateStatus.Checking || UpdateState == UpdateStatus.Installing;

        /// <summary> تعطيل أزرار الرخصة: إذا كان النظام يقلع أو الرخصة لم تفحص بعد أو المزامنة تعمل </summary>
        public bool IsLicenseBusy => IsBusy || LicenseCheck.UtcTime == DateTime.MinValue || DataSync.Status == SyncStatus.Running;

        public bool IsOnline => Connectivity == ConnectivityStatus.Online;
        public bool IsLicenseActive => User != null && User.IsActiveNow;

        // أضف هذا السطر داخل كلاس AddinSnapshot
        public bool IsIconBusy => IconState == IconSyncStatus.Checking || IconState == IconSyncStatus.Syncing;
        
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
            BootStatus bootState,
            bool isUpdateRequired,
            string updateSha256,
            IconSyncStatus iconState,
            int iconsTotal,
            int iconsDownloaded,
            string iconVersion,
            int iconsFound,    // جديد
            int iconsMissing,  // جديد
            int iconsOrphan    // جديد
        )
        {
            Origin = origin;
            Connectivity = conn;
            LicenseCheck = lic;
            User = user;
            DataSync = sync;
            Extra = extra;
            UpdateState = updateState;
            NewVersion = newVersion;
            DownloadUrl = downloadUrl;
            UpdateNotes = updateNotes;
            UpdateError = updateError;
            LastUpdateCheck = lastUpdateCheck;
            SystemBootState = bootState;
            IsUpdateRequired = isUpdateRequired;
            UpdateSha256 = updateSha256;
            IconState = iconState;
            IconsTotal = iconsTotal;
            IconsDownloaded = iconsDownloaded;
            IconVersion = iconVersion;
            IconsFound = iconsFound;     // تعيين القيمة
            IconsMissing = iconsMissing; // تعيين القيمة
            IconsOrphan = iconsOrphan;   // تعيين القيمة
        }

        public string GetStatusDescription()
        {
            if (SystemBootState == BootStatus.Initializing) return "System: Starting services...";
            if (UpdateState == UpdateStatus.Installing) return "Wait: Installing Update...";
            if (UpdateState == UpdateStatus.Checking) return "Wait: Checking for Updates...";
            if (IconState == IconSyncStatus.Syncing) return $"Icons: Syncing ({IconsDownloaded}/{IconsTotal})";
            if (DataSync.Status == SyncStatus.Running) return "Wait: Synchronizing...";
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
        void SetLicense(UserProfile user, LicenseCheckState check);
        void SetSync(SyncStatus status, string error = null);
        void SetExtra(string key, string value);
        IDisposable BeginUserAction();

        // دوال التحكم بالبيئة والنظام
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

        /// <summary> الوصول الآمن للقطة الحالة الحالية </summary>
        public AddinSnapshot Snapshot => Volatile.Read(ref _current);

        public AddinStateService(ILoggerService logger)
        {
            _logger = logger;
            // الحالة الابتدائية للنظام عند التشغيل
            _current = new AddinSnapshot(
                AddinOrigin.Background,
                ConnectivityStatus.Unknown,
                LicenseCheckState.NotChecked,
                new UserProfile(),
                new DataSyncState(SyncStatus.Idle),
                new ReadOnlyDictionary<string, string>(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)),
                UpdateStatus.Idle,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                DateTime.MinValue,
                BootStatus.Initializing,
                false,
                string.Empty,
                IconSyncStatus.Idle, 0, 0, "0.0",
                 0, 0, 0 // الأرقام الثلاثة الجديدة (Found, Missing, Orphan)
            );
        }

        /// <summary>
        /// المحرك الأساسي لتغيير الحالة بشكل ذري (Atomic Operation).
        /// يضمن عدم حدوث تعارض عند محاولة خيوط متعددة تحديث الحالة في وقت واحد.
        /// </summary>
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

        // --- تنفيذ الدوال العامة لتغيير الحالة ---

        public void SetBootStatus(BootStatus status)
            => InternalUpdate(s => new AddinSnapshot(s.Origin, s.Connectivity, s.LicenseCheck, s.User, s.DataSync, s.Extra, s.UpdateState, s.NewVersion, s.DownloadUrl, s.UpdateNotes, s.UpdateError, s.LastUpdateCheck, status, s.IsUpdateRequired, s.UpdateSha256,s.IconState, s.IconsTotal, s.IconsDownloaded, s.IconVersion, s.IconsFound, s.IconsMissing, s.IconsOrphan));

        public void SetOrigin(AddinOrigin origin)
            => InternalUpdate(s => new AddinSnapshot(origin, s.Connectivity, s.LicenseCheck, s.User, s.DataSync, s.Extra, s.UpdateState, s.NewVersion, s.DownloadUrl, s.UpdateNotes, s.UpdateError, s.LastUpdateCheck, s.SystemBootState, s.IsUpdateRequired, s.UpdateSha256,s.IconState, s.IconsTotal, s.IconsDownloaded, s.IconVersion, s.IconsFound, s.IconsMissing, s.IconsOrphan));

        public void SetConnectivity(ConnectivityStatus status, string error = null)
            => InternalUpdate(s => new AddinSnapshot(s.Origin, status, s.LicenseCheck, s.User, s.DataSync, s.Extra, s.UpdateState, s.NewVersion, s.DownloadUrl, s.UpdateNotes, s.UpdateError, s.LastUpdateCheck, s.SystemBootState, s.IsUpdateRequired, s.UpdateSha256,s.IconState, s.IconsTotal, s.IconsDownloaded, s.IconVersion, s.IconsFound, s.IconsMissing, s.IconsOrphan));

        public void SetLicense(UserProfile user, LicenseCheckState check)
            => InternalUpdate(s => new AddinSnapshot(s.Origin, s.Connectivity, check, user?.Clone(), s.DataSync, s.Extra, s.UpdateState, s.NewVersion, s.DownloadUrl, s.UpdateNotes, s.UpdateError, s.LastUpdateCheck, s.SystemBootState, s.IsUpdateRequired, s.UpdateSha256,s.IconState, s.IconsTotal, s.IconsDownloaded, s.IconVersion, s.IconsFound, s.IconsMissing, s.IconsOrphan));

        public void SetSync(SyncStatus status, string error = null)
            => InternalUpdate(s => new AddinSnapshot(s.Origin, s.Connectivity, s.LicenseCheck, s.User, new DataSyncState(status, error), s.Extra, s.UpdateState, s.NewVersion, s.DownloadUrl, s.UpdateNotes, s.UpdateError, s.LastUpdateCheck, s.SystemBootState, s.IsUpdateRequired, s.UpdateSha256,s.IconState, s.IconsTotal, s.IconsDownloaded, s.IconVersion, s.IconsFound, s.IconsMissing, s.IconsOrphan));

        public void SetUpdateStatus(UpdateStatus status)
            => InternalUpdate(s => {
                DateTime checkTime = (status == UpdateStatus.Idle || status == UpdateStatus.RestartRequired || status == UpdateStatus.UpdateAvailable) ? DateTime.Now : s.LastUpdateCheck;
                return new AddinSnapshot(s.Origin, s.Connectivity, s.LicenseCheck, s.User, s.DataSync, s.Extra, status, s.NewVersion, s.DownloadUrl, s.UpdateNotes, null, checkTime, s.SystemBootState, s.IsUpdateRequired, s.UpdateSha256, s.IconState, s.IconsTotal, s.IconsDownloaded, s.IconVersion, s.IconsFound, s.IconsMissing, s.IconsOrphan);
            });

        public void SetUpdateResult(string version, string url, string notes, bool isRequired, string sha256)
            => InternalUpdate(s => new AddinSnapshot(s.Origin, s.Connectivity, s.LicenseCheck, s.User, s.DataSync, s.Extra, UpdateStatus.UpdateAvailable, version, url, notes, null, DateTime.Now, s.SystemBootState, isRequired, sha256,s.IconState, s.IconsTotal, s.IconsDownloaded, s.IconVersion, s.IconsFound, s.IconsMissing, s.IconsOrphan));

        public void SetUpdateError(string error)
            => InternalUpdate(s => new AddinSnapshot(s.Origin, s.Connectivity, s.LicenseCheck, s.User, s.DataSync, s.Extra, UpdateStatus.Error, s.NewVersion, s.DownloadUrl, s.UpdateNotes, error, DateTime.Now, s.SystemBootState, s.IsUpdateRequired, s.UpdateSha256,s.IconState, s.IconsTotal, s.IconsDownloaded, s.IconVersion, s.IconsFound, s.IconsMissing, s.IconsOrphan));

        public void SetExtra(string key, string value) => InternalUpdate(s => {
            var dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in s.Extra) dictionary[kv.Key] = kv.Value;
            dictionary[key] = value ?? string.Empty;
            return new AddinSnapshot(s.Origin, s.Connectivity, s.LicenseCheck, s.User, s.DataSync, new ReadOnlyDictionary<string, string>(dictionary), s.UpdateState, s.NewVersion, s.DownloadUrl, s.UpdateNotes, s.UpdateError, s.LastUpdateCheck, s.SystemBootState, s.IsUpdateRequired, s.UpdateSha256,s.IconState, s.IconsTotal, s.IconsDownloaded, s.IconVersion, s.IconsFound, s.IconsMissing, s.IconsOrphan);
        });


        public void SetIconSyncStatus(IconSyncStatus st)
    => InternalUpdate(s => new AddinSnapshot(s.Origin, s.Connectivity, s.LicenseCheck, s.User, s.DataSync, s.Extra, s.UpdateState, s.NewVersion, s.DownloadUrl, s.UpdateNotes, s.UpdateError, s.LastUpdateCheck, s.SystemBootState, s.IsUpdateRequired, s.UpdateSha256, st, s.IconsTotal, s.IconsDownloaded, s.IconVersion, s.IconsFound, s.IconsMissing, s.IconsOrphan));

        public void SetIconSyncProgress(int total, int downloaded)
            => InternalUpdate(s => new AddinSnapshot(s.Origin, s.Connectivity, s.LicenseCheck, s.User, s.DataSync, s.Extra, s.UpdateState, s.NewVersion, s.DownloadUrl, s.UpdateNotes, s.UpdateError, s.LastUpdateCheck, s.SystemBootState, s.IsUpdateRequired, s.UpdateSha256, s.IconState, total, downloaded, s.IconVersion, s.IconsFound, s.IconsMissing, s.IconsOrphan));

        public void SetIconVersion(string ver)
            => InternalUpdate(s => new AddinSnapshot(s.Origin, s.Connectivity, s.LicenseCheck, s.User, s.DataSync, s.Extra, s.UpdateState, s.NewVersion, s.DownloadUrl, s.UpdateNotes, s.UpdateError, s.LastUpdateCheck, s.SystemBootState, s.IsUpdateRequired, s.UpdateSha256, s.IconState, s.IconsTotal, s.IconsDownloaded, ver, s.IconsFound, s.IconsMissing, s.IconsOrphan));

        public void SetIconStats(int found, int missing, int orphan)
    => InternalUpdate(s => new AddinSnapshot(s.Origin, s.Connectivity, s.LicenseCheck, s.User, s.DataSync, s.Extra, s.UpdateState, s.NewVersion, s.DownloadUrl, s.UpdateNotes, s.UpdateError, s.LastUpdateCheck, s.SystemBootState, s.IsUpdateRequired, s.UpdateSha256, s.IconState, s.IconsTotal, s.IconsDownloaded, s.IconVersion, found, missing, orphan));

        /// <summary> يمثل نطاقاً زمنياً لعملية يقوم بها المستخدم لتمييزها عن العمليات الخلفية </summary>
        public IDisposable BeginUserAction()
        {
            SetOrigin(AddinOrigin.UserAction);
            return new ActionScope(() => SetOrigin(AddinOrigin.Background));
        }

        /// <summary> إرسال إشعار لكافة المشتركين (غالباً الـ UI) بحدوث تغيير في الحالة </summary>
        private void Notify(AddinSnapshot snap)
        {
            var handler = Changed;
            if (handler == null) return;

            // إذا كنا في خيط الواجهة البرمجية لإكسيل (Excel UI Thread) نقوم بالتنفيذ فوراً
            if (SynchronizationContext.Current is System.Windows.Forms.WindowsFormsSynchronizationContext)
            {
                try { handler.Invoke(snap); }
                catch (Exception ex) { _logger?.LogError("UI Notify Failure", ex); }
            }
            else
            {
                // إذا كنا في خيط خلفي، نقوم بجدولة التحديث في طابور العمل
                ThreadPool.QueueUserWorkItem(_ => {
                    try { handler.Invoke(snap); }
                    catch (Exception ex) { _logger?.LogError("Background Notify Failure", ex); }
                });
            }
        }

        public void Dispose()
        {
            Changed = null;
        }

        // كلاس داخلي مساعد لإدارة نطاق العمليات (Scope Management)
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