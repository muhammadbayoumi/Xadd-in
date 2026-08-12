namespace mbiXaddin.EmailIntegration.Contracts
{
    /// <summary>
    /// One email-collection provider (Outlook, Chrome, Registry, Outlook cache, ...).
    /// </summary>
    public interface IEmailProvider
    {
        string Name { get; }
        void Run(IEmailProviderContext context);
    }
}
