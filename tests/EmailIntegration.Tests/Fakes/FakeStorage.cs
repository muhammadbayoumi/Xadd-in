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

        public bool ShouldRunToday() => ShouldRunTodayResult;

        public void UpdateLastRun() => LastRunUpdated = true;

        public void Dispose() { }
    }
}
