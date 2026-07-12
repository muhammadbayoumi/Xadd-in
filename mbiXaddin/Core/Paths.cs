using System;
using System.Collections.Generic;
using System.IO;
using System.Diagnostics;

namespace mbiXaddin.Core
{
    /// <summary>
    /// نتيجة تهيئة المجلدات — تُبلّغ المستدعي بأي فشل بدلاً من إخفائه.
    /// </summary>
    public sealed class PathsInitResult
    {
        public bool CriticalOk { get; }
        public IReadOnlyList<string> Failures { get; }

        public PathsInitResult(bool criticalOk, List<string> failures)
        {
            CriticalOk = criticalOk;
            Failures = failures?.AsReadOnly() ?? (IReadOnlyList<string>)Array.Empty<string>();
        }
    }

    public static class Paths
    {
        private static readonly string Storage = Identity.StorageKey;
        private static readonly string Vendor = Identity.VendorKey;

        public static readonly string RoamingRoot =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Vendor, Storage);

        public static readonly string LocalRoot =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Vendor, Storage);

        public static readonly string DatabaseDir = Path.Combine(RoamingRoot, "Data");
        public static readonly string CacheDir = Path.Combine(LocalRoot, "Cache");
        public static readonly string LogsDir = Path.Combine(LocalRoot, "Logs");
        public static readonly string IconsDir = Path.Combine(LocalRoot, "Icons");
        public static readonly string SheetsDir = Path.Combine(LocalRoot, "Sheets");

        /// <summary>
        /// Root for downloaded document-library files (PDFs, etc.), organized into per-library / per-group
        /// sub-folders. Kept separate from SheetsDir (which holds downloaded spreadsheets) so the name
        /// reflects what it stores. License enforcement deletes a library's sub-folder here on downgrade.
        /// </summary>
        public static readonly string LibraryDir = Path.Combine(LocalRoot, "Library");

        public static readonly string DatabaseFullPath =
            Path.Combine(DatabaseDir, $"{Identity.StorageKey}_Local.db");

        // ─── تصنيف المجلدات حسب الأهمية ───
        // حرجة: فشلها يعني إن الـ Add-in لن يعمل بشكل صحيح
        private static readonly string[] CriticalDirs = { DatabaseDir, LogsDir };

        // اختيارية: فشلها مقبول — الخدمة المعنية ستتعامل مع الغياب
        private static readonly string[] OptionalDirs = { CacheDir, IconsDir, SheetsDir, LibraryDir };

        /// <summary>
        /// Ensures all required application directories exist.
        /// Call this during Add-in startup.
        /// </summary>
        /// <returns>
        /// نتيجة تحتوي على:
        /// - <see cref="PathsInitResult.CriticalOk"/>: هل كل المجلدات الحرجة تم إنشاؤها بنجاح؟
        /// - <see cref="PathsInitResult.Failures"/>: قائمة بالمجلدات التي فشل إنشاؤها (إن وُجدت).
        /// </returns>
        public static PathsInitResult Initialize()
        {
            bool criticalOk = true;
            var failures = new List<string>();

            // 1. المجلدات الحرجة — فشلها يُبلَّغ كحالة حرجة
            foreach (var dir in CriticalDirs)
            {
                if (!TryEnsureDirectory(dir, out string error))
                {
                    criticalOk = false;
                    failures.Add($"[CRITICAL] {dir} — {error}");
                }
            }

            // 2. المجلدات الاختيارية — فشلها يُسجّل فقط
            foreach (var dir in OptionalDirs)
            {
                if (!TryEnsureDirectory(dir, out string error))
                {
                    failures.Add($"[OPTIONAL] {dir} — {error}");
                }
            }

            return new PathsInitResult(criticalOk, failures);
        }

        /// <summary>
        /// محاولة إنشاء مجلد مع التقاط أي خطأ.
        /// </summary>
        private static bool TryEnsureDirectory(string path, out string error)
        {
            error = null;
            try
            {
                if (!Directory.Exists(path))
                {
                    Directory.CreateDirectory(path);
                }
                return true;
            }
            catch (UnauthorizedAccessException ex)
            {
                error = $"Access denied: {ex.Message}";
                Debug.WriteLine($"[Paths] {error}");
                return false;
            }
            catch (IOException ex)
            {
                error = $"IO error: {ex.Message}";
                Debug.WriteLine($"[Paths] {error}");
                return false;
            }
            catch (Exception ex)
            {
                error = $"Unexpected: {ex.Message}";
                Debug.WriteLine($"[Paths] {error}");
                return false;
            }
        }

        /// <summary>
        /// يخفي مسار المستخدم من النصوص قبل تسجيلها في اللوج.
        /// يمنع تسريب PII — اسم المستخدم مضمّن في مسار AppData.
        /// 
        /// مثال:
        ///   "C:\Users\محمد\AppData\..." → "%USERPROFILE%\AppData\..."
        /// </summary>
        public static string SanitizePath(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;

            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(userProfile) &&
                path.StartsWith(userProfile, StringComparison.OrdinalIgnoreCase))
            {
                return "%USERPROFILE%" + path.Substring(userProfile.Length);
            }

            return path;
        }
    }
}