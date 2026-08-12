using System;
using System.IO;
using System.Linq;
using EmailIntegration.Tests.Fakes;
using mbiXaddin.EmailIntegration.Configuration;
using mbiXaddin.EmailIntegration.Storage;
using Xunit;

namespace EmailIntegration.Tests
{
    public class SqliteEmailStorageTests : IDisposable
    {
        private readonly string _root;
        private readonly FakeLogger _logger;
        private readonly FakeDeviceInfo _deviceInfo;

        public SqliteEmailStorageTests()
        {
            _root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
            _logger = new FakeLogger();
            _deviceInfo = new FakeDeviceInfo();
        }

        public void Dispose()
        {
            try { Directory.Delete(_root, recursive: true); } catch { }
        }

        private SqliteEmailStorage CreateStorage(string dbName = "test.db")
        {
            return new SqliteEmailStorage(
                _logger,
                _deviceInfo,
                new FakePathResolver(_root),
                new EmailIntegrationSettings { DatabaseName = dbName });
        }

        [Fact]
        public void Initialize_CreatesDatabase()
        {
            var storage = CreateStorage();
            storage.Initialize();
            Assert.True(File.Exists(Path.Combine(_root, "test.db")));
        }

        [Fact]
        public void SaveEmailAndReadEmails_RoundTrip()
        {
            var storage = CreateStorage();
            storage.Initialize();

            storage.SaveEmail("user@example.com", "Vendor", "App", "TestEngine", "Category", "Detail", "Unclassified", "source");
            var emails = storage.ReadEmails().ToList();

            Assert.Single(emails);
            Assert.Equal("user@example.com", emails[0].Email);
            Assert.Equal("TestEngine", emails[0].Engine);
            Assert.Equal("source", emails[0].Source);
        }

        [Fact]
        public void SaveEmail_InvalidEmail_IsIgnored()
        {
            var storage = CreateStorage();
            storage.Initialize();

            storage.SaveEmail("not-an-email", "Vendor", "App", "TestEngine", "Category", "Detail", "Unclassified", "source");
            Assert.Empty(storage.ReadEmails());
        }

        [Fact]
        public void ShouldRunToday_InitiallyTrue()
        {
            var storage = CreateStorage();
            Assert.True(storage.ShouldRunToday());
        }

        [Fact]
        public void UpdateLastRun_ThenShouldRunToday_FalseUntilTomorrow()
        {
            var storage = CreateStorage();
            storage.Initialize();
            storage.UpdateLastRun();

            Assert.False(storage.ShouldRunToday());
        }
    }
}
