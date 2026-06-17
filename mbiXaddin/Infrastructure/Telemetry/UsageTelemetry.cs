using mbiXaddin.Core;
using System;

namespace mbiXaddin.Infrastructure.Telemetry
{
    /// <summary>
    /// Channel 2 — usage / feature analytics (NON-PII). Reports which feature/button was used, the
    /// license tier, and the app version. Contains no emails, paths, or personal data.
    /// </summary>
    internal sealed class UsageTelemetry
    {
        private readonly TelemetryClient _client;
        public UsageTelemetry(TelemetryClient client) => _client = client;

        public void Track(string eventName, string category, string detail)
        {
            _client.Post(new
            {
                action = "telemetry_marketing",
                hwid = _client.DeviceId,
                tier = _client.Tier,
                event_name = eventName,
                category = category,
                detail = detail ?? "N/A",
                app_version = Identity.Version,
                timestamp = DateTime.UtcNow
            }, $"Usage telemetry failed [{eventName}]");
        }
    }
}
