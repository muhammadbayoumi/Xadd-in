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

        public IReadOnlyList<EmailRecord> SavedEmails => _emails;
        public bool Initialized { get; private set; }
        public bool ShouldRunTodayResult { get; set; } = true;
        public bool LastRunUpdated { get; private set; }

        public void Initialize() => Initialized = true;

        public void SaveEmail(string email, string vendor, string app, string engine, string category,
            string detail, string scope, string path)
        {
            if (string.IsNullOrWhiteSpace(email)) return;
            _emails.Add(new EmailRecord { Email = email, Engine = engine, Source = path });
        }

        public IEnumerable<EmailRecord> ReadEmails() => _emails.ToList();

        public bool ShouldRunToday() => ShouldRunTodayResult;

        public void UpdateLastRun() => LastRunUpdated = true;

        public void Dispose() { }
    }
}
