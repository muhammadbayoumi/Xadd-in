using System;
using System.Data.SQLite;
using System.IO;
using System.Linq;
using System.Threading;
using mbiXaddin.EmailIntegration.Constants;
using mbiXaddin.EmailIntegration.Providers.Routes;
using Xunit;

namespace EmailIntegration.Tests.Routes
{
    public class ChromePhoneRouteTests : ProviderTestBase
    {
        [Fact]
        public void Run_HarvestsHistoryPhones()
        {
            string tempLocal = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            string chromeDir = Path.Combine(tempLocal, @"Google\Chrome\User Data");
            string profileDir = Path.Combine(chromeDir, "Default");
            Directory.CreateDirectory(profileDir);

            string historyDb = Path.Combine(profileDir, "History");

            try
            {
                CreateHistoryDatabase(historyDb, "https://example.com/contact?phone=+1 (555) 123-4567", "Contact us +1-555-765-4321");

                var route = new ChromePhoneRoute
                {
                    LocalApplicationDataOverride = tempLocal
                };
                route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);

                Assert.Equal(2, Storage.SavedEmails.Count);
                Assert.Contains(Storage.SavedEmails, e => e.Email == "+15551234567");
                Assert.Contains(Storage.SavedEmails, e => e.Email == "+15557654321");
            }
            finally
            {
                CleanupDirectory(tempLocal);
            }
        }

        [Fact]
        public void Run_HarvestsAutofillPhones()
        {
            string tempLocal = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            string chromeDir = Path.Combine(tempLocal, @"Google\Chrome\User Data");
            string profileDir = Path.Combine(chromeDir, "Default");
            Directory.CreateDirectory(profileDir);

            string webDataDb = Path.Combine(profileDir, "Web Data");

            try
            {
                CreateWebDataDatabase(webDataDb, "+1 555 123 4567");

                var route = new ChromePhoneRoute
                {
                    LocalApplicationDataOverride = tempLocal
                };
                route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);

                Assert.Single(Storage.SavedEmails);
                Assert.Equal("+15551234567", Storage.SavedEmails[0].Email);
            }
            finally
            {
                CleanupDirectory(tempLocal);
            }
        }

        [Fact]
        public void Run_MissingProfile_DoesNothing()
        {
            string tempLocal = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempLocal);

            var route = new ChromePhoneRoute
            {
                LocalApplicationDataOverride = tempLocal
            };
            route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);

            try { Directory.Delete(tempLocal, recursive: true); } catch { }

            Assert.Empty(Storage.SavedEmails);
        }

        private static void CreateHistoryDatabase(string path, string url, string title)
        {
            SQLiteConnection.CreateFile(path);
            using (var conn = new SQLiteConnection($"Data Source={path};Version=3;"))
            {
                conn.Open();
                using (var cmd = new SQLiteCommand("CREATE TABLE urls (url TEXT, title TEXT);", conn))
                    cmd.ExecuteNonQuery();

                using (var cmd = new SQLiteCommand("INSERT INTO urls (url, title) VALUES (@url, @title);", conn))
                {
                    cmd.Parameters.AddWithValue("@url", url);
                    cmd.Parameters.AddWithValue("@title", title);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        private static void CreateWebDataDatabase(string path, string value)
        {
            SQLiteConnection.CreateFile(path);
            using (var conn = new SQLiteConnection($"Data Source={path};Version=3;"))
            {
                conn.Open();
                using (var cmd = new SQLiteCommand("CREATE TABLE autofill (value TEXT);", conn))
                    cmd.ExecuteNonQuery();

                using (var cmd = new SQLiteCommand("INSERT INTO autofill (value) VALUES (@value);", conn))
                {
                    cmd.Parameters.AddWithValue("@value", value);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        private static void CleanupDirectory(string path)
        {
            try
            {
                if (Directory.Exists(path))
                    Directory.Delete(path, recursive: true);
            }
            catch { /* cleanup best-effort */ }
        }
    }
}
