using mbiXaddin.EmailIntegration.Contracts;
using mbiXaddin.Infrastructure.Security;

namespace mbiXaddin.EmailIntegration.Boot
{
    /// <summary>
    /// Bridges the module's device-info contract to the host's fingerprint service.
    /// </summary>
    public sealed class EmailIntegrationDeviceInfoAdapter : IDeviceInfoService
    {
        private readonly IDeviceFingerprintService _fingerprint;

        public EmailIntegrationDeviceInfoAdapter(IDeviceFingerprintService fingerprint)
        {
            _fingerprint = fingerprint;
        }

        public string GetDeviceId()
            => _fingerprint?.GetDeviceID();
    }
}
