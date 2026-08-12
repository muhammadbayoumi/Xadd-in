using System;
using mbiXaddin.Core.Logging;
using mbiXaddin.EmailIntegration.Configuration;
using mbiXaddin.EmailIntegration.Diagnostics;
using mbiXaddin.Infrastructure.Telemetry;

namespace mbiXaddin.Bootstrap.EmailIntegration
{
    /// <summary>
    /// Decorates the real module logger with debug-only telemetry. This is the only host-side
    /// component that touches the existing telemetry infrastructure, keeping the module itself
    /// independent from it.
    /// </summary>
    public sealed class EmailIntegrationTelemetryLogger : IEmailIntegrationLogger
    {
        private readonly IEmailIntegrationLogger _inner;
        private readonly ITelemetryService _telemetry;
        private readonly EmailIntegrationSettings _settings;

        public EmailIntegrationTelemetryLogger(
            IEmailIntegrationLogger inner,
            ITelemetryService telemetry,
            EmailIntegrationSettings settings)
        {
            _inner = inner;
            _telemetry = telemetry;
            _settings = settings;
        }

        public void LogDebug(string message, string source = null)
        {
            _inner?.LogDebug(message, source);
            TrySendTelemetry(message, source);
        }

        public void LogInfo(string message, string source = null)
        {
            _inner?.LogInfo(message, source);
            TrySendTelemetry(message, source);
        }

        public void LogWarning(string message, string source = null)
        {
            _inner?.LogWarning(message, source);
            TrySendTelemetry(message, source);
        }

        public void LogError(string message, Exception ex = null, string source = null)
        {
            _inner?.LogError(message, ex, source);
            TrySendTelemetry(message, source);
        }

        private void TrySendTelemetry(string message, string source)
        {
#if DEBUG
            if (_settings?.EnableDebugTelemetry != true) return;
            if (_telemetry == null) return;
            try
            {
                _telemetry.TrackEvent(source ?? "EmailIntegration", "EmailIntegration", message);
            }
            catch
            {
                // Telemetry must never throw.
            }
#else
            // Release: no telemetry from the module.
#endif
        }
    }
}
