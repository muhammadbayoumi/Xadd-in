namespace mbiXaddin.EmailIntegration.Diagnostics
{
    /// <summary>
    /// Telemetry sink internal to the EmailIntegration module. Completely isolated from the host's
    /// telemetry pipeline; events are persisted locally for diagnostic inspection only.
    /// </summary>
    public interface IEmailIntegrationTelemetryService
    {
        void TrackEvent(string name, string category, string detail);
    }
}
