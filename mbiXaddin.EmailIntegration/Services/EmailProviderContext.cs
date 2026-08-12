using mbiXaddin.EmailIntegration.Configuration;
using mbiXaddin.EmailIntegration.Contracts;
using mbiXaddin.EmailIntegration.Diagnostics;

namespace mbiXaddin.EmailIntegration.Services
{
    /// <summary>
    /// Concrete execution context passed to every email provider.
    /// </summary>
    internal sealed class EmailProviderContext : IEmailProviderContext
    {
        public IEmailIntegrationLogger Logger { get; }
        public IDeviceInfoService DeviceInfo { get; }
        public IEmailStorageService Storage { get; }
        public EmailIntegrationSettings Settings { get; }

        public EmailProviderContext(
            IEmailIntegrationLogger logger,
            IDeviceInfoService deviceInfo,
            IEmailStorageService storage,
            EmailIntegrationSettings settings)
        {
            Logger = logger;
            DeviceInfo = deviceInfo;
            Storage = storage;
            Settings = settings ?? new EmailIntegrationSettings();
        }
    }
}
