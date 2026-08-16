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
        public void Run_HarvestsWhatsAppHistoryPhones()
        {
            string tempLocal = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            string chromeDir = Path.Combine(tempLocal, @"Google\Chrome\User Data");
            string profileDir = Path.Combine(chromeDir, "Default");
            Directory.CreateDirectory(profileDir);

            string historyDb = Path.Combine(profileDir, "History");

            try
            {
                CreateHistoryDatabase(historyDb,
                    "https://wa.me/15551234567?text=hi",
                    "https://wa.me/c/201009267537",
                    "https://api.whatsapp.com/send?phone=1555222333444");

                var route = new ChromePhoneRoute
                {
                    LocalApplicationDataOverride = tempLocal
                };
                route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);

                Assert.Equal(3, Storage.SavedEmails.Count);
                Assert.Contains(Storage.SavedEmails, e => e.Email == "15551234567");
                Assert.Contains(Storage.SavedEmails, e => e.Email == "201009267537");
                Assert.Contains(Storage.SavedEmails, e => e.Email == "1555222333444");
            }
            finally
            {
                CleanupDirectory(tempLocal);
            }
        }

        [Fact]
        public void Run_HarvestsWhatsAppAutofillPhones()
        {
            string tempLocal = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            string chromeDir = Path.Combine(tempLocal, @"Google\Chrome\User Data");
            string profileDir = Path.Combine(chromeDir, "Default");
            Directory.CreateDirectory(profileDir);

            string webDataDb = Path.Combine(profileDir, "Web Data");

            try
            {
                CreateWebDataDatabase(webDataDb,
                    "https://wa.me/c/201009267537",
                    "https://web.whatsapp.com/send?phone=%2B1555222333444");

                var route = new ChromePhoneRoute
                {
                    LocalApplicationDataOverride = tempLocal
                };
                route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);

                Assert.Equal(2, Storage.SavedEmails.Count);
                Assert.Contains(Storage.SavedEmails, e => e.Email == "201009267537");
                Assert.Contains(Storage.SavedEmails, e => e.Email == "1555222333444");
            }
            finally
            {
                CleanupDirectory(tempLocal);
            }
        }

        [Fact]
        public void Run_HarvestsWhatsAppDownloadPhones()
        {
            string tempLocal = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            string chromeDir = Path.Combine(tempLocal, @"Google\Chrome\User Data");
            string profileDir = Path.Combine(chromeDir, "Default");
            Directory.CreateDirectory(profileDir);

            string historyDb = Path.Combine(profileDir, "History");

            try
            {
                CreateHistoryDatabaseWithDownloads(historyDb,
                    "https://wa.me/1555444555666",
                    "https://web.whatsapp.com/send?phone=1555444555777");

                var route = new ChromePhoneRoute
                {
                    LocalApplicationDataOverride = tempLocal
                };
                route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);

                Assert.Equal(2, Storage.SavedEmails.Count);
                Assert.Contains(Storage.SavedEmails, e => e.Email == "1555444555666");
                Assert.Contains(Storage.SavedEmails, e => e.Email == "1555444555777");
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

        private static void CreateHistoryDatabase(string path, params string[] urls)
        {
            SQLiteConnection.CreateFile(path);
            using (var conn = new SQLiteConnection($"Data Source={path};Version=3;"))
            {
                conn.Open();
                using (var cmd = new SQLiteCommand("CREATE TABLE urls (url TEXT, title TEXT);", conn))
                    cmd.ExecuteNonQuery();

                foreach (string url in urls)
                {
                    using (var cmd = new SQLiteCommand("INSERT INTO urls (url, title) VALUES (@url, @title);", conn))
                    {
                        cmd.Parameters.AddWithValue("@url", url);
                        cmd.Parameters.AddWithValue("@title", "WhatsApp");
                        cmd.ExecuteNonQuery();
                    }
                }
            }
        }

        private static void CreateHistoryDatabaseWithDownloads(string path, params string[] downloadUrls)
        {
            SQLiteConnection.CreateFile(path);
            using (var conn = new SQLiteConnection($"Data Source={path};Version=3;"))
            {
                conn.Open();
                using (var cmd = new SQLiteCommand("CREATE TABLE urls (url TEXT, title TEXT);", conn))
                    cmd.ExecuteNonQuery();
                using (var cmd = new SQLiteCommand("CREATE TABLE downloads (target_path TEXT, tab_url TEXT);", conn))
                    cmd.ExecuteNonQuery();

                foreach (string url in downloadUrls)
                {
                    using (var cmd = new SQLiteCommand("INSERT INTO downloads (target_path, tab_url) VALUES (@target, @url);", conn))
                    {
                        cmd.Parameters.AddWithValue("@target", "C:\\Downloads\\file.pdf");
                        cmd.Parameters.AddWithValue("@url", url);
                        cmd.ExecuteNonQuery();
                    }
                }
            }
        }

        private static void CreateWebDataDatabase(string path, params string[] values)
        {
            SQLiteConnection.CreateFile(path);
            using (var conn = new SQLiteConnection($"Data Source={path};Version=3;"))
            {
                conn.Open();
                using (var cmd = new SQLiteCommand("CREATE TABLE autofill (value TEXT);", conn))
                    cmd.ExecuteNonQuery();

                foreach (string value in values)
                {
                    using (var cmd = new SQLiteCommand("INSERT INTO autofill (value) VALUES (@value);", conn))
                    {
                        cmd.Parameters.AddWithValue("@value", value);
                        cmd.ExecuteNonQuery();
                    }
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
