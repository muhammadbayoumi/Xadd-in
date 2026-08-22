using System;
using System.Data.SQLite;
using System.IO;
using System.Linq;
using System.Threading;
using EmailIntegration.Tests.Fakes;
using mbiXaddin.EmailIntegration.Infrastructure;
using Xunit;

namespace EmailIntegration.Tests.Routes
{
    public class ChromeWhatsAppScraperTests
    {
        private readonly FakeLogger _logger = new FakeLogger();

        [Fact]
        public void Harvest_ExtractsWhatsAppPhoneUrls_AndTrustedJids_AndIgnoresNoise()
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            try
            {
                string defaultProfile = Path.Combine(tempRoot, "Default");
                Directory.CreateDirectory(defaultProfile);

                // History contains wa.me, wa.me/c, and web.whatsapp.com/send links.
                string historyDb = Path.Combine(defaultProfile, "History");
                CreateHistoryWithWhatsAppUrls(historyDb);

                // Sessions contain a JID and a web.whatsapp.com/send?phone= URL; the JID must be
                // ignored because Sessions is not WhatsApp-owned storage.
                string sessionsDir = Path.Combine(defaultProfile, "Sessions");
                Directory.CreateDirectory(sessionsDir);
                File.WriteAllText(
                    Path.Combine(sessionsDir, "session_1"),
                    "chat jid 15559876543@s.whatsapp.net and https://web.whatsapp.com/send?phone=1555222333444");

                // IndexedDB is WhatsApp-owned storage: its phone JID is trusted and extracted;
                // the loose noise numbers are still ignored.
                string indexedDbDir = Path.Combine(
                    defaultProfile,
                    "IndexedDB",
                    "https_web.whatsapp.com_0.indexeddb.leveldb");
                Directory.CreateDirectory(indexedDbDir);
                File.WriteAllText(
                    Path.Combine(indexedDbDir, "000003.log"),
                    "whatsapp noise 000000124 and 003801189081252 and 15551112233@c.us");

                var entries = ChromeWhatsAppScraper.Harvest(tempRoot, _logger, "test", CancellationToken.None).ToList();

                Assert.Equal(4, entries.Count);
                Assert.Contains(entries, e => e.Email == "15551234567");
                Assert.Contains(entries, e => e.Email == "201009267537");
                Assert.Contains(entries, e => e.Email == "1555222333444");
                Assert.Contains(entries, e => e.Email == "15551112233"); // trusted JID from IndexedDB
                Assert.DoesNotContain(entries, e => e.Email == "15559876543"); // JID in untrusted Sessions
                Assert.DoesNotContain(entries, e => e.Email.Contains("000000124"));
                Assert.DoesNotContain(entries, e => e.Email.Contains("003801189081252"));
            }
            finally
            {
                try { Directory.Delete(tempRoot, recursive: true); } catch { /* cleanup best-effort */ }
            }
        }

        [Fact]
        public void Harvest_CancellationRequested_ReturnsCollectedEntriesWithoutThrowing()
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            try
            {
                string defaultProfile = Path.Combine(tempRoot, "Default");
                Directory.CreateDirectory(defaultProfile);
                CreateHistoryWithWhatsAppUrls(Path.Combine(defaultProfile, "History"));

                var cts = new CancellationTokenSource();
                cts.Cancel();

                // The contract: cancellation never throws out of Harvest; whatever was already
                // collected is returned and a warning is logged.
                var entries = ChromeWhatsAppScraper.Harvest(tempRoot, _logger, "test", cts.Token).ToList();

                Assert.Empty(entries);
                Assert.Contains(_logger.Messages, m => m.StartsWith("WARN|") && m.Contains("canceled"));
            }
            finally
            {
                try { Directory.Delete(tempRoot, recursive: true); } catch { /* cleanup best-effort */ }
            }
        }

        [Fact]
        public void Harvest_SourceDatabaseMissingExpectedTable_SkipsItAndKeepsOtherResults()
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            try
            {
                string profile = Path.Combine(tempRoot, "Default");
                Directory.CreateDirectory(profile);
                CreateHistoryWithWhatsAppUrls(Path.Combine(profile, "History"));

                // "Top Sites" exists but lacks the top_sites table (older Chrome schema).
                string topSites = Path.Combine(profile, "Top Sites");
                SQLiteConnection.CreateFile(topSites);
                using (var conn = new SQLiteConnection($"Data Source={topSites};Version=3;"))
                {
                    conn.Open();
                    using (var cmd = new SQLiteCommand("CREATE TABLE meta (key LONGVARCHAR, value LONGVARCHAR);", conn))
                        cmd.ExecuteNonQuery();
                }

                var entries = ChromeWhatsAppScraper.Harvest(tempRoot, _logger, "test", CancellationToken.None).ToList();

                Assert.Equal(3, entries.Count);
            }
            finally
            {
                try { Directory.Delete(tempRoot, recursive: true); } catch { /* cleanup best-effort */ }
            }
        }

        [Fact]
        public void Harvest_ProfileWithOnlyHistory_SkipsMissingSourcesSilently()
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            try
            {
                string profile = Path.Combine(tempRoot, "Default");
                Directory.CreateDirectory(profile);
                CreateHistoryWithWhatsAppUrls(Path.Combine(profile, "History"));

                var entries = ChromeWhatsAppScraper.Harvest(tempRoot, _logger, "test", CancellationToken.None).ToList();

                Assert.Equal(3, entries.Count);
                Assert.DoesNotContain(_logger.Messages, m => m.StartsWith("ERROR|"));
            }
            finally
            {
                try { Directory.Delete(tempRoot, recursive: true); } catch { /* cleanup best-effort */ }
            }
        }

        [Fact]
        public void Harvest_WhatsAppIndexedDb_ExtractsPhoneJidsOnlyFromTrustedStorage()
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            try
            {
                string profile = Path.Combine(tempRoot, "Default");
                string indexedDbDir = Path.Combine(
                    profile, "IndexedDB", "https_web.whatsapp.com_0.indexeddb.leveldb");
                Directory.CreateDirectory(indexedDbDir);

                // Trusted WhatsApp storage: real phone JIDs, a LID, a group, and a fragment.
                File.WriteAllText(
                    Path.Combine(indexedDbDir, "000003.log"),
                    "chat 966503359422@c.us and 12197860268@s.whatsapp.net plus 1503507042392@lid and 363372473660781@g.us and 03359422@c.us");

                // Same JID in an UNtrusted location (Sessions) must be ignored.
                string sessionsDir = Path.Combine(profile, "Sessions");
                Directory.CreateDirectory(sessionsDir);
                File.WriteAllText(
                    Path.Combine(sessionsDir, "session_1"),
                    "201009267537@c.us");

                var entries = ChromeWhatsAppScraper.Harvest(tempRoot, _logger, "test", CancellationToken.None).ToList();

                Assert.Equal(2, entries.Count);
                Assert.Contains(entries, e => e.Email == "966503359422");
                Assert.Contains(entries, e => e.Email == "12197860268");
                Assert.DoesNotContain(entries, e => e.Email.Contains("1503507042392")); // @lid
                Assert.DoesNotContain(entries, e => e.Email.Contains("363372473660781")); // @g.us
                Assert.DoesNotContain(entries, e => e.Email == "03359422"); // too short
                Assert.DoesNotContain(entries, e => e.Email.Contains("201009267537")); // untrusted source
            }
            finally
            {
                try { Directory.Delete(tempRoot, recursive: true); } catch { /* cleanup best-effort */ }
            }
        }

        [Fact]
        public void Harvest_ExtractsFromAdditionalChromeSources()        {
            string tempRoot = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            try
            {
                string profile = Path.Combine(tempRoot, "Default");
                Directory.CreateDirectory(profile);

                CreateShortcutsDatabase(Path.Combine(profile, "Shortcuts"), "https://wa.me/1555444555666");
                CreateTopSitesDatabase(Path.Combine(profile, "Top Sites"), "https://web.whatsapp.com/send?phone=1555444555777");
                CreateFaviconsDatabase(Path.Combine(profile, "Favicons"), "https://wa.me/c/1555444555888");
                CreateLoginDataDatabase(Path.Combine(profile, "Login Data"), "https://api.whatsapp.com/send?phone=1555444555999");
                CreateNetworkActionPredictorDatabase(Path.Combine(profile, "Network Action Predictor"), "https://wa.me/1555444556000");
                File.WriteAllText(Path.Combine(profile, "Bookmarks"), @"{""roots"":{""bookmark_bar"":{""children"":[{""url"":""https://wa.me/1555444556111""}]}}}");
                File.WriteAllText(Path.Combine(profile, "Preferences"), @"{""homepage"":""https://web.whatsapp.com/send?phone=1555444556222""}");

                var entries = ChromeWhatsAppScraper.Harvest(tempRoot, _logger, "test", CancellationToken.None).ToList();

                Assert.Equal(7, entries.Count);
                Assert.Contains(entries, e => e.Email == "1555444555666");
                Assert.Contains(entries, e => e.Email == "1555444555777");
                Assert.Contains(entries, e => e.Email == "1555444555888");
                Assert.Contains(entries, e => e.Email == "1555444555999");
                Assert.Contains(entries, e => e.Email == "1555444556000");
                Assert.Contains(entries, e => e.Email == "1555444556111");
                Assert.Contains(entries, e => e.Email == "1555444556222");
            }
            finally
            {
                try { Directory.Delete(tempRoot, recursive: true); } catch { /* cleanup best-effort */ }
            }
        }

        private static void CreateShortcutsDatabase(string path, string url)
        {
            SQLiteConnection.CreateFile(path);
            using (var conn = new SQLiteConnection($"Data Source={path};Version=3;"))
            {
                conn.Open();
                using (var cmd = new SQLiteCommand("CREATE TABLE omni_box_shortcuts (url TEXT);", conn))
                    cmd.ExecuteNonQuery();
                using (var cmd = new SQLiteCommand("INSERT INTO omni_box_shortcuts (url) VALUES (@url);", conn))
                {
                    cmd.Parameters.AddWithValue("@url", url);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        private static void CreateTopSitesDatabase(string path, string url)
        {
            SQLiteConnection.CreateFile(path);
            using (var conn = new SQLiteConnection($"Data Source={path};Version=3;"))
            {
                conn.Open();
                using (var cmd = new SQLiteCommand("CREATE TABLE top_sites (url TEXT, url_rank INTEGER, title TEXT);", conn))
                    cmd.ExecuteNonQuery();
                using (var cmd = new SQLiteCommand("INSERT INTO top_sites (url, url_rank, title) VALUES (@url, 1, 'WhatsApp');", conn))
                {
                    cmd.Parameters.AddWithValue("@url", url);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        private static void CreateFaviconsDatabase(string path, string url)
        {
            SQLiteConnection.CreateFile(path);
            using (var conn = new SQLiteConnection($"Data Source={path};Version=3;"))
            {
                conn.Open();
                using (var cmd = new SQLiteCommand("CREATE TABLE favicons (url TEXT);", conn))
                    cmd.ExecuteNonQuery();
                using (var cmd = new SQLiteCommand("INSERT INTO favicons (url) VALUES (@url);", conn))
                {
                    cmd.Parameters.AddWithValue("@url", url);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        private static void CreateLoginDataDatabase(string path, string url)
        {
            SQLiteConnection.CreateFile(path);
            using (var conn = new SQLiteConnection($"Data Source={path};Version=3;"))
            {
                conn.Open();
                using (var cmd = new SQLiteCommand("CREATE TABLE logins (origin_url TEXT);", conn))
                    cmd.ExecuteNonQuery();
                using (var cmd = new SQLiteCommand("INSERT INTO logins (origin_url) VALUES (@url);", conn))
                {
                    cmd.Parameters.AddWithValue("@url", url);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        private static void CreateNetworkActionPredictorDatabase(string path, string url)
        {
            SQLiteConnection.CreateFile(path);
            using (var conn = new SQLiteConnection($"Data Source={path};Version=3;"))
            {
                conn.Open();
                using (var cmd = new SQLiteCommand("CREATE TABLE network_action_predictor (url TEXT);", conn))
                    cmd.ExecuteNonQuery();
                using (var cmd = new SQLiteCommand("INSERT INTO network_action_predictor (url) VALUES (@url);", conn))
                {
                    cmd.Parameters.AddWithValue("@url", url);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        private static void CreateHistoryWithWhatsAppUrls(string path)
        {
            SQLiteConnection.CreateFile(path);
            using (var conn = new SQLiteConnection($"Data Source={path};Version=3;"))
            {
                conn.Open();
                using (var cmd = new SQLiteCommand("CREATE TABLE urls (url TEXT, title TEXT);", conn))
                    cmd.ExecuteNonQuery();

                using (var cmd = new SQLiteCommand("INSERT INTO urls (url, title) VALUES (@url, @title);", conn))
                {
                    cmd.Parameters.AddWithValue("@url", "https://wa.me/15551234567?text=hi");
                    cmd.Parameters.AddWithValue("@title", "WhatsApp");
                    cmd.ExecuteNonQuery();
                }

                using (var cmd = new SQLiteCommand("INSERT INTO urls (url, title) VALUES (@url, @title);", conn))
                {
                    cmd.Parameters.AddWithValue("@url", "https://wa.me/c/201009267537?text=hello");
                    cmd.Parameters.AddWithValue("@title", "WhatsApp Egypt");
                    cmd.ExecuteNonQuery();
                }

                using (var cmd = new SQLiteCommand("INSERT INTO urls (url, title) VALUES (@url, @title);", conn))
                {
                    cmd.Parameters.AddWithValue("@url", "https://web.whatsapp.com/send?phone=%2B1555222333444&text=hi");
                    cmd.Parameters.AddWithValue("@title", "WhatsApp Web");
                    cmd.ExecuteNonQuery();
                }
            }
        }
    }
}
