using mbiXaddin.Core;
using mbiXaddin.EmailIntegration.Contracts;

namespace mbiXaddin.Bootstrap.EmailIntegration
{
    /// <summary>
    /// Resolves the EmailIntegration database path using the host's central path configuration.
    /// </summary>
    public sealed class EmailIntegrationPathResolver : IPathResolver
    {
        public string ResolveDatabasePath(string databaseName)
            => System.IO.Path.Combine(Paths.DatabaseDir, databaseName);
    }
}
