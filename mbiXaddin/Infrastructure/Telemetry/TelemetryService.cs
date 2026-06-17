using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Security;
using System;

namespace mbiXaddin.Infrastructure.Telemetry
{
    public interface ITelemetryService
    {
        /// <summary>Channel 1 — one-shot identity report at startup (privacy-sensitive; see IdentityTelemetry).</summary>
        void TrackIdentity();

        /// <summary>Channel 2 — lightweight usage/feature analytics (no PII).</summary>
        void TrackEvent(string eventName, string category, string detail = null);

        /// <summary>Channel 3 — error/diagnostics report (PII-scrubbed).</summary>
        void TrackException(Exception ex, string context, string severity = "WARNING");
    }

    /// <summary>
    /// Facade over the telemetry channels. Each channel is a small, single-responsibility class so
    /// the privacy-sensitive identity channel is isolated from the (PII-free) usage and
    /// (PII-scrubbed) error channels:
    ///   - IdentityTelemetry — Channel 1, DORMANT email-harvest path (see that class).
    ///   - UsageTelemetry    — Channel 2, feature/usage analytics.
    ///   - ErrorTelemetry    — Channel 3, scrubbed error reporting.
    /// All three share one TelemetryClient (online gate + POST transport).
    /// </summary>
    public sealed class TelemetryService : ITelemetryService
    {
        private readonly IdentityTelemetry _identity;
        private readonly UsageTelemetry _usage;
        private readonly ErrorTelemetry _error;

        public TelemetryService(
            IHttpClientService http,
            IDeviceFingerprintService device,
            IAddinState state,
            ILoggerService logger)
        {
            var client = new TelemetryClient(http, device, state, logger);
            _identity = new IdentityTelemetry(client);
            _usage = new UsageTelemetry(client);
            _error = new ErrorTelemetry(client);
        }

        public void TrackIdentity() => _identity.Track();

        public void TrackEvent(string eventName, string category, string detail = null)
            => _usage.Track(eventName, category, detail);

        public void TrackException(Exception ex, string context, string severity = "WARNING")
            => _error.Track(ex, context, severity);
    }
}
