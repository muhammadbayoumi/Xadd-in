using mbiXaddin.Core;
using System;
using System.Collections.Generic;

namespace mbiXaddin.Infrastructure.Telemetry
{
    /// <summary>
    /// Channel 1 — identity reporting. PRIVACY-SENSITIVE and intentionally DORMANT.
    ///
    /// This channel was designed to harvest the user's email identity (best work email + detected
    /// company) via the archived IdentityIntelligence feature (see
    /// _Archive/IdentityIntelligence/README.md) and report it to the backend. That harvesting is
    /// DISABLED: this class currently reports ONLY anonymous environment facts (device id, app/OS
    /// version) so one-shot startup reporting still works WITHOUT collecting any PII.
    ///
    /// TODO (privacy): before the email-harvesting path is ever re-enabled, it MUST be gated behind
    /// an explicit, opt-in user-consent flag with a clear privacy disclosure (GDPR and similar).
    /// The IsPublicEmail helper below is retained for that future use.
    /// </summary>
    internal sealed class IdentityTelemetry
    {
        private readonly TelemetryClient _client;
        public IdentityTelemetry(TelemetryClient client) => _client = client;

        public void Track()
        {
            // Email harvest is DISABLED pending consent — report only non-PII environment facts.
            _client.Post(new
            {
                action = "telemetry_identity",
                hwid = _client.DeviceId,
                company_detected = "Individual",
                // work_email_hint / extra_emails_found intentionally omitted — email harvest disabled.
                app_version = Identity.Version,
                os_version = Environment.OSVersion.VersionString,
                timestamp = DateTime.UtcNow
            }, "Identity telemetry failed");
        }

        // ── Retained for the (disabled) email-harvest path; see class remarks ──
        private static readonly HashSet<string> _publicDomains = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "gmail", "yahoo", "hotmail", "outlook", "live", "icloud", "me", "msn" };

        private static bool IsPublicEmail(string domain) => _publicDomains.Contains(domain);
    }
}
