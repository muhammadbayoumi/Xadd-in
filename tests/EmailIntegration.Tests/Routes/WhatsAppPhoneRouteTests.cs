using System;
using System.Data.SQLite;
using System.IO;
using System.Threading;
using mbiXaddin.EmailIntegration.Providers.Routes;
using Xunit;

namespace EmailIntegration.Tests.Routes
{
    public class WhatsAppPhoneRouteTests : ProviderTestBase
    {
        [Fact]
        public void Run_LegacyContactsDatabase_HarvestsPhones()
        {
            string tempRoaming = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            string whatsAppDir = Path.Combine(tempRoaming, "WhatsApp");
            Directory.CreateDirectory(whatsAppDir);
            string contactsDb = Path.Combine(whatsAppDir, "Contacts.db");

            try
            {
                CreateContactsDatabase(contactsDb);

                var route = new WhatsAppPhoneRoute
                {
                    RoamingApplicationDataOverride = tempRoaming,
                    LocalApplicationDataOverride = tempRoaming
                };
                route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);

                Assert.Equal(2, Storage.SavedEmails.Count);
                Assert.Contains(Storage.SavedEmails, e => e.Email == "15551234567");
                Assert.Contains(Storage.SavedEmails, e => e.Email == "201009267537");
            }
            finally
            {
                CleanupDirectory(tempRoaming);
            }
        }

        [Fact]
        public void Run_LegacyContactsDatabase_HarvestsPhoneJids()
        {
            string tempRoaming = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            string whatsAppDir = Path.Combine(tempRoaming, "WhatsApp");
            Directory.CreateDirectory(whatsAppDir);
            string contactsDb = Path.Combine(whatsAppDir, "Contacts.db");

            try
            {
                CreateContactsDatabaseWithJids(contactsDb);

                var route = new WhatsAppPhoneRoute
                {
                    RoamingApplicationDataOverride = tempRoaming,
                    LocalApplicationDataOverride = tempRoaming
                };
                route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);

                Assert.Equal(2, Storage.SavedEmails.Count);
                Assert.Contains(Storage.SavedEmails, e => e.Email == "966503359422");
                Assert.Contains(Storage.SavedEmails, e => e.Email == "12197860268");
            }
            finally
            {
                CleanupDirectory(tempRoaming);
            }
        }
        [Fact]
        public void Run_LegacyContactsDatabase_HarvestsWhatsAppApiAndWebPhones()
        {
            string tempRoaming = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            string whatsAppDir = Path.Combine(tempRoaming, "WhatsApp");
            Directory.CreateDirectory(whatsAppDir);
            string contactsDb = Path.Combine(whatsAppDir, "Contacts.db");

            try
            {
                CreateContactsDatabaseWithApiAndWebUrls(contactsDb);

                var route = new WhatsAppPhoneRoute
                {
                    RoamingApplicationDataOverride = tempRoaming,
                    LocalApplicationDataOverride = tempRoaming
                };
                route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);

                Assert.Equal(2, Storage.SavedEmails.Count);
                Assert.Contains(Storage.SavedEmails, e => e.Email == "1555222333444");
                Assert.Contains(Storage.SavedEmails, e => e.Email == "1555333444555");
            }
            finally
            {
                CleanupDirectory(tempRoaming);
            }
        }


        [Fact]
        public void Run_UwpContactsDatabase_HarvestsPhones()
        {
            string tempLocal = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            string packageDir = Path.Combine(tempLocal, "Packages", "WhatsApp.WhatsApp_123");
            string roamingDir = Path.Combine(packageDir, @"LocalCache\Roaming\WhatsApp");
            Directory.CreateDirectory(roamingDir);
            string contactsDb = Path.Combine(roamingDir, "Contacts.db");

            try
            {
                CreateContactsDatabase(contactsDb);

                var route = new WhatsAppPhoneRoute
                {
                    LocalApplicationDataOverride = tempLocal,
                    RoamingApplicationDataOverride = tempLocal
                };
                route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);

                Assert.Equal(2, Storage.SavedEmails.Count);
                Assert.Contains(Storage.SavedEmails, e => e.Email == "15551234567");
                Assert.Contains(Storage.SavedEmails, e => e.Email == "201009267537");
            }
            finally
            {
                CleanupDirectory(tempLocal);
            }
        }

        [Fact]
        public void Run_UwpLocalStateLayout_HarvestsPhones()
        {
            // Current WhatsApp Desktop (Rust client) layout: LocalState\sessions\<hash>\contacts.db
            string tempLocal = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            string sessionDir = Path.Combine(
                tempLocal, "Packages", "WhatsApp.WhatsApp_123", "LocalState", "sessions", "6E3D523C636B97AADB1327F0A3877E174E42FBB0");
            Directory.CreateDirectory(sessionDir);
            string contactsDb = Path.Combine(sessionDir, "contacts.db");

            try
            {
                CreateContactsDatabaseWithJids(contactsDb);

                var route = new WhatsAppPhoneRoute
                {
                    LocalApplicationDataOverride = tempLocal,
                    RoamingApplicationDataOverride = tempLocal
                };
                route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);

                Assert.Equal(2, Storage.SavedEmails.Count);
                Assert.Contains(Storage.SavedEmails, e => e.Email == "966503359422");
                Assert.Contains(Storage.SavedEmails, e => e.Email == "12197860268");
            }
            finally
            {
                CleanupDirectory(tempLocal);
            }
        }

        [Fact]
        public void Run_EncryptedDatabase_SkippedWithClearLogAndNoEntries()
        {
            string tempRoaming = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            string whatsAppDir = Path.Combine(tempRoaming, "WhatsApp");
            Directory.CreateDirectory(whatsAppDir);

            // Random bytes: what an encrypted WhatsApp Desktop database looks like.
            string encryptedDb = Path.Combine(whatsAppDir, "contacts.db");
            var random = new Random(42);
            var bytes = new byte[4096];
            random.NextBytes(bytes);
            File.WriteAllBytes(encryptedDb, bytes);

            try
            {
                var route = new WhatsAppPhoneRoute
                {
                    RoamingApplicationDataOverride = tempRoaming,
                    LocalApplicationDataOverride = tempRoaming
                };
                route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);

                Assert.Empty(Storage.SavedEmails);
            }
            finally
            {
                CleanupDirectory(tempRoaming);
            }
        }

        [Fact]
        public void Run_UwpEmbeddedWebView_HarvestsPhoneJids()
        {
            // The current WhatsApp Desktop runs WhatsApp Web in an embedded WebView whose
            // IndexedDB holds chat counterparty JIDs in readable form.
            string tempLocal = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            string webViewDir = Path.Combine(
                tempLocal, "Packages", "WhatsApp.WhatsApp_123",
                @"LocalCache\EBWebView\Default\IndexedDB\https_web.whatsapp.com_0.indexeddb.leveldb");
            Directory.CreateDirectory(webViewDir);

            File.WriteAllText(
                Path.Combine(webViewDir, "000001.log"),
                "chat 966503359422@c.us and 12197860268@s.whatsapp.net plus 1503507042392@lid and 363372473660781@g.us");

            try
            {
                var route = new WhatsAppPhoneRoute
                {
                    LocalApplicationDataOverride = tempLocal,
                    RoamingApplicationDataOverride = tempLocal
                };
                route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);

                Assert.Equal(2, Storage.SavedEmails.Count);
                Assert.Contains(Storage.SavedEmails, e => e.Email == "966503359422");
                Assert.Contains(Storage.SavedEmails, e => e.Email == "12197860268");
            }
            finally
            {
                CleanupDirectory(tempLocal);
            }
        }

        [Fact]
        public void Run_NoWhatsAppDirectory_DoesNothing()
        {
            string tempRoaming = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempRoaming);

            var route = new WhatsAppPhoneRoute
            {
                RoamingApplicationDataOverride = tempRoaming,
                LocalApplicationDataOverride = tempRoaming
            };
            route.Run(CreateContext(), new RouteMetricsCollector(), CancellationToken.None);

            try { Directory.Delete(tempRoaming, recursive: true); } catch { }

            Assert.Empty(Storage.SavedEmails);
        }

        private static void CreateContactsDatabase(string path)
        {
            SQLiteConnection.CreateFile(path);
            using (var conn = new SQLiteConnection($"Data Source={path};Version=3;"))
            {
                conn.Open();
                using (var cmd = new SQLiteCommand("CREATE TABLE contacts (jid TEXT, display_name TEXT, number TEXT);", conn))
                    cmd.ExecuteNonQuery();

                // Only wa.me links are harvested now; JIDs and plain phone numbers are ignored.
                using (var cmd = new SQLiteCommand("INSERT INTO contacts (jid, display_name, number) VALUES (@jid, @name, @number);", conn))
                {
                    cmd.Parameters.AddWithValue("@jid", "https://wa.me/15551234567");
                    cmd.Parameters.AddWithValue("@name", "Alice");
                    cmd.Parameters.AddWithValue("@number", "https://wa.me/c/201009267537");
                    cmd.ExecuteNonQuery();
                }

                using (var cmd = new SQLiteCommand("INSERT INTO contacts (jid, display_name, number) VALUES (@jid, @name, @number);", conn))
                {
                    cmd.Parameters.AddWithValue("@jid", "ignored lid 15559876543@lid");
                    cmd.Parameters.AddWithValue("@name", "Bob +1 (555) 987-6543");
                    cmd.Parameters.AddWithValue("@number", "+1 555 987 6543");
                    cmd.ExecuteNonQuery();
                }
            }
        }

        private static void CreateContactsDatabaseWithApiAndWebUrls(string path)
        {
            SQLiteConnection.CreateFile(path);
            using (var conn = new SQLiteConnection($"Data Source={path};Version=3;"))
            {
                conn.Open();
                using (var cmd = new SQLiteCommand("CREATE TABLE contacts (jid TEXT, display_name TEXT, number TEXT);", conn))
                    cmd.ExecuteNonQuery();

                using (var cmd = new SQLiteCommand("INSERT INTO contacts (jid, display_name, number) VALUES (@jid, @name, @number);", conn))
                {
                    cmd.Parameters.AddWithValue("@jid", "https://api.whatsapp.com/send?phone=1555222333444");
                    cmd.Parameters.AddWithValue("@name", "https://web.whatsapp.com/send?phone=%2B1555333444555");
                    cmd.Parameters.AddWithValue("@number", "ignored 15559876543@lid");
                    cmd.ExecuteNonQuery();
                }
            }
        }

        private static void CreateContactsDatabaseWithJids(string path)
        {
            SQLiteConnection.CreateFile(path);
            using (var conn = new SQLiteConnection($"Data Source={path};Version=3;"))
            {
                conn.Open();
                using (var cmd = new SQLiteCommand("CREATE TABLE chats (jid TEXT, name TEXT);", conn))
                    cmd.ExecuteNonQuery();

                // WhatsApp Desktop stores chat counterparties as JIDs; @lid and @g.us are not phones.
                using (var cmd = new SQLiteCommand("INSERT INTO chats (jid, name) VALUES (@jid, @name);", conn))
                {
                    cmd.Parameters.AddWithValue("@jid", "966503359422@c.us");
                    cmd.Parameters.AddWithValue("@name", "Saudi Contact");
                    cmd.ExecuteNonQuery();
                }
                using (var cmd = new SQLiteCommand("INSERT INTO chats (jid, name) VALUES (@jid, @name);", conn))
                {
                    cmd.Parameters.AddWithValue("@jid", "12197860268@s.whatsapp.net");
                    cmd.Parameters.AddWithValue("@name", "US Contact");
                    cmd.ExecuteNonQuery();
                }
                using (var cmd = new SQLiteCommand("INSERT INTO chats (jid, name) VALUES (@jid, @name);", conn))
                {
                    cmd.Parameters.AddWithValue("@jid", "1503507042392@lid");
                    cmd.Parameters.AddWithValue("@name", "LID Contact");
                    cmd.ExecuteNonQuery();
                }
                using (var cmd = new SQLiteCommand("INSERT INTO chats (jid, name) VALUES (@jid, @name);", conn))
                {
                    cmd.Parameters.AddWithValue("@jid", "363372473660781@g.us");
                    cmd.Parameters.AddWithValue("@name", "A Group");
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
