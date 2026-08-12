using EmailIntegration.Tests.Fakes;
using mbiXaddin.EmailIntegration.Configuration;
using mbiXaddin.EmailIntegration.Contracts;
using mbiXaddin.EmailIntegration.Diagnostics;
using mbiXaddin.EmailIntegration.Services;

namespace EmailIntegration.Tests
{
    public abstract class ProviderTestBase
    {
        protected FakeLogger Logger { get; } = new FakeLogger();
        protected FakeDeviceInfo DeviceInfo { get; } = new FakeDeviceInfo();
        protected FakeStorage Storage { get; } = new FakeStorage();
        protected EmailIntegrationSettings Settings { get; } = new EmailIntegrationSettings();

        protected IEmailProviderContext CreateContext()
            => new EmailProviderContext(Logger, DeviceInfo, Storage, Settings);
    }
}
