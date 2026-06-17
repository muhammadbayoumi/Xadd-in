using mbiXaddin.Core;
using System;

namespace mbiXaddin.Infrastructure.Telemetry
{
    /// <summary>
    /// Channel 3 — error / diagnostics reporting. Sends exception type, context, message and stack
    /// trace so failures can be investigated. The message and stack trace are PII-scrubbed (shared
    /// <see cref="PiiScrubber"/>) and length-capped before transmission — the local logger's scrub
    /// only covers the file, so this channel must scrub on its own before leaving the machine.
    /// </summary>
    internal sealed class ErrorTelemetry
    {
        private const int MaxMessageLength = 500;
        private const int MaxStackLength = 2000;
        private const int MaxBreadcrumbLength = 1500;

        private readonly TelemetryClient _client;
        public ErrorTelemetry(TelemetryClient client) => _client = client;

        public void Track(Exception ex, string context, string severity, string logMessage = null)
        {
            // Prefer the human-readable log message when present (the funnel bridge passes it);
            // append the exception message for technical detail. Falls back to the exception
            // message, then a placeholder, when no log text is available.
            string rawMessage =
                !string.IsNullOrEmpty(logMessage) && ex != null ? logMessage + " | " + ex.Message :
                !string.IsNullOrEmpty(logMessage) ? logMessage :
                ex?.Message ?? "No Message";

            string message = PiiScrubber.Scrub(Truncate(rawMessage, MaxMessageLength));
            string stack = PiiScrubber.Scrub(Truncate(ex?.StackTrace ?? "No Stack", MaxStackLength));
            string breadcrumbs = PiiScrubber.Scrub(Truncate(_client.Breadcrumbs, MaxBreadcrumbLength));

            _client.PostDurable(new
            {
                action = "telemetry_error",
                severity = (severity ?? "WARNING").ToUpperInvariant(),
                context = context,
                error_type = ex?.GetType().Name ?? "GenericError",
                message = message,
                stack_trace = stack,
                breadcrumbs = breadcrumbs,
                hwid = _client.DeviceId,
                app_version = Identity.Version,
                os_version = Environment.OSVersion.VersionString,
                timestamp = DateTime.UtcNow
            });
        }

        private static string Truncate(string value, int max)
            => value == null ? null : value.Length <= max ? value : value.Substring(0, max) + "...";
    }
}
