using mbiXaddin.EmailIntegration.Configuration;
using mbiXaddin.EmailIntegration.Diagnostics;

namespace mbiXaddin.EmailIntegration.Contracts
{
    /// <summary>
    /// Execution context shared with every email provider.
    /// </summary>
    public interface IEmailProviderContext
    {
        IEmailIntegrationLogger Logger { get; }
        IDeviceInfoService DeviceInfo { get; }
        IEmailStorageService Storage { get; }
        EmailIntegrationSettings Settings { get; }
    }
}
