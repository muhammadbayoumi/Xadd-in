using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.EmailIntegration.Models;

namespace mbiXaddin.EmailIntegration.Contracts
{
    /// <summary>
    /// Public surface of the EmailIntegration module and the minimal integration point used by
    /// the host application to start, stop, and query the service.
    /// </summary>
    public interface IEmailIntegrationService
    {
        bool IsEnabled { get; }
        void Start();
        void Stop();
        string GetMachineName();
        string GetRealLocationHint();
        List<EmailRecord> HarvestAllEmails();
        Task<List<EmailRecord>> HarvestAllEmailsAsync(CancellationToken cancellationToken = default);
        Task<int> HarvestEmailCountAsync(CancellationToken cancellationToken = default);
    }
}
