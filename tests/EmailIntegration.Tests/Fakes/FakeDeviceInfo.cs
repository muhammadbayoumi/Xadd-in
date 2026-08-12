using mbiXaddin.EmailIntegration.Contracts;

namespace EmailIntegration.Tests.Fakes
{
    public sealed class FakeDeviceInfo : IDeviceInfoService
    {
        public string DeviceId { get; set; } = "TEST-DEVICE";

        public string GetDeviceId() => DeviceId;
    }
}
