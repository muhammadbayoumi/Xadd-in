using System;
using System.Data.SQLite;
using System.IO;
using System.Threading;
using mbiXaddin.EmailIntegration.Providers.Routes;
using Xunit;

namespace EmailIntegration.Tests.Routes
{
    public class OutlookWebRouteTests : ProviderTestBase
    {
        [Fact]
        public void Run_HarvestsOutlookWebEmails()
        {
            string tempLocal = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            string chromeDir = Path.Combine(tempLocal, @"Google\Chrome\User Data");
            string profileDir = Path.Combine(chromeDir, "Default");
            Directory.CreateDirectory(profileDir);

            string historyDb = Path.Combine(profileDir, "History");

            try
            {
                CreateHistoryDatabase(historyDb,
                    "https://outlook.office.com/mail/?email=outlook.user@contoso.com",
                    "outlook.user@contoso.com - Outlook");

                var route = new OutlookWebRoute
                {
                    LocalApplicationDataOverride = tempLocal
                };
                route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);

                Assert.Single(Storage.SavedEmails);
                Assert.Equal("outlook.user@contoso.com", Storage.SavedEmails[0].Email);
            }
            finally
            {
                CleanupDirectory(tempLocal);
            }
        }

        [Fact]
        public void Run_NonOutlookUrl_Ignored()
        {
            string tempLocal = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            string chromeDir = Path.Combine(tempLocal, @"Google\Chrome\User Data");
            string profileDir = Path.Combine(chromeDir, "Default");
            Directory.CreateDirectory(profileDir);

            string historyDb = Path.Combine(profileDir, "History");

            try
            {
                CreateHistoryDatabase(historyDb,
                    "https://example.com/?email=other.user@example.com",
                    "Example");

                var route = new OutlookWebRoute
                {
                    LocalApplicationDataOverride = tempLocal
                };
                route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);

                Assert.Empty(Storage.SavedEmails);
            }
            finally
            {
                CleanupDirectory(tempLocal);
            }
        }

        [Fact]
        public void Run_OwaLocalStorage_ExtractsIdentityNearOriginMarkersOnly()
        {
            string tempLocal = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            string profileDir = Path.Combine(tempLocal, @"Google\Chrome\User Data\Default");
            string localStorage = Path.Combine(profileDir, "Local Storage", "leveldb");
            Directory.CreateDirectory(localStorage);

            try
            {
                File.WriteAllText(
                    Path.Combine(localStorage, "000001.log"),
                    // Identity near an OWA origin marker, a GUID-prefixed artifact, a WhatsApp
                    // junk domain, and a far-away email.
                    "_https://outlook.cloud.microsoft\u0001user -muhammad.bayoumi@sapac.com.sa junk 11@c.us " +
                    "sedaccount-2f22c2b8-0384-449d-9829-a084d0ba3249-muhammad.bayoumi@sapac.com.sa " +
                    new string('x', 6000) + " faraway@unrelated-site.com");

                var route = new OutlookWebRoute
                {
                    LocalApplicationDataOverride = tempLocal
                };
                route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);

                Assert.Single(Storage.SavedEmails);
                Assert.Equal("muhammad.bayoumi@sapac.com.sa", Storage.SavedEmails[0].Email);
                Assert.Contains("leveldb", Storage.SavedEmails[0].Source);
            }
            finally
            {
                CleanupDirectory(tempLocal);
            }
        }

        [Fact]
        public void Run_HistoryWithCloudMicrosoftDomain_IsHarvested()
        {
            string tempLocal = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            string chromeDir = Path.Combine(tempLocal, @"Google\Chrome\User Data");
            string profileDir = Path.Combine(chromeDir, "Default");
            Directory.CreateDirectory(profileDir);

            string historyDb = Path.Combine(profileDir, "History");

            try
            {
                CreateHistoryDatabase(historyDb,
                    "https://outlook.cloud.microsoft/mail/?email=owa.user@contoso.com",
                    "owa.user@contoso.com - Outlook");

                var route = new OutlookWebRoute
                {
                    LocalApplicationDataOverride = tempLocal
                };
                route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);

                Assert.Contains(Storage.SavedEmails, e => e.Email == "owa.user@contoso.com");
            }
            finally
            {
                CleanupDirectory(tempLocal);
            }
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
