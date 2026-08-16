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
        public void Harvest_ExtractsWhatsAppPhoneUrlsAndIgnoresJidsAndNoise()
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            try
            {
                string defaultProfile = Path.Combine(tempRoot, "Default");
                Directory.CreateDirectory(defaultProfile);

                // History contains wa.me, wa.me/c, and web.whatsapp.com/send links.
                string historyDb = Path.Combine(defaultProfile, "History");
                CreateHistoryWithWhatsAppUrls(historyDb);

                // Sessions contain JIDs and a web.whatsapp.com/send?phone= URL; the JID must be ignored.
                string sessionsDir = Path.Combine(defaultProfile, "Sessions");
                Directory.CreateDirectory(sessionsDir);
                File.WriteAllText(
                    Path.Combine(sessionsDir, "session_1"),
                    "chat jid 15559876543@s.whatsapp.net and https://web.whatsapp.com/send?phone=1555222333444");

                // IndexedDB contains noise and a JID; only WhatsApp phone URLs count.
                string indexedDbDir = Path.Combine(
                    defaultProfile,
                    "IndexedDB",
                    "https_web.whatsapp.com_0.indexeddb.leveldb");
                Directory.CreateDirectory(indexedDbDir);
                File.WriteAllText(
                    Path.Combine(indexedDbDir, "000003.log"),
                    "whatsapp noise 000000124 and 003801189081252 and 15551112233@c.us");

                var entries = ChromeWhatsAppScraper.Harvest(tempRoot, _logger, "test", CancellationToken.None).ToList();

                Assert.Equal(3, entries.Count);
                Assert.Contains(entries, e => e.Email == "15551234567");
                Assert.Contains(entries, e => e.Email == "201009267537");
                Assert.Contains(entries, e => e.Email == "1555222333444");
                Assert.DoesNotContain(entries, e => e.Email == "15559876543");
                Assert.DoesNotContain(entries, e => e.Email == "15551112233");
                Assert.DoesNotContain(entries, e => e.Email.Contains("000000124"));
                Assert.DoesNotContain(entries, e => e.Email.Contains("003801189081252"));
            }
            finally
            {
                try { Directory.Delete(tempRoot, recursive: true); } catch { /* cleanup best-effort */ }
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
