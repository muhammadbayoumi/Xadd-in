namespace mbiXaddin.EmailIntegration.Contracts
{
    /// <summary>
    /// Minimal device-info abstraction supplied by the host so the module does not depend on
    /// the host's fingerprint service.
    /// </summary>
    public interface IDeviceInfoService
    {
        string GetDeviceId();
    }
}
