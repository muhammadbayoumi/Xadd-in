using System.Data.SQLite;

namespace mbiXaddin.EmailIntegration.Infrastructure
{
    /// <summary>
    /// Creates SQLite connections for the module's storage, logging, and telemetry layers.
    /// </summary>
    public static class SqliteConnectionFactory
    {
        public static string BuildConnectionString(string dbPath)
            => $"Data Source={dbPath};Version=3;Busy Timeout=5000;Pooling=True;";

        public static SQLiteConnection Create(string dbPath)
        {
            // VSTO/Office shadow-copies managed assemblies without their native x86/x64 interop
            // dependencies. Make sure SQLite.Interop.dll is where System.Data.SQLite expects it
            // before the first connection is opened.
            SQLiteInteropDeployer.EnsureInteropPresent();
            return new SQLiteConnection(BuildConnectionString(dbPath));
        }
    }
}
