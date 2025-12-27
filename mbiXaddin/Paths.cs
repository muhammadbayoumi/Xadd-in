using System;
using System.IO;

namespace mbiXaddin.Core
{
    /// <summary>
    /// الإدارة المركزية لمسارات الملفات (قاعدة البيانات، السجلات، الكاش، الأيقونات).
    /// </summary>
    public static class Paths
    {
        // استخدام ToolNameSafe لضمان مسارات برمجية نظيفة بدون مسافات
        private static readonly string FolderName = Identity.ToolNameSafe;
        private static readonly string Company = Identity.CompanyName;

        // Roots
        // Roaming: للبيانات الهامة (تنتقل مع المستخدم في الشبكات الداخلية)
        public static readonly string RoamingRoot =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                         Company, FolderName);

        // Local: للبيانات المؤقتة والضخمة (لا تنتقل مع المستخدم)
        public static readonly string LocalRoot =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                         Company, FolderName);

        // Subfolders
        public static readonly string DatabaseDir = Path.Combine(RoamingRoot, "Data");
        public static readonly string CacheDir = Path.Combine(LocalRoot, "Cache");
        public static readonly string LogsDir = Path.Combine(LocalRoot, "Logs");
        public static readonly string IconsDir = Path.Combine(LocalRoot, "Icons");

        // Files
        public static readonly string DatabaseFullPath = Path.Combine(DatabaseDir, "LocalData.db");
    }
}