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
            => new SQLiteConnection(BuildConnectionString(dbPath));
    }
}
