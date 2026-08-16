using System.Data.SQLite;

namespace mbiXaddin.EmailIntegration.Infrastructure
{
    /// <summary>
    /// Creates SQLite connections for the module's storage, logging, and telemetry layers.
    /// </summary>
    public static class SqliteConnectionFactory
    {
        public static string BuildConnectionString(string dbPath)
            // Pooling is disabled for the out-of-process worker. System.Data.SQLite's connection
            // pool can trigger SQLITE_MISUSE when many routes open/close connections sequentially
            // and native handles are finalized on the GC thread.
            => $"Data Source={dbPath};Version=3;Busy Timeout=5000;Pooling=False;";

        public static SQLiteConnection Create(string dbPath)
        {
            // VSTO/Office shadow-copies managed assemblies without their native x86/x64 interop
            // dependencies. Make sure SQLite.Interop.dll is where System.Data.SQLite expects it
            // before the first connection is opened.
            SQLiteInteropDeployer.EnsureInteropPresent();
            return new SQLiteConnection(BuildConnectionString(dbPath));
        }

        /// <summary>
        /// Creates a read-only connection over a snapshot copy of a database owned by another
        /// process (Chrome, Edge, Outlook, WhatsApp). Immutable mode disables SQLite locking
        /// entirely: the snapshot never changes while we read it, and we never contend with the
        /// owning process. Every route that reads a TempFileProcessor copy must use this.
        /// </summary>
        public static SQLiteConnection CreateReadOnly(string snapshotPath)
        {
            SQLiteInteropDeployer.EnsureInteropPresent();
            return new SQLiteConnection(
                $"Data Source={snapshotPath};Version=3;ReadOnly=True;Pooling=False;FailIfMissing=False;Immutable=True;");
        }
    }
}
