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
    public class ChromeVaultRouteTests : ProviderTestBase
    {
        [Fact]
        public void Run_HarvestsVaultEmails()
        {
            string tempLocal = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            string chromeDir = Path.Combine(tempLocal, @"Google\Chrome\User Data");
            string profileDir = Path.Combine(chromeDir, "Default");
            Directory.CreateDirectory(profileDir);

            string localStateFile = Path.Combine(chromeDir, "Local State");
            string loginDb = Path.Combine(profileDir, "Login Data");

            try
            {
                File.WriteAllText(localStateFile, "{\"os_crypt\":{}}");
                CreateLoginDatabase(loginDb);

                var route = new ChromeVaultRoute
                {
                    LocalApplicationDataOverride = tempLocal
                };
                route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);

                Assert.Single(Storage.SavedEmails);
                Assert.Equal("chrome.user@example.com", Storage.SavedEmails[0].Email);
                Assert.Equal(EmailClassification.Chrome, Storage.SavedEmails[0].Engine);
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

            var route = new ChromeVaultRoute
            {
                LocalApplicationDataOverride = tempLocal
            };
            route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);

            try { Directory.Delete(tempLocal, recursive: true); } catch { }

            Assert.Empty(Storage.SavedEmails);
        }

        private static void CreateLoginDatabase(string path)
        {
            SQLiteConnection.CreateFile(path);
            using (var conn = new SQLiteConnection($"Data Source={path};Version=3;"))
            {
                conn.Open();
                using (var cmd = new SQLiteCommand(
                    "CREATE TABLE logins (username_value TEXT, origin_url TEXT);", conn))
                    cmd.ExecuteNonQuery();

                using (var cmd = new SQLiteCommand(
                    "INSERT INTO logins (username_value, origin_url) VALUES (@user, @url);", conn))
                {
                    cmd.Parameters.AddWithValue("@user", "chrome.user@example.com");
                    cmd.Parameters.AddWithValue("@url", "https://example.com/login");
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
