using System;
using mbiXaddin.Core.Logging;
using mbiXaddin.EmailIntegration.Diagnostics;

namespace mbiXaddin.Bootstrap.EmailIntegration
{
    /// <summary>
    /// Bridges the module's logger to the host's <see cref="ILoggerService"/>.
    /// </summary>
    public sealed class EmailIntegrationLoggerAdapter : IEmailIntegrationLogger
    {
        private readonly ILoggerService _logger;

        public EmailIntegrationLoggerAdapter(ILoggerService logger)
        {
            _logger = logger;
        }

        public void LogDebug(string message, string source = null)
            => _logger?.LogDebug(message, source);

        public void LogInfo(string message, string source = null)
            => _logger?.LogInfo(message, source);

        public void LogWarning(string message, string source = null)
            => _logger?.LogWarning(message, source);

        public void LogError(string message, Exception ex = null, string source = null)
            => _logger?.LogError(message, ex, source);
    }
}
