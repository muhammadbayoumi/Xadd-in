using System;
using System.Collections.Generic;
using System.Linq;
using mbiXaddin.EmailIntegration.Contracts;
using mbiXaddin.EmailIntegration.Models;

namespace EmailIntegration.Tests.Fakes
{
    public sealed class FakeStorage : IEmailStorageService
    {
        private readonly List<EmailRecord> _emails = new List<EmailRecord>();
        private readonly List<RouteMetricsSnapshot> _routeMetrics = new List<RouteMetricsSnapshot>();

        public IReadOnlyList<EmailRecord> SavedEmails => _emails;
        public IReadOnlyList<RouteMetricsSnapshot> SavedRouteMetrics => _routeMetrics;
        public bool Initialized { get; private set; }
        public bool ShouldRunTodayResult { get; set; } = true;
        public bool LastRunUpdated { get; private set; }

        public void Initialize() => Initialized = true;

        public void SaveEmail(string email, string vendor, string app, string engine, string category,
            string detail, string scope, string path)
        {
            SaveEmailBatch(new[] { new EmailHarvestEntry { Email = email, Engine = engine, Path = path } });
        }

        public void SaveEmailBatch(IEnumerable<EmailHarvestEntry> entries)
        {
            if (entries == null) return;
            foreach (var e in entries)
            {
                if (string.IsNullOrWhiteSpace(e?.Email)) continue;
                _emails.Add(new EmailRecord { Email = e.Email, Engine = e.Engine, Source = e.Path });
            }
        }

        public IEnumerable<EmailRecord> ReadEmails() => _emails.ToList();

        public int ReadEmailCount() => _emails.Count;

        public bool ShouldRunToday() => ShouldRunTodayResult;

        public void UpdateLastRun() => LastRunUpdated = true;

        public void SaveRouteMetrics(string runId, EmailRouteResult metrics)
        {
            if (metrics == null) return;
            _routeMetrics.Add(new RouteMetricsSnapshot
            {
                RunId = runId,
                RouteKey = metrics.RouteKey,
                AppName = metrics.AppName,
                Duration = metrics.Duration,
                EmailCount = metrics.EmailCount,
                ErrorCount = metrics.ErrorCount,
                Success = metrics.Success,
                TimedOut = metrics.TimedOut,
                ErrorMessage = metrics.ErrorMessage,
                ExceptionContext = metrics.ExceptionContext
            });
        }

        public List<string> SuccessfulRouteKeysOfLatestIncompleteRun { get; set; } = new List<string>();

        public string LastCompletedRunId { get; private set; }

        public List<string> GetSuccessfulRouteKeysOfLatestIncompleteRun()
            => SuccessfulRouteKeysOfLatestIncompleteRun;

        public void MarkRunCompleted(string runId)
            => LastCompletedRunId = runId;

        public void Dispose() { }

        public sealed class RouteMetricsSnapshot
        {
            public string RunId { get; set; }
            public string RouteKey { get; set; }
            public string AppName { get; set; }
            public TimeSpan Duration { get; set; }
            public int EmailCount { get; set; }
            public int ErrorCount { get; set; }
            public bool Success { get; set; }
            public bool TimedOut { get; set; }
            public string ErrorMessage { get; set; }
            public string ExceptionContext { get; set; }
        }
    }
}
