using System;
using System.IO;

namespace mbiXaddin.Core
{
    /// <summary>
    /// Central paths for db/logs/icons.
    /// </summary>
    public static class Paths
    {
        // Roots
        public static readonly string RoamingRoot =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                         Identity.CompanyName, Identity.ToolName);

        public static readonly string LocalRoot =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                         Identity.CompanyName, Identity.ToolName);

        // Subfolders
        public static readonly string DatabaseDir = Path.Combine(RoamingRoot, "Data");
        public static readonly string CacheDir = Path.Combine(LocalRoot, "Cache");
        public static readonly string LogsDir = Path.Combine(LocalRoot, "Logs");
        public static readonly string IconsDir = Path.Combine(LocalRoot, "Icons");

        // Files
        public static readonly string DatabaseFullPath = Path.Combine(DatabaseDir, "LocalData.db");
    }
}
