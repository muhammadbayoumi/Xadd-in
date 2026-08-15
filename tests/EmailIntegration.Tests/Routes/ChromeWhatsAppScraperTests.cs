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
        public void Harvest_FindsExplicitWhatsAppArtifactsAndIgnoresNoise()
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            try
            {
                string defaultProfile = Path.Combine(tempRoot, "Default");
                Directory.CreateDirectory(defaultProfile);

                // History contains a wa.me link.
                string historyDb = Path.Combine(defaultProfile, "History");
                CreateHistoryWithWaMe(historyDb);

                // Sessions contains a WhatsApp JID.
                string sessionsDir = Path.Combine(defaultProfile, "Sessions");
                Directory.CreateDirectory(sessionsDir);
                File.WriteAllText(
                    Path.Combine(sessionsDir, "session_1"),
                    "chat jid 15559876543@s.whatsapp.net ended");

                // IndexedDB contains both noise numeric IDs and one valid JID.
                string indexedDbDir = Path.Combine(
                    defaultProfile,
                    "IndexedDB",
                    "https_web.whatsapp.com_0.indexeddb.leveldb");
                Directory.CreateDirectory(indexedDbDir);
                File.WriteAllText(
                    Path.Combine(indexedDbDir, "000003.log"),
                    "whatsapp noise 000000124 and 003801189081252 but valid 15551112233@c.us");

                // LocalStorage contains a web.whatsapp.com send URL.
                string localStorageDir = Path.Combine(defaultProfile, "Local Storage", "leveldb");
                Directory.CreateDirectory(localStorageDir);
                File.WriteAllText(
                    Path.Combine(localStorageDir, "leveldb_1"),
                    "https://web.whatsapp.com/send?phone=1555222333444");

                var entries = ChromeWhatsAppScraper.Harvest(tempRoot, _logger, "test", CancellationToken.None).ToList();

                Assert.Equal(4, entries.Count);
                Assert.Contains(entries, e => e.Email == "15551234567");
                Assert.Contains(entries, e => e.Email == "15559876543");
                Assert.Contains(entries, e => e.Email == "15551112233");
                Assert.Contains(entries, e => e.Email == "1555222333444");
                Assert.DoesNotContain(entries, e => e.Email.Contains("000000124"));
                Assert.DoesNotContain(entries, e => e.Email.Contains("003801189081252"));
            }
            finally
            {
                try { Directory.Delete(tempRoot, recursive: true); } catch { /* cleanup best-effort */ }
            }
        }

        private static void CreateHistoryWithWaMe(string path)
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
            }
        }
    }
}
