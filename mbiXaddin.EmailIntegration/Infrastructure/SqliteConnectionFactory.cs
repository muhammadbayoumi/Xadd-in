using System.Data.SQLite;
using mbiXaddin.EmailIntegration.Configuration;
using mbiXaddin.EmailIntegration.Diagnostics;

namespace mbiXaddin.EmailIntegration.Infrastructure
{
    /// <summary>
    /// Creates SQLite connections for the module's storage layer.
    /// </summary>
    public static class SqliteConnectionFactory
    {
        public static SQLiteConnection Create(string connectionString, IEmailIntegrationLogger logger, string source)
        {
            try
            {
                return new SQLiteConnection(connectionString);
            }
            catch (System.Exception ex)
            {
                logger?.LogError($"[{source}] Failed to create SQLite connection", ex, source);
                throw;
            }
        }
    }
}
