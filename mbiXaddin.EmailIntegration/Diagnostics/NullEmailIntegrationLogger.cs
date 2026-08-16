using System;

namespace mbiXaddin.EmailIntegration.Diagnostics
{
    /// <summary>
    /// No-op logger for scenarios where the host chooses not to provide one.
    /// </summary>
    public sealed class NullEmailIntegrationLogger : IEmailIntegrationLogger
    {
        public static readonly IEmailIntegrationLogger Instance = new NullEmailIntegrationLogger();

        public void LogDebug(string message, string source = null) { }
        public void LogInfo(string message, string source = null) { }
        public void LogWarning(string message, string source = null) { }
        public void LogError(string message, Exception ex = null, string source = null) { }
        public void Flush() { }
    }
}
