using System;
using System.Collections.Generic;
using mbiXaddin.EmailIntegration.Models;
using mbiXaddin.EmailIntegration.Providers.Routes;

namespace mbiXaddin.EmailIntegration.Contracts
{
    /// <summary>
    /// Persistence abstraction for the email integration vault.
    /// </summary>
    public interface IEmailStorageService : IDisposable
    {
        void Initialize();
        void SaveEmail(string email, string vendor, string app, string engine, string category,
            string detail, string scope, string path);
        void SaveEmailBatch(IEnumerable<EmailHarvestEntry> entries);
        IEnumerable<EmailRecord> ReadEmails();
        int ReadEmailCount();
        bool ShouldRunToday();
        void UpdateLastRun();
        void SaveRouteMetrics(string runId, EmailRouteResult metrics);
    }
}
