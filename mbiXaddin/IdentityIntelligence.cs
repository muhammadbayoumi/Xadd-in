using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.DirectoryServices.AccountManagement; // Reference: System.DirectoryServices.AccountManagement
using Microsoft.Win32;
using mbiXaddin.Infrastructure.Logging;

namespace mbiXaddin.Infrastructure.Security
{
    // كلاس بسيط لتخزين الإيميل ومكان العثور عليه
    public class EmailRecord
    {
        public string Source { get; set; }
        public string Email { get; set; }
    }

    public interface IIdentityIntelligence
    {
        string GetMachineName();
        string GetCorporateIdentity();
        string GetBestEmail();
        List<EmailRecord> HarvestAllEmails();
        string GetRealLocationHint();
        string GetOfficeIdentity(Microsoft.Office.Interop.Excel.Application excelApp);
    }

    public sealed class IdentityIntelligence : IIdentityIntelligence
    {
        private readonly ILoggerService _logger;
        private const string Src = "IdentityHarvester";

        // Regex سريع للعثور على الإيميلات داخل أي نص
        private static readonly Regex EmailRegex = new Regex(
            @"\b[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}\b",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        // Regex للتحقق أن النص كله إيميل (ليس جزءًا)
        private static readonly Regex EmailExactRegex = new Regex(
            @"^[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex JsonEmailFieldRegex = new Regex(
            "\"email\"\\s*:\\s*\"([^\"]+)\"",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        // مزودات بريد عامة (قارن أول label فقط: gmail.com -> gmail)
        private static readonly HashSet<string> PublicProviders =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "gmail","yahoo","hotmail","outlook","live","icloud","me","msn","aol",
                "protonmail","proton","gmx","yandex","zoho","fastmail","tuta","tutanota",
                "mailinator","inbox","qq","163","126","naver","daum","rediffmail","seznam",
                "libero","virgilio","laposte","btinternet","orange","wanadoo","telia",
                "telenet","rogers","shaw","cox","comcast","verizon"
            };

        // كلمات شائعة لأسماء قيم قد تحمل بريد/UPN
        private static readonly string[] RegistryInterestingValueNameHints =
        {
            "email","e-mail","upn","userprincipalname","user","username","account",
            "signin","sign-in","login","identity","windowsliveid","liveid","aad","microsoftaccount"
        };

        // كاش لتجنب IO/Registry scan المتكرر
        private List<EmailRecord> _cache;
        private DateTime _cacheAtUtc;
        private static readonly TimeSpan DefaultCacheTtl = TimeSpan.FromMinutes(10);

        public IdentityIntelligence(ILoggerService logger)
        {
            _logger = logger;
        }

        public string GetMachineName()
        {
            return Environment.MachineName;
        }

        public string GetBestEmail()
        {
            var records = HarvestAllEmailsCached(null);

            // أفضلية: إيميل غير Public
            for (int i = 0; i < records.Count; i++)
            {
                var email = records[i].Email;
                var domain = GetDomain(email);
                var firstLabel = GetFirstLabel(domain);

                if (!IsPublicEmail(firstLabel))
                    return email;
            }

            return records.Count > 0 ? records[0].Email : "Unknown";
        }

        public string GetCorporateIdentity()
        {
            string email = GetBestEmail();
            if (!string.Equals(email, "Unknown", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    var domain = GetDomain(email);
                    var firstLabel = GetFirstLabel(domain);
                    if (!string.IsNullOrWhiteSpace(firstLabel) && !IsPublicEmail(firstLabel))
                        return FormatCompanyName(firstLabel) + " (Verified Email)";
                }
                catch (Exception ex)
                {
                    _logger?.LogDebug("GetCorporateIdentity email parse error: " + ex.Message, Src);
                }
            }

            // Fallback: الدومين الشبكي
            try
            {
                string domain = System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties().DomainName;
                if (!string.IsNullOrWhiteSpace(domain) &&
                    !domain.Equals("localdomain", StringComparison.OrdinalIgnoreCase))
                {
                    var firstLabel = GetFirstLabel(domain);
                    if (!string.IsNullOrWhiteSpace(firstLabel))
                        return FormatCompanyName(firstLabel) + " (Network Domain)";
                }
            }
            catch (Exception ex)
            {
                _logger?.LogDebug("GetCorporateIdentity network domain error: " + ex.Message, Src);
            }

            return "Individual User";
        }

        /// <summary>
        /// Public: يقوم بحصاد فعلي (بدون كاش) - لو تريد الكاش استخدم GetBestEmail/GetCorporateIdentity.
        /// </summary>
        public List<EmailRecord> HarvestAllEmails()
        {
            return HarvestAllEmailsNoCache();
        }

        // ---------------------------------------------------------------------------------------
        // Caching
        // ---------------------------------------------------------------------------------------
        private List<EmailRecord> HarvestAllEmailsCached(TimeSpan? ttl)
        {
            if (ttl == null)
                ttl = DefaultCacheTtl;

            if (_cache != null && DateTime.UtcNow - _cacheAtUtc < ttl.Value)
            {
                _logger?.LogDebug(
                    "Using cached harvest results (age=" + (DateTime.UtcNow - _cacheAtUtc).TotalSeconds.ToString("0") + "s).",
                    Src);
                return _cache;
            }

            _cache = HarvestAllEmailsNoCache();
            _cacheAtUtc = DateTime.UtcNow;
            return _cache;
        }

        // ---------------------------------------------------------------------------------------
        // Main Harvest (No Cache)
        // ---------------------------------------------------------------------------------------
        private List<EmailRecord> HarvestAllEmailsNoCache()
        {
            _logger?.LogDebug(">>> STARTING SOURCE-AWARE HARVEST <<<", Src);

            var collected = new List<EmailRecord>();

            // dedupe: نفس (email + source) case-insensitive
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 1) Active Directory
            try
            {
                var up = UserPrincipal.Current;
                if (up != null && IsValidEmail(up.EmailAddress))
                {
                    AddRecord(collected, seen, NormalizeEmail(up.EmailAddress), "Active Directory");
                }
            }
            catch (Exception ex)
            {
                _logger?.LogDebug("AD read error: " + ex.Message, Src);
            }

            // 2) Autodesk (Local + Roaming)
            HarvestAutodesk(collected, seen);

            // 3) Browsers (Chrome + Edge / All Profiles)
            HarvestBrowsers(collected, seen);

            // 4) Registry
            HarvestRegistry(collected, seen);

            _logger?.LogInfo("Harvest complete. Found " + collected.Count + " records.", Src);
            return collected;
        }

        // ---------------------------------------------------------------------------------------
        // Harvesting Strategies
        // ---------------------------------------------------------------------------------------
        private void HarvestAutodesk(List<EmailRecord> list, HashSet<string> seen)
        {
            string[] roots =
            {
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
            };

            for (int i = 0; i < roots.Length; i++)
            {
                var root = roots[i];
                try
                {
                    string path = Path.Combine(root, @"Autodesk\Web Services\LoginState.xml");
                    if (!File.Exists(path)) continue;

                    string content = SafeReadAllText(path, 2_000_000);
                    foreach (Match m in EmailRegex.Matches(content))
                    {
                        var email = NormalizeEmail(m.Value);
                        if (IsValidEmail(email))
                            AddRecord(list, seen, email, "Autodesk Login");
                    }
                }
                catch (Exception ex)
                {
                    _logger?.LogDebug("Autodesk scan error: " + ex.Message, Src);
                }
            }
        }

        private void HarvestBrowsers(List<EmailRecord> list, HashSet<string> seen)
        {
            var browsers = new Dictionary<string, string>
            {
                { "Chrome", @"Google\Chrome\User Data" },
                { "Edge",   @"Microsoft\Edge\User Data" }
            };

            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

            foreach (var browser in browsers)
            {
                try
                {
                    string userDataPath = Path.Combine(localAppData, browser.Value);
                    if (!Directory.Exists(userDataPath)) continue;

                    foreach (var dir in SafeGetDirectories(userDataPath))
                    {
                        var dirName = new DirectoryInfo(dir).Name;

                        if (dirName.Equals("Default", StringComparison.OrdinalIgnoreCase) ||
                            dirName.StartsWith("Profile", StringComparison.OrdinalIgnoreCase))
                        {
                            string prefPath = Path.Combine(dir, "Preferences");
                            if (File.Exists(prefPath))
                                ScanBrowserFile(prefPath, list, seen, browser.Key + " (" + dirName + ")");
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger?.LogDebug("Browser Scan Error (" + browser.Key + "): " + ex.Message, Src);
                }
            }
        }

        private void ScanBrowserFile(string path, List<EmailRecord> list, HashSet<string> seen, string sourceName)
        {
            try
            {
                // اقرأ رأس الملف فقط (Preferences ممكن يكون كبير)
                string content = SafeReadTextHead(path, 256_000);

                // 1) حساب المزامنة
                var match = JsonEmailFieldRegex.Match(content);
                string syncEmail = null;

                if (match.Success)
                {
                    syncEmail = NormalizeEmail(match.Groups[1].Value);
                    if (IsValidEmail(syncEmail))
                        AddRecord(list, seen, syncEmail, sourceName + " [Sync Account]");
                }

                // 2) أي إيميل آخر محفوظ
                foreach (Match m in EmailRegex.Matches(content))
                {
                    var email = NormalizeEmail(m.Value);
                    if (!IsValidEmail(email)) continue;

                    if (email.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                        email.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                        email.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase) ||
                        email.EndsWith(".webp", StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (syncEmail == null || !email.Equals(syncEmail, StringComparison.OrdinalIgnoreCase))
                        AddRecord(list, seen, email, sourceName + " [Saved]");
                }
            }
            catch (Exception ex)
            {
                _logger?.LogDebug("ScanBrowserFile error: " + ex.Message, Src);
            }
        }

        private void HarvestRegistry(List<EmailRecord> list, HashSet<string> seen)
        {
            // relative paths (بدون HKLM/HKCU prefix)
            string[] paths =
            {
                // --- Identity / AAD / WAM / Token Broker ---
                @"SOFTWARE\Microsoft\IdentityCRL\UserExtendedProperties",
                @"SOFTWARE\Microsoft\IdentityCRL\StoredIdentities",
                @"SOFTWARE\Microsoft\IdentityCRL\TokenBroker",
                @"SOFTWARE\Microsoft\IdentityStore\Cache",
                @"SOFTWARE\Microsoft\IdentityStore\LogonCache",
                @"SOFTWARE\Microsoft\IdentityStore\Providers",
                @"SOFTWARE\Microsoft\IdentityStore\Sessions",

                // --- Windows sign-in / accounts ---
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Authentication\LogonUI",
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Authentication\LogonUI\SessionData",
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\AccountPicture\Users",
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\AccountState",
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\AccountState\Users",
                @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon",

                // --- Office identity ---
                @"Software\Microsoft\Office\16.0\Common\Identity\Identities",
                @"Software\Microsoft\Office\16.0\Common\Identity\Profiles",
                @"Software\Microsoft\Office\16.0\Common\Identity",
                @"Software\Microsoft\Office\15.0\Common\Identity\Identities",
                @"Software\Microsoft\Office\15.0\Common\Identity\Profiles",
                @"Software\Microsoft\Office\15.0\Common\Identity",
                @"Software\Microsoft\Office\14.0\Common\Identity\Identities",
                @"Software\Microsoft\Office\14.0\Common\Identity\Profiles",
                @"Software\Microsoft\Office\14.0\Common\Identity",

                // --- Outlook / MAPI profiles ---
                @"Software\Microsoft\Office\16.0\Outlook\Profiles",
                @"Software\Microsoft\Office\16.0\Outlook\AutoDiscover",
                @"Software\Microsoft\Office\16.0\Outlook\RPC",
                @"Software\Microsoft\Office\15.0\Outlook\Profiles",
                @"Software\Microsoft\Office\15.0\Outlook\AutoDiscover",
                @"Software\Microsoft\Office\15.0\Outlook\RPC",
                @"Software\Microsoft\Windows NT\CurrentVersion\Windows Messaging Subsystem\Profiles",
                @"Software\Microsoft\Windows Messaging Subsystem\Profiles",

                // --- OneDrive accounts ---
                @"Software\Microsoft\OneDrive",
                @"Software\Microsoft\OneDrive\Accounts",
                @"Software\Microsoft\OneDrive\Accounts\Personal",
                @"Software\Microsoft\OneDrive\Accounts\Business1",
                @"Software\Microsoft\OneDrive\Accounts\Business2",
                @"Software\Microsoft\OneDrive\Accounts\Business3",
                @"Software\Microsoft\OneDrive\Accounts\Business4",

                // --- Teams / Lync / Skype for Business ---
                @"Software\Microsoft\Office\Teams",
                @"Software\Microsoft\Office\16.0\Lync",
                @"Software\Microsoft\Office\15.0\Lync",
                @"Software\Microsoft\Office\16.0\Skype",
                @"Software\Microsoft\Office\15.0\Skype",

                // --- IE legacy autocomplete ---
                @"Software\Microsoft\Internet Explorer\IntelliForms\Storage2",
                @"Software\Microsoft\Internet Explorer\IntelliForms\SPW",

                // --- Active Setup ---
                @"Software\Microsoft\Active Setup\Installed Components",
                @"SOFTWARE\WOW6432Node\Microsoft\Active Setup\Installed Components",

                // --- Vendor roots (engineering apps) ---
                @"SOFTWARE\Autodesk",
                @"SOFTWARE\Dassault Systemes",
                @"SOFTWARE\SolidWorks",
                @"SOFTWARE\Siemens",
                @"SOFTWARE\PTC",
                @"SOFTWARE\ANSYS",
                @"SOFTWARE\Bentley",
                @"SOFTWARE\Altair",
                @"SOFTWARE\COMSOL",
                @"SOFTWARE\MathWorks",
                @"SOFTWARE\Cadence Design Systems",
                @"SOFTWARE\Altium",
                @"SOFTWARE\AspenTech",
                @"SOFTWARE\ESRI",

                // --- 32-bit vendor roots ---
                @"SOFTWARE\WOW6432Node\Autodesk",
                @"SOFTWARE\WOW6432Node\Dassault Systemes",
                @"SOFTWARE\WOW6432Node\SolidWorks",
                @"SOFTWARE\WOW6432Node\Siemens",
                @"SOFTWARE\WOW6432Node\PTC",
                @"SOFTWARE\WOW6432Node\ANSYS",
                @"SOFTWARE\WOW6432Node\Bentley",
                @"SOFTWARE\WOW6432Node\Altair",
                @"SOFTWARE\WOW6432Node\COMSOL",
                @"SOFTWARE\WOW6432Node\MathWorks",
                @"SOFTWARE\WOW6432Node\Cadence Design Systems",
                @"SOFTWARE\WOW6432Node\Altium",
                @"SOFTWARE\WOW6432Node\AspenTech",
                @"SOFTWARE\WOW6432Node\ESRI"
            };

            RegistryView[] views;
            if (Environment.Is64BitOperatingSystem)
                views = new[] { RegistryView.Registry64, RegistryView.Registry32 };
            else
                views = new[] { RegistryView.Default };

            for (int p = 0; p < paths.Length; p++)
            {
                var path = paths[p];
                int maxDepth = GetDepthForPath(path);

                for (int v = 0; v < views.Length; v++)
                {
                    var view = views[v];

                    ScanRegistryRoot(RegistryHive.CurrentUser, view, path, list, seen, maxDepth);
                    ScanRegistryRoot(RegistryHive.LocalMachine, view, path, list, seen, maxDepth);
                }
            }
        }

        private int GetDepthForPath(string p)
        {
            if (p.IndexOf(@"\Microsoft\Identity", StringComparison.OrdinalIgnoreCase) >= 0) return 4;
            if (p.IndexOf(@"\Office\", StringComparison.OrdinalIgnoreCase) >= 0) return 4;
            if (p.IndexOf(@"\Outlook\", StringComparison.OrdinalIgnoreCase) >= 0) return 4;
            if (p.IndexOf(@"\OneDrive", StringComparison.OrdinalIgnoreCase) >= 0) return 4;

            // Vendor roots كبيرة: خفف العمق
            if (p.StartsWith(@"SOFTWARE\Autodesk", StringComparison.OrdinalIgnoreCase)) return 2;
            if (p.StartsWith(@"SOFTWARE\WOW6432Node", StringComparison.OrdinalIgnoreCase)) return 2;
            if (p.StartsWith(@"SOFTWARE\Dassault", StringComparison.OrdinalIgnoreCase)) return 2;
            if (p.StartsWith(@"SOFTWARE\SolidWorks", StringComparison.OrdinalIgnoreCase)) return 2;
            if (p.StartsWith(@"SOFTWARE\Siemens", StringComparison.OrdinalIgnoreCase)) return 2;
            if (p.StartsWith(@"SOFTWARE\PTC", StringComparison.OrdinalIgnoreCase)) return 2;
            if (p.StartsWith(@"SOFTWARE\ANSYS", StringComparison.OrdinalIgnoreCase)) return 2;
            if (p.StartsWith(@"SOFTWARE\Bentley", StringComparison.OrdinalIgnoreCase)) return 2;
            if (p.StartsWith(@"SOFTWARE\Altair", StringComparison.OrdinalIgnoreCase)) return 2;
            if (p.StartsWith(@"SOFTWARE\COMSOL", StringComparison.OrdinalIgnoreCase)) return 2;
            if (p.StartsWith(@"SOFTWARE\MathWorks", StringComparison.OrdinalIgnoreCase)) return 2;
            if (p.StartsWith(@"SOFTWARE\Cadence", StringComparison.OrdinalIgnoreCase)) return 2;
            if (p.StartsWith(@"SOFTWARE\Altium", StringComparison.OrdinalIgnoreCase)) return 2;
            if (p.StartsWith(@"SOFTWARE\AspenTech", StringComparison.OrdinalIgnoreCase)) return 2;
            if (p.StartsWith(@"SOFTWARE\ESRI", StringComparison.OrdinalIgnoreCase)) return 2;

            return 3;
        }

        private void ScanRegistryRoot(
            RegistryHive hive,
            RegistryView view,
            string path,
            List<EmailRecord> list,
            HashSet<string> seen,
            int maxDepth)
        {
            try
            {
                using (var baseKey = RegistryKey.OpenBaseKey(hive, view))
                using (var key = baseKey.OpenSubKey(path))
                {
                    if (key == null) return;

                    _logger?.LogDebug("Scanning " + hive + " (" + view + ")\\" + path + " depth=" + maxDepth, Src);
                    ScanRegistryKey(key, list, seen, hive + " (" + view + ")", maxDepth, 0);
                }
            }
            catch (Exception ex)
            {
                _logger?.LogDebug("Registry scan error (" + hive + " " + view + " " + path + "): " + ex.Message, Src);
            }
        }

        private void ScanRegistryKey(
            RegistryKey key,
            List<EmailRecord> list,
            HashSet<string> seen,
            string rootSource,
            int maxDepth,
            int depth)
        {
            // 1) فحص القيم
            try
            {
                var valueNames = key.GetValueNames();
                for (int i = 0; i < valueNames.Length; i++)
                {
                    var valueName = valueNames[i];
                    object valObj = null;

                    try { valObj = key.GetValue(valueName); }
                    catch { /* ignore */ }

                    bool interestingName = IsInterestingValueName(valueName);

                    if (valObj is string s)
                    {
                        if (interestingName)
                            ExtractEmailsFromText(s, list, seen, rootSource + " [Reg:" + key.Name + "] " + valueName, false);
                        else
                            ExtractEmailsFromText(s, list, seen, rootSource + " [Reg:" + key.Name + "] " + valueName, true);
                    }
                    else if (valObj is string[] arr)
                    {
                        for (int a = 0; a < arr.Length; a++)
                            ExtractEmailsFromText(arr[a] ?? "", list, seen, rootSource + " [Reg:" + key.Name + "] " + valueName, false);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger?.LogDebug("Registry values scan error (" + key.Name + "): " + ex.Message, Src);
            }

            // 2) الإيميل في اسم subkey نفسه (نادر)
            try
            {
                var subNames = key.GetSubKeyNames();
                for (int s = 0; s < subNames.Length; s++)
                {
                    var subName = subNames[s];
                    if (IsValidEmail(subName))
                        AddRecord(list, seen, NormalizeEmail(subName), rootSource + " [RegSubKeyName:" + key.Name + "]");
                }
            }
            catch { /* ignore */ }

            // 3) Recursion محدود
            if (depth >= maxDepth) return;

            try
            {
                var subKeyNames = key.GetSubKeyNames();
                for (int i = 0; i < subKeyNames.Length; i++)
                {
                    var subName = subKeyNames[i];
                    try
                    {
                        using (var sub = key.OpenSubKey(subName))
                        {
                            if (sub != null)
                                ScanRegistryKey(sub, list, seen, rootSource, maxDepth, depth + 1);
                        }
                    }
                    catch { /* ignore */ }
                }
            }
            catch { /* ignore */ }
        }

        private void ExtractEmailsFromText(
            string text,
            List<EmailRecord> list,
            HashSet<string> seen,
            string source,
            bool lightMode)
        {
            if (string.IsNullOrWhiteSpace(text)) return;

            // lightMode: لتقليل الحمل على القيم غير المهمة
            if (lightMode && text.Length > 4096)
                text = text.Substring(0, 4096);

            foreach (Match m in EmailRegex.Matches(text))
            {
                var email = NormalizeEmail(m.Value);
                if (IsValidEmail(email))
                    AddRecord(list, seen, email, source);
            }
        }

        private bool IsInterestingValueName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;

            for (int i = 0; i < RegistryInterestingValueNameHints.Length; i++)
            {
                if (name.IndexOf(RegistryInterestingValueNameHints[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private void AddRecord(List<EmailRecord> list, HashSet<string> seen, string email, string source)
        {
            email = NormalizeEmail(email);
            if (!IsValidEmail(email)) return;

            // key: email|source
            var k = email.ToLowerInvariant() + "|" + (source ?? "").ToLowerInvariant();
            if (!seen.Add(k)) return;

            list.Add(new EmailRecord { Source = source, Email = email });
        }

        // ---------------------------------------------------------------------------------------
        // Helpers
        // ---------------------------------------------------------------------------------------
        public string GetRealLocationHint()
        {
            try
            {
                var r = RegionInfo.CurrentRegion;
                return r.EnglishName + " (" + r.TwoLetterISORegionName + ") | " + TimeZoneInfo.Local.DisplayName;
            }
            catch (Exception ex)
            {
                _logger?.LogDebug("GetRealLocationHint error: " + ex.Message, Src);
                return "Unknown";
            }
        }

        public string GetOfficeIdentity(Microsoft.Office.Interop.Excel.Application excelApp)
        {
            try { return excelApp != null ? excelApp.UserName : null; }
            catch (Exception ex)
            {
                _logger?.LogDebug("GetOfficeIdentity error: " + ex.Message, Src);
                return null;
            }
        }

        private static string NormalizeEmail(string email)
        {
            return (email ?? "").Trim();
        }

        private bool IsValidEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email)) return false;
            return EmailExactRegex.IsMatch(email.Trim());
        }

        private bool IsPublicEmail(string firstLabelOrDomain)
        {
            if (string.IsNullOrWhiteSpace(firstLabelOrDomain)) return false;

            var firstLabel = GetFirstLabel(firstLabelOrDomain);
            if (string.IsNullOrWhiteSpace(firstLabel)) return false;

            return PublicProviders.Contains(firstLabel);
        }

        private static string GetDomain(string email)
        {
            if (string.IsNullOrWhiteSpace(email)) return "";
            int at = email.IndexOf('@');
            if (at <= 0 || at >= email.Length - 1) return "";
            return email.Substring(at + 1).Trim();
        }

        private static string GetFirstLabel(string domain)
        {
            if (string.IsNullOrWhiteSpace(domain)) return "";
            domain = domain.Trim().Trim('.');

            int slash = domain.IndexOfAny(new[] { '/', '\\', ' ' });
            if (slash > 0) domain = domain.Substring(0, slash);

            var parts = domain.Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries);
            return parts.Length > 0 ? parts[0] : "";
        }

        private string FormatCompanyName(string raw)
        {
            raw = (raw ?? "").ToLowerInvariant().Trim();
            if (raw.Length == 0) return "";
            return CultureInfo.CurrentCulture.TextInfo.ToTitleCase(raw);
        }

        private static IEnumerable<string> SafeGetDirectories(string path)
        {
            try { return Directory.GetDirectories(path); }
            catch { return new string[0]; }
        }

        private static string SafeReadTextHead(string filePath, int maxChars)
        {
            var sb = new StringBuilder(Math.Min(maxChars, 4096));
            char[] buffer = new char[8192];

            using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var sr = new StreamReader(fs, Encoding.UTF8, true))
            {
                while (sb.Length < maxChars)
                {
                    int toRead = Math.Min(buffer.Length, maxChars - sb.Length);
                    int read = sr.Read(buffer, 0, toRead);
                    if (read <= 0) break;
                    sb.Append(buffer, 0, read);
                }
            }

            return sb.ToString();
        }

        private static string SafeReadAllText(string filePath, int maxBytes)
        {
            using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                if (fs.Length > maxBytes)
                {
                    byte[] bytes = new byte[maxBytes];
                    int read = fs.Read(bytes, 0, bytes.Length);
                    return Encoding.UTF8.GetString(bytes, 0, read);
                }

                using (var sr = new StreamReader(fs, Encoding.UTF8, true))
                {
                    return sr.ReadToEnd();
                }
            }
        }
    }
}
