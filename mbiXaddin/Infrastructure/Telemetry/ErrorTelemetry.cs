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

        private readonly TelemetryClient _client;
        public ErrorTelemetry(TelemetryClient client) => _client = client;

        public void Track(Exception ex, string context, string severity)
        {
            string message = PiiScrubber.Scrub(Truncate(ex?.Message ?? "No Message", MaxMessageLength));
            string stack = PiiScrubber.Scrub(Truncate(ex?.StackTrace ?? "No Stack", MaxStackLength));

            _client.Post(new
            {
                action = "telemetry_error",
                severity = (severity ?? "WARNING").ToUpperInvariant(),
                context = context,
                error_type = ex?.GetType().Name ?? "GenericError",
                message = message,
                stack_trace = stack,
                hwid = _client.DeviceId,
                app_version = Identity.Version,
                os_version = Environment.OSVersion.VersionString,
                timestamp = DateTime.UtcNow
            }, "Error telemetry failed");
        }

        private static string Truncate(string value, int max)
            => value == null ? null : value.Length <= max ? value : value.Substring(0, max) + "...";
    }
}
