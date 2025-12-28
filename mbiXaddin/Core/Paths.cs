using System;
using System.IO;
using System.Diagnostics;

namespace mbiXaddin.Core
{
    public static class Paths
    {
        private static readonly string TechnicalName = Identity.TechnicalName;
        private static readonly string Company = Identity.CompanyName;

        public static readonly string RoamingRoot =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Company, TechnicalName);

        public static readonly string LocalRoot =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Company, TechnicalName);

        public static readonly string DatabaseDir = Path.Combine(RoamingRoot, "Data");
        public static readonly string CacheDir = Path.Combine(LocalRoot, "Cache");
        public static readonly string LogsDir = Path.Combine(LocalRoot, "Logs");
        public static readonly string IconsDir = Path.Combine(LocalRoot, "Icons");
        public static readonly string SheetsDir = Path.Combine(LocalRoot, "Sheets");

        public static readonly string DatabaseFullPath =
            Path.Combine(DatabaseDir, $"{Identity.ProductCode}_Local.db");

        /// <summary>
        /// Ensures all required application directories exist.
        /// Call this during Add-in startup.
        /// </summary>
        public static void Initialize()
        {
            try
            {
                // قائمة بالمجلدات التي يجب التأكد من وجودها
                string[] dirs = { DatabaseDir, CacheDir, LogsDir, IconsDir, SheetsDir };

                foreach (var dir in dirs)
                {
                    if (!Directory.Exists(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }
                }
            }
            catch (Exception ex)
            {
                //  (Fail Safe)
                Debug.WriteLine($"Failed to create directories: {ex.Message}");
            }
        }
    }
}