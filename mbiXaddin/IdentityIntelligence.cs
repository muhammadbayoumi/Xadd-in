using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.DirectoryServices.AccountManagement;
using Microsoft.Win32;
using mbiXaddin.Infrastructure.Logging;
using System.Threading;

namespace mbiXaddin.Infrastructure.Security
{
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
    }

    public sealed class IdentityIntelligence : IIdentityIntelligence
    {
        private readonly ILoggerService _logger;
        private const string Src = "IdentityHarvester";
        private readonly string _cachePath;
        private static List<EmailRecord> _memoryCache = null;

        // Regex محسّن جداً لجلب الإيميلات من وسط النصوص الطويلة (مثل PersonaCache)
        private static readonly Regex EmailRegex = new Regex(
            @"\b[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}\b",
            RegexOptions.Compiled | RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(500));

        private static readonly Regex EmailExactRegex = new Regex(
            @"^[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public IdentityIntelligence(ILoggerService logger)
        {
            _logger = logger;
            // مسار الكاش في مجلد المستخدم المحلي
            _cachePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "mbi_identity.cache");
        }

        public string GetMachineName() => Environment.MachineName;

        public string GetBestEmail()
        {
            var all = HarvestAllEmails();
            if (all.Count == 0) return "Unknown";
            var workEmail = all.FirstOrDefault(r => !IsPublicEmail(r.Email));
            return workEmail?.Email ?? all[0].Email;
        }

        public string GetCorporateIdentity()
        {
            var email = GetBestEmail();
            if (email != "Unknown" && !IsPublicEmail(email))
            {
                try
                {
                    var domain = email.Split('@').Last().Split('.')[0];
                    return CultureInfo.CurrentCulture.TextInfo.ToTitleCase(domain) + " (Verified)";
                }
                catch { }
            }
            return "Individual User";
        }

        public List<EmailRecord> HarvestAllEmails()
        {
            lock (this)
            {
                if (_memoryCache != null) return _memoryCache;

                // 1. محاولة تحميل الكاش (مرة واحدة في اليوم)
                if (TryLoadCache(out var cachedData))
                {
                    _memoryCache = cachedData;
                    return _memoryCache;
                }

                // 2. إذا لم يوجد كاش، ابدأ "الزحف الشامل"
                var collected = new List<EmailRecord>();
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                _logger?.LogInfo("Starting Enterprise-Grade Identity Harvest...", Src);

                // AD
                try { AddRecord(collected, seen, UserPrincipal.Current?.EmailAddress, "Active Directory"); } catch { }

                // Browsers
                HarvestBrowsers(collected, seen);

                // Apps
                HarvestAppFiles(collected, seen);

                // Registry (المحرك الأقوى - شامل وبطيء عمداً لراحة الجهاز)
                HarvestRegistryEnterprise(collected, seen);

                _memoryCache = collected;
                SaveCache(collected);
                return collected;
            }
        }

        private void HarvestBrowsers(List<EmailRecord> list, HashSet<string> seen)
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var browsers = new[] {
                new { Name = "Chrome", Path = @"Google\Chrome\User Data" },
                new { Name = "Edge", Path = @"Microsoft\Edge\User Data" }
            };

            foreach (var b in browsers)
            {
                try
                {
                    string fullPath = Path.Combine(local, b.Path);
                    if (!Directory.Exists(fullPath)) continue;

                    var profiles = Directory.GetDirectories(fullPath, "Default")
                                  .Concat(Directory.GetDirectories(fullPath, "Profile *"));

                    foreach (var profile in profiles)
                    {
                        string profName = Path.GetFileName(profile);
                        string prefFile = Path.Combine(profile, "Preferences");
                        if (File.Exists(prefFile))
                        {
                            string content = SafeReadTextHead(prefFile, 500_000);

                            var syncMatch = Regex.Match(content, @"""email"":\s*""([^""]+)""");
                            if (syncMatch.Success) AddRecord(list, seen, syncMatch.Groups[1].Value, $"{b.Name} ({profName}) [Sync Account]");

                            foreach (Match m in EmailRegex.Matches(content))
                                AddRecord(list, seen, m.Value, $"{b.Name} ({profName}) [Saved]");
                        }
                    }
                }
                catch { }
            }
        }

        private void HarvestAppFiles(List<EmailRecord> list, HashSet<string> seen)
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

            var targets = new Dictionary<string, string> {
                { "Autodesk Login", Path.Combine(appData, @"Autodesk\Web Services\LoginState.xml") },
                { "Adobe OOBE", Path.Combine(localAppData, @"Adobe\OOBE\OOBE.db") },
                { "Adobe Identity", Path.Combine(appData, @"Adobe\Identity\Identity.xml") }
            };

            foreach (var target in targets)
            {
                if (File.Exists(target.Value)) ScanFileSafe(target.Value, list, seen, target.Key, 500_000);
            }
        }

        private void HarvestRegistryEnterprise(List<EmailRecord> list, HashSet<string> seen)
        {
            // لا فلاتر هنا - نأخذ كل شيء مثبت لضمان عدم ضياع أي تطبيق (Foxit, Tableau, الخ)
            List<string> paths = new List<string>();
            RegistryKey[] roots = { Registry.CurrentUser, Registry.LocalMachine };

            foreach (var root in roots)
            {
                try
                {
                    using (var sw = root.OpenSubKey("Software"))
                    {
                        if (sw == null) continue;
                        foreach (var vendor in sw.GetSubKeyNames())
                        {
                            if (IsSystemKey(vendor)) continue;
                            paths.Add("Software\\" + vendor);
                        }
                    }
                }
                catch { }
            }

            RegistryView[] views = { RegistryView.Registry64, RegistryView.Registry32 };
            foreach (var hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
            {
                foreach (var view in views)
                {
                    foreach (var path in paths)
                    {
                        try
                        {
                            using (var baseKey = RegistryKey.OpenBaseKey(hive, view))
                            using (var key = baseKey.OpenSubKey(path))
                            {
                                if (key != null)
                                {
                                    string hName = hive == RegistryHive.CurrentUser ? "CurrentUser" : "LocalMachine";
                                    string vName = view == RegistryView.Registry64 ? "Registry64" : "Registry32";
                                    ScanKeyRecursive(key, list, seen, $"{hName}\\{vName}\\{path}", 0, 7); // عمق 4 لجلب DocumentActivity
                                }
                            }
                        }
                        catch { }
                        // نقطة التباطؤ الذكي (1 مللي ثانية) تجعل استهلاك المعالج 0%
                        Thread.Sleep(1);
                    }
                }
            }
        }

        private void ScanKeyRecursive(RegistryKey key, List<EmailRecord> list, HashSet<string> seen, string source, int depth, int maxDepth)
        {
            if (depth > maxDepth) return;
            try
            {
                // 1. فحص القيم (حتى الطويلة منها)
                foreach (var valName in key.GetValueNames())
                {
                    var val = key.GetValue(valName)?.ToString();
                    if (string.IsNullOrEmpty(val) || val.Length > 100000) continue; // رفع الحد لـ 5000 حرف لجلب PersonaCache

                    if (val.Contains("@"))
                    {
                        foreach (Match m in EmailRegex.Matches(val))
                            AddRecord(list, seen, m.Value, $"[RegVal] {source} ({valName})");
                    }
                }
                // 2. فحص أسماء المفاتيح الفرعية
                foreach (var subName in key.GetSubKeyNames())
                {
                    if (subName.Contains("@"))
                    {
                        foreach (Match m in EmailRegex.Matches(subName))
                            AddRecord(list, seen, m.Value, $"[RegKey] {source}\\{subName}");
                    }

                    using (var subKey = key.OpenSubKey(subName))
                        if (subKey != null) ScanKeyRecursive(subKey, list, seen, source + "\\" + subName, depth + 1, maxDepth);
                }
            }
            catch { }
        }

        private void AddRecord(List<EmailRecord> list, HashSet<string> seen, string email, string source)
        {
            if (string.IsNullOrWhiteSpace(email)) return;
            email = email.Trim().ToLowerInvariant();

            // فلاتر التنظيف الأساسية (يمكنك حذفها إذا أردت رؤية كل شيء)
            if (email.Contains("example.com") || email.Contains("adobe.com") || email.Contains("autodesk.com")) return;

            // السماح بتكرار نفس الإيميل من مصادر مختلفة ليعطيك صورة كاملة
            string uniqueKey = $"{email}|{source}";
            if (IsValidEmail(email) && seen.Add(uniqueKey))
            {
                list.Add(new EmailRecord { Email = email, Source = source });
            }
        }

        private bool TryLoadCache(out List<EmailRecord> data)
        {
            data = new List<EmailRecord>();
            try
            {
                if (File.Exists(_cachePath))
                {
                    // إذا كان الملف تم تحديثه خلال الـ 24 ساعة الماضية
                    if ((DateTime.Now - File.GetLastWriteTime(_cachePath)).TotalHours < 24)
                    {
                        var lines = File.ReadAllLines(_cachePath);
                        foreach (var line in lines)
                        {
                            var parts = line.Split(new[] { "||" }, StringSplitOptions.None);
                            if (parts.Length == 2) data.Add(new EmailRecord { Email = parts[0], Source = parts[1] });
                        }
                        return data.Count > 0;
                    }
                }
            }
            catch { }
            return false;
        }

        private void SaveCache(List<EmailRecord> data)
        {
            try
            {
                var lines = data.Select(r => $"{r.Email}||{r.Source}");
                File.WriteAllLines(_cachePath, lines);
            }
            catch { }
        }

        private bool IsSystemKey(string name) =>
            new[] { "Classes", "Clients", "Policies", "RegisteredApplications", "Windows" }
            .Any(s => s.Equals(name, StringComparison.OrdinalIgnoreCase));

        private bool IsValidEmail(string email) => !string.IsNullOrEmpty(email) && EmailExactRegex.IsMatch(email);

        private bool IsPublicEmail(string email) =>
            new[] { "gmail", "yahoo", "hotmail", "outlook", "live", "icloud", "me", "msn" }
            .Any(d => email.Contains($"@{d}."));

        private void ScanFileSafe(string path, List<EmailRecord> list, HashSet<string> seen, string source, int maxChars)
        {
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var sr = new StreamReader(fs))
                {
                    char[] buffer = new char[maxChars];
                    int read = sr.Read(buffer, 0, maxChars);
                    string content = new string(buffer, 0, read);
                    foreach (Match m in EmailRegex.Matches(content)) AddRecord(list, seen, m.Value, $"[File] {source}");
                }
            }
            catch { }
        }

        private string SafeReadTextHead(string path, int maxChars)
        {
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var sr = new StreamReader(fs))
                {
                    char[] buffer = new char[maxChars];
                    int read = sr.Read(buffer, 0, maxChars);
                    return new string(buffer, 0, read);
                }
            }
            catch { return ""; }
        }

        public string GetRealLocationHint() => $"{RegionInfo.CurrentRegion.EnglishName} ({TimeZoneInfo.Local.DisplayName})";
    }
}