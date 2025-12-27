using System;
using System.IO;

namespace mbiXaddin.Core
{
    /// <summary>
    /// Central management for file system paths (DB, Logs, Cache, Icons).
    /// </summary>
    public static class Paths
    {
        private static readonly string TechnicalName = Identity.TechnicalName;
        private static readonly string Company = Identity.CompanyName;

        // Roaming Root: For critical data that follows the user (e.g., License, Settings)
        public static readonly string RoamingRoot =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                         Company, TechnicalName);

        // Local Root: For temporary or heavy data (e.g., Logs, Cache)
        public static readonly string LocalRoot =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                         Company, TechnicalName);

        // Subdirectories
        public static readonly string DatabaseDir = Path.Combine(RoamingRoot, "Data");
        public static readonly string CacheDir = Path.Combine(LocalRoot, "Cache");
        public static readonly string LogsDir = Path.Combine(LocalRoot, "Logs");
        public static readonly string IconsDir = Path.Combine(LocalRoot, "Icons");

        // Files - Using ProductCode for unique identification
        public static readonly string DatabaseFullPath =
            Path.Combine(DatabaseDir, $"{Identity.ProductCode}_Local.db");
    }
}