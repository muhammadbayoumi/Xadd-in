using System.IO;
using mbiXaddin.EmailIntegration.Contracts;
using mbiXaddin.EmailIntegration.Infrastructure;

namespace mbiXaddin.EmailIntegration.Worker
{
    /// <summary>
    /// Path resolver used by the worker process. Returns the fixed database path passed by the host.
    /// </summary>
    internal sealed class FixedPathResolver : IPathResolver
    {
        private readonly string _databasePath;

        public FixedPathResolver(string databasePath)
        {
            _databasePath = databasePath;
        }

        public string ResolveDatabasePath(string databaseName)
            => _databasePath ?? Path.Combine(EmailIntegrationPaths.DatabaseDir, databaseName);
    }
}
