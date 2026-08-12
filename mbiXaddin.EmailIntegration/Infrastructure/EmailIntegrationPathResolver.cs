using System.IO;
using mbiXaddin.EmailIntegration.Contracts;

namespace mbiXaddin.EmailIntegration.Infrastructure
{
    /// <summary>
    /// Resolves the EmailIntegration database path using the module's own path configuration.
    /// </summary>
    public sealed class EmailIntegrationPathResolver : IPathResolver
    {
        public string ResolveDatabasePath(string databaseName)
            => Path.Combine(EmailIntegrationPaths.DatabaseDir, databaseName);
    }
}
