using System;
using System.Data.SQLite;
using System.IO;
using System.Linq;
using EmailIntegration.Tests.Fakes;
using mbiXaddin.EmailIntegration.Configuration;
using mbiXaddin.EmailIntegration.Constants;
using mbiXaddin.EmailIntegration.Contracts;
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
        public void SaveEmail_LegacySchemaWithoutEngineUniqueConstraint_MigratesAndSaves()
        {
            var dbName = "legacy.db";
            var dbPath = Path.Combine(_root, dbName);
            Directory.CreateDirectory(_root);

            // Create a legacy database with the old unique constraint (no engine column).
            string legacySql = @"CREATE TABLE IF NOT EXISTS IntelVault (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                machine_id TEXT,
                vendor TEXT,
                app_name TEXT,
                category TEXT,
                analysis_detail TEXT,
                scope TEXT,
                email TEXT,
                source_path TEXT,
                hit_count INTEGER DEFAULT 1,
                confidence_score INTEGER,
                first_discovery DATETIME DEFAULT CURRENT_TIMESTAMP,
                last_discovery DATETIME DEFAULT CURRENT_TIMESTAMP,
                UNIQUE(email, app_name, source_path));";

            using (var conn = new SQLiteConnection($"Data Source={dbPath};Version=3;"))
            {
                conn.Open();
                using (var cmd = new SQLiteCommand(legacySql, conn)) cmd.ExecuteNonQuery();
            }

            var storage = CreateStorage(dbName);
            storage.Initialize();

            // This should not throw the SQLite "ON CONFLICT clause does not match..." error.
            storage.SaveEmail("legacy@example.com", "Vendor", "App", "Engine", "Category", "Detail", "Unclassified", "source");

            var emails = storage.ReadEmails().ToList();
            Assert.Single(emails);
            Assert.Equal("legacy@example.com", emails[0].Email);
            Assert.Equal("Engine", emails[0].Engine);
        }

        [Fact]
        public void Initialize_DatabaseWithEngineColumnAlreadyPresent_MigratesAndSaves()
        {
            var dbName = "engine_present.db";
            var dbPath = Path.Combine(_root, dbName);

            // Simulate an intermediate database where the engine column exists but the unique
            // constraint does not include it. This reproduces the real-world state that caused
            // both the "duplicate column name: engine" and the "ON CONFLICT clause does not match"
            // SQLite errors before the migration system was introduced.
            using (var conn = new SQLiteConnection($"Data Source={dbPath};Version=3;"))
            {
                conn.Open();
                using (var cmd = new SQLiteCommand(@"
                    CREATE TABLE IF NOT EXISTS IntelVault (
                        id INTEGER PRIMARY KEY AUTOINCREMENT,
                        machine_id TEXT,
                        vendor TEXT,
                        app_name TEXT,
                        engine TEXT,
                        category TEXT,
                        analysis_detail TEXT,
                        scope TEXT,
                        email TEXT,
                        source_path TEXT,
                        hit_count INTEGER DEFAULT 1,
                        confidence_score INTEGER,
                        first_discovery DATETIME DEFAULT CURRENT_TIMESTAMP,
                        last_discovery DATETIME DEFAULT CURRENT_TIMESTAMP,
                        UNIQUE(email, app_name, source_path));", conn))
                    cmd.ExecuteNonQuery();
            }

            var storage = CreateStorage(dbName);
            storage.Initialize();

            storage.SaveEmail("engine_present@example.com", "Vendor", "App", "Engine", "Category", "Detail", "Unclassified", "source");

            var emails = storage.ReadEmails().ToList();
            Assert.Single(emails);
            Assert.Equal("engine_present@example.com", emails[0].Email);
            Assert.Equal("Engine", emails[0].Engine);
            Assert.DoesNotContain(_logger.Messages, m => m.StartsWith("ERROR"));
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

        [Fact]
        public void SaveEmail_PhoneCategory_BypassesEmailRegexAndStoresNumber()
        {
            var storage = CreateStorage();
            storage.Initialize();

            // A raw WhatsApp number does not match the email regex; the Phone category branch
            // in NormalizeEntry must keep it instead of rejecting it.
            storage.SaveEmail("201009267537", "WhatsApp", "WhatsApp", "WhatsApp",
                EmailClassification.Phone, "Contacts", "Personal", "https://wa.me/c/201009267537");

            var emails = storage.ReadEmails().ToList();
            Assert.Single(emails);
            Assert.Equal("201009267537", emails[0].Email);
        }

        [Fact]
        public void SaveEmail_PhoneCategory_TooShortNumber_IsIgnored()
        {
            var storage = CreateStorage();
            storage.Initialize();

            storage.SaveEmail("12345", "WhatsApp", "WhatsApp", "WhatsApp",
                EmailClassification.Phone, "Contacts", "Personal", "https://wa.me/12345");

            Assert.Empty(storage.ReadEmails());
        }

        [Fact]
        public void SaveEmail_DuplicateEntry_IncrementsHitCount()
        {
            var storage = CreateStorage();
            storage.Initialize();

            storage.SaveEmail("dup@example.com", "Vendor", "App", "Engine", "Category", "Detail", "Unclassified", "source");
            storage.SaveEmail("dup@example.com", "Vendor", "App", "Engine", "Category", "Detail", "Unclassified", "source");

            string dbPath = Path.Combine(_root, "test.db");
            using (var conn = new SQLiteConnection($"Data Source={dbPath};Version=3;ReadOnly=True;"))
            {
                conn.Open();
                using (var cmd = new SQLiteCommand("SELECT hit_count FROM IntelVault WHERE email='dup@example.com';", conn))
                {
                    object value = cmd.ExecuteScalar();
                    Assert.Equal(2L, (long)value);
                }
            }
        }

        [Fact]
        public void ReadEmailCount_MatchesSavedRowsWithoutMaterializingThem()
        {
            var storage = CreateStorage();
            storage.Initialize();

            Assert.Equal(0, storage.ReadEmailCount());

            storage.SaveEmail("one@example.com", "Vendor", "App", "Engine", "Category", "Detail", "Unclassified", "source");
            storage.SaveEmail("two@example.com", "Vendor", "App", "Engine", "Category", "Detail", "Unclassified", "source");

            Assert.Equal(2, storage.ReadEmailCount());
            Assert.Equal(storage.ReadEmails().Count(), storage.ReadEmailCount());
        }

        [Fact]
        public void SaveEmailBatch_LargerThanOneChunk_SavesEveryRow()
        {
            var storage = CreateStorage();
            storage.Initialize();

            // 250 rows crosses the 100-row chunk boundary used by the multi-row INSERT.
            var entries = Enumerable.Range(1, 250)
                .Select(i => new mbiXaddin.EmailIntegration.Models.EmailHarvestEntry
                {
                    Email = $"user{i}@example.com",
                    Vendor = "Vendor",
                    App = "App",
                    Engine = "Engine",
                    Category = "Category",
                    Detail = "Detail",
                    Scope = "Unclassified",
                    Path = "source"
                })
                .ToList();

            storage.SaveEmailBatch(entries);

            Assert.Equal(250, storage.ReadEmailCount());
        }

        [Fact]
        public void GetSuccessfulRouteKeysOfLatestIncompleteRun_NoMetrics_ReturnsEmpty()
        {
            var storage = CreateStorage();
            storage.Initialize();

            Assert.Empty(storage.GetSuccessfulRouteKeysOfLatestIncompleteRun());
        }

        [Fact]
        public void GetSuccessfulRouteKeysOfLatestIncompleteRun_IncompleteRun_ReturnsOnlySuccessfulKeys()
        {
            var storage = CreateStorage();
            storage.Initialize();

            storage.SaveRouteMetrics("run-1", new EmailRouteResult { RouteKey = "alpha", Success = true });
            storage.SaveRouteMetrics("run-1", new EmailRouteResult { RouteKey = "beta", Success = false });

            var keys = storage.GetSuccessfulRouteKeysOfLatestIncompleteRun();
            Assert.Single(keys);
            Assert.Equal("alpha", keys[0]);
        }

        [Fact]
        public void GetSuccessfulRouteKeysOfLatestIncompleteRun_CompletedRun_ReturnsEmpty()
        {
            var storage = CreateStorage();
            storage.Initialize();

            storage.SaveRouteMetrics("run-1", new EmailRouteResult { RouteKey = "alpha", Success = true });
            storage.MarkRunCompleted("run-1");

            Assert.Empty(storage.GetSuccessfulRouteKeysOfLatestIncompleteRun());
        }
    }
}
