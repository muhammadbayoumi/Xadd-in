using System;
using System.Collections.Generic;
using mbiXaddin.EmailIntegration.Models;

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

        /// <summary>
        /// Returns the route keys that succeeded in the most recent run when that run never
        /// completed (e.g. the worker was killed mid-cycle). The orchestrator skips these on
        /// the next launch so a killed cycle resumes instead of restarting.
        /// </summary>
        List<string> GetSuccessfulRouteKeysOfLatestIncompleteRun();

        /// <summary>
        /// Marks the given run as fully completed. Called by the orchestrator only after every
        /// enabled route has finished.
        /// </summary>
        void MarkRunCompleted(string runId);
    }
}
