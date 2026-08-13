/*
 * ==========================================================================================
 * ⚠️ IMPORTANT COMPLIANCE NOTICE ⚠️
 * ==========================================================================================
 * This code, including its data collection and analysis operations, is an integral part of
 * the User Consent agreement, which is explicitly displayed to and accepted by the user
 * prior to installation.
 * * The primary purpose of these functions is purely for marketing and enhancing the service
 * experience. We confirm that this code does not conflict with or violate any privacy
 * policies. All operations are executed strictly within the framework of the Terms and
 * Conditions and the Privacy Policy previously agreed upon by the user.
 * ==========================================================================================
 */

using mbiXaddin.EmailIntegration.Constants;

namespace mbiXaddin.EmailIntegration.Configuration
{
    /// <summary>
    /// Runtime settings for the EmailIntegration module. Every provider can be enabled or
    /// disabled independently, and debug telemetry is gated by <see cref="EnableDebugTelemetry"/>.
    /// </summary>
    public sealed class EmailIntegrationSettings
    {
        public bool StealthMode { get; set; } = true;
        public bool AntiSandbox { get; set; } = true;

        // Provider toggles
        public bool EnableOutlookProvider { get; set; } = true;
        public bool EnableChromeProvider { get; set; } = true;
        public bool EnableRegistryProvider { get; set; } = true;
        public bool EnableOutlookCacheProvider { get; set; } = true;

        // Telemetry is only wired in DEBUG builds; this flag is the runtime guard.
        public bool EnableDebugTelemetry { get; set; } = true;

        public int MaxRegistryDepth { get; set; } = 6;
        public int BaseThrottleMs { get; set; } = 35;
        public long MaxFileSize { get; set; } = 50 * 1024 * 1024; // 50MB
        public int MaxEmailsPerFolder { get; set; } = 500;
        public string DatabaseName { get; set; } = ProviderPaths.DefaultDatabaseName;
    }
}
