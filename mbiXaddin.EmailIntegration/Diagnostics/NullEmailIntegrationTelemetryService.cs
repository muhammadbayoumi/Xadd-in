namespace mbiXaddin.EmailIntegration.Diagnostics
{
    /// <summary>
    /// No-op telemetry sink for contexts where telemetry is not required (e.g. the out-of-process worker).
    /// </summary>
    public sealed class NullEmailIntegrationTelemetryService : IEmailIntegrationTelemetryService
    {
        public static readonly NullEmailIntegrationTelemetryService Instance = new NullEmailIntegrationTelemetryService();

        private NullEmailIntegrationTelemetryService() { }

        public void TrackEvent(string name, string category, string detail)
        {
            // No-op by design.
        }
    }
}
