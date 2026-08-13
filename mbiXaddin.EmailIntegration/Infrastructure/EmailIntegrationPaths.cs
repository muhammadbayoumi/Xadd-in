using System;
using System.Diagnostics;
using System.IO;

namespace mbiXaddin.EmailIntegration.Infrastructure
{
    /// <summary>
    /// Self-contained path resolution for the EmailIntegration module.
    /// Mirrors the host's directory layout without depending on the host's Paths class.
    /// </summary>
    public static class EmailIntegrationPaths
    {
        // Stable storage keys — kept here so the module does not depend on the host's Identity class.
        private const string VendorKey = "MBI";
        private const string StorageKey = "mbiXaddin";

        public static string RoamingRoot =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), VendorKey, StorageKey);

        public static string LocalRoot =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), VendorKey, StorageKey);

        public static string DatabaseDir => Path.Combine(RoamingRoot, "Data");
        public static string LogsDir => Path.Combine(LocalRoot, "Logs");

        /// <summary>
        /// Ensures the database directory exists. Safe to call repeatedly.
        /// </summary>
        public static void EnsureDatabaseDirectory()
        {
            try
            {
                string dir = DatabaseDir;
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"[EmailIntegrationPaths] Failed to ensure database directory: {ex}");
            }
        }
    }
}
