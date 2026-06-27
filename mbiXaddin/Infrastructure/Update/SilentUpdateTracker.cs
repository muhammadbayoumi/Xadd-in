using System;
using System.IO;
using mbiXaddin.Core;
using Newtonsoft.Json;

namespace mbiXaddin.Infrastructure.Update
{
    /// <summary>
    /// يتتبع عدد مرات ضغط "Later" وتاريخ آخر تنبيه.
    /// يُحفظ كملف JSON بسيط في LocalRoot.
    /// </summary>
    public static class SilentUpdateTracker
    {
        private static readonly string _filePath = Path.Combine(Paths.LocalRoot, "update_tracker.json");

        private class TrackerData
        {
            public int LaterCount { get; set; }
            public string LastPromptDate { get; set; }
            public string TrackedVersion { get; set; }
        }

        /// <summary>عدد مرات ضغط Later للإصدار الحالي</summary>
        public static int GetLaterCount(string version)
        {
            var data = Load();
            if (data.TrackedVersion != version) return 0;
            return data.LaterCount;
        }

        /// <summary>هل تم عرض التنبيه اليوم؟</summary>
        public static bool WasPromptedToday(string version)
        {
            var data = Load();
            if (data.TrackedVersion != version) return false;
            return data.LastPromptDate == DateTime.Today.ToString("yyyy-MM-dd");
        }

        /// <summary>تسجيل ضغط Later</summary>
        public static void RecordLater(string version)
        {
            var data = Load();
            if (data.TrackedVersion != version)
            {
                data.TrackedVersion = version;
                data.LaterCount = 0;
            }
            data.LaterCount++;
            data.LastPromptDate = DateTime.Today.ToString("yyyy-MM-dd");
            Save(data);
        }

        /// <summary>تسجيل أن التنبيه ظهر اليوم</summary>
        public static void RecordPromptShown(string version)
        {
            var data = Load();
            if (data.TrackedVersion != version)
            {
                data.TrackedVersion = version;
                data.LaterCount = 0;
            }
            data.LastPromptDate = DateTime.Today.ToString("yyyy-MM-dd");
            Save(data);
        }

        /// <summary>مسح البيانات بعد تثبيت ناجح</summary>
        public static void Reset()
        {
            try { if (File.Exists(_filePath)) File.Delete(_filePath); }
            catch { /* intentional: best-effort reset; a locked/absent file is non-fatal */ }
        }

        /// <summary>هل تجاوز الحد المسموح (3 مرات Later)؟</summary>
        public static bool IsLaterExhausted(string version)
        {
            return GetLaterCount(version) >= 3;
        }

        private static TrackerData Load()
        {
            try
            {
                if (File.Exists(_filePath))
                {
                    string json = File.ReadAllText(_filePath);
                    return JsonConvert.DeserializeObject<TrackerData>(json) ?? new TrackerData();
                }
            }
            catch { /* intentional: a corrupt/locked tracker file falls back to defaults */ }
            return new TrackerData();
        }

        private static void Save(TrackerData data)
        {
            try
            {
                string dir = Path.GetDirectoryName(_filePath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(_filePath, JsonConvert.SerializeObject(data));
            }
            catch { /* intentional: tracker persistence is best-effort; failure only loses prompt-throttle state */ }
        }
    }
}