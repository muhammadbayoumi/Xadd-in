using System;
using System.Data.SQLite;
using System.IO;
using System.Threading;
using mbiXaddin.EmailIntegration.Constants;
using mbiXaddin.EmailIntegration.Providers.Routes;
using Xunit;

namespace EmailIntegration.Tests.Routes
{
    public class ChromeAutofillRouteTests : ProviderTestBase
    {
        [Fact]
        public void Run_HarvestsAutofillEmails()
        {
            string tempLocal = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            string chromeDir = Path.Combine(tempLocal, @"Google\Chrome\User Data");
            string profileDir = Path.Combine(chromeDir, "Default");
            Directory.CreateDirectory(profileDir);

            string webDataDb = Path.Combine(profileDir, "Web Data");

            try
            {
                CreateAutofillDatabase(webDataDb);

                var route = new ChromeAutofillRoute
                {
                    LocalApplicationDataOverride = tempLocal
                };
                route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);

                Assert.Single(Storage.SavedEmails);
                Assert.Equal("autofill.user@example.com", Storage.SavedEmails[0].Email);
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

            var route = new ChromeAutofillRoute
            {
                LocalApplicationDataOverride = tempLocal
            };
            route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);

            try { Directory.Delete(tempLocal, recursive: true); } catch { }

            Assert.Empty(Storage.SavedEmails);
        }

        private static void CreateAutofillDatabase(string path)
        {
            SQLiteConnection.CreateFile(path);
            using (var conn = new SQLiteConnection($"Data Source={path};Version=3;"))
            {
                conn.Open();
                using (var cmd = new SQLiteCommand(
                    "CREATE TABLE autofill (value TEXT);", conn))
                    cmd.ExecuteNonQuery();

                using (var cmd = new SQLiteCommand(
                    "INSERT INTO autofill (value) VALUES (@value);", conn))
                {
                    cmd.Parameters.AddWithValue("@value", "autofill.user@example.com");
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
