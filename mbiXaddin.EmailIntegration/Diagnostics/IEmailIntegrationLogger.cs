using System;

namespace mbiXaddin.EmailIntegration.Diagnostics
{
    /// <summary>
    /// Minimal logging abstraction internal to the EmailIntegration module. The host supplies an
    /// implementation that bridges to its own logging/telemetry pipeline.
    /// </summary>
    public interface IEmailIntegrationLogger
    {
        void LogDebug(string message, string source = null);
        void LogInfo(string message, string source = null);
        void LogWarning(string message, string source = null);
        void LogError(string message, Exception ex = null, string source = null);
    }
}
